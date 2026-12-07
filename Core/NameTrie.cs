// Core/NameTrie.cs
// =============================================================================
// CÂY TIỀN TỐ (TRIE) — gợi ý tên sinh viên khi gõ (tự cài, không dùng collection thư viện)
// =============================================================================
// - Mỗi cạnh ứng với 1 ký tự của khóa. Các tên cùng tiền tố dùng chung nhánh.
// - Khóa đã được chuẩn hóa KHÔNG DẤU (VietnameseText.Fold): "Nguyễn Đức" -> "nguyen duc",
//   nên gõ "nguyen", "Nguyễn" hay "NGUYỄN" (dạng dựng sẵn hay tổ hợp) đều ra kết quả.
//   HoTen gốc (có dấu, có hoa) vẫn giữ trên đối tượng Student để hiển thị.
// - Ngoài họ tên đầy đủ, MỖI TỪ phía sau cũng là một khóa riêng, nên gõ "an" ra
//   "Nguyễn Văn An":  "Nguyễn Văn An" -> "nguyen van an", "van", "an".
// - Con của một nút là danh sách liên kết (first-child / next-sibling) giữ TĂNG DẦN
//   theo ký tự => DFS tiền thứ tự trả kết quả theo thứ tự chữ cái, không cần sắp lại.
// - Nút kết thúc một khóa giữ danh sách liên kết các Student (nhiều người trùng tên).
//
// Độ phức tạp (L = độ dài tên, W = số từ, P = độ dài tiền tố, σ = số con của một nút):
//   Insert / Remove : O(W · L · σ)  — mỗi khóa đi một đường dài ≤ L, mỗi bước dò ≤ σ con.
//   SearchByPrefix  : O(P · σ + V)  — V = số nút cây con được DFS ghé thăm trước khi đủ
//                     `limit` kết quả (gồm cả nút trung gian không có sinh viên).
// =============================================================================
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>Trie tên không dấu, không phân biệt hoa thường; đánh chỉ mục cả từng từ trong tên.</summary>
public class NameTrie
{
    // Danh sách liên kết đơn các sinh viên tại nút cuối của một khóa
    private sealed class StudentNode(Student value, StudentNode? next)
    {
        public readonly Student Value = value;
        public StudentNode? Next = next;
    }

    private sealed class TrieNode(char ch)
    {
        public readonly char Ch = ch;
        public TrieNode? FirstChild;   // con có ký tự nhỏ nhất
        public TrieNode? NextSibling;  // anh em kế tiếp (ký tự lớn hơn)
        public StudentNode? Students;  // != null <=> có khóa kết thúc tại đây

        public bool IsDead => Students == null && FirstChild == null;

        public TrieNode? GetChild(char c)
        {
            // Danh sách con đã sắp tăng dần -> gặp ký tự lớn hơn c thì dừng sớm
            for (TrieNode? x = FirstChild; x != null && x.Ch <= c; x = x.NextSibling)
                if (x.Ch == c) return x;
            return null;
        }

        /// <summary>Lấy con theo ký tự; chưa có thì chèn vào ĐÚNG VỊ TRÍ để danh sách luôn tăng dần.</summary>
        public TrieNode GetOrAddChild(char c)
        {
            TrieNode? prev = null, cur = FirstChild;
            while (cur != null && cur.Ch < c) { prev = cur; cur = cur.NextSibling; }
            if (cur != null && cur.Ch == c) return cur;

            var node = new TrieNode(c) { NextSibling = cur };
            if (prev == null) FirstChild = node; else prev.NextSibling = node;
            return node;
        }

        public void RemoveChild(TrieNode child)
        {
            if (FirstChild == child) { FirstChild = child.NextSibling; return; }
            for (TrieNode? x = FirstChild; x != null; x = x.NextSibling)
                if (x.NextSibling == child) { x.NextSibling = child.NextSibling; return; }
        }
    }

    private readonly TrieNode _root = new('\0');

    /// <summary>Số sinh viên đang được đánh chỉ mục.</summary>
    public int Count { get; private set; }

    /// <summary>Dùng cho test: true khi mọi nhánh đã bị cắt hết.</summary>
    internal bool IsEmpty => _root.IsDead;

    /// <summary>
    /// Các khóa của một tên: họ tên đầy đủ (không dấu) + từng từ phía sau. Bỏ từ đầu
    /// vì nó đã là tiền tố của họ tên đầy đủ. Tự tách từ, không dùng Split/LINQ.
    /// </summary>
    private static string[] Keys(string name)
    {
        string full = VietnameseText.Fold(name);
        int words = 1;
        for (int i = 0; i < full.Length; i++) if (full[i] == ' ') words++;

        var keys = new string[words];          // [0] = đầy đủ, [1..] = các từ sau
        keys[0] = full;
        int k = 1, start = -1;                 // start = -1: bỏ qua từ đầu tiên
        for (int i = 0; i <= full.Length; i++)
        {
            if (i == full.Length || full[i] == ' ')
            {
                if (start >= 0) keys[k++] = full.Substring(start, i - start);
                start = i + 1;
            }
        }
        return keys;
    }

    // Thứ tự các sinh viên trong cùng một nút: họ tên theo bảng chữ cái tiếng Việt, rồi MSSV
    private static int CompareStudents(Student a, Student b)
    {
        int c = VietnameseText.Compare(a.HoTen, b.HoTen);
        return c != 0 ? c : string.CompareOrdinal(a.Mssv, b.Mssv);
    }

    /// <summary>Chèn con trỏ tới Student theo mọi khóa của họ tên.</summary>
    public void Insert(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool added = false;
        foreach (string key in Keys(s.HoTen))
        {
            TrieNode node = _root;
            for (int i = 0; i < key.Length; i++) node = node.GetOrAddChild(key[i]);
            added |= InsertSorted(node, s);
        }
        if (added) Count++;
    }

    // Chèn vào danh sách sinh viên của nút, giữ thứ tự; bỏ qua nếu đã có (vd. tên "A B B").
    private static bool InsertSorted(TrieNode node, Student s)
    {
        StudentNode? prev = null, cur = node.Students;
        while (cur != null && CompareStudents(cur.Value, s) < 0) { prev = cur; cur = cur.Next; }
        for (var x = cur; x != null && CompareStudents(x.Value, s) == 0; x = x.Next)
            if (ReferenceEquals(x.Value, s)) return false;

        var sn = new StudentNode(s, cur);
        if (prev == null) node.Students = sn; else prev.Next = sn;
        return true;
    }

    /// <summary>
    /// Xóa đúng object Student khỏi mọi khóa của nó và cắt các nhánh trở nên rỗng.
    /// Phải gọi TRƯỚC khi đổi HoTen (cần tên cũ để tìm đường đi).
    /// </summary>
    public bool Remove(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool removed = false;
        foreach (string key in Keys(s.HoTen)) removed |= RemoveKey(key, s);
        if (removed) Count--;
        return removed;
    }

    private bool RemoveKey(string key, Student s)
    {
        // Lưu đường đi để dọn nút từ dưới lên
        var path = new TrieNode[key.Length + 1];
        path[0] = _root;
        for (int i = 0; i < key.Length; i++)
        {
            TrieNode? next = path[i].GetChild(key[i]);
            if (next == null) return false;
            path[i + 1] = next;
        }

        TrieNode end = path[key.Length];
        StudentNode? prev = null, cur = end.Students;
        while (cur != null && !ReferenceEquals(cur.Value, s)) { prev = cur; cur = cur.Next; }
        if (cur == null) return false;
        if (prev == null) end.Students = cur.Next; else prev.Next = cur.Next;

        // Nút không còn sinh viên lẫn con -> cắt khỏi cha; gặp nút còn dùng thì dừng
        for (int i = key.Length; i > 0 && path[i].IsDead; i--)
            path[i - 1].RemoveChild(path[i]);
        return true;
    }

    /// <summary>
    /// Gợi ý theo tiền tố (có dấu hay không dấu đều được): đi theo prefix từ gốc, rồi DFS
    /// tiền thứ tự cây con theo thứ tự chữ cái, dừng khi đủ <paramref name="limit"/> kết quả.
    /// </summary>
    public Student[] SearchByPrefix(string prefix, int limit = int.MaxValue)
    {
        if (limit <= 0) return [];
        string key = VietnameseText.Fold(prefix);

        TrieNode? node = _root;
        for (int i = 0; i < key.Length && node != null; i++) node = node.GetChild(key[i]);
        if (node == null) return [];

        var result = new DynamicArray<Student>();
        var seen = new StudentHashTable();     // loại trùng: 1 sinh viên có thể khớp nhiều khóa
        Dfs(node, result, seen, limit);
        return result.ToArray();
    }

    // DFS tiền thứ tự: sinh viên ở nút hiện tại trước (khóa ngắn hơn), rồi các con theo a→z.
    private static void Dfs(TrieNode node, DynamicArray<Student> result, StudentHashTable seen, int limit)
    {
        for (var x = node.Students; x != null; x = x.Next)
        {
            if (result.Count >= limit) return;
            if (seen.Add(x.Value)) result.Add(x.Value);
        }
        for (TrieNode? c = node.FirstChild; c != null; c = c.NextSibling)
        {
            if (result.Count >= limit) return;
            Dfs(c, result, seen, limit);
        }
    }
}
