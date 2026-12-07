// Services/JsonStorage.cs
// Lưu/nạp dữ liệu dạng JSON: [{"sid": ..., "hoTen": ..., "gpa": ..., "major": ...}] (major không bắt buộc).
// File cũ ghi mã sinh viên dưới tên "mssv" vẫn nạp được; lần lưu sau sẽ ghi thành "sid".
// Khi nạp KHÔNG ghi thẳng vào các chỉ mục mà gọi StudentService.Insert cho từng
// dòng, để dữ liệu được kiểm tra và ba chỉ mục được dựng lại đồng bộ.
using System.Text.Json;
using System.Text.Json.Serialization;
using StudentIndex.Core;
namespace StudentIndex.Services;

/// <summary>Lưu / nạp danh sách sinh viên dạng JSON.</summary>
public static class JsonStorage
{
    // Một dòng trong file JSON. Các trường cho phép null để dòng hỏng không làm sập cả file.
    private record Row(string? Sid, string? HoTen, double Gpa, string? Major = null)
    {
        /// <summary>Tên trường cũ của mã sinh viên — chỉ dùng khi đọc file cũ, không bao giờ ghi ra.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Mssv { get; init; }
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // giữ dấu tiếng Việt
    };

    /// <summary>Ghi toàn bộ sinh viên ra file (theo thứ tự MSSV).</summary>
    public static void Save(StudentService service, string path)
    {
        var all = service.ListAll();
        var rows = new Row[all.Count];
        for (int i = 0; i < all.Count; i++) rows[i] = new Row(all[i].Sid, all[i].HoTen, all[i].Gpa, all[i].Major);
        File.WriteAllText(path, JsonSerializer.Serialize(rows, Options));
    }

    /// <summary>Nạp file, dựng lại 3 chỉ mục qua Insert. Dòng lỗi bị bỏ qua và báo trong Skipped.</summary>
    public static (StudentService Service, DynamicArray<string> Skipped) Load(string path)
    {
        var service = new StudentService();
        var skipped = new DynamicArray<string>();
        var rows = JsonSerializer.Deserialize<Row[]>(File.ReadAllText(path), Options) ?? [];
        for (int i = 0; i < rows.Length; i++)
        {
            try { service.Insert(rows[i].Sid ?? rows[i].Mssv ?? "", rows[i].HoTen ?? "", rows[i].Gpa, rows[i].Major); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                skipped.Add($"Dòng {i + 1}: {e.Message}");
            }
        }
        return (service, skipped);
    }
}
