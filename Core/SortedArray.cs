// Core/SortedArray.cs
// =============================================================================
// MẢNG LUÔN ĐƯỢC SẮP (SORTED ARRAY) — giữ sẵn một thứ tự, khỏi sắp lại mỗi lần đọc
// =============================================================================
// Bài toán: "Hiện tất cả theo SID / theo tên" trên 1 triệu sinh viên. Nếu mỗi lần
// đọc đều sắp lại thì tốn O(n log n) (~1 giây theo SID, cả phút theo tên tiếng Việt),
// mà sau mỗi lần thêm / sửa / xóa trang lại đọc lần nữa.
//
// Cách làm: dựng mảng đã sắp MỘT lần (MergeSort), sau đó giữ cho nó luôn đúng thứ tự:
//   - Thêm : tìm nhị phân vị trí O(log n), dời các phần tử sau sang phải một ô O(n).
//   - Xóa  : tìm nhị phân đúng phần tử O(log n), dời các phần tử sau sang trái O(n).
// O(n) ở đây chỉ là chép tham chiếu liên tiếp trong bộ nhớ (1 triệu ô ≈ 1 ms),
// rẻ hơn rất nhiều so với O(n log n) phép so sánh tiếng Việt.
//
// Yêu cầu: hàm so sánh phải là thứ tự TOÀN PHẦN (không có hai phần tử khác nhau
// mà so bằng nhau — ở đây luôn phân xử cuối bằng MSSV), để tìm nhị phân ra đúng
// một vị trí. Phải gọi Remove TRƯỚC khi sửa trường dùng để so sánh (vd. đổi tên).
// =============================================================================
namespace StudentIndex.Core;

/// <summary>Mảng giữ thứ tự theo <c>compare</c>: Add/Remove O(log n + n dời chỗ), đọc theo chỉ số O(1).</summary>
public sealed class SortedArray<T> where T : class
{
    private T[] _items;
    private readonly Comparison<T> _compare;

    public int Count { get; private set; }

    /// <summary>Dựng từ các phần tử bất kỳ: sắp một lần bằng MergeSort. O(n log n).</summary>
    public SortedArray(T[] items, Comparison<T> compare)
    {
        _compare = compare;
        MergeSort.Sort(items, compare);
        _items = items.Length > 0 ? items : new T[4];
        Count = items.Length;
    }

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];
        }
    }

    /// <summary>Chèn đúng chỗ. O(log n) so sánh + O(n) dời chỗ.</summary>
    public void Add(T item)
    {
        if (Count == _items.Length)
        {
            var bigger = new T[_items.Length * 2];
            for (int i = 0; i < Count; i++) bigger[i] = _items[i];
            _items = bigger;
        }
        int pos = LowerBound(item);
        Array.Copy(_items, pos, _items, pos + 1, Count - pos);   // dời sang phải một ô
        _items[pos] = item;
        Count++;
    }

    /// <summary>Xóa đúng object (khóa so sánh phải còn là khóa lúc chèn). O(log n + n).</summary>
    public bool Remove(T item)
    {
        int pos = LowerBound(item);
        if (pos == Count || !ReferenceEquals(_items[pos], item)) return false;
        Array.Copy(_items, pos + 1, _items, pos, Count - pos - 1); // dời sang trái một ô
        _items[--Count] = null!;
        return true;
    }

    /// <summary>Chép ra DynamicArray (giữ thứ tự). O(n).</summary>
    public DynamicArray<T> ToDynamicArray()
    {
        var r = new DynamicArray<T>(Count);
        for (int i = 0; i < Count; i++) r.Add(_items[i]);
        return r;
    }

    // Vị trí đầu tiên có phần tử >= item (tìm nhị phân).
    private int LowerBound(T item)
    {
        int lo = 0, hi = Count;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (_compare(_items[mid], item) < 0) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
}
