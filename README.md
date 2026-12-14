# DSA-StudentSearchSystem

Hệ thống quản lý và tra cứu sinh viên (MSSV, họ tên, GPA thang 4) cho môn **Cấu trúc dữ liệu và Giải thuật**.
Mọi cấu trúc dữ liệu đều **tự cài đặt**: `Core/` và `Services/` không dùng `List`, `Dictionary`, `HashSet`,
`SortedDictionary` hay LINQ. Giao diện web viết bằng Blazor Server, đã thử với **1 triệu sinh viên**.

## Mục lục

- [Yêu cầu và cách chạy](#yêu-cầu-và-cách-chạy)
- [Cấu trúc thư mục](#cấu-trúc-thư-mục)
- [Cấu trúc dữ liệu và thuật toán](#cấu-trúc-dữ-liệu-và-thuật-toán)
- [Độ phức tạp](#độ-phức-tạp)
- [Giao diện](#giao-diện)
- [Tối ưu cho dữ liệu lớn](#tối-ưu-cho-dữ-liệu-lớn)
- [Kiểm thử](#kiểm-thử)
- [Định dạng dữ liệu](#định-dạng-dữ-liệu)

## Yêu cầu và cách chạy

Cần [.NET SDK 10](https://dotnet.microsoft.com/download) trở lên.

```bash
# Giao diện web: mở http://localhost:5080 -> "Get started" -> trang /students
cd UI && dotnet run

# Bản console: nạp seed_data.json và in danh sách theo GPA giảm dần
dotnet run

# Chạy toàn bộ unit test (xUnit)
cd Tests && dotnet test
```

Lần chạy UI đầu tiên nạp dữ liệu mẫu `seed_data.json` (20 sinh viên). Mọi thay đổi sau đó được lưu vào `UI/students.json`;
file mẫu gốc không bao giờ bị ghi đè. Muốn quay về dữ liệu mẫu thì xóa `UI/students.json`.

## Cấu trúc thư mục

```text
├── Core/                     Cấu trúc dữ liệu và thuật toán (tự cài đặt)
│   ├── StudentHashTable.cs   Bảng băm theo MSSV
│   ├── OrderStatisticAVL.cs  Cây AVL thống kê thứ tự theo GPA
│   ├── NameTrie.cs           Trie tìm theo tiền tố họ tên
│   ├── DynamicArray.cs       Mảng động
│   ├── SortedArray.cs        Mảng luôn giữ thứ tự
│   ├── MergeSort.cs          Sắp xếp trộn (ổn định)
│   └── VietnameseText.cs     Chuẩn hóa và so sánh chuỗi tiếng Việt
├── Models/
│   ├── Student.cs            Sinh viên: kiểm tra và chuẩn hóa dữ liệu
│   └── GpaKey.cs             Khóa (GPA, MSSV) của cây AVL
├── Services/
│   ├── StudentService.cs     Điều phối, giữ mọi chỉ mục luôn đồng bộ
│   ├── CsvImport.cs          Nhập file CSV
│   └── JsonStorage.cs        Lưu / nạp JSON
├── UI/                       Giao diện web Blazor Server (trang mở đầu + trang /students)
├── Tests/                    Unit test xUnit
├── Program.cs                Bản console
└── seed_data.json            Dữ liệu mẫu
```

## Cấu trúc dữ liệu và thuật toán

`StudentService` giữ **cùng một tập sinh viên** trong nhiều cấu trúc. Mỗi cấu trúc phục vụ một loại truy vấn, và mọi
thao tác thêm / sửa / xóa đều cập nhật tất cả. Các cấu trúc chỉ lưu tham chiếu tới cùng các đối tượng `Student`, nên
dữ liệu không bị nhân bản. Giao diện chỉ gọi `StudentService`.

### Ba chỉ mục chính

| Chỉ mục | Cấu trúc | Ý tưởng chính |
|---|---|---|
| MSSV | **Bảng băm** (`StudentHashTable`) | Hàm băm đa thức cơ số 31. Xử lý đụng độ bằng danh sách liên kết đơn (separate chaining). Gấp đôi số ô và băm lại khi hệ số tải > 0,75. |
| GPA | **Cây AVL thống kê thứ tự** (`OrderStatisticAvl`) | Khóa là cặp (GPA, MSSV) nên sinh viên trùng GPA vẫn có khóa riêng. Tự cân bằng bằng phép xoay. Mỗi nút lưu `Size` của cây con, nhờ đó tìm người hạng k và đếm theo khoảng GPA chỉ mất O(log n). |
| Họ tên | **Trie** (`NameTrie`) | Khóa đã bỏ dấu, viết thường. Mỗi sinh viên được lập chỉ mục theo họ tên đầy đủ và mọi hậu tố bắt đầu từ một từ sau họ ("Nguyễn Văn An" → `nguyen van an`, `van an`, `an`), nên gõ họ, tên, tên đệm hay cụm "đệm + tên" đều ra. Con của mỗi nút là danh sách liên kết đã sắp. Danh sách sinh viên ở mỗi nút chỉ được sắp khi có người tìm tới (sắp lười). |

### Cấu trúc và thuật toán hỗ trợ

| File | Nội dung |
|---|---|
| `DynamicArray.cs` | Mảng động thay cho `List<T>`. Gấp đôi sức chứa khi đầy, nên `Add` là O(1) khấu hao. |
| `MergeSort.cs` | Sắp xếp trộn ổn định, O(n log n). Bỏ qua bước trộn khi hai nửa đã nối tiếp đúng thứ tự, nên dữ liệu đã sắp sẵn chỉ tốn n − 1 phép so sánh. |
| `SortedArray.cs` | Dựng một lần bằng merge sort; sau đó thêm / xóa bằng tìm nhị phân rồi dời phần tử. |
| `VietnameseText.cs` | Chuẩn hóa Unicode, bỏ dấu, so sánh theo bảng chữ cái tiếng Việt (a < ă < â < b < … < d < đ < …), chữ cái trước rồi mới tới thanh điệu. Họ tên được sắp theo kiểu Việt Nam: **tên trước, rồi họ và đệm**. |
| `StudentService.cs` | Chọn thuật toán theo kích thước kết quả: khi tìm theo khoảng GPA rộng thì dùng **counting sort** trên 401 mức GPA thay cho sắp xếp so sánh. |

## Độ phức tạp

**Ký hiệu:**

| Ký hiệu | Ý nghĩa |
|---|---|
| n | Số sinh viên đang có |
| k | Số sinh viên trong kết quả. Với `TopK` là số K người dùng nhập |
| r | Số gợi ý tối đa của `SuggestNames` (tham số `limit`) |
| L | Độ dài họ tên (số ký tự) sau khi chuẩn hóa |
| W | Số từ trong họ tên |
| P | Độ dài chuỗi người dùng gõ vào ô tìm tên |
| σ | Số con tối đa của một nút Trie (≤ 27, vì khóa chỉ còn `a`–`z` và dấu cách) |
| B | Số sinh viên trong ngăn của một nút Trie, tức là có chung đúng một khóa (ví dụ mọi người có tên "An" nằm chung ngăn `an`) |
| V | Số nút Trie phải duyệt trước khi gom đủ r gợi ý |
| G | Số mức GPA có thể có: 0,00 … 4,00, bước 0,01, tức 401 mức |
| m | Số dòng trong file JSON / CSV đang nạp |

"Trung bình" là khi hàm băm rải đều các khóa; "khấu hao" là chi phí chia đều cho nhiều lần gọi (thỉnh thoảng một lần
tốn nhiều, như khi gấp đôi mảng). Băm hay so sánh một MSSV được coi là O(1).

| Thao tác | Độ phức tạp | Ghi chú |
|---|---|---|
| `Insert` | O(log n + W·L·σ + n) | O(n) là chi phí dời phần tử trong hai `SortedArray`. Lúc nạp file, hai danh sách này chưa được dựng nên chỉ còn O(log n + W·L·σ) |
| `Delete` | O(log n + W·(L·σ + B) + n) | Xóa khỏi Trie phải dò tuần tự trong ngăn: O(B) cho mỗi khóa |
| `Update` | O(1) nếu không đổi gì; thêm O(log n) nếu đổi GPA; thêm O(W·(L·σ + B) + n) nếu đổi tên | MSSV không sửa được nên bảng băm không phải cập nhật |
| `FindById` | O(1) trung bình, O(n) xấu nhất | Xấu nhất khi mọi MSSV rơi vào cùng một ô |
| `FindByGpa` khi k < n/8 | O(log n + k log k) | Lấy k sinh viên từ cây AVL rồi merge sort theo tên |
| `FindByGpa` khi k ≥ n/8 | O(n + G) | Counting sort trên danh sách đã sắp theo tên, không cần phép so sánh |
| `CountByGpa`, `SelectKth` | O(log n) | Dựa vào `Size` lưu ở mỗi nút |
| `TopK` | O(log n + k) | Duyệt ngược cây, dừng ngay khi đủ k |
| `ListAll` theo GPA | O(n) | Duyệt cây theo thứ tự, không cần sắp |
| `ListAll` theo MSSV / tên | O(n log n) lần đầu, O(n) các lần sau | Lần đầu dựng `SortedArray` (thường đã dựng sẵn ở luồng nền lúc khởi động), sau đó chỉ chép ra |
| `SuggestNames` | O(P·σ + V + r) | Thêm O(B log B) cho mỗi ngăn bị thay đổi kể từ lần tìm trước (sắp lười) |
| GPA trung bình | O(1) | Tổng GPA được cộng dồn khi thêm / sửa / xóa |
| Nạp file JSON | O(m·(log m + W·L·σ)) | Sau đó dựng hai `SortedArray` ở luồng nền: O(m log m) |
| Nhập CSV, chế độ Merge | O(m·(log n + W·L·σ + n)) | Mỗi sinh viên mới phải dời phần tử trong `SortedArray` |
| Nhập CSV, chế độ Replace | O(m·(log m + W·L·σ)) | Dựng một `StudentService` mới từ file, không đụng dữ liệu cũ |

Ngưỡng n/8 của `FindByGpa`: với n = 1.000.000 và k = 125.000, merge sort cần khoảng k·log₂ k ≈ 2,1 triệu phép so sánh,
còn counting sort chỉ duyệt khoảng 2n = 2 triệu phần tử. k càng lớn thì counting sort càng có lợi.

## Giao diện

- **Tổng quan:** tổng số sinh viên, GPA trung bình, GPA cao nhất (`SelectKth(1)`), số sinh viên xuất sắc có GPA ≥ 3.60 (`CountByGpa`).
- **Tìm kiếm:** theo **SID** (bảng băm), theo **tên** (Trie, gợi ý ngay khi gõ, có dấu hay không dấu đều được),
  theo **khoảng GPA** (cây AVL), **Top K** (huy chương cho hạng 1–3). Mỗi lần tìm hiện số kết quả và thời gian chạy (ms).
- **Bảng kết quả:** phân trang 10 dòng. Ở chế độ "Show all", bấm tiêu đề SID / Name / GPA để đổi cách sắp xếp.
- **Xếp loại:** Excellent ≥ 3.6, Very good ≥ 3.2, Good ≥ 2.5, Average ≥ 2.0, Weak < 2.0.
- **Thêm / sửa / xóa** qua hộp thoại. SID không sửa được. Khi xóa, hộp thoại xác nhận hiện SID và tên thật để tránh xóa nhầm.
- **Nhập CSV** (tối đa 50 MB), hai chế độ:
  - **Merge:** SID đã có thì cập nhật, SID mới thì thêm, sinh viên không có trong file giữ nguyên.
  - **Replace:** xem trước số sinh viên sẽ thêm / đổi / bị loại. File không có dòng hợp lệ nào thì bị từ chối.

  Dòng lỗi được bỏ qua và liệt kê kèm số dòng.
- **Dữ liệu lớn:** truy vấn và việc lưu file đều chạy nền. Trong lúc chờ, trang hiện "Loading..." và vẫn bấm được.

## Tối ưu cho dữ liệu lớn

Số đo với 1.000.000 sinh viên:

| Thao tác | Trước | Sau | Cách làm |
|---|---|---|---|
| Show all theo tên | 61 s | 0,03 s | Mỗi `Student` lưu sẵn khóa tên (một chuỗi, so bằng `CompareOrdinal`). `SortedArray` giữ sẵn thứ tự, dựng ở luồng nền lúc khởi động |
| Show all theo SID | 1,4 s | 0,02 s | `SortedArray` giữ sẵn thứ tự |
| Tìm GPA 0 – 4 | 39 s | 0,34 s | Counting sort ổn định trên 401 mức GPA, chạy trên danh sách đã sắp theo tên |
| GPA trung bình | 0,3 s mỗi lần | O(1) | Tổng GPA lưu bằng số nguyên (đơn vị 0,01), cộng dồn khi thêm / sửa / xóa |
| Lưu sau thêm / sửa / xóa | 4,2 s (đứng trang) | chạy nền | Gộp các lần lưu liên tiếp; ghi ra file tạm rồi mới thay file thật |

## Kiểm thử

```bash
cd Tests && dotnet test
```

| File | Kiểm tra |
|---|---|
| `HashTableTests.cs` | Thêm / tìm / xóa theo MSSV, trùng MSSV, băm lại, khóa đụng độ, hàm băm luôn trong phạm vi |
| `AvlTests.cs` | Cân bằng khi chèn tăng dần / ngẫu nhiên, trùng GPA, xóa, tìm và đếm theo khoảng GPA, hạng k |
| `TrieTests.cs` | Tìm theo tiền tố (họ, tên, tên đệm, cụm "đệm + tên"), không phân biệt dấu / hoa thường, giới hạn số kết quả, xóa |
| `TrieLazySortTests.cs` | Sắp lười trong Trie cho đúng thứ tự khi thêm / xóa / tìm xen kẽ |
| `ServiceTests.cs` | `StudentService`: kiểm tra dữ liệu, thêm / sửa / xóa giữ các chỉ mục đồng bộ |
| `CsvImportTests.cs` | Đọc CSV: tiêu đề, dấu phân cách, ô trong ngoặc kép, dòng lỗi, Merge / Replace |
| `StorageTests.cs` | Lưu rồi nạp lại JSON giữ nguyên dữ liệu |
| `LargeDataTests.cs` | Các tối ưu cho dữ liệu lớn: khóa tên tính sẵn, danh sách giữ đúng thứ tự sau khi sửa, GPA trung bình không sai số, dựng danh sách nền trong lúc đang sửa |
| `ReviewFixTests.cs` | Các lỗi đã sửa theo góp ý: xóa nhầm, GPA giảm dần, top K, hạng k, `DynamicArray`, `MergeSort`, sắp xếp và tìm tên tiếng Việt |

`Seed.cs` chứa dữ liệu mẫu dùng chung, giống `seed_data.json`.

## Định dạng dữ liệu

**JSON** (`seed_data.json`, `UI/students.json`):

```json
[
  { "sid": "DH250001", "hoTen": "Nguyễn Văn An", "gpa": 3.45 },
  { "sid": "DH250002", "hoTen": "Trần Thị Bích", "gpa": 3.80 }
]
```

Tên trường không phân biệt hoa thường. File cũ ghi mã sinh viên dưới tên `mssv` vẫn nạp được.

**CSV:** gồm 3 cột MSSV, họ tên, GPA; các cột khác bị bỏ qua.

```csv
MSSV;Họ và tên;Điểm TB
DH250001;Nguyễn Văn An;3,45
DH250002;"Trần Thị Bích";3.80
```

- **Dòng tiêu đề:** không bắt buộc. Tên cột tiếng Việt hay tiếng Anh, có dấu hay không dấu đều được (ví dụ `MSSV`, `Mã SV`, `SID`; `Họ tên`, `Name`; `GPA`, `Điểm TB`). Không có tiêu đề thì chương trình tự tìm cột GPA.
- **Dấu phân cách:** `,`, `;` hoặc tab, tự nhận biết. Hỗ trợ cả dòng `sep=;` mà Excel thêm vào đầu file.
- **GPA:** viết `3.45` hay `3,45` đều được, phải nằm trong [0, 4].
- **Mã hóa:** UTF-8 (có hoặc không có BOM) hoặc Windows-1258.
- **Ô trong ngoặc kép:** đọc đúng theo chuẩn RFC 4180, kể cả khi ô chứa dấu phân cách hoặc xuống dòng.
