// Services/JsonStorage.cs
// Lưu/nạp dữ liệu dạng JSON: [{"sid": ..., "hoTen": ..., "gpa": ...}]. Trường lạ (vd "major" ở file cũ) bị bỏ qua.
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
    internal record Row(string? Sid, string? HoTen, double Gpa)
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
    public static void Save(StudentService service, string path) => Write(Snapshot(service), path);

    /// <summary>
    /// Bản chụp dữ liệu hiện tại (theo thứ tự MSSV), tách khỏi các đối tượng Student đang dùng.
    /// Chụp nhanh (chỉ chép), còn phần ghi file chậm có thể chạy trên luồng khác bằng <see cref="Write"/>
    /// mà không sợ dữ liệu bị sửa giữa chừng.
    /// </summary>
    public static SaveData Snapshot(StudentService service)
    {
        var all = service.ListAll();
        var rows = new Row[all.Count];
        for (int i = 0; i < all.Count; i++) rows[i] = new Row(all[i].Sid, all[i].HoTen, all[i].Gpa);
        return new SaveData(rows);
    }

    /// <summary>
    /// Ghi bản chụp ra file. Ghi vào file tạm rồi mới thay file thật, nên nếu bị ngắt
    /// giữa chừng thì file cũ vẫn còn nguyên.
    /// </summary>
    public static void Write(SaveData snapshot, string path)
    {
        string tmp = path + ".tmp";
        using (var stream = File.Create(tmp)) JsonSerializer.Serialize(stream, snapshot.Rows, Options);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Dữ liệu đã chụp, chờ ghi ra file.</summary>
    public sealed class SaveData
    {
        internal Row[] Rows { get; }
        internal SaveData(Row[] rows) => Rows = rows;
        public int Count => Rows.Length;
    }

    /// <summary>Nạp file, dựng lại 3 chỉ mục qua Insert. Dòng lỗi bị bỏ qua và báo trong Skipped.</summary>
    public static (StudentService Service, DynamicArray<string> Skipped) Load(string path)
    {
        var service = new StudentService();
        var skipped = new DynamicArray<string>();
        var rows = JsonSerializer.Deserialize<Row[]>(File.ReadAllText(path), Options) ?? [];
        for (int i = 0; i < rows.Length; i++)
        {
            try { service.Insert(rows[i].Sid ?? rows[i].Mssv ?? "", rows[i].HoTen ?? "", rows[i].Gpa); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                skipped.Add($"Dòng {i + 1}: {e.Message}");
            }
        }
        return (service, skipped);
    }
}
