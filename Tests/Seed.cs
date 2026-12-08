using StudentIndex.Core;
using StudentIndex.Models;
using StudentIndex.Services;

// Dữ liệu mẫu cố định dùng chung cho các test (giống seed_data.json).
public static class Seed
{
    public static readonly (string Id, string Name, double Gpa)[] Rows =
    [
        ("DH250001", "Nguyễn Văn An", 3.45), ("DH250002", "Trần Thị Bích", 3.80),
        ("DH250003", "Lê Hoàng Anh", 2.95), ("DH250004", "Phạm Minh Châu", 3.45),
        ("DH250005", "Hoàng Đức Duy", 2.10), ("DH250006", "Vũ Thị Hà", 3.92),
        ("DH250007", "Đặng Quốc Huy", 1.85), ("DH250008", "Bùi Thu Hương", 3.10),
        ("DH250009", "Đỗ Gia Khánh", 2.75), ("DH250010", "Ngô Thị Lan", 3.60),
        ("DH250011", "Dương Văn Long", 2.40), ("DH250012", "Lý Ngọc Mai", 3.25),
        ("DH250013", "Nguyễn Thị Ngọc Anh", 4.00), ("DH250014", "Trịnh Công Nam", 0.95),
        ("DH250015", "Phan Thanh Phong", 2.95), ("DH250016", "Hồ Bảo Quyên", 3.70),
        ("DH250017", "Mai Xuân Sơn", 2.20), ("DH250018", "Châu Minh Tâm", 3.10),
        ("DH250019", "Tạ Quang Trung", 1.50), ("DH250020", "Lâm Thảo Vy", 3.55),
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

    // Thay cho InOrder()/GetRank() đã xóa khỏi code chính (ứng dụng không dùng).
    // Toàn bộ cây theo GPA tăng dần (trái - nút - phải).
    public static DynamicArray<Student> Ascending(OrderStatisticAvl t) => t.FindRange(double.MinValue, double.MaxValue);

    // Hạng của khóa = vị trí (đếm từ 1) trong danh sách GPA giảm dần; -1 nếu không có.
    public static int Rank(OrderStatisticAvl t, GpaKey key)
    {
        int i = 0;
        foreach (var s in t.InOrderDescending()) { i++; if (GpaKey.From(s).CompareTo(key) == 0) return i; }
        return -1;
    }

    // Hạng theo GPA của MSSV trong service (ListAll("gpa") = thứ tự hạng); -1 nếu không có.
    public static int Rank(StudentService svc, string mssv)
    {
        int i = 0;
        foreach (var s in svc.ListAll("gpa")) { i++; if (s.Mssv == mssv.Trim()) return i; }
        return -1;
    }
}
