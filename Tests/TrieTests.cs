using StudentIndex.Core;
using StudentIndex.Models;

public class TrieTests
{
    // ---- Gợi ý theo tiền tố trên dữ liệu mẫu (so tập kết quả) ----
    [Theory]
    [InlineData("trần", "DH250002")]
    [InlineData("nguyễn", "DH250001,DH250013")]
    [InlineData("an", "DH250001,DH250003,DH250013")]   // từ "an" và "anh"
    [InlineData("anh", "DH250003,DH250013")]
    [InlineData("hoàng", "DH250003,DH250005")]      // từ giữa + họ
    [InlineData("thị", "DH250002,DH250006,DH250010,DH250013")]
    [InlineData("mai", "DH250012,DH250017")]
    [InlineData("vy", "DH250020")]
    [InlineData("lâm thảo", "DH250020")]
    [InlineData("văn", "DH250001,DH250011")]       // tên đệm
    [InlineData("văn an", "DH250001")]             // cụm đệm + tên
    [InlineData("thị ngọc", "DH250013")]           // cụm ở giữa tên
    [InlineData("ngọc anh", "DH250013")]
    [InlineData("hoàng anh", "DH250003")]
    [InlineData("nguyễn an", "")]                  // bỏ qua từ ở giữa: không phải tiền tố của khóa nào
    [InlineData("zzz", "")]
    [InlineData("nguyễn văn an x", "")]
    public void PrefixOnSeed(string prefix, string expectedCsv)
    {
        var t = Seed.Trie(out _);
        var expected = expectedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(expected.Order(), t.SearchByPrefix(prefix, 100).Select(s => s.Sid).Order());
    }

    // ---- Không phân biệt hoa thường, bỏ khoảng trắng đầu/cuối ----
    [Theory]
    [InlineData("nguyễn")] [InlineData("NGUYỄN")] [InlineData("Nguyễn")] [InlineData("nGuYễN")] [InlineData(" nguyễn ")]
    [InlineData("NGUY")] [InlineData("Ng")] [InlineData("nG")] [InlineData("NGUYỄN ")] [InlineData("  nguy")]
    public void CaseInsensitive(string prefix)
    {
        var ids = Seed.Trie(out _).SearchByPrefix(prefix, 100).Select(s => s.Sid).ToHashSet();
        Assert.Contains("DH250001", ids);
        Assert.Contains("DH250013", ids);
    }

    // ---- Giới hạn số kết quả ----
    [Theory]
    [InlineData(0, 0)] [InlineData(1, 1)] [InlineData(2, 2)] [InlineData(5, 5)] [InlineData(10, 10)]
    [InlineData(15, 15)] [InlineData(19, 19)] [InlineData(20, 20)] [InlineData(21, 20)] [InlineData(100, 20)]
    public void LimitRespected(int limit, int expected)
    {
        var r = Seed.Trie(out _).SearchByPrefix("", limit);
        Assert.Equal(expected, r.Length);
        Assert.Equal(r.Length, r.Distinct().Count()); // không trùng lặp
    }

    // ---- Thứ tự chữ cái (tên ASCII để thứ tự rõ ràng) ----
    [Theory]
    [InlineData("b", "ba,bab,bac,bb")]
    [InlineData("ba", "ba,bab,bac")]
    [InlineData("bac", "bac")]
    [InlineData("a", "a,ab,abc,ac")]
    [InlineData("ab", "ab,abc")]
    [InlineData("c", "c,cz")]
    [InlineData("cz", "cz")]
    [InlineData("", "a,ab,abc,ac,ba,bab,bac,bb,c,cz")]
    [InlineData("d", "")]
    [InlineData("abcd", "")]
    public void AlphabeticalOrder(string prefix, string expectedCsv)
    {
        var t = new NameTrie();
        foreach (var n in new[] { "cz", "bac", "a", "bb", "abc", "c", "ba", "ac", "bab", "ab" })
            t.Insert(new Student(n, n, 2));
        Assert.Equal(expectedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries), t.SearchByPrefix(prefix, 100).Select(s => s.HoTen));
    }

    // ---- Xóa: sinh viên biến mất, người khác vẫn còn ----
    [Theory]
    [InlineData(0)] [InlineData(2)] [InlineData(4)] [InlineData(6)] [InlineData(8)]
    [InlineData(10)] [InlineData(12)] [InlineData(14)] [InlineData(16)] [InlineData(19)]
    public void RemoveOneStudent(int index)
    {
        var t = Seed.Trie(out var students);
        var victim = students[index];
        Assert.True(t.Remove(victim));
        Assert.False(t.Remove(victim));
        Assert.DoesNotContain(victim, t.SearchByPrefix("", 100));
        Assert.Equal(19, t.SearchByPrefix("", 100).Length);
        foreach (var s in students.Where(s => s != victim))
            Assert.Contains(s, t.SearchByPrefix(s.HoTen, 100));
    }

    // ---- Nhiều người trùng tên: xóa một người không ảnh hưởng người khác ----
    [Theory]
    [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)] [InlineData(11)]
    public void SameNameRemoveOneByOne(int n)
    {
        var t = new NameTrie();
        var list = Enumerable.Range(0, n).Select(i => new Student($"S{i}", "Trần Lan", 3)).ToList();
        foreach (var s in list) t.Insert(s);
        for (int i = 0; i < n; i++)
        {
            Assert.True(t.Remove(list[i]));
            Assert.Equal(n - i - 1, t.SearchByPrefix("lan", 100).Length);
            Assert.Equal(n - i - 1, t.SearchByPrefix("trần", 100).Length);
        }
    }

    // ---- Xóa hết thì cây trống (nhánh đã bị cắt) ----
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RemoveAllPrunesTree(int seed)
    {
        var t = new NameTrie();
        var all = Seed.Random(seed, 100);
        foreach (var s in all) t.Insert(s);
        foreach (var s in all) Assert.True(t.Remove(s));
        Assert.Empty(t.SearchByPrefix(""));
        Assert.True(t.IsEmpty);
    }
}
