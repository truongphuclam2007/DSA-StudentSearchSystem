using StudentIndex.Services;
namespace StudentIndex.UI;

// Giữ StudentService dùng chung; tự lưu vào dataPath sau mỗi thay đổi.
// Lần đầu (chưa có dataPath) thì nạp seed_data.json gốc — file gốc không bao giờ bị ghi đè.
public class AppState
{
    private readonly string dataPath;
    public StudentService Service { get; private set; }

    public AppState(string dataPath, string seedPath)
    {
        this.dataPath = dataPath;
        var path = File.Exists(dataPath) ? dataPath : seedPath;
        Service = File.Exists(path) ? JsonStorage.Load(path).Service : new StudentService();
    }

    /// <summary>Ghi toàn bộ sinh viên hiện tại ra file dữ liệu.</summary>
    public void Save() => JsonStorage.Save(Service, dataPath);

    /// <summary>
    /// Áp dữ liệu CSV đã đọc (CsvImport.Parse) theo chế độ Merge / Replace rồi lưu.
    /// Replace đổi sang StudentService mới, mọi tab trình duyệt dùng chung bản mới.
    /// </summary>
    public CsvImportResult ImportCsv(CsvParseResult parsed, ImportMode mode)
    {
        var result = CsvImport.Apply(Service, parsed, mode);
        Service = result.Service;
        Save();
        return result;
    }
}
