// Core/StudentHashTable.cs
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>
/// Primary Index theo MSSV.
/// - Polynomial Hash: h = (h * P + c) mod Capacity
/// - Separate Chaining: mỗi bucket là một danh sách liên kết đơn
/// - Auto Rehashing: khi Count / Capacity > 0.75 thì nhân đôi mảng và băm lại
/// </summary>
public class StudentHashTable
{
    private const int DefaultCapacity = 16;
    private const double MaxLoadFactor = 0.75;
    private const ulong P = 31;               // cơ số của Polynomial hash

    // Nút của danh sách liên kết đơn trong mỗi bucket
    private sealed class Node 
    {
        public readonly Student Value; 
        public Node? Next; // Next có thể null khi node là node cuối cùng trong danh sách
        public Node(Student value, Node? next) { Value = value; Next = next; } // value cho giá trị node, next là pointer chỉ tới node tiếp theo
    }

    private Node?[] _buckets; // Arr chứa cái node

    public int Count { get; private set; } // Đối với bên ngoài class, chỉ có thể đọc chứ không thể điều chỉnh như bên trong class
    /// Vì Count phải luôn phản ánh chính xác số sinh viên đang được lưu trong Hash Table.
    /// Nếu cho phép bên ngoài tự ý thay đổi Count, dữ liệu thực tế và Count có thể không khớp nhau.
    public int Capacity { get; private set; }
    public long CollisionCount { get; private set; }
    public double LoadFactor => (double)Count / Capacity; // chuyển Count sang double để tính LoadFactor. Vd nếu không để double thì 5/16 = 0, nhưng nếu để double thì 5/16 = 0.3125

    public StudentHashTable(int initialCapacity = DefaultCapacity)
    {
        if (initialCapacity < 1) initialCapacity = DefaultCapacity;
        Capacity = initialCapacity;
        _buckets = new Node?[Capacity]; // Tạo mảng bucket với kích thước Capacity, mỗi phần tử là null ban đầu
    }

    /// <summary>Polynomial Hash: Σ c_i * P^(n-1-i) mod capacity (Horner).</summary>
    internal static int Hash(string key, int capacity)
    {
        ulong h = 0;
        ulong m = (ulong)capacity;
        for (int i = 0; i < key.Length; i++)
            h = (h * P + key[i]) % m;
        return (int)h;
    }

    /// <summary>Thêm sinh viên. Trả về false nếu trùng MSSV.</summary>
    public bool Add(Student s) // Trả về false nếu trùng MSSV, true nếu thêm thành công
    {
        ArgumentNullException.ThrowIfNull(s); // Kiểm tra s có phải null ko, vì những dòng tiếp theo sẽ dùng s

        int idx = Hash(s.Sid, Capacity); // Tính chỉ số bucket bằng cách băm MSSV của sinh viên s
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next) // Check từng node trong bucket xem có MSSV trùng ko, nếu trùng thì return false
            if (cur.Value.Sid == s.Sid) return false;

        if (_buckets[idx] != null) CollisionCount++; // Nếu add thành công vào bucket đã có phần tử, thì tăng CollisionCount lên 1
        _buckets[idx] = new Node(s, _buckets[idx]);   // chèn đầu danh sách: O(1), vì là linked list nên nếu chèn cuối sẽ là O(n) vì cần phải duyệt qua từng node trong bucket
        Count++;

        if (LoadFactor > MaxLoadFactor) Rehash(Capacity * 2); // Nếu LoadFactor vượt quá MaxLoadFactor thì nhân đôi mảng bucket và băm lại toàn bộ phần tử, vd từ 16 thành 32 bucket
        return true;
    }

    /// <summary>Tìm sinh viên theo MSSV, trung bình O(1).</summary>
    public Student? Find(string sid)
    {
        if (sid == null) return null; // Nếu sid là null thì return null luôn, vì ko thể tìm sinh viên với MSSV null
        int idx = Hash(sid, Capacity); // tính xem id ở bucket nào
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next) // Duyệt qua từng node trong bucket
            if (cur.Value.Sid == sid) return cur.Value; // Nếu tìm được MSSV cần tìm thì return SV đó
        return null; // Ko thì return null
    }

    /// <summary>Xóa sinh viên theo MSSV. Trả về false nếu không tồn tại.</summary>
    public bool Remove(string sid)
    {
        if (sid == null) return false; // Nếu sid là null thì return false luôn, vì ko thể xóa sinh viên với MSSV null
        int idx = Hash(sid, Capacity); // tính xem id ở bucket nào

        Node? prev = null;
        for (Node? cur = _buckets[idx]; cur != null; prev = cur, cur = cur.Next)
        {
            if (cur.Value.Sid != sid) continue; // nếu ko phải node cần xoá thì duyệt qua node khác

            if (prev == null) _buckets[idx] = cur.Next; // nếu node cần xoá là node đầu tiên trong bucket thì gán node đầu của bucket đó bằng node tiếp theo của node cần xoá
            else prev.Next = cur.Next; // Nếu node cần xoá không phải node đầu tiên của bucket mà là ở giữa linked list thì lấy pointer node trước đó point vào node tiếp theo của node bị xoá. Vd: A -> B -> C, muốn xoá B thì A.Next = B.Next = C, A->C
            Count--;
            return true;
        }
        return false;
    }

    /// <summary>Nhân đôi mảng bucket và băm lại toàn bộ phần tử (tái sử dụng các Node cũ).</summary>
    private void Rehash(int newCapacity)
    {
        var newBuckets = new Node?[newCapacity];
        for (int i = 0; i < _buckets.Length; i++)
        {
            Node? cur = _buckets[i];
            while (cur != null) 
            {
                Node? next = cur.Next; // Biến tạm để lưu node tiếp theo trước khi thay đổi cur.Next, vì sau khi thay đổi cur.Next thì sẽ mất liên kết với node tiếp theo
                int idx = Hash(cur.Value.Sid, newCapacity);
                cur.Next = newBuckets[idx]; // cur.Next trỏ đến node đầu tiên của bucket mới, vì cur sẽ trở thành node đầu tiên của bucket mới 
                newBuckets[idx] = cur; // cur trở thành node đầu tiên của bucket mới, hoàn thành việc chuyển bucket cũ sang bucket mới
                cur = next; // Chuyển sang node tiếp theo trong bucket cũ
            }
        }
        _buckets = newBuckets; // Cập nhật _buckets thành newBuckets
        Capacity = newCapacity; // Cập nhật capacity cũ thành newCapacity = 2 * capacity cũ
    }

    /// <summary>Trả về toàn bộ sinh viên (phục vụ in danh sách / debug).</summary>
    public Student[] ToArray()
    {
        var result = new Student[Count];
        int k = 0;
        for (int i = 0; i < _buckets.Length; i++)
            for (Node? cur = _buckets[i]; cur != null; cur = cur.Next)
                result[k++] = cur.Value;
        return result;
    }
}
