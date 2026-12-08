using System.Text;
using StudentIndex.Services;

public class CsvImportTests
{
    private static (string, string, double)[] Data(StudentService s) =>
        s.ListAll().Select(x => (x.Mssv, x.HoTen, x.Gpa)).ToArray();

    // Ba chỉ mục phải khớp nhau sau khi nhập: mọi sinh viên tìm được qua MSSV, GPA và tên.
    private static void AssertIndexesInSync(StudentService s)
    {
        var all = s.ListAll("gpa");
        Assert.Equal(s.Count, all.Count);
        Assert.Equal(s.Count, s.CountByGpa());
        for (int i = 0; i < all.Count; i++)
        {
            var st = all[i];
            Assert.Same(st, s.FindById(st.Mssv));
            Assert.Same(st, s.SelectKth(i + 1));
            Assert.Contains(st, s.FindByGpa(gpa: st.Gpa));
            Assert.Contains(st, s.SuggestNames(st.HoTen, int.MaxValue));
        }
    }

    // ---- Đọc CSV: các định dạng thường gặp ----
    [Theory]
    [InlineData("mssv,hoTen,gpa\nA,An,3.5\nB,Bình,2")]                         // có tiêu đề, dấu phẩy
    [InlineData("A,An,3.5\nB,Bình,2\n")]                                       // không tiêu đề, xuống dòng cuối
    [InlineData("A,An,3.5\r\nB,Bình,2\r\n\r\n")]                               // CRLF + dòng trống
    [InlineData("MSSV;Họ và tên;GPA\nA;An;3,5\nB;Bình;2")]                     // Excel tiếng Việt: ; và 3,5
    [InlineData("sep=;\nA;An;3,5\nB;Bình;2")]                                  // dòng sep= của Excel
    [InlineData("gpa\tten\tma sv\n3.5\tAn\tA\n2\tBình\tB")]                    // tab, cột đảo thứ tự
    [InlineData("﻿Mã số sinh viên,Tên,Điểm\nA,An,3.5\nB,Bình,2")]       // BOM + tiêu đề có dấu
    [InlineData("A,\"An\",\"3,5\"\n\"B\",\"Bình\",2")]                        // ô bọc ngoặc kép
    [InlineData("  A , An ,3.5\nB,  Bình  ,2")]                               // khoảng trắng thừa
    public void ParsesCommonFormats(string csv)
    {
        var (incoming, skipped, _) = CsvImport.Parse(csv);
        Assert.Empty(skipped);
        Assert.Equal([("A", "An", 3.5), ("B", "Bình", 2.0)], Data(incoming));
    }

    [Fact]
    public void QuotedFieldsKeepSeparatorsAndQuotes()
    {
        var (incoming, skipped, _) = CsvImport.Parse("A,\"Nguyễn, \"\"Tí\"\" Văn\",3\nB,\"Hai\ndòng\",2");
        Assert.Empty(skipped);
        Assert.Equal("Nguyễn, \"Tí\" Văn", incoming.FindById("A")!.HoTen);
        Assert.Equal("Hai dòng", incoming.FindById("B")!.HoTen); // xuống dòng trong tên bị gộp thành khoảng trắng
    }

    // ---- Dòng lỗi bị bỏ qua, báo đúng số dòng ----
    [Fact]
    public void BadRowsAreSkippedWithLineNumbers()
    {
        var csv = string.Join("\n",
            "mssv,hoTen,gpa", // dòng 1
            "A,An,3",         // 2 ok
            ",Không mã,3",    // 3 MSSV rỗng
            "C,,3",           // 4 tên rỗng
            "D,Dũng,5",       // 5 GPA > 4
            "E,Em,abc",       // 6 GPA chữ
            "F,Phong,",       // 7 GPA rỗng
            "G,Giang",        // 8 thiếu cột
            "",               // 9 dòng trống: bỏ qua lặng lẽ
            "A,Trùng,2",      // 10 trùng MSSV trong file
            "H,\"Hà\nNội\",1",// 11-12 ô nhiều dòng: ok
            "I,Ích,-1");      // 13 GPA < 0
        var (incoming, skipped, _) = CsvImport.Parse(csv);
        Assert.Equal(["A", "H"], incoming.ListAll().Select(s => s.Mssv));
        Assert.Equal(["3", "4", "5", "6", "7", "8", "10", "13"],
            skipped.Select(m => m.Split(':')[0].Replace("Dòng ", "")));
        Assert.DoesNotContain(skipped, m => m.Contains("(Parameter"));
    }

    [Theory]
    [InlineData("mssv,gpa\nA,3")]
    [InlineData("hoTen,gpa\nAn,3")]
    [InlineData("mssv,hoTen\nA,An")]
    public void HeaderMissingColumnThrows(string csv) =>
        Assert.Throws<ArgumentException>(() => CsvImport.Parse(csv));

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("mssv,hoTen,gpa")]
    [InlineData("mssv,hoTen,gpa\n,,\n")]
    public void EmptyFilesGiveNoRows(string csv)
    {
        var (incoming, skipped, _) = CsvImport.Parse(csv);
        Assert.Equal(0, incoming.Count);
        Assert.Empty(skipped);
    }

    // ---- Giải mã bytes ----
    [Fact]
    public void DecodesUtf8WithAndWithoutBom()
    {
        const string text = "A,Nguyễn Thị Ánh,3";
        Assert.Equal(text, CsvImport.Decode(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(text, CsvImport.Decode([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)]));
    }

    [Fact]
    public void FallsBackToWindows1258()
    {
        // Windows-1258 ghi dấu thanh thành ký tự riêng: "ầ" = â (0xE2) + dấu huyền (0xCC).
        // "A,Trần Văn Đức,3" — không phải UTF-8 hợp lệ.
        byte[] bytes = [(byte)'A', (byte)',', (byte)'T', (byte)'r', 0xE2, 0xCC, (byte)'n', (byte)' ',
                        (byte)'V', 0xE3, (byte)'n', (byte)' ', 0xD0, 0xFD, 0xEC, (byte)'c', (byte)',', (byte)'3'];
        Assert.Equal("A,Trần Văn Đức,3", CsvImport.Decode(bytes)); // đã ghép lại thành dạng NFC
    }

    // ---- Gộp ----
    [Fact]
    public void MergeAddsUpdatesAndKeepsOthers()
    {
        var svc = Seed.Service(); // DH250001..DH250020
        var csv = "mssv,hoTen,gpa\n" +
                  "DH250001,Nguyễn Văn An,3.45\n" +   // giống hệt -> giữ nguyên
                  "DH250002,Trần Thị Bích,1.00\n" +   // đổi GPA
                  "DH250003,Lê Hoàng Ánh,2.95\n" +    // đổi tên
                  "DH250100,Người Mới,3.33\n" +       // thêm
                  "DH250101,Lỗi,9";                    // bỏ qua
        var r = CsvImport.Import(svc, csv, ImportMode.Merge);

        Assert.Same(svc, r.Service);
        Assert.Equal((1, 2, 1, 0, 1), (r.Added, r.Updated, r.Unchanged, r.Removed, r.Skipped.Count));
        Assert.Equal(21, svc.Count);
        Assert.Equal(1.00, svc.FindById("DH250002")!.Gpa);
        Assert.Equal("Lê Hoàng Ánh", svc.FindById("DH250003")!.HoTen);
        Assert.Equal("Người Mới", svc.FindById("DH250100")!.HoTen);
        Assert.Equal("Lâm Thảo Vy", svc.FindById("DH250020")!.HoTen); // không có trong file -> giữ
        Assert.Null(svc.FindById("DH250101"));
        Assert.DoesNotContain(svc.SuggestNames("le hoang", 100), s => s.HoTen == "Lê Hoàng Anh"); // tên cũ đã ra khỏi Trie
        AssertIndexesInSync(svc);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void MergeMatchesDictionaryModel(int seed)
    {
        var rnd = new Random(seed);
        var svc = new StudentService();
        var model = new Dictionary<string, (string, double)>();
        foreach (var s in Seed.Random(seed, 200)) { svc.Insert(s.Mssv, s.HoTen, s.Gpa); model[s.Mssv] = (s.HoTen, s.Gpa); }

        var csv = new StringBuilder("mssv;hoTen;gpa\n");
        var seen = new HashSet<string>();
        for (int i = 0; i < 300; i++)
        {
            var id = $"R{rnd.Next(400):0000}";
            var name = $"Tên {rnd.Next(30)}";
            var gpa = rnd.Next(17) * 0.25;
            csv.Append($"{id};{name};{gpa.ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')}\n");
            if (seen.Add(id)) model[id] = (name, gpa); // dòng trùng MSSV sau bị bỏ qua
        }

        var r = CsvImport.Import(svc, csv.ToString(), ImportMode.Merge);
        Assert.Equal(300 - seen.Count, r.Skipped.Count);
        Assert.Equal(model.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => (kv.Key, kv.Value.Item1, kv.Value.Item2)), Data(svc));
        AssertIndexesInSync(svc);
    }

    // ---- Thay thế ----
    [Fact]
    public void ReplaceSwapsListAndLeavesOldUntouched()
    {
        var svc = Seed.Service();
        var before = Data(svc);
        var csv = "DH250001,Nguyễn Văn An,3.45\nDH250002,Trần Thị Bích,1\nDH250100,Người Mới,3\nDH250101,Lỗi,9";
        var r = CsvImport.Import(svc, csv, ImportMode.Replace);

        Assert.NotSame(svc, r.Service);
        Assert.Equal(before, Data(svc)); // danh sách cũ không bị sửa (để có thể xem trước rồi hủy)
        Assert.Equal([("DH250001", "Nguyễn Văn An", 3.45), ("DH250002", "Trần Thị Bích", 1.0), ("DH250100", "Người Mới", 3.0)], Data(r.Service));
        Assert.Equal((1, 1, 1, 18, 1), (r.Added, r.Updated, r.Unchanged, r.Removed, r.Skipped.Count));
        AssertIndexesInSync(r.Service);
    }

    [Theory]
    [InlineData("")]
    [InlineData("mssv,hoTen,gpa\n")]
    [InlineData("A,An,7\nB,,3")]
    public void ReplaceWithNoValidRowsIsRefused(string csv)
    {
        var svc = Seed.Service();
        Assert.Throws<ArgumentException>(() => CsvImport.Import(svc, csv, ImportMode.Replace));
        Assert.Equal(20, svc.Count);
    }

    // ---- Lớp / ngành (không bắt buộc) ----
    [Theory]
    [InlineData("mssv,hoTen,gpa,lop\nA,An,3.5,cs0002\nB,Bình,2,\n")]   // có tiêu đề, ô trống
    [InlineData("MSSV;Họ tên;Ngành;GPA\nA;An;CS0002;3,5\nB;Bình;;2")]  // cột ở giữa
    [InlineData("A,An,3.5, cs0002 \nB,Bình,2")]                         // không tiêu đề, cột 4
    public void ReadsOptionalMajor(string csv)
    {
        var p = CsvImport.Parse(csv);
        Assert.True(p.HasMajor);
        Assert.Equal("CS0002", p.Incoming.FindById("A")!.Major); // chuẩn hóa: bỏ khoảng trắng thừa, viết hoa
        Assert.Equal("", p.Incoming.FindById("B")!.Major);
    }

    [Fact]
    public void FileWithoutMajorKeepsExistingMajors()
    {
        var svc = new StudentService();
        svc.Insert("A", "An", 3, "CS0002");
        svc.Insert("B", "Bình", 2, "BA0001");
        var csv = "A,An,3.9\nB,Bình,2\nC,Chi,1";

        var merged = CsvImport.Import(svc, csv, ImportMode.Merge);
        Assert.Equal((1, 1, 1), (merged.Added, merged.Updated, merged.Unchanged)); // B giữ nguyên dù file không có lớp
        Assert.Equal("CS0002", svc.FindById("A")!.Major);
        Assert.Equal("BA0001", svc.FindById("B")!.Major);

        var replaced = CsvImport.Import(svc, csv, ImportMode.Replace);
        Assert.Equal("CS0002", replaced.Service.FindById("A")!.Major);
        Assert.Equal("BA0001", replaced.Service.FindById("B")!.Major);
        Assert.Equal("", replaced.Service.FindById("C")!.Major);
    }

    [Fact]
    public void FileWithMajorUpdatesMajor()
    {
        var svc = new StudentService();
        svc.Insert("A", "An", 3, "CS0002");
        var r = CsvImport.Import(svc, "mssv,hoTen,gpa,major\nA,An,3,DS0001", ImportMode.Merge);
        Assert.Equal(1, r.Updated);
        Assert.Equal("DS0001", svc.FindById("A")!.Major);
    }

    [Fact]
    public void MergeWithNoValidRowsChangesNothing()
    {
        var svc = Seed.Service();
        var before = Data(svc);
        var r = CsvImport.Import(svc, "A,An,7", ImportMode.Merge);
        Assert.Equal((0, 0, 0, 1), (r.Added, r.Updated, r.Unchanged, r.Skipped.Count));
        Assert.Equal(before, Data(svc));
    }
}
