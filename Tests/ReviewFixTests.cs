using StudentIndex.Core;
using StudentIndex.Models;
using StudentIndex.Services;

// Test cho các mục trong bản "Góp ý code": xóa nhầm, GPA giảm dần / top k,
// CTDL tự cài (DynamicArray, MergeSort) và xử lý tiếng Việt.
public class ReviewFixTests
{
    // ---- 1. Xóa: tên nhập vào phải khớp MSSV ----
    [Theory]
    [InlineData("DH250002", "Nguyễn A")] [InlineData("DH250002", "Trần Thị")] [InlineData("DH250001", "Nguyen Van An")]
    [InlineData("DH250010", "Ngô Thị Lân")] [InlineData("DH250020", "Lâm Thảo")]
    public void DeleteWithWrongNameThrowsAndKeepsStudent(string id, string name)
    {
        var s = Seed.Service();
        Assert.Throws<ArgumentException>(() => s.Delete(id, name));
        Assert.Equal(20, s.Count);
        Assert.NotNull(s.FindById(id));
    }

    [Theory]
    [InlineData("DH250002", "Trần Thị Bích")] [InlineData("DH250002", "  trần   THỊ bích ")] [InlineData("DH250002", "")]
    [InlineData("DH250002", null)] [InlineData("DH250001", "Nguyễn Văn An")]   // dạng Unicode tổ hợp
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
        for (int i = 0; i < r.Count; i++) Assert.Same(s.SelectKth(i + 1), r[i]); // vị trí i+1 = hạng i+1
        Assert.Equal("DH250013", r[0].Mssv);   // GPA 4.00 đứng đầu
    }

    [Theory]
    [InlineData(0, "")] [InlineData(1, "DH250013")] [InlineData(3, "DH250013,DH250006,DH250002")]
    [InlineData(5, "DH250013,DH250006,DH250002,DH250016,DH250010")]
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
    [InlineData(1, "DH250013")] [InlineData(2, "DH250006")] [InlineData(3, "DH250002")] [InlineData(7, "DH250004")]
    [InlineData(8, "DH250001")] [InlineData(20, "DH250014")]
    public void SelectKthOnSeed(int k, string expectedId)
    {
        var s = Seed.Service();
        var st = s.SelectKth(k);
        Assert.Equal(expectedId, st.Mssv);
        Assert.Equal(k, Seed.Rank(s, st.Mssv));   // SelectKth và hạng là hai chiều ngược nhau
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
        Assert.Equal(Seed.Ascending(t).Reverse(), t.InOrderDescending());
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
    [InlineData("nguyen", "DH250001,DH250013")] [InlineData("NGUYEN VAN", "DH250001")] [InlineData("duc", "DH250005")]
    [InlineData("dang", "DH250007")] [InlineData("huong", "DH250008")] [InlineData("lam thao", "DH250020")]
    [InlineData("Nguyễn", "DH250001,DH250013")]   // gõ bằng dấu tổ hợp (NFD)
    [InlineData("đỗ", "DH250009")] [InlineData("do", "DH250009")] [InlineData("quyen", "DH250016")]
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
            "DH250001", // Nguyễn Văn An
            "DH250003", // Lê Hoàng Anh        (cùng tên Anh: họ "Lê" < "Nguyễn")
            "DH250013", // Nguyễn Thị Ngọc Anh
            "DH250002", "DH250004", "DH250005", "DH250006",
            "DH250007", // Huy    (u đứng trước ư trong bảng chữ cái)
            "DH250008", // Hương
            "DH250009", "DH250010", "DH250011", "DH250012", "DH250014", "DH250015", "DH250016", "DH250017", "DH250018", "DH250019", "DH250020",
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
