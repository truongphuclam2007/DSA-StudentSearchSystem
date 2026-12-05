// Core/NameTrie.cs
// =============================================================================
// CÂY TIỀN TỐ (TRIE) — gợi ý tên sinh viên khi gõ tiền tố (autocomplete)
// =============================================================================
// Ý tưởng:
//   - Mỗi nút đại diện cho một ký tự; đường đi từ gốc xuống một nút ghép lại
//     thành một tiền tố. Các tên có chung tiền tố thì dùng chung nhánh.
//   - Nút nào là điểm KẾT THÚC của một tên/từ thì lưu sinh viên tương ứng.
//
//   Ví dụ với "an", "anh", "bình":
//
//        (gốc)
//        /   \
//       a     b
//       |     |
//       n*    ì
//       |     |
//       h*    n
//             |
//             h*        (* = nút có lưu sinh viên)
//
// Tìm gợi ý cho tiền tố P:
//   B1. Đi từ gốc theo từng ký tự của P -> O(P) (P = độ dài tiền tố).
//   B2. DFS toàn bộ cây con bên dưới để gom sinh viên, dừng khi đủ `limit`
//       -> O(k) với k = số kết quả.
//   Tổng: O(P + k), KHÔNG phụ thuộc tổng số sinh viên n.
//
// Chi tiết cài đặt:
//   - Không phân biệt hoa thường: mọi khóa đều được đưa về chữ thường.
//     HoTen gốc (có hoa, có dấu) vẫn giữ trên đối tượng Student để hiển thị.
//   - Children là SortedDictionary nên DFS tự đi theo thứ tự chữ cái.
//   - Ngoài họ tên đầy đủ, MỖI TỪ phía sau cũng được chèn làm một khóa riêng,
//     nên gõ "an" sẽ ra "Nguyễn Anh" (khớp từ "anh").
// =============================================================================
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>
/// Trie tên (không phân biệt hoa thường). Ngoài họ tên đầy đủ, mỗi từ trong tên cũng
/// được đánh chỉ mục, nên gõ "an" sẽ gợi ý "Nguyễn Anh".
/// </summary>
public class NameTrie
{
    private sealed class Node
    {
        // Ký tự -> nút con. Sắp xếp theo khóa để DFS ra đúng thứ tự chữ cái.
        public readonly SortedDictionary<char, Node> Children = new();

        // Các sinh viên có tên/từ KẾT THÚC đúng tại nút này.
        // Là tập hợp vì nhiều sinh viên có thể trùng tên (vd. hai bạn tên "Lan").
        public readonly HashSet<Student> Students = new();
    }

    // Nút gốc ứng với chuỗi rỗng, không lưu ký tự nào.
    private readonly Node _root = new();

    // Dùng cho test: true khi gốc không còn nhánh con nào (các nhánh rỗng đã bị cắt hết).
    internal bool IsEmpty => _root.Children.Count == 0 && _root.Students.Count == 0;

    /// <summary>Thêm sinh viên theo HoTen hiện tại. O(L), L = độ dài tên.</summary>
    public void Insert(Student s)
    {
        foreach (var key in Keys(s.HoTen))
        {
            // Đi xuống theo từng ký tự; nhánh nào chưa có thì tạo mới.
            var n = _root;
            foreach (char c in key)
            {
                if (!n.Children.TryGetValue(c, out var next)) n.Children[c] = next = new Node();
                n = next;
            }
            // Tới ký tự cuối: đánh dấu sinh viên kết thúc tại đây.
            n.Students.Add(s);
        }
    }

    /// <summary>
    /// Xóa sinh viên (phải gọi TRƯỚC khi đổi HoTen, vì cần tên cũ để tìm đường đi);
    /// cắt bỏ các nhánh trở nên rỗng. O(L).
    /// </summary>
    public bool Remove(Student s)
    {
        bool removed = false;
        foreach (var key in Keys(s.HoTen)) removed |= Remove(_root, key, 0, s);
        return removed;
    }

    /// <summary>Gợi ý theo tiền tố, DFS theo thứ tự chữ cái, tối đa limit kết quả. O(P + k).</summary>
    public Student[] SearchByPrefix(string prefix, int limit = 10)
    {
        // B1: đi theo tiền tố. Hết đường giữa chừng => không có tên nào khớp.
        var n = _root;
        foreach (char c in prefix.Trim().ToLowerInvariant())
            if (!n.Children.TryGetValue(c, out n!)) return [];

        // B2: DFS cây con để gom kết quả.
        // `seen` để loại trùng: một sinh viên có thể khớp nhiều khóa
        // (vd. "Anh An" khớp cả tên đầy đủ lẫn từ "an").
        var result = new List<Student>();
        var seen = new HashSet<Student>();
        Dfs(n, result, seen, limit);
        return result.ToArray();
    }

    // Sinh các khóa cần chèn cho một tên: họ tên đầy đủ + từng từ phía sau.
    // Bỏ qua từ đầu tiên vì nó đã là tiền tố của họ tên đầy đủ (tránh lưu thừa).
    //   "Nguyễn Văn An" -> "nguyễn văn an", "văn", "an"
    private static IEnumerable<string> Keys(string name)
    {
        var full = name.ToLowerInvariant();
        yield return full;
        foreach (var w in full.Split(' ').Skip(1)) yield return w;
    }

    // Xóa đệ quy: đi xuống tới cuối khóa, gỡ sinh viên, rồi trên đường quay lên
    // nếu nút con không còn sinh viên lẫn con nào thì cắt nó khỏi cha (prune),
    // để cây không giữ lại các nhánh "chết".
    private static bool Remove(Node n, string key, int i, Student s)
    {
        if (i == key.Length) return n.Students.Remove(s);
        if (!n.Children.TryGetValue(key[i], out var child)) return false;
        bool removed = Remove(child, key, i + 1, s);
        if (child.Students.Count == 0 && child.Children.Count == 0) n.Children.Remove(key[i]);
        return removed;
    }

    // DFS tiền thứ tự: lấy sinh viên ở nút hiện tại trước (tên ngắn hơn đứng trước),
    // rồi lần lượt các nút con theo thứ tự chữ cái. Dừng sớm khi đủ `limit`.
    private static void Dfs(Node n, List<Student> result, HashSet<Student> seen, int limit)
    {
        // Trong cùng một nút, sắp theo tên rồi MSSV để kết quả luôn ổn định.
        foreach (var s in n.Students.OrderBy(s => s.HoTen, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Mssv, StringComparer.Ordinal))
        {
            if (result.Count >= limit) return;
            if (seen.Add(s)) result.Add(s);
        }
        foreach (var child in n.Children.Values)
        {
            if (result.Count >= limit) return;
            Dfs(child, result, seen, limit);
        }
    }
}
