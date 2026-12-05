// Services/StudentService.cs
// =============================================================================
// LỚP DỊCH VỤ — API công khai duy nhất mà UI sẽ gọi
// =============================================================================
// Giữ BA chỉ mục cùng trỏ tới một tập đối tượng Student:
//
//     StudentHashTable  (MSSV -> Student)   : nguồn sự thật, tra cứu O(1)
//     OrderStatisticAvl ((GPA, MSSV))        : tìm theo GPA, khoảng, hạng
//     NameTrie          (tên -> Student)     : gợi ý tên
//
// Nguyên tắc quan trọng nhất: MỌI thao tác ghi phải cập nhật CẢ BA chỉ mục,
// và phải KIỂM TRA HỢP LỆ TRƯỚC khi chạm vào bất kỳ chỉ mục nào. Nếu dữ liệu
// sai mà đã sửa được một nửa thì ba chỉ mục sẽ lệch nhau (half-updated state).
//
// Ngoại lệ trả về cho UI:
//   ArgumentException          : dữ liệu không hợp lệ
//   InvalidOperationException  : MSSV đã tồn tại
//   KeyNotFoundException       : không tìm thấy MSSV
// =============================================================================
using StudentIndex.Core;
using StudentIndex.Models;
namespace StudentIndex.Services;

/// <summary>API công khai cho UI: giữ 3 chỉ mục (hash, AVL, trie) luôn đồng bộ.</summary>
public class StudentService
{
    private readonly StudentHashTable _byId = new();
    private readonly OrderStatisticAvl _byGpa = new();
    private readonly NameTrie _byName = new();

    /// <summary>Tổng số sinh viên.</summary>
    public int Count => _byId.Count;

    /// <summary>
    /// Thêm sinh viên. ArgumentException nếu dữ liệu sai, InvalidOperationException nếu trùng MSSV.
    /// O(log n + L).
    /// </summary>
    public Student Insert(string mssv, string hoTen, double gpa)
    {
        var s = new Student(mssv, hoTen, gpa);  // constructor tự gọi Validate -> ném lỗi trước khi chạm chỉ mục
        // Thêm vào bảng băm TRƯỚC: nếu trùng MSSV thì dừng ngay, AVL/Trie chưa bị đụng tới.
        if (!_byId.Add(s)) throw new InvalidOperationException($"MSSV {s.Mssv} đã tồn tại.");
        _byGpa.Insert(s);   // O(log n)
        _byName.Insert(s);  // O(L)
        return s;
    }

    /// <summary>Xóa và trả về sinh viên. KeyNotFoundException nếu không có. O(log n + L).</summary>
    public Student Delete(string mssv)
    {
        var s = Require(mssv);
        _byId.Remove(s.Mssv);
        _byGpa.Remove(GpaKey.From(s));  // GPA hiện tại chính là khóa đang nằm trong cây
        _byName.Remove(s);
        return s;
    }

    /// <summary>
    /// Sửa tên và/hoặc GPA (MSSV không đổi). Kiểm tra hợp lệ trước khi chạm chỉ mục.
    /// Truyền null cho trường không muốn đổi.
    /// </summary>
    public Student Update(string mssv, string? hoTen = null, double? gpa = null)
    {
        var s = Require(mssv);
        // Kiểm tra + chuẩn hóa giá trị MỚI trước. Sai thì ném lỗi, chưa có gì bị sửa.
        var (_, newName, newGpa) = Student.Validate(s.Mssv, hoTen ?? s.HoTen, gpa ?? s.Gpa);

        if (newGpa != s.Gpa)
        {
            // GPA là một phần của khóa AVL => không thể sửa tại chỗ.
            // Phải xóa bằng khóa CŨ, đổi GPA, rồi chèn lại với khóa MỚI.
            _byGpa.Remove(GpaKey.From(s));
            s.Gpa = newGpa;
            _byGpa.Insert(s);
        }
        if (newName != s.HoTen)
        {
            // Tương tự: Trie tìm đường theo tên, nên phải xóa bằng tên CŨ rồi chèn tên MỚI.
            _byName.Remove(s);
            s.HoTen = newName;
            _byName.Insert(s);
        }
        // Bảng băm không cần sửa: khóa là MSSV (không đổi) và nó giữ cùng đối tượng s.
        return s;
    }

    /// <summary>Tìm theo MSSV, O(1) trung bình — chỉ dùng bảng băm.</summary>
    public Student? FindById(string mssv) => _byId.Find(mssv.Trim());

    /// <summary>
    /// Truyền gpa để tìm đúng, hoặc low/high cho khoảng (thiếu cận = 0.0 / 4.0).
    /// Truyền cả hai kiểu -> ArgumentException. Kết quả sắp theo GPA rồi tên.
    /// </summary>
    public List<Student> FindByGpa(double? gpa = null, double? low = null, double? high = null)
    {
        if (gpa != null && (low != null || high != null))
            throw new ArgumentException("Chỉ truyền gpa hoặc khoảng low/high, không cả hai.");
        var list = gpa != null ? _byGpa.FindExact(gpa.Value) : _byGpa.FindRange(low ?? 0.0, high ?? 4.0);
        // Cây trả về theo (GPA, MSSV); đề yêu cầu (GPA, tên) nên sắp lại. O(k log k) trên k kết quả.
        return list.OrderBy(s => s.Gpa).ThenBy(s => s.HoTen, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Gợi ý tên theo tiền tố (không phân biệt hoa thường). O(P + k).</summary>
    public Student[] SuggestNames(string prefix, int limit = 10) => _byName.SearchByPrefix(prefix, limit);

    /// <summary>Hạng theo GPA (1 = cao nhất), -1 nếu không có. O(log n).</summary>
    public int GetRank(string mssv) => FindById(mssv) is { } s ? _byGpa.GetRank(GpaKey.From(s)) : -1;

    /// <summary>Danh sách tất cả, sortBy = "id" | "name" | "gpa".</summary>
    public List<Student> ListAll(string sortBy = "id") => sortBy switch
    {
        "id" => _byId.Items().OrderBy(s => s.Mssv, StringComparer.Ordinal).ToList(),
        "name" => _byId.Items().OrderBy(s => s.HoTen, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Mssv, StringComparer.Ordinal).ToList(),
        "gpa" => _byGpa.InOrder(), // cây AVL đã sẵn thứ tự GPA, không cần sắp
        _ => throw new ArgumentException($"sortBy không hợp lệ: {sortBy}"),
    };

    // Chỉ dùng cho test (InternalsVisibleTo) để kiểm tra ba chỉ mục khớp nhau.
    internal OrderStatisticAvl GpaIndex => _byGpa;
    internal NameTrie NameIndex => _byName;

    // Lấy sinh viên hoặc ném KeyNotFoundException.
    private Student Require(string mssv) =>
        FindById(mssv) ?? throw new KeyNotFoundException($"Không tìm thấy MSSV {mssv}.");
}
