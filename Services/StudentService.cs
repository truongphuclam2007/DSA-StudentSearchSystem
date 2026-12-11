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
using System.Diagnostics;
using StudentIndex.Core;
using StudentIndex.Models;
namespace StudentIndex.Services;

/// <summary>API công khai cho UI: giữ 3 chỉ mục (hash, AVL, trie) luôn đồng bộ.</summary>
public class StudentService
{
    private readonly StudentHashTable _byId = new();
    private readonly OrderStatisticAvl _byGpa = new();
    private readonly NameTrie _byName = new();

    // Thứ tự "hiện tất cả" theo MSSV / theo tên: dựng lười ở lần ListAll đầu tiên, sau đó
    // mỗi lần thêm / sửa / xóa chỉ chèn hoặc gỡ đúng một phần tử (null = chưa dựng).
    private SortedArray<Student>? _sortedById, _sortedByName;

    // Tổng GPA tính theo phần trăm điểm (GPA đã làm tròn 2 chữ số => số nguyên, cộng trừ
    // không sai số) để lấy điểm trung bình O(1) thay vì duyệt cả danh sách.
    private long _gpaHundredths;

    // Trang web chạy truy vấn nặng trên luồng nền, và nhiều tab dùng chung một StudentService:
    // mọi thao tác đọc / ghi đi qua khóa này để không bao giờ đọc ba chỉ mục đang sửa dở.
    private readonly Lock _sync = new();
    private long _version;   // tăng sau mỗi lần thêm / sửa / xóa (để biết bản chụp còn mới không)

    /// <summary>Tổng số sinh viên.</summary>
    public int Count => _byId.Count;

    /// <summary>GPA trung bình (0 nếu chưa có ai). O(1).</summary>
    public double AverageGpa => Count == 0 ? 0 : _gpaHundredths / 100.0 / Count;

    private static long Hundredths(double gpa) => (long)Math.Round(gpa * 100);

    /// <summary>
    /// Thêm sinh viên. ArgumentException nếu dữ liệu sai, InvalidOperationException nếu trùng MSSV.
    /// O(log n + L).
    /// </summary>
    public Student Insert(string sid, string hoTen, double gpa)
    {
        var s = new Student(sid, hoTen, gpa);
        lock (_sync) return InsertLocked(s);
    }

    private Student InsertLocked(Student s)
    {  // constructor tự gọi Validate -> ném lỗi trước khi chạm chỉ mục
        // Thêm vào bảng băm TRƯỚC: nếu trùng MSSV thì dừng ngay, AVL/Trie chưa bị đụng tới.
        if (!_byId.Add(s)) throw new InvalidOperationException($"MSSV {s.Sid} đã tồn tại.");
        _byGpa.Insert(s);   // O(log n)
        _byName.Insert(s);  // O(L)
        _sortedById?.Add(s);
        _sortedByName?.Add(s);
        _gpaHundredths += Hundredths(s.Gpa);
        _version++;
        return s;
    }

    /// <summary>
    /// Xóa và trả về sinh viên. KeyNotFoundException nếu không có MSSV.
    /// Nếu truyền <paramref name="expectedName"/> (không rỗng) mà khác tên thật của MSSV đó
    /// thì ném ArgumentException và KHÔNG xóa — tránh xóa nhầm người. O(log n + L).
    /// </summary>
    public Student Delete(string? sid, string? expectedName = null)
    {
        lock (_sync) return DeleteLocked(sid, expectedName);
    }

    private Student DeleteLocked(string? sid, string? expectedName)
    {
        var s = Require(sid);
        if (!string.IsNullOrWhiteSpace(expectedName) && !NameMatches(s, expectedName))
            throw new ArgumentException(
                $"MSSV {s.Sid} là của \"{s.HoTen}\", không khớp với tên đã nhập \"{expectedName.Trim()}\". Không xóa.");

        _byId.Remove(s.Sid);
        _byGpa.Remove(GpaKey.From(s));  // GPA hiện tại chính là khóa đang nằm trong cây
        _byName.Remove(s);
        _sortedById?.Remove(s);
        _sortedByName?.Remove(s);
        _gpaHundredths -= Hundredths(s.Gpa);
        _version++;
        return s;
    }

    /// <summary>
    /// Tên nhập vào có đúng là tên của sinh viên không: không phân biệt hoa thường,
    /// khoảng trắng thừa hay dạng Unicode; vẫn phân biệt dấu ("Lan" khác "Lân").
    /// </summary>
    public static bool NameMatches(Student s, string name) => VietnameseText.Clean(s.HoTen) == VietnameseText.Clean(name);

    /// <summary>
    /// Sửa tên và/hoặc GPA (MSSV không đổi). Kiểm tra hợp lệ trước khi chạm chỉ mục.
    /// Truyền null cho trường không muốn đổi.
    /// </summary>
    public Student Update(string? sid, string? hoTen = null, double? gpa = null)
    {
        lock (_sync) return UpdateLocked(sid, hoTen, gpa);
    }

    private Student UpdateLocked(string? sid, string? hoTen, double? gpa)
    {
        var s = Require(sid);
        // Kiểm tra + chuẩn hóa giá trị MỚI trước. Sai thì ném lỗi, chưa có gì bị sửa.
        var (_, newName, newGpa) = Student.Validate(s.Sid, hoTen ?? s.HoTen, gpa ?? s.Gpa);

        if (newGpa != s.Gpa)
        {
            // GPA là một phần của khóa AVL => không thể sửa tại chỗ.
            // Phải xóa bằng khóa CŨ, đổi GPA, rồi chèn lại với khóa MỚI.
            _byGpa.Remove(GpaKey.From(s));
            _gpaHundredths += Hundredths(newGpa) - Hundredths(s.Gpa);
            s.Gpa = newGpa;
            _byGpa.Insert(s);
        }
        if (newName != s.HoTen)
        {
            // Tương tự: Trie tìm đường theo tên, nên phải xóa bằng tên CŨ rồi chèn tên MỚI.
            // Danh sách sắp theo tên cũng vậy: gỡ khi khóa còn là tên cũ, đổi tên, chèn lại.
            _byName.Remove(s);
            _sortedByName?.Remove(s);
            s.HoTen = newName;
            _byName.Insert(s);
            _sortedByName?.Add(s);
        }
        // Bảng băm không cần sửa: khóa là MSSV (không đổi) và nó giữ cùng đối tượng s.
        _version++;
        return s;
    }

    /// <summary>Tìm theo MSSV, O(1) trung bình — chỉ dùng bảng băm.</summary>
    public Student? FindById(string? sid)
    {
        if (string.IsNullOrWhiteSpace(sid)) return null;
        lock (_sync) return _byId.Find(sid.Trim());
    }

    /// <summary>
    /// Truyền gpa để tìm đúng, hoặc low/high cho khoảng (thiếu cận = 0.0 / 4.0).
    /// Truyền cả hai kiểu -> ArgumentException.
    /// Kết quả sắp GPA GIẢM DẦN (khớp cột hạng), cùng GPA thì theo tên.
    /// </summary>
    /// <remarks>
    /// Hai cách, chọn theo số kết quả k (đếm trước bằng CountInRange, O(log n)):
    ///   - k nhỏ: lấy k người từ cây AVL O(log n + k) rồi MergeSort O(k log k).
    ///   - k lớn (≥ n/8) và danh sách theo tên đã dựng: SẮP ĐẾM theo GPA trên danh sách đó.
    ///     GPA chỉ có 401 giá trị (0.00..4.00) nên đếm được O(n + 401), và sắp đếm ỔN ĐỊNH
    ///     nên trong cùng một GPA vẫn giữ thứ tự tên — khỏi so sánh tên lần nào.
    ///     (1 triệu người, GPA 0 - 4: ~2,6 giây với MergeSort, còn ~0,1 giây.)
    /// </remarks>
    public DynamicArray<Student> FindByGpa(double? gpa = null, double? low = null, double? high = null)
    {
        if (gpa != null && (low != null || high != null))
            throw new ArgumentException("Chỉ truyền gpa hoặc khoảng low/high, không cả hai.");
        // Làm tròn 2 chữ số như cây AVL (3.0999999 được coi là 3.1).
        double lo = Student.RoundGpa(gpa ?? low ?? 0.0), hi = Student.RoundGpa(gpa ?? high ?? 4.0);
        DynamicArray<Student> found;
        lock (_sync)
        {
            int k = _byGpa.CountInRange(lo, hi);
            if (_sortedByName != null && k >= Count / 8 && k > 0)
                return CountingSortByGpaDesc(_sortedByName, lo, hi, k);
            found = _byGpa.FindRange(lo, hi);
        }
        // Sắp trên bản chép riêng nên không cần giữ khóa (khóa tên của Student tự tính lại khi đổi tên).
        // Cây trả về theo (GPA, MSSV); sắp lại theo (GPA giảm, tên). O(k log k) trên k kết quả.
        return Sorted(WithNameKeys(found.ToArray()), CompareByGpaDescThenName);
    }

    /// <summary>
    /// Sắp đếm (counting sort) ổn định theo GPA giảm dần, chỉ lấy người có GPA trong [lo, hi].
    /// Đầu vào đã theo tên => kết quả theo (GPA giảm, tên). O(n + 401).
    /// </summary>
    private static DynamicArray<Student> CountingSortByGpaDesc(SortedArray<Student> byName, double lo, double hi, int expected)
    {
        const int Levels = 401;   // 0.00, 0.01, ..., 4.00
        long loH = Math.Max(0, Hundredths(lo)), hiH = Math.Min(Levels - 1, Hundredths(hi));
        var count = new int[Levels];
        for (int i = 0; i < byName.Count; i++)
        {
            long g = Hundredths(byName[i].Gpa);
            if (g >= loH && g <= hiH) count[g]++;
        }
        // Vị trí bắt đầu của từng mức GPA, mức cao nhất đứng đầu.
        var next = new int[Levels];
        int total = 0;
        for (int g = Levels - 1; g >= 0; g--) { next[g] = total; total += count[g]; }

        var result = new Student[total];
        for (int i = 0; i < byName.Count; i++)   // duyệt theo thứ tự tên => ổn định
        {
            var s = byName[i];
            long g = Hundredths(s.Gpa);
            if (g >= loH && g <= hiH) result[next[g]++] = s;
        }
        Debug.Assert(total == expected);
        return DynamicArray<Student>.From(result);
    }

    /// <summary>
    /// Đếm số sinh viên có GPA trong [low, high] (thiếu cận = 0.0 / 4.0) bằng
    /// CountInRange của cây — O(log n), không cần duyệt từng người.
    /// </summary>
    public int CountByGpa(double? low = null, double? high = null)
    {
        lock (_sync) return _byGpa.CountInRange(low ?? 0.0, high ?? 4.0);
    }

    /// <summary>k sinh viên GPA cao nhất (hạng 1..k). ArgumentException nếu k &lt; 0. O(log n + k).</summary>
    public DynamicArray<Student> TopK(int k)
    {
        if (k < 0) throw new ArgumentException("K phải là số nguyên ≥ 0.");
        lock (_sync) return _byGpa.TopK(k);
    }

    /// <summary>
    /// Sinh viên đứng hạng k theo GPA (1 = cao nhất) — SelectKth của cây AVL thống kê
    /// thứ tự, O(log n): tại mỗi nút dùng Size của cây con phải để biết rẽ trái hay phải.
    /// ArgumentException nếu k ngoài [1, Count].
    /// </summary>
    public Student SelectKth(int k)
    {
        lock (_sync) return SelectKthLocked(k);
    }

    private Student SelectKthLocked(int k)
    {
        if (Count == 0) throw new ArgumentException("Chưa có sinh viên nào.");
        if (k < 1 || k > Count) throw new ArgumentException($"Hạng k phải trong khoảng [1, {Count}].");
        return _byGpa.SelectKth(k);
    }

    /// <summary>Gợi ý tên theo tiền tố (có dấu hay không dấu, không phân biệt hoa thường).</summary>
    public Student[] SuggestNames(string prefix, int limit = 10)
    {
        lock (_sync) return _byName.SearchByPrefix(prefix, limit);
    }


    /// <summary>
    /// Danh sách tất cả, sortBy = "id" | "name" | "gpa".
    ///   id   : MSSV tăng dần.
    ///   name : theo TÊN rồi họ + tên đệm, đúng bảng chữ cái tiếng Việt.
    ///   gpa  : GPA giảm dần, đúng thứ tự hạng 1, 2, 3, ...
    /// id / name: lần đầu O(n log n) để dựng mảng đã sắp, các lần sau chỉ chép ra O(n).
    /// </summary>
    public DynamicArray<Student> ListAll(string sortBy = "id")
    {
        lock (_sync) return ListAllLocked(sortBy);
    }

    private DynamicArray<Student> ListAllLocked(string sortBy) => sortBy switch
    {
        "id" => SortedById().ToDynamicArray(),
        "name" => SortedByName().ToDynamicArray(),
        "gpa" => _byGpa.InOrderDescending(), // duyệt ngược cây AVL, không cần sắp
        _ => throw new ArgumentException($"sortBy không hợp lệ: {sortBy}"),
    };

    private SortedArray<Student> SortedById() =>
        _sortedById ??= new SortedArray<Student>(_byId.ToArray(), CompareById); // chuyển từ hash sang arr để có thể sort ID

    private SortedArray<Student> SortedByName() =>
        _sortedByName ??= new SortedArray<Student>(WithNameKeys(_byId.ToArray()), CompareByName);

    /// <summary>
    /// Dựng sẵn hai danh sách sắp theo MSSV và theo tên (mỗi cái O(n log n), chỉ một lần).
    /// Gọi trên luồng nền ngay sau khi nạp dữ liệu, để lần đầu người dùng bấm "theo tên"
    /// không phải chờ vài giây với 1 triệu sinh viên.
    /// </summary>
    /// <remarks>
    /// Phần nặng (tính khóa tên, sắp) chạy NGOÀI khóa trên một bản chụp, để thêm / sửa / xóa
    /// trong lúc đó không phải chờ. Xong thì vào khóa: dữ liệu chưa đổi kể từ lúc chụp thì
    /// dùng kết quả; đã đổi thì chụp và làm lại.
    /// </remarks>
    public void PrepareSortedLists()
    {
        while (true)
        {
            Student[] items;
            long version;
            lock (_sync)
            {
                if (_sortedById != null && _sortedByName != null) return;
                items = _byId.ToArray();
                version = _version;
            }
            var byId = new SortedArray<Student>((Student[])items.Clone(), CompareById);
            var byName = new SortedArray<Student>(WithNameKeys(items), CompareByName);
            lock (_sync)
            {
                if (version != _version) continue;   // có thay đổi trong lúc sắp: làm lại
                _sortedById ??= byId;
                _sortedByName ??= byName;
                return;
            }
        }
    }

    private static int CompareById(Student a, Student b) => string.CompareOrdinal(a.Sid, b.Sid);

    /// <summary>
    /// Thứ tự theo tên kiểu Việt Nam (tên → họ + đệm), cuối cùng theo MSSV.
    /// Dùng khóa tên tính sẵn trên mỗi Student nên mỗi phép so sánh không phải chuẩn hóa lại chuỗi.
    /// </summary>
    public static int CompareByName(Student a, Student b)
    {
        int c = string.CompareOrdinal(a.NameKey, b.NameKey);
        return c != 0 ? c : string.CompareOrdinal(a.Sid, b.Sid);
    }

    private static int CompareByGpaDescThenName(Student a, Student b)
    {
        int c = b.Gpa.CompareTo(a.Gpa);
        return c != 0 ? c : CompareByName(a, b);
    }

    /// <summary>
    /// Tính sẵn khóa tên cho cả mảng trước khi sắp. Mỗi khóa tính độc lập nên chia cho
    /// nhiều luồng được (1 triệu tên: ~2 giây một luồng -> vài trăm ms); mỗi phần tử chỉ
    /// do một luồng đụng tới.
    /// </summary>
    private static Student[] WithNameKeys(Student[] items)
    {
        if (items.Length >= 10_000) Parallel.For(0, items.Length, i => _ = items[i].NameKey);
        return items;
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
    private Student Require(string? sid)
    {
        if (string.IsNullOrWhiteSpace(sid))
            throw new ArgumentException("MSSV không được để trống.", nameof(sid));
        return _byId.Find(sid.Trim()) ?? throw new KeyNotFoundException($"Không tìm thấy MSSV {sid}.");
    }
}
