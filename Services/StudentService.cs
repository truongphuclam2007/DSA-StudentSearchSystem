// Services/StudentService.cs
// =============================================================================
// LỚP DỊCH VỤ — API công khai duy nhất mà UI sẽ gọi
// =============================================================================
// Giữ BA chỉ mục cùng trỏ tới một tập đối tượng Student:
//
//     StudentHashTable  (MSSV -> Student)   : nguồn sự thật, tra cứu O(1)
//     OrderStatisticAvl ((GPA, MSSV))        : tìm theo GPA, khoảng, hạng, top k
//     NameTrie          (tên -> Student)     : gợi ý tên (gõ có dấu hay không dấu)
//
// Nguyên tắc quan trọng nhất: MỌI thao tác ghi phải cập nhật CẢ BA chỉ mục,
// và phải KIỂM TRA HỢP LỆ TRƯỚC khi chạm vào bất kỳ chỉ mục nào. Nếu dữ liệu
// sai mà đã sửa được một nửa thì ba chỉ mục sẽ lệch nhau (half-updated state).
//
// Không dùng List/LINQ: danh sách trả về là DynamicArray tự cài, sắp xếp bằng
// MergeSort tự cài.
//
// Ngoại lệ trả về cho UI:
//   ArgumentException          : dữ liệu không hợp lệ / tên không khớp MSSV khi xóa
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
    public Student Insert(string mssv, string hoTen, double gpa, string? major = null)
    {
        var s = new Student(mssv, hoTen, gpa, major);  // constructor tự gọi Validate -> ném lỗi trước khi chạm chỉ mục
        // Thêm vào bảng băm TRƯỚC: nếu trùng MSSV thì dừng ngay, AVL/Trie chưa bị đụng tới.
        if (!_byId.Add(s)) throw new InvalidOperationException($"MSSV {s.Mssv} đã tồn tại.");
        _byGpa.Insert(s);   // O(log n)
        _byName.Insert(s);  // O(L)
        return s;
    }

    /// <summary>
    /// Xóa và trả về sinh viên. KeyNotFoundException nếu không có MSSV.
    /// Nếu truyền <paramref name="expectedName"/> (không rỗng) mà khác tên thật của MSSV đó
    /// thì ném ArgumentException và KHÔNG xóa — tránh xóa nhầm người. O(log n + L).
    /// </summary>
    public Student Delete(string mssv, string? expectedName = null)
    {
        var s = Require(mssv);
        if (!string.IsNullOrWhiteSpace(expectedName) && !NameMatches(s, expectedName))
            throw new ArgumentException(
                $"MSSV {s.Mssv} là của \"{s.HoTen}\", không khớp với tên đã nhập \"{expectedName.Trim()}\". Không xóa.");

        _byId.Remove(s.Mssv);
        _byGpa.Remove(GpaKey.From(s));  // GPA hiện tại chính là khóa đang nằm trong cây
        _byName.Remove(s);
        return s;
    }

    /// <summary>
    /// Tên nhập vào có đúng là tên của sinh viên không: không phân biệt hoa thường,
    /// khoảng trắng thừa hay dạng Unicode; vẫn phân biệt dấu ("Lan" khác "Lân").
    /// </summary>
    public static bool NameMatches(Student s, string name) => VietnameseText.Clean(s.HoTen) == VietnameseText.Clean(name);

    /// <summary>
    /// Sửa tên và/hoặc GPA (MSSV không đổi). Kiểm tra hợp lệ trước khi chạm chỉ mục.
    /// Truyền null cho trường không muốn đổi. Lớp/ngành không thuộc chỉ mục nào nên sửa tại chỗ.
    /// </summary>
    public Student Update(string mssv, string? hoTen = null, double? gpa = null, string? major = null)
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
        if (major != null) s.Major = Student.CleanMajor(major);
        // Bảng băm không cần sửa: khóa là MSSV (không đổi) và nó giữ cùng đối tượng s.
        return s;
    }

    /// <summary>Tìm theo MSSV, O(1) trung bình — chỉ dùng bảng băm.</summary>
    public Student? FindById(string mssv) => _byId.Find(mssv.Trim());

    /// <summary>
    /// Truyền gpa để tìm đúng, hoặc low/high cho khoảng (thiếu cận = 0.0 / 4.0).
    /// Truyền cả hai kiểu -> ArgumentException.
    /// Kết quả sắp GPA GIẢM DẦN (khớp cột hạng), cùng GPA thì theo tên.
    /// </summary>
    public DynamicArray<Student> FindByGpa(double? gpa = null, double? low = null, double? high = null)
    {
        if (gpa != null && (low != null || high != null))
            throw new ArgumentException("Chỉ truyền gpa hoặc khoảng low/high, không cả hai.");
        var found = gpa != null ? _byGpa.FindExact(gpa.Value) : _byGpa.FindRange(low ?? 0.0, high ?? 4.0);
        // Cây trả về theo (GPA, MSSV); sắp lại theo (GPA giảm, tên). O(k log k) trên k kết quả.
        return Sorted(found.ToArray(), CompareByGpaDescThenName);
    }

    /// <summary>
    /// Đếm số sinh viên có GPA trong [low, high] (thiếu cận = 0.0 / 4.0) bằng
    /// CountInRange của cây — O(log n), không cần duyệt từng người.
    /// </summary>
    public int CountByGpa(double? low = null, double? high = null) => _byGpa.CountInRange(low ?? 0.0, high ?? 4.0);

    /// <summary>k sinh viên GPA cao nhất (hạng 1..k). ArgumentException nếu k &lt; 0. O(log n + k).</summary>
    public DynamicArray<Student> TopK(int k)
    {
        if (k < 0) throw new ArgumentException("K phải là số nguyên ≥ 0.");
        return _byGpa.TopK(k);
    }

    /// <summary>
    /// Sinh viên đứng hạng k theo GPA (1 = cao nhất) — SelectKth của cây AVL thống kê
    /// thứ tự, O(log n): tại mỗi nút dùng Size của cây con phải để biết rẽ trái hay phải.
    /// ArgumentException nếu k ngoài [1, Count].
    /// </summary>
    public Student SelectKth(int k)
    {
        if (Count == 0) throw new ArgumentException("Chưa có sinh viên nào.");
        if (k < 1 || k > Count) throw new ArgumentException($"Hạng k phải trong khoảng [1, {Count}].");
        return _byGpa.SelectKth(k);
    }

    /// <summary>Gợi ý tên theo tiền tố (có dấu hay không dấu, không phân biệt hoa thường).</summary>
    public Student[] SuggestNames(string prefix, int limit = 10) => _byName.SearchByPrefix(prefix, limit);

    /// <summary>Hạng theo GPA (1 = cao nhất), -1 nếu không có. O(log n).</summary>
    public int GetRank(string mssv) => FindById(mssv) is { } s ? _byGpa.GetRank(GpaKey.From(s)) : -1;

    /// <summary>
    /// Danh sách tất cả, sortBy = "id" | "name" | "gpa".
    ///   id   : MSSV tăng dần.
    ///   name : theo TÊN rồi họ + tên đệm, đúng bảng chữ cái tiếng Việt.
    ///   gpa  : GPA giảm dần, đúng thứ tự hạng 1, 2, 3, ...
    /// </summary>
    public DynamicArray<Student> ListAll(string sortBy = "id") => sortBy switch
    {
        "id" => Sorted(_byId.ToArray(), (a, b) => string.CompareOrdinal(a.Mssv, b.Mssv)),
        "name" => Sorted(_byId.ToArray(), CompareByName),
        "gpa" => _byGpa.InOrderDescending(), // duyệt ngược cây AVL, không cần sắp
        _ => throw new ArgumentException($"sortBy không hợp lệ: {sortBy}"),
    };

    /// <summary>Thứ tự theo tên kiểu Việt Nam (tên → họ + đệm), cuối cùng theo MSSV.</summary>
    public static int CompareByName(Student a, Student b)
    {
        int c = VietnameseText.CompareNames(a.HoTen, b.HoTen);
        return c != 0 ? c : string.CompareOrdinal(a.Mssv, b.Mssv);
    }

    private static int CompareByGpaDescThenName(Student a, Student b)
    {
        int c = b.Gpa.CompareTo(a.Gpa);
        return c != 0 ? c : CompareByName(a, b);
    }

    private static DynamicArray<Student> Sorted(Student[] items, Comparison<Student> compare)
    {
        MergeSort.Sort(items, compare);
        return DynamicArray<Student>.From(items);
    }

    // Chỉ dùng cho test (InternalsVisibleTo) để kiểm tra ba chỉ mục khớp nhau.
    internal OrderStatisticAvl GpaIndex => _byGpa;
    internal NameTrie NameIndex => _byName;

    // Lấy sinh viên hoặc ném KeyNotFoundException.
    private Student Require(string mssv) =>
        FindById(mssv) ?? throw new KeyNotFoundException($"Không tìm thấy MSSV {mssv}.");
}
