using StudentIndex.Services;
namespace StudentIndex.UI;

// Giữ StudentService dùng chung; tự lưu vào dataPath sau mỗi thay đổi.
// Lần đầu (chưa có dataPath) thì nạp seed_data.json gốc — file gốc không bao giờ bị ghi đè.
public class AppState
{
    private readonly string dataPath;
    public StudentService Service { get; }

    public AppState(string dataPath, string seedPath)
    {
        this.dataPath = dataPath;
        var path = File.Exists(dataPath) ? dataPath : seedPath;
        Service = File.Exists(path) ? JsonStorage.Load(path).Service : new StudentService();
    }

    /// <summary>Ghi toàn bộ sinh viên hiện tại ra file dữ liệu.</summary>
    public void Save() => JsonStorage.Save(Service, dataPath);
}
