using System.Diagnostics;
using StudentIndex.Core;
using StudentIndex.Models;
using StudentIndex.Services;

// Các tối ưu cho dữ liệu lớn: khóa tên dạng chuỗi, danh sách giữ sẵn thứ tự,
// tổng GPA cộng dồn. Mọi kết quả phải giống hệt cách tính cũ (chậm nhưng hiển nhiên đúng).
public class LargeDataTests
{
    private static readonly string[] Family = ["Nguyễn", "Trần", "Lê", "Phạm", "Đỗ", "Vũ", "Võ", "Đặng", "Bùi", "Hồ", "Ngô", "Dương", "Lý"];
    private static readonly string[] Middle = ["Văn", "Thị", "Hữu", "Đức", "Minh", "Ngọc", "Thanh", "", "Gia", "Quốc"];
    private static readonly string[] Given = ["An", "Ân", "Anh", "Ánh", "Bình", "Cường", "Dũng", "Đạt", "Em", "Hà", "Hạ", "Hải", "Long", "Lan", "Lân", "Tú", "Tư", "Từ", "Ý", "Yến", "Zoe", "an", "AN", "Ăn"];

    private static string RandomName(Random r)
    {
        string mid = Middle[r.Next(Middle.Length)];
        string name = mid.Length == 0
            ? $"{Family[r.Next(Family.Length)]} {Given[r.Next(Given.Length)]}"
            : $"{Family[r.Next(Family.Length)]} {mid} {Given[r.Next(Given.Length)]}";
        // Thỉnh thoảng dùng dạng Unicode tổ hợp (NFD) như một số bộ gõ
        return r.Next(5) == 0 ? name.Normalize(System.Text.NormalizationForm.FormD) : name;
    }

    // Cách so sánh tên CŨ (trước khi có khóa dạng chuỗi), viết lại từ các hàm công khai.
    private static int ReferenceCompareNames(string a, string b)
    {
        static (string Family, string Given) Split(string s)
        {
            int sp = s.LastIndexOf(' ');
            return sp < 0 ? ("", s) : (s[..sp], s[(sp + 1)..]);
        }
        var (restA, givenA) = Split(VietnameseText.Clean(a));
        var (restB, givenB) = Split(VietnameseText.Clean(b));
        int c = VietnameseText.CompareKeys(VietnameseText.MakeKey(givenA), VietnameseText.MakeKey(givenB));
        if (c != 0) return c;
        c = VietnameseText.CompareKeys(VietnameseText.MakeKey(restA), VietnameseText.MakeKey(restB));
        return c != 0 ? c : string.CompareOrdinal(a, b);
    }

    [Fact]
    public void NameKeyOrdersExactlyLikeTheOldComparison()
    {
        var r = new Random(7);
        var names = new string[400];
        for (int i = 0; i < names.Length; i++) names[i] = RandomName(r);
        names[0] = "Nguyễn Văn An"; names[1] = "Nguyen Van An"; names[2] = "An"; names[3] = "Ann ☃"; names[4] = "Lê  Anh";
        foreach (var a in names)
            foreach (var b in names)
                Assert.Equal(Math.Sign(ReferenceCompareNames(a, b)), Math.Sign(VietnameseText.CompareNames(a, b)));
    }

    [Fact]
    public void NameKeyHandlesNullLikeOrdinal()
    {
        Assert.True(VietnameseText.CompareNames(null, "") < 0);
        Assert.Equal(0, VietnameseText.CompareNames(null, null));
        Assert.True(VietnameseText.CompareNames("", "a") < 0);
    }

    private static void AssertListsMatchReference(StudentService s, Dictionary<string, (string Name, double Gpa)> model)
    {
        var byId = model.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        Assert.Equal(byId, s.ListAll("id").Select(x => x.Sid));

        var byName = model.OrderBy(kv => kv.Key, Comparer<string>.Create((x, y) =>
        {
            int c = ReferenceCompareNames(model[x].Name, model[y].Name);
            return c != 0 ? c : string.CompareOrdinal(x, y);
        })).Select(kv => kv.Key).ToArray();
        Assert.Equal(byName, s.ListAll("name").Select(x => x.Sid));

        // FindByGpa: khoảng rộng đi đường sắp đếm trên danh sách theo tên, khoảng hẹp đi cây AVL.
        foreach (var (lo, hi) in new[] { (0.0, 4.0), (2.0, 3.5), (3.99, 4.0), (1.234, 1.236), (-1.0, 9.0), (3.0, 2.0) })
        {
            var expected = byName.Where(k => model[k].Gpa >= Student.RoundGpa(lo) && model[k].Gpa <= Student.RoundGpa(hi))
                                 .OrderByDescending(k => model[k].Gpa).ToArray();   // OrderBy ổn định: giữ thứ tự tên
            Assert.Equal(expected, s.FindByGpa(low: lo, high: hi).Select(x => x.Sid));
        }
        if (model.Count > 0)
        {
            double g = model.First().Value.Gpa;
            Assert.Equal(byName.Where(k => model[k].Gpa == g), s.FindByGpa(gpa: g).Select(x => x.Sid));
        }

        Assert.Equal(model.Count, s.Count);
        double avg = model.Count == 0 ? 0 : model.Values.Sum(v => v.Gpa) / model.Count;
        Assert.Equal(avg, s.AverageGpa, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SortedListsStayCorrectAfterRandomEdits(int seed)
    {
        var r = new Random(seed);
        var s = new StudentService();
        var model = new Dictionary<string, (string Name, double Gpa)>();
        for (int i = 0; i < 300; i++)
        {
            string id = $"DH25{r.Next(10000):D4}";
            if (model.ContainsKey(id)) continue;
            var st = s.Insert(id, RandomName(r), r.Next(401) / 100.0);
            model[id] = (st.HoTen, st.Gpa);
        }
        AssertListsMatchReference(s, model);   // dựng hai danh sách lần đầu

        for (int step = 0; step < 400; step++)
        {
            var ids = model.Keys.ToArray();
            switch (r.Next(4))
            {
                case 0:
                    string id = $"DH25{r.Next(10000):D4}";
                    if (model.ContainsKey(id)) break;
                    var added = s.Insert(id, RandomName(r), r.Next(401) / 100.0);
                    model[id] = (added.HoTen, added.Gpa);
                    break;
                case 1 when ids.Length > 0:
                    string del = ids[r.Next(ids.Length)];
                    s.Delete(del);
                    model.Remove(del);
                    break;
                case 2 when ids.Length > 0:
                    string ren = ids[r.Next(ids.Length)];
                    var renamed = s.Update(ren, hoTen: RandomName(r));
                    model[ren] = (renamed.HoTen, renamed.Gpa);
                    break;
                case 3 when ids.Length > 0:
                    string up = ids[r.Next(ids.Length)];
                    var regraded = s.Update(up, gpa: r.Next(401) / 100.0);
                    model[up] = (regraded.HoTen, regraded.Gpa);
                    break;
            }
            if (step % 50 == 0) AssertListsMatchReference(s, model);   // danh sách được sửa từng phần tử
        }
        AssertListsMatchReference(s, model);
        Assert.True(s.GpaIndex.IsBalanced());
    }

    [Fact]
    public void AverageGpaHasNoRoundingDrift()
    {
        var s = new StudentService();
        for (int i = 0; i < 1000; i++) s.Insert($"DH25{i:D4}", "Lê Văn Tám", 0.1);
        for (int i = 0; i < 1000; i++) s.Update($"DH25{i:D4}", gpa: 0.2);
        for (int i = 0; i < 999; i++) s.Delete($"DH25{i:D4}");
        Assert.Equal(0.2, s.AverageGpa);
        s.Delete("DH250999");
        Assert.Equal(0, s.AverageGpa);
    }

    [Fact]
    public void PrepareSortedListsWhileEditingStaysConsistent()
    {
        var r = new Random(11);
        var s = new StudentService();
        var model = new Dictionary<string, (string Name, double Gpa)>();
        for (int i = 0; i < 20000; i++)
        {
            var st = s.Insert($"DH25{i:D5}", RandomName(r), r.Next(401) / 100.0);
            model[st.Sid] = (st.HoTen, st.Gpa);
        }
        var prepare = Task.Run(s.PrepareSortedLists);
        for (int i = 0; i < 200; i++)   // sửa song song trong lúc luồng nền đang sắp
        {
            string id = $"DH25{r.Next(20000):D5}";
            var st = s.Update(id, hoTen: RandomName(r), gpa: r.Next(401) / 100.0);
            model[id] = (st.HoTen, st.Gpa);
        }
        prepare.Wait();
        AssertListsMatchReference(s, model);
    }

    [Fact]
    public void ListAllIsFastAfterFirstCall()
    {
        var r = new Random(3);
        var s = new StudentService();
        for (int i = 0; i < 100_000; i++) s.Insert($"DH{i:D6}", RandomName(r), r.Next(401) / 100.0);
        s.PrepareSortedLists();
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            s.ListAll("name");
            s.ListAll("id");
            s.Insert($"X{i}", RandomName(r), 2.5);   // mỗi lần sửa chỉ chèn một phần tử, không sắp lại
        }
        Assert.True(sw.ElapsedMilliseconds < 3000, $"20 lượt ListAll + Insert mất {sw.ElapsedMilliseconds} ms");
    }
}
