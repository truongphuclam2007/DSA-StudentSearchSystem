using StudentIndex.Core;
using StudentIndex.Models;
using StudentIndex.Services;

// Test cho các mục trong bản "Góp ý code": xóa nhầm, GPA giảm dần / top k,
// CTDL tự cài (DynamicArray, MergeSort) và xử lý tiếng Việt.
public class ReviewFixTests
{
    // ---- 1. Xóa: tên nhập vào phải khớp MSSV ----
    [Theory]
    [InlineData("SV002", "Nguyễn A")] [InlineData("SV002", "Trần Thị")] [InlineData("SV001", "Nguyen Van An")]
    [InlineData("SV010", "Ngô Thị Lân")] [InlineData("SV020", "Lâm Thảo")]
    public void DeleteWithWrongNameThrowsAndKeepsStudent(string id, string name)
    {
        var s = Seed.Service();
        Assert.Throws<ArgumentException>(() => s.Delete(id, name));
        Assert.Equal(20, s.Count);
        Assert.NotNull(s.FindById(id));
    }

    [Theory]
    [InlineData("SV002", "Trần Thị Bích")] [InlineData("SV002", "  trần   THỊ bích ")] [InlineData("SV002", "")]
    [InlineData("SV002", null)] [InlineData("SV001", "Nguyễn Văn An")]   // dạng Unicode tổ hợp
    public void DeleteWithMatchingOrEmptyNameSucceeds(string id, string? name)
    {
        var s = Seed.Service();
        Assert.Equal(id, s.Delete(id, name).Mssv);
        Assert.Equal(19, s.Count);
    }

    // ---- 2. GPA giảm dần, top k, CountInRange ----
    [Fact]
    public void ListAllByGpaFollowsRank()
    {
        var s = Seed.Service();
        var r = s.ListAll("gpa");
        for (int i = 0; i < r.Count; i++) Assert.Equal(i + 1, s.GetRank(r[i].Mssv));
        Assert.Equal("SV013", r[0].Mssv);   // GPA 4.00 đứng đầu
    }

    [Theory]
    [InlineData(0, "")] [InlineData(1, "SV013")] [InlineData(3, "SV013,SV006,SV002")]
    [InlineData(5, "SV013,SV006,SV002,SV016,SV010")]
    public void TopKOnSeed(int k, string expectedCsv)
    {
        Assert.Equal(expectedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries), Seed.Service().TopK(k).Select(x => x.Mssv));
    }

    [Theory]
    [InlineData(20)] [InlineData(21)] [InlineData(1000)]
    public void TopKLargerThanCountReturnsAll(int k) => Assert.Equal(20, Seed.Service().TopK(k).Count);

    [Fact]
    public void TopKNegativeThrows() => Assert.Throws<ArgumentException>(() => Seed.Service().TopK(-1));

    // ---- SelectKth qua Service ----
    [Theory]
    [InlineData(1, "SV013")] [InlineData(2, "SV006")] [InlineData(3, "SV002")] [InlineData(7, "SV004")]
    [InlineData(8, "SV001")] [InlineData(20, "SV014")]
    public void SelectKthOnSeed(int k, string expectedId)
    {
        var s = Seed.Service();
        var st = s.SelectKth(k);
        Assert.Equal(expectedId, st.Mssv);
        Assert.Equal(k, s.GetRank(st.Mssv));   // SelectKth và GetRank là hai chiều ngược nhau
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)] [InlineData(21)] [InlineData(int.MaxValue)]
    public void SelectKthOutOfRangeThrows(int k) => Assert.Throws<ArgumentException>(() => Seed.Service().SelectKth(k));

    [Fact]
    public void SelectKthOnEmptyThrows() => Assert.Throws<ArgumentException>(() => new StudentService().SelectKth(1));

    [Theory]
    [InlineData(1, 50)] [InlineData(2, 400)] [InlineData(3, 1000)]
    public void TopKMatchesSelectKth(int seed, int n)
    {
        var t = new OrderStatisticAvl();
        foreach (var st in Seed.Random(seed, n)) t.Insert(st);
        var top = t.TopK(n / 3);
        for (int i = 0; i < top.Count; i++) Assert.Same(t.SelectKth(i + 1), top[i]);
        Assert.Equal(t.InOrder().Reverse(), t.InOrderDescending());
    }

    [Theory]
    [InlineData(null, null)] [InlineData(3.0, null)] [InlineData(null, 2.0)] [InlineData(2.0, 3.0)] [InlineData(3.45, 3.45)]
    public void CountByGpaMatchesFindByGpa(double? low, double? high)
    {
        var s = Seed.Service();
        Assert.Equal(s.FindByGpa(low: low, high: high).Count, s.CountByGpa(low, high));
    }

    // ---- 3. CTDL tự cài ----
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(5)] [InlineData(100)] [InlineData(1000)]
    public void DynamicArrayGrowsAndKeepsOrder(int n)
    {
        var a = new DynamicArray<int>(1);
        for (int i = 0; i < n; i++) a.Add(i * 3);
        Assert.Equal(n, a.Count);
        for (int i = 0; i < n; i++) Assert.Equal(i * 3, a[i]);
        Assert.Equal(Enumerable.Range(0, n).Select(i => i * 3), a.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => a[n]);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void MergeSortSortsAndIsStable(int seed)
    {
        var rnd = new Random(seed);
        var items = Enumerable.Range(0, 500).Select(i => (Key: rnd.Next(20), Index: i)).ToArray();
        MergeSort.Sort(items, (x, y) => x.Key.CompareTo(y.Key));
        Assert.Equal(items.OrderBy(x => x.Key).ThenBy(x => x.Index), items);   // ổn định: cùng Key giữ thứ tự gốc
    }

    // ---- 4. Tiếng Việt: tìm không dấu, NFC ----
    [Theory]
    [InlineData("nguyen", "SV001,SV013")] [InlineData("NGUYEN VAN", "SV001")] [InlineData("duc", "SV005")]
    [InlineData("dang", "SV007")] [InlineData("huong", "SV008")] [InlineData("lam thao", "SV020")]
    [InlineData("Nguyễn", "SV001,SV013")]   // gõ bằng dấu tổ hợp (NFD)
    [InlineData("đỗ", "SV009")] [InlineData("do", "SV009")] [InlineData("quyen", "SV016")]
    public void SuggestWithoutDiacriticsOrNfd(string prefix, string expectedCsv)
    {
        var ids = Seed.Service().SuggestNames(prefix, 100).Select(x => x.Mssv).Order();
        Assert.Equal(expectedCsv.Split(','), ids);
    }

    // ---- 4. Tiếng Việt: sắp theo tên rồi họ, đúng bảng chữ cái ----
    [Fact]
    public void ListAllByNameOnSeed()
    {
        string[] expected =
        [
            "SV001", // Nguyễn Văn An
            "SV003", // Lê Hoàng Anh        (cùng tên Anh: họ "Lê" < "Nguyễn")
            "SV013", // Nguyễn Thị Ngọc Anh
            "SV002", "SV004", "SV005", "SV006",
            "SV007", // Huy    (u đứng trước ư trong bảng chữ cái)
            "SV008", // Hương
            "SV009", "SV010", "SV011", "SV012", "SV014", "SV015", "SV016", "SV017", "SV018", "SV019", "SV020",
        ];
        Assert.Equal(expected, Seed.Service().ListAll("name").Select(x => x.Mssv));
    }

    [Theory]
    [InlineData("Dũng", "Đạt")] [InlineData("Đạt", "Em")] [InlineData("Vũ", "Đặng Zan")] [InlineData("An", "Ăn")]
    [InlineData("Ăn", "Ân")] [InlineData("Huy", "Hương")] [InlineData("Vũ An", "Đỗ Bình")] [InlineData("Lê Anh", "Nguyễn Anh")]
    [InlineData("a", "à")] [InlineData("à", "ả")] [InlineData("ả", "ã")] [InlineData("ã", "á")] [InlineData("á", "ạ")]
    [InlineData("Ư", "V")] [InlineData("Ơn", "Pa")]
    public void VietnameseNameOrder(string first, string second)
    {
        Assert.True(VietnameseText.CompareNames(first, second) < 0, $"\"{first}\" phải đứng trước \"{second}\"");
        Assert.True(VietnameseText.CompareNames(second, first) > 0);
    }

    [Theory]
    [InlineData("Nguyễn Văn An", "nguyen van an")] [InlineData("ĐẶNG  Quốc   Huy", "dang quoc huy")]
    [InlineData("Nguyễn", "nguyen")] [InlineData("  Lâm Thảo Vy ", "lam thao vy")] [InlineData("", "")]
    public void FoldRemovesDiacritics(string input, string expected) => Assert.Equal(expected, VietnameseText.Fold(input));
}
