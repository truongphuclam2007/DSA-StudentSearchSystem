using System.Globalization;
using StudentIndex.Core;
using StudentIndex.Models;

public class AvlTests
{
    private static Student S(double gpa) => new("S" + gpa.ToString(CultureInfo.InvariantCulture), "X", gpa);

    // ---- Chèn dữ liệu đã sắp xếp vẫn cân bằng ----
    [Theory]
    [InlineData(1, true)] [InlineData(2, true)] [InlineData(3, false)] [InlineData(10, true)] [InlineData(50, false)]
    [InlineData(100, true)] [InlineData(500, false)] [InlineData(1000, true)] [InlineData(1000, false)] [InlineData(5000, true)]
    public void SortedInsertStaysBalanced(int n, bool ascending)
    {
        var t = new OrderStatisticAvl();
        for (int i = 0; i < n; i++)
        {
            int v = ascending ? i : n - 1 - i;
            t.Insert(new Student($"S{v:00000}", "X", Math.Round(v * 4.0 / Math.Max(n, 1), 2)));
        }
        Assert.Equal(n, t.Count);
        Assert.True(t.IsBalanced());
        Assert.True(t.Height <= 1.44 * Math.Log2(n + 2));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RandomInsertStaysBalancedAndSorted(int seed)
    {
        var all = Seed.Random(seed, 300);
        var t = new OrderStatisticAvl();
        foreach (var s in all) Assert.True(t.Insert(s));
        Assert.True(t.IsBalanced());
        Assert.Equal(all.OrderBy(GpaKey.From), Seed.Ascending(t));
    }

    // ---- GPA trùng ----
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void DuplicateGpas(int n)
    {
        var t = new OrderStatisticAvl();
        for (int i = 0; i < n; i++) t.Insert(new Student($"S{i}", "X", 3.5));
        t.Insert(new Student("other", "X", 3.0));
        Assert.Equal(n, t.FindExact(3.5).Count);
        Assert.True(t.Remove(new GpaKey(3.5, "S0")));
        Assert.Equal(n - 1, t.FindExact(3.5).Count);
        Assert.Single(t.FindExact(3.0));
        Assert.True(t.IsBalanced());
    }

    // ---- Chèn trùng khóa (GPA, MSSV) bị từ chối ----
    [Theory]
    [InlineData(0.0)] [InlineData(0.5)] [InlineData(1.0)] [InlineData(1.99)] [InlineData(2.0)]
    [InlineData(2.5)] [InlineData(3.0)] [InlineData(3.33)] [InlineData(3.99)] [InlineData(4.0)]
    public void InsertSameKeyTwiceReturnsFalse(double gpa)
    {
        var t = new OrderStatisticAvl();
        Assert.True(t.Insert(S(gpa)));
        Assert.False(t.Insert(S(gpa)));
        Assert.Equal(1, t.Count);
    }

    // ---- Xóa: lá, một con, hai con, gốc, khóa không tồn tại ----
    // Cây: 2.0 gốc; 1.0, 3.0; 0.5, 2.5, 3.5; 3.8
    [Theory]
    [InlineData(0.5, true)]   // lá
    [InlineData(2.5, true)]   // lá
    [InlineData(3.8, true)]   // lá sâu nhất
    [InlineData(1.0, true)]   // một con
    [InlineData(3.5, true)]   // một con
    [InlineData(3.0, true)]   // hai con
    [InlineData(2.0, true)]   // gốc, hai con
    [InlineData(0.1, false)]  // không có
    [InlineData(2.2, false)]
    [InlineData(4.0, false)]
    public void RemoveCases(double gpa, bool present)
    {
        double[] values = [2.0, 1.0, 3.0, 0.5, 2.5, 3.5, 3.8];
        var t = new OrderStatisticAvl();
        foreach (var g in values) t.Insert(S(g));
        Assert.Equal(present, t.Remove(GpaKey.From(S(gpa))));
        Assert.True(t.IsBalanced());
        Assert.Equal(values.Where(v => v != gpa).Order(), Seed.Ascending(t).Select(s => s.Gpa));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RandomRemoveMatchesBruteForce(int seed)
    {
        var rnd = new Random(seed);
        var all = Seed.Random(seed, 300);
        var t = new OrderStatisticAvl();
        foreach (var s in all) t.Insert(s);
        var left = all.ToList();
        foreach (var s in all.OrderBy(_ => rnd.Next()).Take(200))
        {
            Assert.True(t.Remove(GpaKey.From(s)));
            left.Remove(s);
            Assert.True(t.IsBalanced());
        }
        Assert.Equal(left.Count, t.Count);
        Assert.Equal(left.OrderBy(GpaKey.From), Seed.Ascending(t));
    }

    // ---- FindExact trên dữ liệu mẫu ----
    [Theory]
    [InlineData(3.45, 2)] [InlineData(3.10, 2)] [InlineData(2.95, 2)] [InlineData(4.00, 1)] [InlineData(0.95, 1)]
    [InlineData(0.0, 0)] [InlineData(3.0, 0)] [InlineData(3.0999999, 2)] [InlineData(1.5, 1)] [InlineData(3.92, 1)]
    public void FindExactOnSeed(double gpa, int expected)
    {
        var r = Seed.Avl().FindExact(gpa);
        Assert.Equal(expected, r.Count);
        Assert.All(r, s => Assert.Equal(Student.RoundGpa(gpa), s.Gpa));
    }

    // ---- FindRange + CountInRange so với brute force ----
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RangeMatchesBruteForce(int seed)
    {
        var rnd = new Random(seed);
        var all = Seed.Random(seed, 400);
        var t = new OrderStatisticAvl();
        foreach (var s in all) t.Insert(s);
        for (int q = 0; q < 50; q++)
        {
            double a = rnd.Next(0, 401) / 100.0, b = rnd.Next(0, 401) / 100.0;
            if (a > b) (a, b) = (b, a);
            var expected = all.Where(s => s.Gpa >= a && s.Gpa <= b).OrderBy(GpaKey.From).ToList();
            Assert.Equal(expected, t.FindRange(a, b));
            Assert.Equal(expected.Count, t.CountInRange(a, b));
        }
    }

    [Theory]
    [InlineData(0, 4, 20)] [InlineData(3.45, 3.45, 2)] [InlineData(3, 4, 11)] [InlineData(0, 1, 1)] [InlineData(2, 3, 6)]
    [InlineData(3.5, 3.5, 0)] [InlineData(4, 0, 0)] [InlineData(1.5, 1.85, 2)] [InlineData(3.1, 3.25, 3)] [InlineData(-1, 5, 20)]
    public void CountAndFindRangeOnSeed(double a, double b, int expected)
    {
        var t = Seed.Avl();
        Assert.Equal(expected, t.CountInRange(a, b));
        Assert.Equal(expected, t.FindRange(a, b).Count);
    }

    // ---- Hạng / SelectKth ----
    [Theory]
    [InlineData("DH250013", 4.00, 1)] [InlineData("DH250006", 3.92, 2)] [InlineData("DH250002", 3.80, 3)]
    [InlineData("DH250004", 3.45, 7)] [InlineData("DH250001", 3.45, 8)] [InlineData("DH250018", 3.10, 10)]
    [InlineData("DH250008", 3.10, 11)] [InlineData("DH250015", 2.95, 12)] [InlineData("DH250003", 2.95, 13)]
    [InlineData("DH250014", 0.95, 20)]
    public void RankAndSelectOnSeed(string id, double gpa, int rank)
    {
        var t = Seed.Avl();
        Assert.Equal(rank, Seed.Rank(t, new GpaKey(gpa, id)));
        Assert.Equal(id, t.SelectKth(rank).Mssv);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RankAndSelectMatchBruteForce(int seed)
    {
        var all = Seed.Random(seed, 200);
        var t = new OrderStatisticAvl();
        foreach (var s in all) t.Insert(s);
        var desc = all.OrderByDescending(GpaKey.From).ToList();
        for (int k = 1; k <= desc.Count; k++)
        {
            Assert.Same(desc[k - 1], t.SelectKth(k));
            Assert.Equal(k, Seed.Rank(t, GpaKey.From(desc[k - 1])));
        }
        Assert.Equal(-1, Seed.Rank(t, new GpaKey(9.99, "none")));
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)] [InlineData(-5)] [InlineData(21)] [InlineData(22)]
    [InlineData(50)] [InlineData(100)] [InlineData(1000)] [InlineData(int.MaxValue)] [InlineData(int.MinValue)]
    public void SelectKthOutOfRangeThrows(int k)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Seed.Avl().SelectKth(k));
    }
}
