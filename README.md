# DSA-StudentSearchSystem

Quản lý sinh viên (MSSV, họ tên, GPA) bằng 3 cấu trúc dữ liệu **tự cài đặt 100%** (không dùng `List`, `Dictionary`, `HashSet`, `SortedDictionary` hay LINQ trong `Core/` và `Services/`), luôn đồng bộ:

| Chỉ mục | Cấu trúc | File |
|---|---|---|
| MSSV | Bảng băm: hash đa thức cơ số 31, separate chaining bằng danh sách liên kết đơn, rehash ×2 khi load > 0.75 | `Core/StudentHashTable.cs` |
| GPA | Cây AVL thống kê thứ tự, khóa (GPA, MSSV) | `Core/OrderStatisticAVL.cs` |
| Tên | Trie không dấu, không phân biệt hoa thường, chỉ mục cả từng từ; con của nút là danh sách liên kết đã sắp | `Core/NameTrie.cs` |

CTDL / thuật toán hỗ trợ, cũng tự cài:

| File | Nội dung |
|---|---|
| `Core/DynamicArray.cs` | Mảng động (thay `List<T>`), Add O(1) khấu hao |
| `Core/MergeSort.cs` | Merge sort ổn định O(n log n) (thay `OrderBy`/`ThenBy`) |
| `Core/VietnameseText.cs` | Chuẩn hóa NFC, bỏ dấu, so sánh theo bảng chữ cái tiếng Việt (a ă â b c d đ …), sắp theo tên rồi họ |

UI chỉ gọi `Services/StudentService.cs`. Lưu/nạp JSON: `Services/JsonStorage.cs`. Nhập CSV: `Services/CsvImport.cs`.

## Giao diện

```bash
cd UI && dotnet run      # mở http://localhost:5080
```

- Thêm / sửa / xóa. Khi xóa, bước xác nhận hiện **tên và GPA thật** của MSSV; nếu ô họ tên có nhập mà không khớp thì báo lỗi, không xóa.
- Nhập từ file CSV (cột MSSV, Họ tên, GPA; có hoặc không dòng tiêu đề; phân cách `,` `;` hoặc tab; GPA `3.45` hay `3,45`; UTF-8 hoặc Windows-1258), hai chế độ:
  - **Gộp**: MSSV đã có thì cập nhật tên/GPA, MSSV mới thì thêm, sinh viên không có trong file giữ nguyên.
  - **Thay thế toàn bộ**: hiện số sinh viên thêm / đổi / bị xóa để xác nhận trước; file không có dòng hợp lệ nào thì từ chối.
  Dòng lỗi (thiếu cột, GPA sai, trùng MSSV trong file...) bị bỏ qua và liệt kê kèm số dòng.
- Tìm theo MSSV, theo GPA (chính xác / khoảng, kèm số lượng đếm bằng `CountInRange`), **Top K** GPA cao nhất, **ai đứng hạng k** (`SelectKth`).
- Gợi ý tên khi gõ, **có dấu hoặc không dấu** ("nguyen" ra "Nguyễn").
- Danh sách sắp theo MSSV, theo **tên → họ** (đúng bảng chữ cái tiếng Việt), hoặc theo **GPA cao → thấp** (đúng thứ tự hạng).

## Chạy

```bash
dotnet run                 # nạp seed_data.json và in danh sách theo GPA
cd Tests && dotnet test    # chạy test xUnit
```

## Độ phức tạp

n = số sinh viên, k = số kết quả, L = độ dài tên, W = số từ trong tên, P = độ dài tiền tố, σ = số con của một nút Trie.

| Thao tác | Độ phức tạp |
|---|---|
| Insert / Delete / Update | O(log n + W · L · σ) trung bình |
| FindById | O(1) trung bình |
| FindByGpa (đúng / khoảng) | O(log n + k log k) (lấy từ cây + sắp lại theo tên) |
| CountByGpa (CountInRange) / GetRank / SelectKth | O(log n) |
| TopK | O(log n + k) (duyệt ngược cây, dừng sớm) |
| ListAll theo GPA | O(n) (duyệt ngược cây, không cần sắp) |
| ListAll theo MSSV / tên | O(n log n) (merge sort) |
| SuggestNames | O(P · σ + V), V = số nút Trie được DFS ghé thăm trước khi đủ `limit` kết quả |
