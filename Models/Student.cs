using System.Text.RegularExpressions;

namespace StudentIndex.Models;

// Đối tượng sinh viên. Được tạo MỘT lần, do bảng băm sở hữu; cây AVL và Trie
// chỉ giữ tham chiếu tới cùng đối tượng. MSSV bất biến; HoTen/Gpa chỉ được sửa
// qua StudentService.Update (internal set) để ba chỉ mục luôn đồng bộ.
public class Student
{
    public string Sid { get; }
    public string HoTen { get; internal set; }
    public double Gpa { get; internal set; }
    /// <summary>Lớp / ngành (vd "CS0002"). Không bắt buộc, không thuộc chỉ mục nào; "" nếu chưa có.</summary>
    public string Major { get; internal set; } = "";

    public Student(string sid, string hoTen, double gpa, string? major = null)
    {
        // Luôn đi qua Validate => không thể tồn tại Student không hợp lệ.
        (Sid, HoTen, Gpa) = Validate(sid, hoTen, gpa);
        Major = CleanMajor(major);
    }

    /// <summary>Chuẩn hóa lớp/ngành: bỏ khoảng trắng thừa, viết hoa. null -> "".</summary>
    public static string CleanMajor(string? major) =>
        string.IsNullOrWhiteSpace(major) ? "" : Regex.Replace(major.Trim(), @"\s+", " ").ToUpperInvariant();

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
