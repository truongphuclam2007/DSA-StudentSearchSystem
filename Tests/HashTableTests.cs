using StudentIndex.Core;
using StudentIndex.Models;

public class HashTableTests
{
    // ---- Add + Find ----
    [Theory]
    [InlineData("DH250001")] [InlineData("a")] [InlineData("Z")] [InlineData("DH250999999")]
    [InlineData("12345")] [InlineData("Nguyễn")] [InlineData("sv-001")] [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    [InlineData("x y")] [InlineData("!@#")]
    public void AddThenFind(string id)
    {
        var t = new StudentHashTable();
        var s = new Student(id, "Tên", 3);
        Assert.True(t.Add(s));
        Assert.Same(s, t.Find(id));
        Assert.Equal(1, t.Count);
    }

    // ---- Add trùng MSSV ----
    [Theory]
    [InlineData("DH250001")] [InlineData("DH250002")] [InlineData("DH250010")] [InlineData("DH250020")] [InlineData("DH250005")]
    [InlineData("DH250013")] [InlineData("DH250014")] [InlineData("DH250017")] [InlineData("DH250019")] [InlineData("DH250003")]
    public void DuplicateAddFails(string id)
    {
        var t = new StudentHashTable();
        foreach (var s in Seed.Students()) t.Add(s);
        Assert.False(t.Add(new Student(id, "Khác", 1)));
        Assert.Equal(20, t.Count);
        Assert.NotEqual("Khác", t.Find(id)!.HoTen);
    }

    // ---- Find không tồn tại ----
    [Theory]
    [InlineData("DH250000")] [InlineData("DH250021")] [InlineData("dh250001")] [InlineData("")] [InlineData(" DH250001")]
    [InlineData("DH2500011")] [InlineData("X")] [InlineData("DH25001")] [InlineData("Nguyễn")] [InlineData("DH250100")]
    public void FindMissingReturnsNull(string id)
    {
        var t = new StudentHashTable();
        foreach (var s in Seed.Students()) t.Add(s);
        Assert.Null(t.Find(id));
    }

    // ---- Remove ----
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(5)] [InlineData(12)] [InlineData(13)]
    [InlineData(16)] [InlineData(50)] [InlineData(100)] [InlineData(500)] [InlineData(1000)]
    public void RemoveEvenKeepsOdd(int n)
    {
        var t = new StudentHashTable();
        for (int i = 0; i < n; i++) t.Add(new Student($"S{i}", "X", 2));
        for (int i = 0; i < n; i += 2) Assert.True(t.Remove($"S{i}"));
        for (int i = 0; i < n; i++) Assert.Equal(i % 2 == 1, t.Find($"S{i}") != null);
        Assert.Equal(n / 2, t.Count);
    }

    [Theory]
    [InlineData("DH250000")] [InlineData("DH250021")] [InlineData("dh250001")] [InlineData("")] [InlineData("A")]
    [InlineData("DH2500011")] [InlineData("B")] [InlineData("DH25001")] [InlineData("C")] [InlineData("DH250100")]
    public void RemoveMissingReturnsFalse(string id)
    {
        var t = new StudentHashTable();
        foreach (var s in Seed.Students()) t.Add(s);
        Assert.False(t.Remove(id));
        Assert.Equal(20, t.Count);
    }

    // ---- Resize: tăng tới capacity nguyên tố kế tiếp khi load > 0.75 ----
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(12)] [InlineData(13)] [InlineData(24)]
    [InlineData(25)] [InlineData(48)] [InlineData(49)] [InlineData(100)] [InlineData(1000)]
    public void ResizeKeepsAllEntries(int n)
    {
        var t = new StudentHashTable();
        for (int i = 0; i < n; i++) t.Add(new Student($"DH250{i}", "X", 2));
        int[] primeCapacities = [17, 37, 79, 163, 331, 673, 1361, 2729];
        int cap = primeCapacities[0];
        int nextCapacity = 1;
        while (n > cap * 0.75) cap = primeCapacities[nextCapacity++];
        Assert.Equal(cap, t.Capacity);
        Assert.Equal(n, t.Count);
        Assert.Equal(n, t.ToArray().Length);
        for (int i = 0; i < n; i++) Assert.NotNull(t.Find($"DH250{i}"));
    }

    // ---- Đụng độ: hai khóa cùng ô vẫn tìm/xóa đúng ----
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    public void CollidingKeysBothWork(int i)
    {
        string a = $"K{i}";
        string b = Enumerable.Range(0, 10000).Select(j => $"X{j}")
            .First(k => StudentHashTable.Hash(k, 17) == StudentHashTable.Hash(a, 17));
        var t = new StudentHashTable();
        t.Add(new Student(a, "A", 1));
        t.Add(new Student(b, "B", 2));
        Assert.Equal(1, t.CollisionCount);
        Assert.Equal("A", t.Find(a)!.HoTen);
        Assert.Equal("B", t.Find(b)!.HoTen);
        Assert.True(t.Remove(a));
        Assert.Null(t.Find(a));
        Assert.Equal("B", t.Find(b)!.HoTen);
    }

    // ---- Hàm băm: trong khoảng [0, capacity), tất định, đúng công thức ----
    [Theory]
    [InlineData("", 16)] [InlineData("a", 16)] [InlineData("DH250001", 16)] [InlineData("DH250001", 32)]
    [InlineData("DH250001", 1024)] [InlineData("Nguyễn", 64)] [InlineData("zzzzzzzzzzzzzzzzzzzz", 16)]
    [InlineData("ab", 7)] [InlineData("ba", 7)] [InlineData("DH250999", 2048)]
    public void HashInRangeAndMatchesFormula(string key, int cap)
    {
        int h = StudentHashTable.Hash(key, cap);
        Assert.InRange(h, 0, cap - 1);
        Assert.Equal(h, StudentHashTable.Hash(key, cap));
        System.Numerics.BigInteger expected = 0;
        foreach (char c in key) expected = expected * 31 + c;
        Assert.Equal((int)(expected % cap), h);
    }
}
