using StudentIndex.Models;
using StudentIndex.Services;

public class ServiceTests
{
    // ---- Validation: dữ liệu sai bị từ chối ----
    [Theory]
    [InlineData("", "An", 3.0)] [InlineData("   ", "An", 3.0)] [InlineData("DH2501", "", 3.0)] [InlineData("DH2501", "   ", 3.0)]
    [InlineData("DH2501", "An", -0.01)] [InlineData("DH2501", "An", 4.01)] [InlineData("DH2501", "An", 100)] [InlineData("DH2501", "An", -5)]
    [InlineData("DH2501", "An", double.NaN)] [InlineData("DH2501", "An", double.PositiveInfinity)]
    public void InsertInvalidThrows(string id, string name, double gpa)
    {
        var s = new StudentService();
        Assert.Throws<ArgumentException>(() => s.Insert(id, name, gpa));
        Assert.Equal(0, s.Count);
    }

    // ---- Validation: chuẩn hóa tên, MSSV và GPA ----
    [Theory]
    [InlineData(" DH2501 ", "  An  ", 3.0, "DH2501", "An", 3.0)]
    [InlineData("DH2501", "Nguyễn   Văn  An", 3.0, "DH2501", "Nguyễn Văn An", 3.0)]
    [InlineData("DH2501", "\tAn\tBình ", 3.0, "DH2501", "An Bình", 3.0)]
    [InlineData("DH2501", "An", 3.456, "DH2501", "An", 3.46)]
    [InlineData("DH2501", "An", 3.454, "DH2501", "An", 3.45)]
    [InlineData("DH2501", "An", 3.0999999, "DH2501", "An", 3.1)]
    [InlineData("DH2501", "An", 0.0, "DH2501", "An", 0.0)]
    [InlineData("DH2501", "An", 4.0, "DH2501", "An", 4.0)]
    [InlineData("DH2501", "An", 2.005, "DH2501", "An", 2.01)]
    [InlineData("DH2501", "an", 1.0, "DH2501", "an", 1.0)]
    public void InsertNormalizes(string id, string name, double gpa, string expId, string expName, double expGpa)
    {
        var st = new StudentService().Insert(id, name, gpa);
        Assert.Equal(expId, st.Sid);
        Assert.Equal(expName, st.HoTen);
        Assert.Equal(expGpa, st.Gpa);
    }

    // ---- Insert trùng MSSV ----
    [Theory]
    [InlineData("DH250001")] [InlineData("DH250002")] [InlineData("DH250005")] [InlineData("DH250008")] [InlineData("DH250010")]
    [InlineData("DH250013")] [InlineData("DH250014")] [InlineData("DH250017")] [InlineData("DH250020")] [InlineData(" DH250003 ")]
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
    [InlineData("DH250021", "Kim Ngân", 3.33)] [InlineData("DH250022", "An", 0)] [InlineData("DH250023", "Bình", 4)]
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
    [InlineData("DH250001")] [InlineData("DH250002")] [InlineData("DH250004")] [InlineData("DH250006")] [InlineData("DH250008")]
    [InlineData("DH250010")] [InlineData("DH250013")] [InlineData("DH250014")] [InlineData("DH250018")] [InlineData("DH250020")]
    public void DeleteRemovesFromAllIndexes(string id)
    {
        var s = Seed.Service();
        var st = s.Delete(id);
        Assert.Equal(id, st.Sid);
        Assert.Equal(19, s.Count);
        Assert.Null(s.FindById(id));
        Assert.DoesNotContain(st, s.FindByGpa());
        Assert.DoesNotContain(st, s.SuggestNames(st.HoTen, 100));
        Assert.Equal(-1, Seed.Rank(s, id));
        Assert.True(s.GpaIndex.IsBalanced());
    }

    [Theory]
    [InlineData("DH250000")] [InlineData("DH250021")] [InlineData("dh250001")] [InlineData("X")] [InlineData("DH2500011")]
    [InlineData("DH2501")] [InlineData("DH25001")] [InlineData("ABC")] [InlineData("DH250100")] [InlineData("DH250999")]
    public void DeleteMissingThrows(string id)
    {
        var s = Seed.Service();
        Assert.Throws<KeyNotFoundException>(() => s.Delete(id));
        Assert.Equal(20, s.Count);
    }

    // ---- Update GPA: di chuyển trong AVL ----
    [Theory]
    [InlineData("DH250001", 2.0)] [InlineData("DH250001", 3.45)] [InlineData("DH250013", 0.0)] [InlineData("DH250014", 4.0)]
    [InlineData("DH250004", 3.1)] [InlineData("DH250008", 3.45)] [InlineData("DH250010", 3.601)] [InlineData("DH250020", 1.5)]
    [InlineData("DH250007", 2.95)] [InlineData("DH250019", 3.92)]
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
        int expectedRank = s.ListAll().Count(x => x.Gpa > st.Gpa || (x.Gpa == st.Gpa && string.CompareOrdinal(x.Sid, id) > 0)) + 1;
        Assert.Equal(expectedRank, Seed.Rank(s, id));
    }

    // ---- Update tên: di chuyển trong Trie ----
    [Theory]
    [InlineData("DH250001", "Zed")] [InlineData("DH250002", "Trần Thị Bích Ngọc")] [InlineData("DH250003", "lê hoàng anh")]
    [InlineData("DH250005", "Hoàng   Duy")] [InlineData("DH250010", "Ngô Lan")] [InlineData("DH250013", "Anh")]
    [InlineData("DH250014", "Nam Trịnh")] [InlineData("DH250017", "Mai")] [InlineData("DH250019", "Quang Trung")]
    [InlineData("DH250020", "Vy")]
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
    [InlineData("DH250001", "Mới", 5.0)] [InlineData("DH250001", "", 3.0)] [InlineData("DH250001", "   ", null)]
    [InlineData("DH250002", null, -1.0)] [InlineData("DH250002", "Mới", -0.5)] [InlineData("DH250013", "Mới", 4.5)]
    [InlineData("DH250013", "", null)] [InlineData("DH250020", null, 10.0)] [InlineData("DH250020", "Mới", double.NaN)]
    [InlineData("DH250010", "\t", 2.0)]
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
    [InlineData("DH250000")] [InlineData("DH250021")] [InlineData("dh250001")] [InlineData("X")] [InlineData("DH2500011")]
    [InlineData("DH2501")] [InlineData("DH25001")] [InlineData("ABC")] [InlineData("DH250100")] [InlineData("DH250999")]
    public void UpdateMissingThrows(string id)
    {
        Assert.Throws<KeyNotFoundException>(() => Seed.Service().Update(id, "A", 1));
    }

    // ---- FindById ----
    [Theory]
    [InlineData("DH250001", "Nguyễn Văn An")] [InlineData("DH250013", "Nguyễn Thị Ngọc Anh")] [InlineData("DH250020", "Lâm Thảo Vy")]
    [InlineData(" DH250005 ", "Hoàng Đức Duy")] [InlineData("DH250010\t", "Ngô Thị Lan")] [InlineData("dh250001", null)]
    [InlineData("DH250021", null)] [InlineData("", null)] [InlineData("DH2500011", null)] [InlineData("Nguyễn Văn An", null)]
    public void FindById(string id, string? expectedName)
    {
        Assert.Equal(expectedName, Seed.Service().FindById(id)?.HoTen);
    }

    [Fact]
    public void NullIdsAreHandledWithoutNullReferenceException()
    {
        var service = new StudentService();
        Assert.Null(service.FindById(null));

        var updateError = Assert.Throws<ArgumentException>(() => service.Update(null));
        Assert.StartsWith("MSSV không được để trống.", updateError.Message);
        Assert.Equal("sid", updateError.ParamName);

        var deleteError = Assert.Throws<ArgumentException>(() => service.Delete(null));
        Assert.StartsWith("MSSV không được để trống.", deleteError.Message);
        Assert.Equal("sid", deleteError.ParamName);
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
            "id" => r.OrderBy(s => s.Sid, StringComparer.Ordinal),
            "name" => r.OrderBy(s => s, Comparer<Student>.Create(StudentService.CompareByName)),
            // GPA giảm dần; cùng GPA thì MSSV lớn hơn đứng trước — đúng thứ tự hạng của cây (GPA, MSSV)
            _ => r.OrderByDescending(s => s.Gpa).ThenByDescending(s => s.Sid, StringComparer.Ordinal),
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
        for (int i = 1; i <= deletes; i++) s.Delete($"DH250{i:000}");
        foreach (var sort in new[] { "id", "name", "gpa" }) Assert.Equal(20 - deletes, s.ListAll(sort).Count);
    }

    // ---- Hạng theo GPA ----
    [Theory]
    [InlineData("DH250013", 1)] [InlineData("DH250006", 2)] [InlineData("DH250002", 3)] [InlineData("DH250004", 7)]
    [InlineData("DH250001", 8)] [InlineData("DH250018", 10)] [InlineData("DH250008", 11)] [InlineData("DH250014", 20)]
    [InlineData("DH250999", -1)] [InlineData("", -1)]
    public void RankByGpa(string id, int expected)
    {
        Assert.Equal(expected, Seed.Rank(Seed.Service(), id));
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
            string id = $"DH250{rnd.Next(60)}";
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
        var ids = s.ListAll().Select(x => x.Sid).ToHashSet();
        Assert.True(ids.SetEquals(Seed.Ascending(s.GpaIndex).Select(x => x.Sid)));
        Assert.Equal(ids.Count, s.GpaIndex.Count);
        Assert.True(ids.SetEquals(s.NameIndex.SearchByPrefix("", int.MaxValue).Select(x => x.Sid)));
        Assert.True(s.GpaIndex.IsBalanced());
    }
}
