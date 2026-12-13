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
// - Nút kết thúc một khóa giữ một "ngăn" (Bucket) các Student có khóa đó. Tên tiếng Việt
//   trùng rất nhiều ("văn", "thị", "anh"...) nên một ngăn có thể chứa k rất lớn.
// - SẮP XẾP LƯỜI (lazy): Insert chỉ nối vào cuối ngăn O(1) và đánh dấu "chưa sắp".
//   Lần đầu SearchByPrefix đi qua ngăn đó mới sắp một lần (MergeSort, O(k log k)) rồi
//   nhớ kết quả tới lần sửa tiếp theo. Trước đây Insert chèn đúng chỗ vào danh sách
//   liên kết đã sắp => O(k) phép so sánh tiếng Việt mỗi lần, nạp n người tên trùng
//   tốn ~O(n²) (8.000 người: ~23 giây).
// - Mỗi phần tử trong ngăn mang sẵn khóa so sánh tiếng Việt (VietnameseText.Key) tính
//   MỘT lần khi Insert, nên mỗi phép so sánh lúc sắp chỉ là so hai dãy số.
//
// Độ phức tạp (L = độ dài tên, W = số từ, P = độ dài tiền tố, σ = số con của một nút,
// k = số sinh viên trong một ngăn):
//   Insert          : O(W · L · σ)      — mỗi khóa đi một đường dài ≤ L, nối vào ngăn O(1).
//   Remove          : O(W · (L · σ + k)) — tìm đúng object trong ngăn bằng so sánh tham chiếu.
//   SearchByPrefix  : O(P · σ + V)      — V = số nút cây con được DFS ghé thăm trước khi đủ
//                     `limit` kết quả; cộng O(k log k) cho mỗi ngăn bị sửa từ lần tìm trước.
// =============================================================================
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>Trie tên không dấu, không phân biệt hoa thường; đánh chỉ mục cả từng từ trong tên.</summary>
public class NameTrie
{
    // Một sinh viên trong ngăn, kèm khóa sắp xếp tính sẵn (dùng chung cho mọi khóa của người đó)
    private sealed class Entry(Student student, VietnameseText.Key nameKey) // Lưu sẵn khoá tiêngs việt để so sánh các lần sau thay vì phải tính lại khoá
    {
        public readonly Student Student = student;
        public readonly VietnameseText.Key NameKey = nameKey;
    }

    // Thứ tự trong ngăn: họ tên theo bảng chữ cái tiếng Việt, rồi MSSV (như trước đây)
    private static int CompareEntries(Entry a, Entry b)
    {
        int c = VietnameseText.CompareKeys(a.NameKey, b.NameKey); // So sánh tên tiếng Việt (đã chuẩn hóa) của hai sinh viên a và b, trả về c < 0 nếu a<b, c == 0 nếu a==b, c > 0 nếu a>b
        return c != 0 ? c : string.CompareOrdinal(a.Student.Sid, b.Student.Sid); // Nếu c!=0 tức là tên khác nhau, sử dụng kết quả so sánh tên. Nếu c==0, tức là tên giống nhau, sử dụng MSSV để phân xử cuối cùng
    }

    /// <summary>
    /// Ngăn sinh viên tại nút cuối của một khóa: mảng động + cờ "đã sắp chưa".
    /// Add O(1) khấu hao, sắp lười khi cần đọc.
    /// </summary>
    private sealed class Bucket
    {
        private Entry[] _items = new Entry[2];
        private bool _sorted = true; // Biến này cho biết các Entry hiện tại đã được sắp xếp đúng thứ tự hay chưa.
        public int Count { get; private set; }

        public void Add(Entry e)
        {
            if (Count == _items.Length)
            {
                var bigger = new Entry[_items.Length * 2]; // Nếu mảng đầy thì tạo mảng mới kích thước gấp 2
                for (int i = 0; i < Count; i++) bigger[i] = _items[i]; // Copy các phần tử từ mảng cũ sang mảng mới
                _items = bigger; // Đưa biến _items trỏ tới mảng mới
            }
            // Thêm vào cuối mà vẫn đúng thứ tự (vd. nạp dữ liệu đã sắp) thì khỏi phải sắp lại.
            // Lưu ý: Code chỉ cần so sánh phần tử mới với phần tử cuối cùng vì mảng trước đó đã được sắp xếp. Nếu phần tử mới không đứng sau phần tử cuối, chắc chắn mảng không còn được sắp xếp.//
            if (_sorted && Count > 0 && CompareEntries(_items[Count - 1], e) > 0) _sorted = false;
            _items[Count++] = e; // Tương đương với _items[Count] = e; Count++; Thêm phần tử e vào cuối mảng và tăng Count lên 1
        }

        /// <summary>Xóa đúng object (so sánh tham chiếu), dồn các phần tử sau lên nên vẫn giữ thứ tự. O(k).</summary>
        public bool Remove(Student s)
        {
            int i = 0;
            while (i < Count && !ReferenceEquals(_items[i].Student, s)) i++; // Duyệt qua mảng để tìm SV cần xoá
            if (i == Count) return false; // Nếu không tìm thấy thì trả về False
            for (; i < Count - 1; i++) _items[i] = _items[i + 1]; // Dồn phần tử phía sau lên
            _items[--Count] = null!;
            return true;
        }

        /// <summary>
        /// Các phần tử theo đúng thứ tự (sắp nếu cần). Trả về mảng nội bộ: chỉ đọc
        /// [0, Count). Có khóa vì nhiều tab trình duyệt có thể cùng tìm một lúc.
        /// </summary>
        public Entry[] Sorted()
        {
            if (_sorted) return _items; // Nếu đã được sort sẵn thì trả về luôn
            lock (this) // Nếu chưa được sort thì lock để tránh nhiều thread cùng sort một lúc
            {
                if (!_sorted) // check lại vì có khi thread khác đã sort xong trong khi thread này đang chờ lock
                {
                    var a = new Entry[Count]; // Tạo mảng mới
                    for (int i = 0; i < Count; i++) a[i] = _items[i]; // Copy các phần tử từ mảng cũ sang mảng mới
                    MergeSort.Sort(a, CompareEntries);
                    _items = a;        // gán mảng mới rồi mới bật cờ: người đọc khác không thấy mảng sắp dở
                    _sorted = true;
                }
                return _items;
            }
        }
    }

    private sealed class TrieNode(char ch)
    {
        public readonly char Ch = ch;
        public TrieNode? FirstChild;   // con có ký tự nhỏ nhất
        public TrieNode? NextSibling;  // anh em kế tiếp (ký tự lớn hơn)
        public Bucket? Students;       // != null <=> có khóa kết thúc tại đây

        public bool IsDead => Students == null && FirstChild == null;

        public TrieNode? GetChild(char c)
        {
            // Danh sách con đã sắp tăng dần -> gặp ký tự lớn hơn c thì dừng sớm
            for (TrieNode? x = FirstChild; x != null && x.Ch <= c; x = x.NextSibling) // x.Ch <= c cho biết nếu như đã qua các con nhỏ hơn giá trị cần tìm mà chưa thấy giá trị cần tìm thì return null, không cần duyệt hết danh sách
                if (x.Ch == c) return x; // trả về nếu tìm thấy
            return null;
        }

        /// <summary>Lấy con theo ký tự; chưa có thì chèn vào ĐÚNG VỊ TRÍ để danh sách luôn tăng dần.</summary>
        public TrieNode GetOrAddChild(char c)
        {
            TrieNode? prev = null, cur = FirstChild;
            while (cur != null && cur.Ch < c) { prev = cur; cur = cur.NextSibling; } // Duyệt qua linkedlist để tìm vị trí chèn
            if (cur != null && cur.Ch == c) return cur; // Nếu node đã tồn tại thì return không cần thêm mới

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
    /// Khóa trùng (vd. "An Bình Bình" có "binh" hai lần) chỉ giữ một, để mỗi sinh viên
    /// nằm trong một ngăn tối đa một lần.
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
                if (start >= 0)
                {
                    string word = full.Substring(start, i - start);
                    bool dup = false;
                    for (int j = 0; j < k && !dup; j++) dup = keys[j] == word;   // W nhỏ => O(W²) không đáng kể
                    if (!dup) keys[k++] = word;
                }
                start = i + 1;
            }
        }
        if (k == keys.Length) return keys;
        var unique = new string[k];
        for (int i = 0; i < k; i++) unique[i] = keys[i];
        return unique;
    }

    /// <summary>
    /// Chèn con trỏ tới Student theo mọi khóa của họ tên. O(W · L · σ).
    /// Mỗi sinh viên chỉ được chèn một lần (StudentService đảm bảo: trùng MSSV bị chặn
    /// trước); đổi tên thì phải Remove với tên cũ rồi mới Insert lại.
    /// </summary>
    public void Insert(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var entry = new Entry(s, VietnameseText.MakeKey(s.HoTen));   // tính khóa sắp xếp MỘT lần
        foreach (string key in Keys(s.HoTen))
        {
            TrieNode node = _root;
            for (int i = 0; i < key.Length; i++) node = node.GetOrAddChild(key[i]);
            (node.Students ??= new Bucket()).Add(entry);  // O(1), sắp lười
            // Nếu node.Students == null thì tạo mới Bucket, nếu != null thì dùng luôn Bucket hiện có. Sau đó gọi Add để thêm entry vào Bucket.
        }
        Count++;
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
            TrieNode? next = path[i].GetChild(key[i]); // Tìm con của tầng i, lưu vô next
            if (next == null) return false;
            path[i + 1] = next; // lưu next vào path[i+1] vì path[0] là gốc, path[1] là tầng 1, path[2] là tầng 2...
        }

        TrieNode end = path[key.Length];
        if (end.Students == null || !end.Students.Remove(s)) return false;
        //  ^ nút này không có ngăn     ^ có ngăn nhưng không có s trong đó → false
        if (end.Students.Count == 0) end.Students = null; // Nếu bucket ko chứa SV nào thì vứt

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
        if (node.Students is { } bucket)
        {
            Entry[] items = bucket.Sorted();   // sắp lười nếu ngăn vừa bị sửa
            int n = bucket.Count;
            for (int i = 0; i < n; i++)
            {
                if (result.Count >= limit) return;
                if (seen.Add(items[i].Student)) result.Add(items[i].Student);
            }
        }
        for (TrieNode? c = node.FirstChild; c != null; c = c.NextSibling)
        {
            if (result.Count >= limit) return;
            Dfs(c, result, seen, limit);
        }
    }
}
