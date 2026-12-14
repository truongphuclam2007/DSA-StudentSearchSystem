using System.Diagnostics;
using StudentIndex.Core;
using StudentIndex.Models;

// Trie sắp lười: Insert nối vào cuối ngăn, SearchByPrefix mới sắp. Kết quả phải giống hệt
// cách cũ (luôn giữ ngăn đã sắp), kể cả khi thêm / xóa / tìm xen kẽ nhau.
public class TrieLazySortTests
{
    private static readonly string[] Given = ["An", "Anh", "Ánh", "Bình", "Hà", "Hạ", "Lan", "Lân"];
    private static readonly string[] Family = ["Nguyễn", "Trần", "Lê", "Đỗ", "Vũ"];

    // Khóa của người tên "Họ Văn X" mà tìm "van" sẽ đi qua: hậu tố "van x" (không dấu).
    private static string SuffixKey(Student s)
    {
        string full = VietnameseText.Fold(s.HoTen);
        return full[(full.IndexOf(' ') + 1)..];
    }

    // Thứ tự mong đợi: DFS duyệt các ngăn "van an", "van anh", "van binh"... theo thứ tự chữ cái của khóa;
    // trong một ngăn thì theo họ tên tiếng Việt, rồi MSSV.
    private static int Expected(Student a, Student b)
    {
        int c = string.CompareOrdinal(SuffixKey(a), SuffixKey(b));
        if (c != 0) return c;
        c = VietnameseText.Compare(a.HoTen, b.HoTen);
        return c != 0 ? c : string.CompareOrdinal(a.Sid, b.Sid);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void SameKeyStaysSortedThroughInsertRemoveSearch(int seed)
    {
        var rnd = new Random(seed);
        var trie = new NameTrie();
        var live = new List<Student>();
        for (int step = 0; step < 600; step++)
        {
            int op = rnd.Next(10);
            if (op < 6 || live.Count == 0)
            {
                // Mọi người đều có tên "Họ Văn X" => chia vào các ngăn "van x", thêm theo thứ tự ngẫu nhiên.
                var s = new Student($"DH25{rnd.Next(100000):00000}{step}", $"{Family[rnd.Next(5)]} Văn {Given[rnd.Next(8)]}", 2);
                trie.Insert(s);
                live.Add(s);
            }
            else if (op < 8)
            {
                var victim = live[rnd.Next(live.Count)];
                Assert.True(trie.Remove(victim));
                live.Remove(victim);
            }
            else
            {
                var expected = live.ToArray();
                Array.Sort(expected, Expected);
                Assert.Equal(expected.Select(x => x.Sid), trie.SearchByPrefix("van", int.MaxValue).Select(x => x.Sid));
            }
        }
        Assert.Equal(live.Count, trie.Count);
    }

    [Fact]
    public void RepeatedWordInNameIsIndexedOnce()
    {
        var trie = new NameTrie();
        var s = new Student("DH250001", "An Bình Bình", 3);
        trie.Insert(s);
        Assert.Single(trie.SearchByPrefix("binh"));
        Assert.True(trie.Remove(s));
        Assert.True(trie.IsEmpty);
        Assert.Equal(0, trie.Count);
    }

    [Theory]
    [InlineData("An", "Ân")] [InlineData("Ân", "An")] [InlineData("Lan", "Lân")] [InlineData("Hà", "Hạ")]
    [InlineData("an", "An")] [InlineData("Nguyễn Văn An", "Nguyễn Văn Anh")] [InlineData("", "a")]
    [InlineData(null, "")] [InlineData("", null)] [InlineData(null, null)] [InlineData("Đỗ", "Do")]
    public void PrecomputedKeyMatchesCompare(string? a, string? b) =>
        Assert.Equal(Math.Sign(VietnameseText.Compare(a, b)),
                     Math.Sign(VietnameseText.CompareKeys(VietnameseText.MakeKey(a), VietnameseText.MakeKey(b))));

    // Trước khi sửa: 8.000 người trùng từ "văn" mất ~23 giây (O(n²)). Giờ phải gần tuyến tính.
    [Fact]
    public void ManyStudentsWithSameNameInsertFast()
    {
        var trie = new NameTrie();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 50_000; i++) trie.Insert(new Student($"DH{i:00000000}", $"Nguyễn Văn {Given[i % 8]}", 2));
        var top = trie.SearchByPrefix("van", 5);
        sw.Stop();
        Assert.Equal(5, top.Length);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Insert 50.000 tên trùng mất {sw.Elapsed.TotalSeconds:0.0} giây");
    }
}
