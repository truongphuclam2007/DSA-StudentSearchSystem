// Services/JsonStorage.cs
// Lưu/nạp dữ liệu dạng JSON: [{"mssv": ..., "hoTen": ..., "gpa": ...}].
// Khi nạp KHÔNG ghi thẳng vào các chỉ mục mà gọi StudentService.Insert cho từng
// dòng, để dữ liệu được kiểm tra và ba chỉ mục được dựng lại đồng bộ.
using System.Text.Json;
using StudentIndex.Models;
namespace StudentIndex.Services;

/// <summary>Lưu / nạp danh sách sinh viên dạng JSON.</summary>
public static class JsonStorage
{
    // Một dòng trong file JSON. Các trường cho phép null để dòng hỏng không làm sập cả file.
    private record Row(string? Mssv, string? HoTen, double Gpa);

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // giữ dấu tiếng Việt
    };

    /// <summary>Ghi toàn bộ sinh viên ra file.</summary>
    public static void Save(StudentService service, string path)
    {
        var rows = service.ListAll().Select(s => new Row(s.Mssv, s.HoTen, s.Gpa));
        File.WriteAllText(path, JsonSerializer.Serialize(rows, Options));
    }

    /// <summary>Nạp file, dựng lại 3 chỉ mục qua Insert. Dòng lỗi bị bỏ qua và báo trong Skipped.</summary>
    public static (StudentService Service, List<string> Skipped) Load(string path)
    {
        var service = new StudentService();
        var skipped = new List<string>();
        var rows = JsonSerializer.Deserialize<List<Row>>(File.ReadAllText(path), Options) ?? [];
        for (int i = 0; i < rows.Count; i++)
        {
            try { service.Insert(rows[i].Mssv ?? "", rows[i].HoTen ?? "", rows[i].Gpa); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                skipped.Add($"Dòng {i + 1}: {e.Message}");
            }
        }
        return (service, skipped);
    }
}
