// Core/StudentHashTable.cs
using StudentIndex.Models;
namespace StudentIndex.Core;

/// <summary>
/// Primary Index theo MSSV.
/// - Polynomial Rolling Hash: h = (h * P + c) mod Capacity
/// - Separate Chaining: mỗi bucket là một danh sách liên kết đơn
/// - Auto Rehashing: khi Count / Capacity > 0.75 thì tăng tới kích thước nguyên tố tiếp theo
/// </summary>
public class StudentHashTable
{
    private const int DefaultCapacity = 17;
    private const double MaxLoadFactor = 0.75;
    private const ulong P = 31;               // cơ số của rolling hash
    private static readonly int[] PrimeCapacities =
        [17, 37, 79, 163, 331, 673, 1361, 2729, 5471, 10949, 21911, 43853, 87719, 175447, 350899, 701819, 1403641];

    // Nút của danh sách liên kết đơn trong mỗi bucket
    private sealed class Node
    {
        public readonly Student Value;
        public Node? Next;
        public Node(Student value, Node? next) { Value = value; Next = next; }
    }

    private Node?[] _buckets;

    public int Count { get; private set; }
    public int Capacity { get; private set; }
    public long CollisionCount { get; private set; }
    public double LoadFactor => (double)Count / Capacity;

    public StudentHashTable(int initialCapacity = DefaultCapacity)
    {
        if (initialCapacity < 1) initialCapacity = DefaultCapacity;
        Capacity = GetPrimeAtLeast(initialCapacity);
        _buckets = new Node?[Capacity];
    }

    /// <summary>Polynomial Rolling Hash: Σ c_i * P^(n-1-i) mod capacity (Horner).</summary>
    internal static int Hash(string key, int capacity)
    {
        ulong h = 0;
        ulong m = (ulong)capacity;
        for (int i = 0; i < key.Length; i++)
            h = (h * P + key[i]) % m;
        return (int)h;
    }

    /// <summary>Thêm sinh viên. Trả về false nếu trùng MSSV.</summary>
    public bool Add(Student s)
    {
        ArgumentNullException.ThrowIfNull(s);

        int idx = Hash(s.Sid, Capacity);
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next)
            if (cur.Value.Sid == s.Sid) return false;

        if (_buckets[idx] != null) CollisionCount++;
        _buckets[idx] = new Node(s, _buckets[idx]);   // chèn đầu danh sách: O(1)
        Count++;

        if (LoadFactor > MaxLoadFactor) Rehash(NextCapacity(Capacity));
        return true;
    }

    /// <summary>Tìm sinh viên theo MSSV, trung bình O(1).</summary>
    public Student? Find(string sid)
    {
        if (sid == null) return null;
        int idx = Hash(sid, Capacity);
        for (Node? cur = _buckets[idx]; cur != null; cur = cur.Next)
            if (cur.Value.Sid == sid) return cur.Value;
        return null;
    }

    /// <summary>Xóa sinh viên theo MSSV. Trả về false nếu không tồn tại.</summary>
    public bool Remove(string sid)
    {
        if (sid == null) return false;
        int idx = Hash(sid, Capacity);

        Node? prev = null;
        for (Node? cur = _buckets[idx]; cur != null; prev = cur, cur = cur.Next)
        {
            if (cur.Value.Sid != sid) continue;

            if (prev == null) _buckets[idx] = cur.Next;
            else prev.Next = cur.Next;
            Count--;
            return true;
        }
        return false;
    }

    private static int GetPrimeAtLeast(int minimum)
    {
        foreach (int prime in PrimeCapacities)
            if (prime >= minimum) return prime;
        return FindPrimeAtLeast(minimum);
    }

    private static int NextCapacity(int capacity) => GetPrimeAtLeast(checked(capacity * 2));

    private static int FindPrimeAtLeast(int minimum)
    {
        int candidate = minimum <= 2 ? 2 : (minimum % 2 == 0 ? minimum + 1 : minimum);
        while (!IsPrime(candidate)) candidate = checked(candidate + 2);
        return candidate;
    }

    private static bool IsPrime(int value)
    {
        if (value < 2) return false;
        if (value % 2 == 0) return value == 2;
        for (int divisor = 3; divisor <= value / divisor; divisor += 2)
            if (value % divisor == 0) return false;
        return true;
    }

    /// <summary>Tăng kích thước bucket và băm lại toàn bộ phần tử (tái sử dụng các Node cũ).</summary>
    private void Rehash(int newCapacity)
    {
        var newBuckets = new Node?[newCapacity];
        for (int i = 0; i < _buckets.Length; i++)
        {
            Node? cur = _buckets[i];
            while (cur != null)
            {
                Node? next = cur.Next;
                int idx = Hash(cur.Value.Sid, newCapacity);
                cur.Next = newBuckets[idx];
                newBuckets[idx] = cur;
                cur = next;
            }
        }
        _buckets = newBuckets;
        Capacity = newCapacity;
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
