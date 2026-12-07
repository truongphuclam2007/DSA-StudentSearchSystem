using StudentIndex.Models;
using StudentIndex.Services;

public class ServiceTests
{
    // ---- Validation: dữ liệu sai bị từ chối ----
    [Theory]
    [InlineData("", "An", 3.0)] [InlineData("   ", "An", 3.0)] [InlineData("SV1", "", 3.0)] [InlineData("SV1", "   ", 3.0)]
    [InlineData("SV1", "An", -0.01)] [InlineData("SV1", "An", 4.01)] [InlineData("SV1", "An", 100)] [InlineData("SV1", "An", -5)]
    [InlineData("SV1", "An", double.NaN)] [InlineData("SV1", "An", double.PositiveInfinity)]
    public void InsertInvalidThrows(string id, string name, double gpa)
    {
        var s = new StudentService();
        Assert.Throws<ArgumentException>(() => s.Insert(id, name, gpa));
        Assert.Equal(0, s.Count);
    }

    // ---- Validation: chuẩn hóa tên, MSSV và GPA ----
    [Theory]
    [InlineData(" SV1 ", "  An  ", 3.0, "SV1", "An", 3.0)]
    [InlineData("SV1", "Nguyễn   Văn  An", 3.0, "SV1", "Nguyễn Văn An", 3.0)]
    [InlineData("SV1", "\tAn\tBình ", 3.0, "SV1", "An Bình", 3.0)]
    [InlineData("SV1", "An", 3.456, "SV1", "An", 3.46)]
    [InlineData("SV1", "An", 3.454, "SV1", "An", 3.45)]
    [InlineData("SV1", "An", 3.0999999, "SV1", "An", 3.1)]
    [InlineData("SV1", "An", 0.0, "SV1", "An", 0.0)]
    [InlineData("SV1", "An", 4.0, "SV1", "An", 4.0)]
    [InlineData("SV1", "An", 2.005, "SV1", "An", 2.01)]
    [InlineData("SV1", "an", 1.0, "SV1", "an", 1.0)]
    public void InsertNormalizes(string id, string name, double gpa, string expId, string expName, double expGpa)
    {
        var st = new StudentService().Insert(id, name, gpa);
        Assert.Equal(expId, st.Mssv);
        Assert.Equal(expName, st.HoTen);
        Assert.Equal(expGpa, st.Gpa);
    }

    // ---- Insert trùng MSSV ----
    [Theory]
    [InlineData("SV001")] [InlineData("SV002")] [InlineData("SV005")] [InlineData("SV008")] [InlineData("SV010")]
    [InlineData("SV013")] [InlineData("SV014")] [InlineData("SV017")] [InlineData("SV020")] [InlineData(" SV003 ")]
    public void InsertDuplicateThrows(string id)
    {
        var s = Seed.Service();
        Assert.Throws<InvalidOperationException>(() => s.Insert(id, "Trùng", 1));
        Assert.Equal(20, s.Count);
        // "trùng" giờ khớp cả "Tạ Quang Trung" (tìm không dấu) -> chỉ kiểm tra không có ai tên "Trùng"
        Assert.DoesNotContain(s.SuggestNames("trùng", 100), x => x.HoTen == "Trùng");
        Assert.Empty(s.FindByGpa(gpa: 1));
    }

    // ---- Insert hợp lệ có mặt ở cả 3 chỉ mục ----
    [Theory]
    [InlineData("SV021", "Kim Ngân", 3.33)] [InlineData("SV022", "An", 0)] [InlineData("SV023", "Bình", 4)]
    [InlineData("A", "Nguyễn Văn An", 3.45)] [InlineData("B", "Z", 2.5)] [InlineData("C", "Đỗ Đạt", 1.1)]
    [InlineData("D", "Hồ Thị Thu Trang", 3.9)] [InlineData("E", "Lê Lê", 2.0)] [InlineData("F", "x y z", 0.01)]
    [InlineData("G", "Trần Bảo", 3.99)]
    public void InsertAddsToAllIndexes(string id, string name, double gpa)
    {
        var s = Seed.Service();
        var st = s.Insert(id, name, gpa);
        Assert.Equal(21, s.Count);
        Assert.Same(st, s.FindById(id));
        Assert.Contains(st, s.FindByGpa(gpa: gpa));
        Assert.Contains(st, s.SuggestNames(name, 100));
        Assert.True(s.GpaIndex.IsBalanced());
    }

    // ---- Delete ----
    [Theory]
    [InlineData("SV001")] [InlineData("SV002")] [InlineData("SV004")] [InlineData("SV006")] [InlineData("SV008")]
    [InlineData("SV010")] [InlineData("SV013")] [InlineData("SV014")] [InlineData("SV018")] [InlineData("SV020")]
    public void DeleteRemovesFromAllIndexes(string id)
    {
        var s = Seed.Service();
        var st = s.Delete(id);
        Assert.Equal(id, st.Mssv);
        Assert.Equal(19, s.Count);
        Assert.Null(s.FindById(id));
        Assert.DoesNotContain(st, s.FindByGpa());
        Assert.DoesNotContain(st, s.SuggestNames(st.HoTen, 100));
        Assert.Equal(-1, s.GetRank(id));
        Assert.True(s.GpaIndex.IsBalanced());
    }

    [Theory]
    [InlineData("SV000")] [InlineData("SV021")] [InlineData("sv001")] [InlineData("X")] [InlineData("SV0011")]
    [InlineData("SV1")] [InlineData("SV01")] [InlineData("ABC")] [InlineData("SV100")] [InlineData("SV999")]
    public void DeleteMissingThrows(string id)
    {
        var s = Seed.Service();
        Assert.Throws<KeyNotFoundException>(() => s.Delete(id));
        Assert.Equal(20, s.Count);
    }

    // ---- Update GPA: di chuyển trong AVL ----
    [Theory]
    [InlineData("SV001", 2.0)] [InlineData("SV001", 3.45)] [InlineData("SV013", 0.0)] [InlineData("SV014", 4.0)]
    [InlineData("SV004", 3.1)] [InlineData("SV008", 3.45)] [InlineData("SV010", 3.601)] [InlineData("SV020", 1.5)]
    [InlineData("SV007", 2.95)] [InlineData("SV019", 3.92)]
    public void UpdateGpaMovesInAvl(string id, double newGpa)
    {
        var s = Seed.Service();
        double old = s.FindById(id)!.Gpa;
        var st = s.Update(id, gpa: newGpa);
        Assert.Equal(Student.RoundGpa(newGpa), st.Gpa);
        Assert.Contains(st, s.FindByGpa(gpa: newGpa));
        if (old != st.Gpa) Assert.DoesNotContain(st, s.FindByGpa(gpa: old));
        Assert.Equal(20, s.GpaIndex.Count);
        Assert.True(s.GpaIndex.IsBalanced());
        int expectedRank = s.ListAll().Count(x => x.Gpa > st.Gpa || (x.Gpa == st.Gpa && string.CompareOrdinal(x.Mssv, id) > 0)) + 1;
        Assert.Equal(expectedRank, s.GetRank(id));
    }

    // ---- Update tên: di chuyển trong Trie ----
    [Theory]
    [InlineData("SV001", "Zed")] [InlineData("SV002", "Trần Thị Bích Ngọc")] [InlineData("SV003", "lê hoàng anh")]
    [InlineData("SV005", "Hoàng   Duy")] [InlineData("SV010", "Ngô Lan")] [InlineData("SV013", "Anh")]
    [InlineData("SV014", "Nam Trịnh")] [InlineData("SV017", "Mai")] [InlineData("SV019", "Quang Trung")]
    [InlineData("SV020", "Vy")]
    public void UpdateNameMovesInTrie(string id, string newName)
    {
        var s = Seed.Service();
        string oldName = s.FindById(id)!.HoTen;
        var st = s.Update(id, hoTen: newName);
        Assert.Contains(st, s.SuggestNames(st.HoTen, 100));
        // tên cũ không còn trỏ tới sinh viên (trừ khi tên mới vẫn bắt đầu bằng tên cũ)
        if (!st.HoTen.StartsWith(oldName, StringComparison.OrdinalIgnoreCase))
            Assert.DoesNotContain(st, s.SuggestNames(oldName, 100));
        Assert.Equal(20, s.SuggestNames("", 100).Length);
    }

    // ---- Update lỗi: không thay đổi gì (không cập nhật nửa vời) ----
    [Theory]
    [InlineData("SV001", "Mới", 5.0)] [InlineData("SV001", "", 3.0)] [InlineData("SV001", "   ", null)]
    [InlineData("SV002", null, -1.0)] [InlineData("SV002", "Mới", -0.5)] [InlineData("SV013", "Mới", 4.5)]
    [InlineData("SV013", "", null)] [InlineData("SV020", null, 10.0)] [InlineData("SV020", "Mới", double.NaN)]
    [InlineData("SV010", "\t", 2.0)]
    public void UpdateInvalidLeavesStateUnchanged(string id, string? name, double? gpa)
    {
        var s = Seed.Service();
        var before = s.FindById(id)!;
        var (oldName, oldGpa) = (before.HoTen, before.Gpa);
        Assert.Throws<ArgumentException>(() => s.Update(id, name, gpa));
        Assert.Equal(oldName, before.HoTen);
        Assert.Equal(oldGpa, before.Gpa);
        Assert.Contains(before, s.FindByGpa(gpa: oldGpa));
        Assert.Contains(before, s.SuggestNames(oldName, 100));
        Assert.Empty(s.SuggestNames("mới"));
    }

    [Theory]
    [InlineData("SV000")] [InlineData("SV021")] [InlineData("sv001")] [InlineData("X")] [InlineData("SV0011")]
    [InlineData("SV1")] [InlineData("SV01")] [InlineData("ABC")] [InlineData("SV100")] [InlineData("SV999")]
    public void UpdateMissingThrows(string id)
    {
        Assert.Throws<KeyNotFoundException>(() => Seed.Service().Update(id, "A", 1));
    }

    // ---- FindById ----
    [Theory]
    [InlineData("SV001", "Nguyễn Văn An")] [InlineData("SV013", "Nguyễn Thị Ngọc Anh")] [InlineData("SV020", "Lâm Thảo Vy")]
    [InlineData(" SV005 ", "Hoàng Đức Duy")] [InlineData("SV010\t", "Ngô Thị Lan")] [InlineData("sv001", null)]
    [InlineData("SV021", null)] [InlineData("", null)] [InlineData("SV0011", null)] [InlineData("Nguyễn Văn An", null)]
    public void FindById(string id, string? expectedName)
    {
        Assert.Equal(expectedName, Seed.Service().FindById(id)?.HoTen);
    }

    // ---- FindByGpa: đúng / khoảng (NaN = không truyền) ----
    [Theory]
    [InlineData(double.NaN, double.NaN, 20)] [InlineData(3.0, double.NaN, 11)] [InlineData(double.NaN, 2.0, 3)]
    [InlineData(2.0, 3.0, 6)] [InlineData(3.45, 3.45, 2)] [InlineData(3.5, 3.6, 2)] [InlineData(4.0, 4.0, 1)]
    [InlineData(0.0, 0.0, 0)] [InlineData(3.95, 4.0, 1)] [InlineData(1.0, 2.0, 2)] [InlineData(3.0, 2.0, 0)]
    public void FindByGpaRange(double low, double high, int expected)
    {
        var r = Seed.Service().FindByGpa(low: double.IsNaN(low) ? null : low, high: double.IsNaN(high) ? null : high);
        Assert.Equal(expected, r.Count);
        // sắp theo GPA GIẢM DẦN rồi theo tên (kiểu Việt Nam)
        Assert.Equal(r.OrderByDescending(s => s.Gpa).ThenBy(s => s, Comparer<Student>.Create(StudentService.CompareByName)), r);
    }

    [Theory]
    [InlineData(3.45, 2)] [InlineData(3.10, 2)] [InlineData(2.95, 2)] [InlineData(4.0, 1)] [InlineData(0.95, 1)]
    [InlineData(0.0, 0)] [InlineData(3.0, 0)] [InlineData(3.0999999, 2)] [InlineData(3.449, 2)] [InlineData(3.92, 1)]
    public void FindByGpaExact(double gpa, int expected)
    {
        Assert.Equal(expected, Seed.Service().FindByGpa(gpa: gpa).Count);
    }

    [Theory]
    [InlineData(3.0, 1.0, double.NaN)] [InlineData(3.0, double.NaN, 4.0)] [InlineData(3.0, 0.0, 4.0)]
    [InlineData(0.0, 0.0, double.NaN)] [InlineData(4.0, double.NaN, 4.0)] [InlineData(2.5, 2.5, 2.5)]
    [InlineData(1.0, 3.0, 1.0)] [InlineData(3.45, 3.0, 4.0)] [InlineData(0.5, double.NaN, 0.0)] [InlineData(3.1, 3.1, double.NaN)]
    public void FindByGpaBothModesThrows(double gpa, double low, double high)
    {
        Assert.Throws<ArgumentException>(() => Seed.Service().FindByGpa(gpa, double.IsNaN(low) ? null : low, double.IsNaN(high) ? null : high));
    }

    // ---- SuggestNames ----
    [Theory]
    [InlineData("nguyễn", 10, 2)] [InlineData("NGUYỄN", 10, 2)] [InlineData("an", 10, 3)] [InlineData("an", 2, 2)]
    [InlineData("thị", 10, 4)] [InlineData("", 10, 10)] [InlineData("", 100, 20)] [InlineData("zzz", 10, 0)]
    [InlineData("h", 100, 6)] [InlineData("  trần ", 10, 1)]
    public void SuggestNamesCount(string prefix, int limit, int expected)
    {
        Assert.Equal(expected, Seed.Service().SuggestNames(prefix, limit).Length);
    }

    // ---- ListAll ----
    [Theory]
    [InlineData("id")] [InlineData("name")] [InlineData("gpa")]
    public void ListAllSorted(string sortBy)
    {
        var r = Seed.Service().ListAll(sortBy);
        Assert.Equal(20, r.Count);
        var expected = sortBy switch
        {
            "id" => r.OrderBy(s => s.Mssv, StringComparer.Ordinal),
            "name" => r.OrderBy(s => s, Comparer<Student>.Create(StudentService.CompareByName)),
            // GPA giảm dần; cùng GPA thì MSSV lớn hơn đứng trước — đúng thứ tự hạng của cây (GPA, MSSV)
            _ => r.OrderByDescending(s => s.Gpa).ThenByDescending(s => s.Mssv, StringComparer.Ordinal),
        };
        Assert.Equal(expected, r);
    }

    [Theory]
    [InlineData("ID")] [InlineData("Name")] [InlineData("GPA")] [InlineData("")] [InlineData("x")]
    [InlineData("ids")] [InlineData("nam")] [InlineData(" id")] [InlineData("gpa ")]
    public void ListAllInvalidSortThrows(string sortBy)
    {
        Assert.Throws<ArgumentException>(() => Seed.Service().ListAll(sortBy));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(5)] [InlineData(10)] [InlineData(19)]
    public void ListAllAfterDeletes(int deletes)
    {
        var s = Seed.Service();
        for (int i = 1; i <= deletes; i++) s.Delete($"SV{i:000}");
        foreach (var sort in new[] { "id", "name", "gpa" }) Assert.Equal(20 - deletes, s.ListAll(sort).Count);
    }

    // ---- GetRank ----
    [Theory]
    [InlineData("SV013", 1)] [InlineData("SV006", 2)] [InlineData("SV002", 3)] [InlineData("SV004", 7)]
    [InlineData("SV001", 8)] [InlineData("SV018", 10)] [InlineData("SV008", 11)] [InlineData("SV014", 20)]
    [InlineData("SV999", -1)] [InlineData("", -1)]
    public void GetRank(string id, int expected)
    {
        Assert.Equal(expected, Seed.Service().GetRank(id));
    }

    // ---- Nhất quán: 500 thao tác ngẫu nhiên, 3 chỉ mục luôn cùng tập MSSV ----
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void RandomOpsKeepIndexesConsistent(int seed)
    {
        var rnd = new Random(seed);
        var s = new StudentService();
        string[] names = ["An", "Bình", "Chi", "Dũng", "Nguyễn Anh"];
        for (int i = 0; i < 500; i++)
        {
            string id = $"SV{rnd.Next(60)}";
            try
            {
                switch (rnd.Next(3))
                {
                    case 0: s.Insert(id, names[rnd.Next(names.Length)], rnd.Next(401) / 100.0); break;
                    case 1: s.Update(id, names[rnd.Next(names.Length)], rnd.Next(401) / 100.0); break;
                    default: s.Delete(id); break;
                }
            }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException) { }
        }
        var ids = s.ListAll().Select(x => x.Mssv).ToHashSet();
        Assert.True(ids.SetEquals(s.GpaIndex.InOrder().Select(x => x.Mssv)));
        Assert.Equal(ids.Count, s.GpaIndex.Count);
        Assert.True(ids.SetEquals(s.NameIndex.SearchByPrefix("", int.MaxValue).Select(x => x.Mssv)));
        Assert.True(s.GpaIndex.IsBalanced());
    }
}
