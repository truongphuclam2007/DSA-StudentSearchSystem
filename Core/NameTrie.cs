// Core/NameTrie.cs
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>
/// Secondary Index theo Họ tên.
/// - Mỗi cạnh ứng với 1 ký tự của tên đã chuẩn hóa (chữ thường, gộp khoảng trắng).
/// - Các tên cùng tiền tố dùng chung đường đi từ gốc.
/// - Nút kết thúc tên lưu danh sách liên kết các Student trùng tên.
/// Con của một nút được lưu dạng danh sách liên kết (first-child / next-sibling)
/// nên hỗ trợ mọi ký tự (kể cả tiếng Việt có dấu) mà không cần mảng 65536 phần tử.
/// </summary>
public class NameTrie
{
    // Danh sách liên kết đơn các sinh viên tại nút cuối
    private sealed class StudentNode
    {
        public readonly Student Value;
        public StudentNode? Next;
        public StudentNode(Student value, StudentNode? next) { Value = value; Next = next; }
    }

    private sealed class TrieNode
    {
        public readonly char Ch;
        public TrieNode? FirstChild;   // con đầu tiên
        public TrieNode? NextSibling;  // anh em kế tiếp
        public StudentNode? Students;  // != null  <=> có tên kết thúc tại đây
        public int SubtreeCount;       // số sinh viên trong cây con (kể cả nút này)

        public TrieNode(char ch) { Ch = ch; }

        public TrieNode? GetChild(char c)
        {
            for (TrieNode? x = FirstChild; x != null; x = x.NextSibling)
                if (x.Ch == c) return x;
            return null;
        }

        public TrieNode GetOrAddChild(char c)
        {
            TrieNode? x = GetChild(c);
            if (x != null) return x;
            x = new TrieNode(c) { NextSibling = FirstChild };
            FirstChild = x;
            return x;
        }

        public void RemoveChild(TrieNode child)
        {
            if (FirstChild == child) { FirstChild = child.NextSibling; return; }
            for (TrieNode? x = FirstChild; x != null; x = x.NextSibling)
                if (x.NextSibling == child) { x.NextSibling = child.NextSibling; return; }
        }
    }

    private readonly TrieNode _root = new('\0');

    public int Count => _root.SubtreeCount;

    /// <summary>Chuẩn hóa: bỏ khoảng trắng đầu/cuối, gộp nhiều khoảng trắng, chuyển chữ thường.</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var buf = new char[s.Length];
        int n = 0;
        bool pendingSpace = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { pendingSpace = n > 0; continue; }
            if (pendingSpace) { buf[n++] = ' '; pendingSpace = false; }
            buf[n++] = char.ToLowerInvariant(c);
        }
        return new string(buf, 0, n);
    }

    /// <summary>Chèn con trỏ tới Student theo họ tên. O(L * σ) với L = độ dài tên.</summary>
    public void Insert(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        string key = Normalize(s.HoTen);

        TrieNode node = _root;
        node.SubtreeCount++;
        for (int i = 0; i < key.Length; i++)
        {
            node = node.GetOrAddChild(key[i]);
            node.SubtreeCount++;
        }
        node.Students = new StudentNode(s, node.Students);
    }

    /// <summary>
    /// Xóa đúng object Student (so sánh theo MSSV) khỏi Trie,
    /// đồng thời dọn các nút không còn sinh viên nào.
    /// </summary>
    public bool Remove(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        string key = Normalize(s.HoTen);

        // Lưu lại đường đi để cập nhật SubtreeCount và dọn nút
        var path = new TrieNode[key.Length + 1];
        path[0] = _root;
        for (int i = 0; i < key.Length; i++)
        {
            TrieNode? next = path[i].GetChild(key[i]);
            if (next == null) return false;
            path[i + 1] = next;
        }

        // Xóa khỏi danh sách sinh viên tại nút cuối
        TrieNode end = path[key.Length];
        StudentNode? prev = null;
        StudentNode? cur = end.Students;
        while (cur != null && cur.Value.Mssv != s.Mssv) { prev = cur; cur = cur.Next; }
        if (cur == null) return false;
        if (prev == null) end.Students = cur.Next;
        else prev.Next = cur.Next;

        // Giảm SubtreeCount dọc đường đi; nút nào về 0 thì cắt khỏi cha
        for (int i = key.Length; i >= 0; i--)
        {
            path[i].SubtreeCount--;
            if (i > 0 && path[i].SubtreeCount == 0)
                path[i - 1].RemoveChild(path[i]);
        }
        return true;
    }

    /// <summary>Đi theo prefix từ gốc rồi DFS toàn bộ cây con để gom sinh viên.</summary>
    public Student[] SearchByPrefix(string prefix)
    {
        string key = Normalize(prefix);

        TrieNode? node = _root;
        for (int i = 0; i < key.Length && node != null; i++)
            node = node.GetChild(key[i]);
        if (node == null || node.SubtreeCount == 0) return Array.Empty<Student>();

        // SubtreeCount cho biết chính xác số kết quả -> cấp phát mảng 1 lần
        var result = new Student[node.SubtreeCount];
        int k = 0;
        Collect(node, result, ref k);
        return result;
    }

    /// <summary>Tìm chính xác theo họ tên đầy đủ.</summary>
    public Student[] SearchExact(string name)
    {
        string key = Normalize(name);
        TrieNode? node = _root;
        for (int i = 0; i < key.Length && node != null; i++)
            node = node.GetChild(key[i]);
        if (node == null || node.Students == null) return Array.Empty<Student>();

        int n = 0;
        for (var x = node.Students; x != null; x = x.Next) n++;
        var result = new Student[n];
        int k = 0;
        for (var x = node.Students; x != null; x = x.Next) result[k++] = x.Value;
        return result;
    }

    /// <summary>DFS bằng stack tự cài (mảng) để tránh tràn stack với tên dài.</summary>
    private static void Collect(TrieNode start, Student[] result, ref int k)
    {
        var stack = new TrieNode[16];
        int top = 0;
        stack[top++] = start;

        while (top > 0)
        {
            TrieNode node = stack[--top];
            for (var x = node.Students; x != null; x = x.Next)
                result[k++] = x.Value;

            for (TrieNode? c = node.FirstChild; c != null; c = c.NextSibling)
            {
                if (top == stack.Length)
                {
                    var bigger = new TrieNode[stack.Length * 2];
                    Array.Copy(stack, bigger, stack.Length);
                    stack = bigger;
                }
                stack[top++] = c;
            }
        }
    }
}
