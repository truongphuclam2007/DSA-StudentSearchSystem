using StudentIndex.Services;

public class StorageTests
{
    // ---- Lưu rồi nạp lại giữ nguyên dữ liệu ----
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    public void SaveLoadRoundTrip(int seed)
    {
        var src = new StudentService();
        foreach (var st in Seed.Random(seed, seed * 20)) src.Insert(st.Sid, st.HoTen, st.Gpa);
        if (seed == 0) foreach (var r in Seed.Rows) src.Insert(r.Id, r.Name, r.Gpa); // có dấu tiếng Việt

        var path = Path.GetTempFileName();
        try
        {
            JsonStorage.Save(src, path);
            var (loaded, skipped) = JsonStorage.Load(path);
            Assert.Empty(skipped);
            Assert.Equal(src.ListAll().Select(s => (s.Sid, s.HoTen, s.Gpa)), loaded.ListAll().Select(s => (s.Sid, s.HoTen, s.Gpa)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MajorSurvivesSaveLoadAndOldFilesStillLoad()
    {
        var src = new StudentService();
        src.Insert("A", "An", 3, " cs0002 ");
        src.Insert("B", "Bình", 2);
        var path = Path.GetTempFileName();
        try
        {
            JsonStorage.Save(src, path);
            var (loaded, _) = JsonStorage.Load(path);
            Assert.Equal("CS0002", loaded.FindById("A")!.Major);
            Assert.Equal("", loaded.FindById("B")!.Major);

            Assert.Contains("\"sid\"", File.ReadAllText(path));      // ghi theo tên trường mới
            Assert.DoesNotContain("mssv", File.ReadAllText(path));

            File.WriteAllText(path, """[{"mssv":"C","hoTen":"Chi","gpa":1}]"""); // file cũ: "mssv", chưa có major
            var old = JsonStorage.Load(path).Service.FindById("C");
            Assert.NotNull(old);
            Assert.Equal("", old.Major);
        }
        finally { File.Delete(path); }
    }

    // ---- Dòng lỗi bị bỏ qua và báo lại ----
    [Theory]
    [InlineData("""[]""", 0, 0)]
    [InlineData("""[{"sid":"A","hoTen":"An","gpa":3}]""", 1, 0)]
    [InlineData("""[{"sid":"","hoTen":"An","gpa":3}]""", 0, 1)]
    [InlineData("""[{"sid":"A","hoTen":"An","gpa":5}]""", 0, 1)]
    [InlineData("""[{"sid":"A","hoTen":"An","gpa":-1}]""", 0, 1)]
    [InlineData("""[{"sid":"A","hoTen":"","gpa":3}]""", 0, 1)]
    [InlineData("""[{"sid":"A","gpa":3}]""", 0, 1)]
    [InlineData("""[{"sid":"A","hoTen":"An","gpa":3},{"sid":"A","hoTen":"Dup","gpa":2}]""", 1, 1)]
    [InlineData("""[{"sid":"A","hoTen":"An","gpa":3},{"sid":"B","hoTen":"Bình","gpa":2}]""", 2, 0)]
    [InlineData("""[{"MSSV":"A","HoTen":"An","Gpa":3},{"sid":"B","hoTen":"   ","gpa":2}]""", 1, 1)]
    public void LoadSkipsBadRows(string json, int loaded, int skipped)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            var (svc, bad) = JsonStorage.Load(path);
            Assert.Equal(loaded, svc.Count);
            Assert.Equal(skipped, bad.Count);
        }
        finally { File.Delete(path); }
    }
}
