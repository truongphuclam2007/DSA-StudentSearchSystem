using StudentIndex.Core;
using StudentIndex.Models;
using StudentIndex.Services;

// Dữ liệu mẫu cố định dùng chung cho các test (giống seed_data.json).
public static class Seed
{
    public static readonly (string Id, string Name, double Gpa)[] Rows =
    [
        ("SV001", "Nguyễn Văn An", 3.45), ("SV002", "Trần Thị Bích", 3.80),
        ("SV003", "Lê Hoàng Anh", 2.95), ("SV004", "Phạm Minh Châu", 3.45),
        ("SV005", "Hoàng Đức Duy", 2.10), ("SV006", "Vũ Thị Hà", 3.92),
        ("SV007", "Đặng Quốc Huy", 1.85), ("SV008", "Bùi Thu Hương", 3.10),
        ("SV009", "Đỗ Gia Khánh", 2.75), ("SV010", "Ngô Thị Lan", 3.60),
        ("SV011", "Dương Văn Long", 2.40), ("SV012", "Lý Ngọc Mai", 3.25),
        ("SV013", "Nguyễn Thị Ngọc Anh", 4.00), ("SV014", "Trịnh Công Nam", 0.95),
        ("SV015", "Phan Thanh Phong", 2.95), ("SV016", "Hồ Bảo Quyên", 3.70),
        ("SV017", "Mai Xuân Sơn", 2.20), ("SV018", "Châu Minh Tâm", 3.10),
        ("SV019", "Tạ Quang Trung", 1.50), ("SV020", "Lâm Thảo Vy", 3.55),
    ];

    public static List<Student> Students() => Rows.Select(r => new Student(r.Id, r.Name, r.Gpa)).ToList();

    public static StudentService Service()
    {
        var s = new StudentService();
        foreach (var r in Rows) s.Insert(r.Id, r.Name, r.Gpa);
        return s;
    }

    public static OrderStatisticAvl Avl()
    {
        var t = new OrderStatisticAvl();
        foreach (var s in Students()) t.Insert(s);
        return t;
    }

    public static NameTrie Trie(out List<Student> students)
    {
        var t = new NameTrie();
        students = Students();
        foreach (var s in students) t.Insert(s);
        return t;
    }

    // Danh sách ngẫu nhiên có GPA hay trùng nhau (0.00..4.00 bước 0.25)
    public static List<Student> Random(int seed, int n)
    {
        var rnd = new Random(seed);
        return Enumerable.Range(0, n).Select(i => new Student($"R{i:0000}", $"Name{rnd.Next(50)}", rnd.Next(17) * 0.25)).ToList();
    }
}
