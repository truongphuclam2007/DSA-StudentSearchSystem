# DSA-StudentSearchSystem

Quản lý sinh viên (MSSV, họ tên, GPA) bằng 3 cấu trúc dữ liệu tự cài đặt, luôn đồng bộ:

| Chỉ mục | Cấu trúc | File |
|---|---|---|
| MSSV | Bảng băm (separate chaining, hash đa thức cơ số 31, resize ×2 khi load > 0.75) | `Core/StudentHashTable.cs` |
| GPA | Cây AVL thống kê thứ tự, khóa (GPA, MSSV) | `Core/OrderStatisticAVL.cs` |
| Tên | Trie không phân biệt hoa thường, chỉ mục cả từng từ | `Core/NameTrie.cs` |

UI (sau này) chỉ cần gọi `Services/StudentService.cs`. Lưu/nạp JSON: `Services/JsonStorage.cs`.

## Giao diện

```bash
cd UI && dotnet run      # mở http://localhost:5080
```

Thêm / sửa / xóa, tìm theo MSSV, tìm theo GPA (chính xác / khoảng), gợi ý tên khi gõ, danh sách sắp xếp, lưu / nạp JSON.

## Chạy

```bash
dotnet run                 # nạp seed_data.json và in danh sách theo GPA
cd Tests && dotnet test    # chạy test xUnit
```

## Độ phức tạp

| Thao tác | Độ phức tạp |
|---|---|
| Insert / Delete / Update | O(log n + L) trung bình (L = độ dài tên) |
| FindById | O(1) trung bình |
| FindByGpa (đúng) | O(log n + k) |
| FindByGpa (khoảng) | O(log n + k) |
| GetRank / SelectKth / CountInRange | O(log n) |
| SuggestNames | O(P + k) (P = độ dài tiền tố) |
