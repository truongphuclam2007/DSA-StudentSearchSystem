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
cd UI && dotnet run      # mở http://localhost:5080 (trang mở đầu) -> Get started -> /students
```

Giao diện theo bản thiết kế PM.pdf (chữ Anton + Be Vietnam Pro, ảnh minh họa trong `UI/wwwroot/img`).

- 4 ô tổng quan: tổng số sinh viên, GPA trung bình, GPA cao nhất (`SelectKth(1)`), số sinh viên xuất sắc GPA ≥ 3.60 (`CountInRange`).
- Tìm theo **SID** (bảng băm), theo **tên** (Trie, gợi ý khi gõ, có dấu hay không dấu), theo **khoảng GPA** (cây AVL), **Top K** (huy chương cho hạng 1–3). Mỗi lần tìm hiện số kết quả và thời gian chạy (ms).
- Bảng kết quả phân trang 10 dòng; khi "Show all" có thể bấm tiêu đề SID / Name / GPA để sắp xếp (tên theo **tên → họ**, đúng bảng chữ cái tiếng Việt).
- Xếp loại: Excellent ≥ 3.6, Very good ≥ 3.2, Good ≥ 2.5, Average ≥ 2.0, Weak < 2.0.
- Thêm / sửa (hộp thoại, SID không sửa được) / xóa (hộp thoại xác nhận hiện SID và tên thật). Có thông báo thành công / lỗi, ví dụ trùng SID.
- Mỗi sinh viên có thêm **Class / Major** (không thuộc chỉ mục nào; dữ liệu cũ chưa có thì để trống).
- **Import CSV** (cột SID, tên, GPA, lớp/ngành tùy chọn; có hoặc không dòng tiêu đề; phân cách `,` `;` hoặc tab; GPA `3.45` hay `3,45`; UTF-8 hoặc Windows-1258), hai chế độ:
  - **Merge**: SID đã có thì cập nhật, SID mới thì thêm, sinh viên không có trong file giữ nguyên.
  - **Replace**: hiện trước số sinh viên thêm / đổi / bị xóa; file không có dòng hợp lệ nào thì từ chối.
  File không có cột lớp/ngành thì lớp/ngành đang có được giữ nguyên. Dòng lỗi bị bỏ qua và liệt kê kèm số dòng.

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
