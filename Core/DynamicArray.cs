// Core/DynamicArray.cs
// =============================================================================
// MẢNG ĐỘNG (DYNAMIC ARRAY) — tự cài, thay cho List<T> của thư viện
// =============================================================================
// - Bên trong là một mảng cố định _items. Khi đầy thì cấp mảng mới GẤP ĐÔI và
//   chép sang => Add tốn O(1) khấu hao (amortized), giống ý tưởng rehash.
// - Cài IEnumerable<T> để dùng được với foreach (đây là interface của ngôn ngữ,
//   không phải một cấu trúc dữ liệu của thư viện).
// =============================================================================
using System.Collections;
namespace StudentIndex.Core;

/// <summary>Mảng động tự cài: Add O(1) khấu hao, truy cập theo chỉ số O(1).</summary>
public sealed class DynamicArray<T> : IEnumerable<T>
{
    private T[] _items;

    public DynamicArray(int capacity = 4) => _items = new T[capacity < 1 ? 1 : capacity];

    /// <summary>Số phần tử đang chứa.</summary>
    public int Count { get; private set; }

    public T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            return _items[index];
        }
    }

    /// <summary>Thêm vào cuối; đầy thì gấp đôi sức chứa. O(1) khấu hao.</summary>
    public void Add(T item)
    {
        if (Count == _items.Length)
        {
            var bigger = new T[_items.Length * 2];
            for (int i = 0; i < Count; i++) bigger[i] = _items[i];
            _items = bigger;
        }
        _items[Count++] = item;
    }

    /// <summary>Chép ra mảng đúng kích thước. O(n).</summary>
    public T[] ToArray()
    {
        var r = new T[Count];
        for (int i = 0; i < Count; i++) r[i] = _items[i];
        return r;
    }

    /// <summary>Tạo từ một mảng có sẵn. O(n).</summary>
    public static DynamicArray<T> From(T[] items)
    {
        var r = new DynamicArray<T>(items.Length);
        for (int i = 0; i < items.Length; i++) r.Add(items[i]);
        return r;
    }

    public IEnumerator<T> GetEnumerator()
    {
        for (int i = 0; i < Count; i++) yield return _items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
