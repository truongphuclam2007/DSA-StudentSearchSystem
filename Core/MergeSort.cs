// Core/MergeSort.cs
// =============================================================================
// SẮP XẾP TRỘN (MERGE SORT) — tự cài, thay cho OrderBy/ThenBy của LINQ
// =============================================================================
// Chia đôi mảng, sắp từng nửa (đệ quy), rồi TRỘN hai nửa đã sắp thành một.
//   - Luôn O(n log n), kể cả trường hợp xấu nhất (khác Quick Sort).
//   - ỔN ĐỊNH (stable): hai phần tử bằng nhau giữ nguyên thứ tự ban đầu — nhờ khi
//     trộn, gặp bằng nhau thì lấy phần tử của nửa TRÁI trước.
//   - Tốn thêm O(n) bộ nhớ cho mảng đệm.
// =============================================================================
namespace StudentIndex.Core;

public static class MergeSort
{
    /// <summary>Sắp xếp tại chỗ theo hàm so sánh <paramref name="compare"/>. O(n log n), ổn định.</summary>
    public static void Sort<T>(T[] items, Comparison<T> compare)
    {
        if (items.Length < 2) return;
        var buffer = new T[items.Length];
        SortRange(items, buffer, 0, items.Length, compare);
    }

    // Sắp đoạn [lo, hi)
    private static void SortRange<T>(T[] a, T[] buf, int lo, int hi, Comparison<T> compare)
    {
        if (hi - lo < 2) return;
        int mid = lo + (hi - lo) / 2;
        SortRange(a, buf, lo, mid, compare);
        SortRange(a, buf, mid, hi, compare);

        // Hai nửa đã nối tiếp đúng thứ tự -> khỏi trộn (dữ liệu gần sắp sẵn chạy rất nhanh)
        if (compare(a[mid - 1], a[mid]) <= 0) return;

        int i = lo, j = mid, k = lo;
        while (i < mid && j < hi)
            buf[k++] = compare(a[j], a[i]) < 0 ? a[j++] : a[i++];   // bằng nhau -> lấy bên trái (ổn định)
        while (i < mid) buf[k++] = a[i++];
        while (j < hi) buf[k++] = a[j++];
        for (k = lo; k < hi; k++) a[k] = buf[k];
    }
}
