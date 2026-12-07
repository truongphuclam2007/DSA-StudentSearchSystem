using System.Text.RegularExpressions;
using StudentIndex.Core;

namespace StudentIndex.Models;

// Đối tượng sinh viên. Được tạo MỘT lần, do bảng băm sở hữu; cây AVL và Trie
// chỉ giữ tham chiếu tới cùng đối tượng. MSSV bất biến; HoTen/Gpa chỉ được sửa
// qua StudentService.Update (internal set) để ba chỉ mục luôn đồng bộ.
public class Student
{
    public string Sid { get; }
    public string HoTen
    {
        get => _hoTen;
        internal set => _hoTen = value;
    }
    public double Gpa { get; internal set; }

    private string _hoTen = "";
    private NameKeyCache? _nameKey;

    // Khóa kèm đúng cái tên đã dùng để tính nó. Một object bất biến nên đọc / ghi là nguyên tử:
    // luồng nền đang tính khóa cho tên CŨ mà tên vừa bị đổi thì lần đọc sau thấy tên không khớp
    // và tính lại, không bao giờ dùng nhầm khóa cũ.
    private sealed record NameKeyCache(string Name, string Key);

    /// <summary>
    /// Khóa sắp theo tên kiểu Việt Nam (VietnameseText.MakeNameKey), tính lười một lần rồi nhớ
    /// tới khi đổi tên. Sắp 1 triệu người cần ~20 triệu phép so sánh: tính lại khóa trong mỗi
    /// phép so sánh thì mất cả phút.
    /// </summary>
    internal string NameKey
    {
        get
        {
            string name = _hoTen;
            var c = _nameKey;
            if (c != null && ReferenceEquals(c.Name, name)) return c.Key;
            string key = VietnameseText.MakeNameKey(name);
            _nameKey = new NameKeyCache(name, key);
            return key;
        }
    }

    public Student(string sid, string hoTen, double gpa)
    {
        // Luôn đi qua Validate => không thể tồn tại Student không hợp lệ.
        (Sid, HoTen, Gpa) = Validate(sid, hoTen, gpa);
    }

    /// <summary>Chuẩn hóa và kiểm tra dữ liệu; ném ArgumentException nếu sai.</summary>
    public static (string Sid, string HoTen, double Gpa) Validate(string sid, string hoTen, double gpa)
    {
        if (string.IsNullOrWhiteSpace(sid))
            throw new ArgumentException("MSSV không được rỗng.", nameof(sid));
        if (string.IsNullOrWhiteSpace(hoTen))
            throw new ArgumentException("Họ tên không được rỗng.", nameof(hoTen));
        if (double.IsNaN(gpa) || gpa < 0 || gpa > 4)
            throw new ArgumentException("GPA phải nằm trong [0, 4].", nameof(gpa));
        // Chuẩn hóa: bỏ khoảng trắng đầu/cuối, gộp nhiều khoảng trắng giữa thành một.
        return (sid.Trim(), Regex.Replace(hoTen.Trim(), @"\s+", " "), RoundGpa(gpa));
    }

    /// <summary>Làm tròn 2 chữ số để so sánh double an toàn (3.1 vs 3.0999999).</summary>
    public static double RoundGpa(double gpa) => Math.Round(gpa, 2, MidpointRounding.AwayFromZero);

    public override string ToString() => $"{Sid} | {HoTen} | {Gpa:0.00}";
}
