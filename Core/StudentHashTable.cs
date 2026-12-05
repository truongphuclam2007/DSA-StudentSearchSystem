// Core/StudentHashTable.cs
// =============================================================================
// BẢNG BĂM (HASH TABLE) — chỉ mục tra cứu sinh viên theo MSSV
// =============================================================================
// Ý tưởng:
//   - Dùng một mảng gồm nhiều "ô" (bucket). Mỗi MSSV được đưa qua hàm băm để ra
//     một số nguyên = chỉ số ô. Sinh viên được cất vào đúng ô đó.
//   - Khi tìm, ta băm lại MSSV -> nhảy thẳng tới ô -> chỉ cần dò vài phần tử
//     trong ô thay vì duyệt cả danh sách => O(1) trung bình.
//
// Xử lý đụng độ (collision) bằng SEPARATE CHAINING:
//   - Hai MSSV khác nhau có thể băm ra cùng một ô. Khi đó mỗi ô là một List,
//     các sinh viên đụng độ nằm nối tiếp nhau trong List đó ("chuỗi").
//
//   Ví dụ (capacity = 8):
//     ô 0: []
//     ô 1: [SV003]
//     ô 2: [SV001, SV010]   <- SV001 và SV010 đụng độ, cùng nằm ở ô 2
//     ô 3: []
//     ...
//
// Hệ số tải (load factor) = Count / Capacity.
//   - Hệ số tải càng cao thì chuỗi càng dài, tra cứu càng chậm.
//   - Quy tắc: khi load factor > 0.75 thì GẤP ĐÔI số ô và băm lại toàn bộ
//     (rehash). Nhờ vậy chiều dài trung bình mỗi chuỗi luôn < 1 => O(1).
//   - Resize tốn O(n) nhưng hiếm khi xảy ra (mỗi lần gấp đôi), nên chi phí
//     trung bình (amortized) cho mỗi lần thêm vẫn là O(1).
//
// Bảng băm là "nguồn sự thật": nó sở hữu các đối tượng Student. Cây AVL và
// Trie chỉ giữ tham chiếu tới cùng các đối tượng này.
// =============================================================================
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>Bảng băm MSSV -> Student, separate chaining, tự viết (không dùng Dictionary).</summary>
public class StudentHashTable
{
    // Mảng các ô. Ô có thể là null (chưa từng dùng) để tiết kiệm bộ nhớ —
    // chỉ tạo List khi có phần tử đầu tiên rơi vào ô đó.
    // Dung lượng ban đầu là 16 ô.
    private List<Student>?[] _buckets = new List<Student>?[16];

    /// <summary>Số sinh viên đang lưu.</summary>
    public int Count { get; private set; }

    /// <summary>Số ô hiện tại của bảng (16, 32, 64, ...).</summary>
    public int Capacity => _buckets.Length;

    /// <summary>
    /// Số lần đụng độ: đếm mỗi khi chèn vào một ô đã có sẵn phần tử.
    /// Dùng để đo chất lượng hàm băm (càng ít càng tốt).
    /// </summary>
    public long CollisionCount { get; private set; }

    /// <summary>Thêm sinh viên; false nếu trùng MSSV.</summary>
    public bool Add(Student s)
    {
        // MSSV phải duy nhất -> kiểm tra trước. O(1) trung bình.
        if (Find(s.Mssv) != null) return false;

        // Nếu thêm phần tử này làm load factor vượt 0.75 thì mở rộng trước.
        // Ví dụ capacity 16: phần tử thứ 13 (13/16 = 0.81 > 0.75) sẽ kích hoạt resize lên 32.
        if ((Count + 1) > Capacity * 0.75) Resize();

        Insert(_buckets, s);
        Count++;
        return true;
    }

    /// <summary>Tìm theo MSSV, null nếu không có. O(1) trung bình.</summary>
    public Student? Find(string mssv)
    {
        // B1: băm MSSV ra chỉ số ô.
        // B2: dò tuần tự trong chuỗi của ô đó (thường chỉ 0–1 phần tử).
        var bucket = _buckets[Hash(mssv, Capacity)];
        return bucket?.Find(s => s.Mssv == mssv);
    }

    /// <summary>Xóa theo MSSV; false nếu không có.</summary>
    public bool Remove(string mssv)
    {
        // Cũng băm ra ô, rồi xóa phần tử khớp MSSV khỏi chuỗi.
        var bucket = _buckets[Hash(mssv, Capacity)];
        if (bucket == null || bucket.RemoveAll(s => s.Mssv == mssv) == 0) return false;
        Count--;
        return true;
        // Ghi chú: bảng không tự thu nhỏ khi xóa — đề bài không yêu cầu.
    }

    /// <summary>Tất cả sinh viên (thứ tự không xác định).</summary>
    // Duyệt qua mọi ô khác null và nối các chuỗi lại. O(n + capacity).
    public IEnumerable<Student> Items() => _buckets.Where(b => b != null).SelectMany(b => b!);

    /// <summary>
    /// Hàm băm đa thức (polynomial rolling hash), cơ số 31, lấy dư cho capacity.
    /// Với chuỗi c0 c1 ... c(k-1):
    ///     h = (c0·31^(k-1) + c1·31^(k-2) + ... + c(k-1)) mod capacity
    /// Tính theo kiểu Horner: h = h·31 + c, lấy mod ở MỖI bước để số không bị tràn.
    /// Cơ số 31 là số nguyên tố lẻ, giúp các ký tự ở vị trí khác nhau đóng góp
    /// khác nhau -> "SV12" và "SV21" ra giá trị khác nhau, phân bố đều hơn.
    /// Không dùng GetHashCode() của .NET theo yêu cầu đề bài.
    /// </summary>
    internal static int Hash(string key, int capacity)
    {
        long h = 0;
        foreach (char c in key) h = (h * 31 + c) % capacity;
        return (int)h;
    }

    // Chèn một sinh viên vào mảng ô cho trước (dùng chung cho Add và Resize).
    private void Insert(List<Student>?[] buckets, Student s)
    {
        // "ref" để có thể gán List mới thẳng vào phần tử của mảng.
        ref var bucket = ref buckets[Hash(s.Mssv, buckets.Length)];
        if (bucket == null) bucket = new List<Student>();   // ô trống: tạo chuỗi mới
        else if (bucket.Count > 0) CollisionCount++;        // ô đã có người: đụng độ
        bucket.Add(s);                                      // nối vào cuối chuỗi
    }

    /// <summary>
    /// Gấp đôi số ô và băm lại TẤT CẢ phần tử.
    /// Bắt buộc phải băm lại vì chỉ số ô = hash mod capacity, capacity đổi thì
    /// chỉ số ô của mỗi MSSV cũng đổi. O(n).
    /// </summary>
    private void Resize()
    {
        var old = _buckets;
        _buckets = new List<Student>?[old.Length * 2];
        foreach (var b in old)
            if (b != null) foreach (var s in b) Insert(_buckets, s);
    }
}
