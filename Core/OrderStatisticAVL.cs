// Core/OrderStatisticAvl.cs
// =============================================================================
// CÂY AVL THỐNG KÊ THỨ TỰ (ORDER-STATISTIC AVL) — chỉ mục theo GPA
// =============================================================================
// 1) Cây nhị phân tìm kiếm (BST):
//    Với mọi nút: khóa cây con TRÁI < khóa nút < khóa cây con PHẢI.
//    Nhờ vậy tìm/chèn/xóa chỉ đi theo MỘT đường từ gốc xuống => O(chiều cao).
//    Nhưng nếu chèn dữ liệu đã sắp xếp (1, 2, 3, ...) BST thường bị lệch thành
//    "danh sách liên kết", chiều cao = n => O(n). AVL giải quyết vấn đề này.
//
// 2) AVL = BST TỰ CÂN BẰNG:
//    Hệ số cân bằng (balance factor) bf = height(trái) - height(phải)
//    luôn thuộc {-1, 0, 1} tại MỌI nút. Khi chèn/xóa làm bf = ±2 thì xoay cây.
//    => chiều cao luôn ≤ 1.44·log2(n+2), mọi thao tác O(log n).
//
//    Bốn trường hợp mất cân bằng và cách xoay:
//
//    LL (lệch trái-trái)        RR (lệch phải-phải)
//         z                       z
//        /                         \
//       y      xoay phải z          y      xoay trái z
//      /       ---------->  y        \     ---------->    y
//     x                    / \        x                  / \
//                         x   z                         z   x
//
//    LR (lệch trái-phải): xoay trái y trước (thành LL), rồi xoay phải z.
//         z            z
//        /            /
//       y     ->     x      ->     x
//        \          /             / \
//         x        y             y   z
//
//    RL (lệch phải-trái): đối xứng với LR — xoay phải y, rồi xoay trái z.
//
// 3) KHÓA KÉP (GPA, MSSV):
//    GPA trùng nhau rất phổ biến. Thay vì mỗi nút giữ một tập MSSV, ta dùng khóa
//    kép GpaKey: so GPA trước, bằng nhau thì so MSSV. Vì MSSV duy nhất nên mọi
//    khóa đều khác nhau => mỗi sinh viên là một nút riêng, BST không có khóa trùng.
//
// 4) "THỐNG KÊ THỨ TỰ" (order-statistic):
//    Mỗi nút lưu thêm Size = số nút trong cây con của nó (tính cả chính nó).
//    Nhờ Size ta trả lời trong O(log n) các câu hỏi:
//      - SelectKth: ai đứng thứ k?
//      - CountInRange: có bao nhiêu người có GPA trong [a, b]?
//    Size (cũng như Height) phải được cập nhật lại sau mỗi lần chèn/xóa/xoay.
// =============================================================================
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>
/// Cây AVL khóa (GPA, MSSV) — GPA trùng nhau vẫn là khóa khác nhau nhờ MSSV.
/// Mỗi nút lưu kích thước cây con để hỗ trợ hạng / phần tử thứ k.
/// </summary>
public class OrderStatisticAvl
{
    private sealed class Node(GpaKey key, Student value)
    {
        public GpaKey Key = key;      // khóa so sánh (GPA, MSSV)
        public Student Value = value; // tham chiếu tới sinh viên (do bảng băm sở hữu)
        public Node? Left, Right;
        public int Height = 1;        // chiều cao cây con gốc tại nút này (lá = 1)
        public int Size = 1;          // số nút trong cây con gốc tại nút này
    }

    private Node? _root;

    /// <summary>Số sinh viên trong cây = Size của gốc. O(1).</summary>
    public int Count => Size(_root);

    /// <summary>Thêm sinh viên theo GPA hiện tại; false nếu khóa đã tồn tại. O(log n).</summary>
    public bool Insert(Student s) // hàm Insert() puplic cho client
    {
        bool added = false;
        // Hàm đệ quy trả về gốc MỚI của cây con (có thể đổi sau khi xoay).
        _root = Insert(_root, GpaKey.From(s), s, ref added); // Gọi hàm Insert() private bên dưới
        return added;
    }

    /// <summary>
    /// Xóa theo khóa (GPA, MSSV); false nếu không có. O(log n).
    /// Lưu ý: phải truyền GPA CŨ của sinh viên (trước khi sửa), nếu không sẽ
    /// tìm sai đường trong cây.
    /// </summary>
    public bool Remove(GpaKey key)
    {
        bool removed = false;
        _root = Remove(_root, key, ref removed);
        return removed;
    }

    /// <summary>
    /// Sinh viên có hạng k (1 = GPA cao nhất). O(log n).
    /// Tại nút n, gọi r = Size(n.Right) (số khóa lớn hơn n trong cây con này):
    ///   - k ≤ r      : đáp án nằm bên phải.
    ///   - k == r + 1 : chính là n.
    ///   - k > r + 1  : sang trái, trừ đi (r + 1) phần tử đã bỏ qua.
    /// </summary>
    public Student SelectKth(int k)
    {
        if (k < 1 || k > Count) throw new ArgumentOutOfRangeException(nameof(k));
        var n = _root!;
        while (true)
        {
            int right = Size(n.Right);
            if (k <= right) n = n.Right!;
            else if (k == right + 1) return n.Value;
            else { k -= right + 1; n = n.Left!; }
        }
    }

    /// <summary>
    /// Số sinh viên có GPA trong [a, b]. O(log n) — không cần duyệt từng người.
    /// = (số người có GPA ≤ b) - (số người có GPA &lt; a).
    /// </summary>
    public int CountInRange(double a, double b) => a > b ? 0 : CountLess(b, inclusive: true) - CountLess(a, inclusive: false);

    /// <summary>Sinh viên có đúng GPA này = khoảng [gpa, gpa]. O(log n + k).</summary>
    public DynamicArray<Student> FindExact(double gpa) => FindRange(gpa, gpa);

    /// <summary>Sinh viên có GPA trong [low, high], tăng dần. O(log n + k).</summary>
    public DynamicArray<Student> FindRange(double low, double high)
    {
        var result = new DynamicArray<Student>();
        // Làm tròn 2 chữ số để 3.0999999 được coi là 3.1, khớp với dữ liệu đã lưu.
        Collect(_root, Student.RoundGpa(low), Student.RoundGpa(high), result); // Có validate [low,high] trong UI
        return result;
    }

    /// <summary>
    /// Duyệt trung thứ tự NGƯỢC (phải - nút - trái) => GPA giảm dần, đúng thứ tự hạng
    /// 1, 2, 3, ... (khớp SelectKth). Không cần sắp lại. O(n).
    /// </summary>
    public DynamicArray<Student> InOrderDescending() => TopK(int.MaxValue);

    /// <summary>
    /// k sinh viên GPA cao nhất (hạng 1..k). Duyệt ngược và DỪNG khi đủ k phần tử:
    /// O(log n + k) thay vì O(n). k ≥ Count thì trả về tất cả.
    /// </summary>
    public DynamicArray<Student> TopK(int k)
    {
        if (k < 0) throw new ArgumentOutOfRangeException(nameof(k), "k phải ≥ 0.");
        var result = new DynamicArray<Student>();
        CollectDescending(_root, k, result);
        return result;
    }

    /// <summary>Chiều cao của cây (dùng cho test).</summary>
    public int Height => H(_root);

    /// <summary>Kiểm tra AVL + size + thứ tự BST (dùng cho test).</summary>
    // Chỉ Tests gọi hàm này — giữ lại vì spec yêu cầu và là cách duy nhất để test kiểm tra cây cân bằng.
    public bool IsBalanced() => Check(_root, null, null) >= 0;

    // =========================================================================
    // PHẦN NỘI BỘ
    // =========================================================================

    // Nút null có chiều cao 0 và kích thước 0 — giúp công thức gọn, khỏi kiểm tra null.
    private static int H(Node? n) => n?.Height ?? 0;
    private static int Size(Node? n) => n?.Size ?? 0;

    // Tính lại Height và Size của n từ hai con. Gọi mỗi khi con của n thay đổi.
    private static void Update(Node n)
    {
        n.Height = 1 + Math.Max(H(n.Left), H(n.Right));
        n.Size = 1 + Size(n.Left) + Size(n.Right);
    }

    // Xoay phải quanh y (dùng cho trường hợp LL):
    //        y              x
    //       / \            / \
    //      x   C   ==>    A   y
    //     / \                / \
    //    A   B              B   C
    // B chuyển từ con phải của x sang con trái của y; thứ tự A < x < B < y < C giữ nguyên.
    // Cập nhật y TRƯỚC vì y giờ là con của x.
    private static Node RotateRight(Node y)
    {
        var x = y.Left!;
        y.Left = x.Right; x.Right = y;
        Update(y); Update(x);
        return x;
    }

    // Xoay trái quanh x (dùng cho trường hợp RR) — đối xứng với xoay phải.
    //      x                  y
    //     / \                / \
    //    A   y     ==>      x   C
    //       / \            / \
    //      B   C          A   B
    private static Node RotateLeft(Node x)
    {
        var y = x.Right!;
        x.Right = y.Left; y.Left = x;
        Update(x); Update(y);
        return y;
    }

    // Cân bằng lại nút n sau khi cây con của nó thay đổi. Trả về gốc mới.
    private static Node Rebalance(Node n)
    {
        Update(n);
        int bf = H(n.Left) - H(n.Right);
        if (bf > 1) // lệch TRÁI
        {
            // Nếu con trái lại lệch PHẢI => trường hợp LR: xoay trái con trái trước để thành LL.
            if (H(n.Left!.Left) < H(n.Left.Right)) n.Left = RotateLeft(n.Left); // LR
            return RotateRight(n);                                               // LL
        }
        if (bf < -1) // lệch PHẢI
        {
            // Nếu con phải lại lệch TRÁI => trường hợp RL: xoay phải con phải trước để thành RR.
            if (H(n.Right!.Right) < H(n.Right.Left)) n.Right = RotateRight(n.Right); // RL
            return RotateLeft(n);                                                    // RR
        }
        return n; // đã cân bằng (bf ∈ {-1, 0, 1})
    }

    // Chèn đệ quy như BST thường, rồi cân bằng lại từng nút trên đường quay về gốc.
    private static Node Insert(Node? n, GpaKey key, Student s, ref bool added)
    {
        if (n == null) { added = true; return new Node(key, s); } // vị trí trống: tạo lá mới
        int c = key.CompareTo(n.Key); // so sánh key input với key của node hiện tại
        if (c < 0) n.Left = Insert(n.Left, key, s, ref added); // nếu key input nhỏ hơn thì tiếp tục đệ quy về trái
        else if (c > 0) n.Right = Insert(n.Right, key, s, ref added); // nếu key input lớn hơn thì tiếp tục đệ quy về phải
        else return n; // khóa đã có: không chèn
        return Rebalance(n); // Balance lại sau khi add node mới
    }

    // Xóa đệ quy. Ba trường hợp khi tìm thấy nút cần xóa:
    //   (1) Lá               : bỏ luôn (trả về null).
    //   (2) Có một con       : thay nút bằng con duy nhất đó.
    //   (3) Có hai con       : chép khóa của nút NHỎ NHẤT bên phải (successor)
    //                          lên nút này, rồi xóa successor ở cây con phải
    //                          (successor không có con trái nên rơi vào (1) hoặc (2)).
    // Sau đó cân bằng lại trên đường quay về gốc (xóa có thể cần xoay nhiều lần).
    private static Node? Remove(Node? n, GpaKey key, ref bool removed)
    {
        if (n == null) return null; // không tìm thấy
        int c = key.CompareTo(n.Key);
        if (c < 0) n.Left = Remove(n.Left, key, ref removed);
        else if (c > 0) n.Right = Remove(n.Right, key, ref removed);
        else
        {
            removed = true;
            if (n.Left == null) return n.Right;   // (1) hoặc (2)
            if (n.Right == null) return n.Left;   // (2)
            var min = n.Right;                    // (3) tìm successor
            while (min.Left != null) min = min.Left; 
            n.Key = min.Key; n.Value = min.Value; // chép successor lên nút bi xóa
            bool dummy = false;
            n.Right = Remove(n.Right, min.Key, ref dummy); // xóa successor (rơi vào (1) hoặc (2))
        }
        return Rebalance(n); // balance lại sau khi xóa
    }

    // Đếm số khóa có GPA < g (hoặc ≤ g nếu inclusive) trong O(log n).
    /* Giải thích logic hàm này:
    Nếu node n thoải đk GPA, nó và các node bên trái nó đều sẽ thoả nên ta cộng Size(n.Left) + 1 để không phải duyệt từng node 
    Sau đó nó đi về phía phải để tìm những node thoả điều kiện còn lại bên phải
    */
    private int CountLess(double g, bool inclusive) // hàm được dùng cho việc đếm số sv bằng GPA, vd tính số sv có GPA từ 3.0 đến 3.5 thì CountLess(3.5, true) - CountLess(3.0, false)
    // Thế tại sao không dùng Collect() rồi count danh sách ấy?
    // Vì lúc ấy để tính tổng số sv thuộc khoảng GPA sẽ phải đi qua 1 array tức là O(k) với k là số sv trong khoảng GPA đó, trong khi CountLess() chỉ cần O(log n) 2 lần.
    {
        g = Student.RoundGpa(g);
        int count = 0;
        for (var n = _root; n != null;)
        {
            bool goRight = inclusive ? n.Key.Gpa <= g : n.Key.Gpa < g;
            if (goRight) { count += Size(n.Left) + 1; n = n.Right; } // => cộng Size(n.Left) + 1 một lần, không cần duyệt từng nút.
            else n = n.Left;
        }
        return count;
    }

    // Duyệt trung thứ tự có CẮT TỈA (pruning) để tìm khoảng [low, high]:
    //   - Chỉ xuống trái nếu GPA nút ≥ low (bên trái có thể còn giá trị ≥ low).
    //   - Chỉ xuống phải nếu GPA nút ≤ high.
    // Nhờ vậy các cây con nằm hẳn ngoài khoảng bị bỏ qua => O(log n + k).
    private static void Collect(Node? n, double low, double high, DynamicArray<Student> result)
    {
        if (n == null) return;
        if (n.Key.Gpa >= low) Collect(n.Left, low, high, result);
        if (n.Key.Gpa >= low && n.Key.Gpa <= high) result.Add(n.Value);
        if (n.Key.Gpa <= high) Collect(n.Right, low, high, result);
    }

    // Duyệt ngược (phải - nút - trái), dừng ngay khi đã đủ k phần tử.
    private static void CollectDescending(Node? n, int k, DynamicArray<Student> result) // dùng cho k sinh viên có GPA cao nhất
    {
        if (n == null || result.Count >= k) return; // hết nhánh HOẶC đã đủ k → dừng, bỏ qua cả cây con này
        CollectDescending(n.Right, k, result);      // bên PHẢI trước: GPA lớn hơn nút → ra trước
        if (result.Count < k) result.Add(n.Value);  // kiểm tra lại: nhánh phải có thể vừa lấp đủ k
        CollectDescending(n.Left, k, result);       // cuối cùng bên TRÁI: GPA nhỏ hơn nút
    }

    // Kiểm tra toàn bộ bất biến của cây (chỉ dùng cho test):
    //   - Thứ tự BST: mọi khóa nằm trong khoảng (min, max) do tổ tiên quy định.
    //   - |bf| ≤ 1 tại mọi nút.
    //   - Height và Size lưu trong nút khớp với giá trị tính lại.
    // Trả về chiều cao nếu hợp lệ, -1 nếu sai.
    private static int Check(Node? n, GpaKey? min, GpaKey? max)
    {
        if (n == null) return 0;
        if (min is { } lo && n.Key.CompareTo(lo) <= 0) return -1;
        if (max is { } hi && n.Key.CompareTo(hi) >= 0) return -1;
        int l = Check(n.Left, min, n.Key), r = Check(n.Right, n.Key, max);
        if (l < 0 || r < 0 || Math.Abs(l - r) > 1) return -1;
        if (n.Height != 1 + Math.Max(l, r) || n.Size != 1 + Size(n.Left) + Size(n.Right)) return -1;
        return 1 + Math.Max(l, r);
    }
}