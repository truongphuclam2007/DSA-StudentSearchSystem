using StudentIndex.Services;
namespace StudentIndex.UI;

// Giữ StudentService dùng chung; tự lưu vào dataPath sau mỗi thay đổi.
// Lần đầu (chưa có dataPath) thì nạp seed_data.json gốc — file gốc không bao giờ bị ghi đè.
public class AppState
{
    private readonly string dataPath;
    public StudentService Service { get; private set; }

    // Lưu chạy nền: với 1 triệu sinh viên, ghi file mất vài giây, không được bắt trang chờ.
    private readonly object saveLock = new();
    private bool saveRequested;   // có thay đổi chưa ghi
    private bool writerRunning;

    public AppState(string dataPath, string seedPath)
    {
        this.dataPath = dataPath;
        var path = File.Exists(dataPath) ? dataPath : seedPath;
        Service = File.Exists(path) ? JsonStorage.Load(path).Service : new StudentService();
        Prepare(Service);
    }

    // Dựng sẵn các danh sách đã sắp trên luồng nền (trang vẫn dùng được trong lúc đó).
    private static void Prepare(StudentService service) => _ = Task.Run(service.PrepareSortedLists);

    /// <summary>
    /// Lưu toàn bộ sinh viên hiện tại, chạy nền (trả về ngay). Nhiều lần lưu liên tiếp trong
    /// lúc đang ghi được gộp lại: ghi xong lần này thì chụp và ghi bản mới nhất một lần nữa.
    /// </summary>
    public void Save()
    {
        lock (saveLock)
        {
            saveRequested = true;
            if (writerRunning) return;   // luồng ghi đang chạy sẽ ghi thêm lần nữa
            writerRunning = true;
        }
        _ = Task.Run(WriteLoop);
    }

    private void WriteLoop()
    {
        while (true)
        {
            lock (saveLock)
            {
                if (!saveRequested) { writerRunning = false; return; }
                saveRequested = false;
            }
            try { JsonStorage.Write(JsonStorage.Snapshot(Service), dataPath); }
            catch (Exception e) { Console.Error.WriteLine($"Không lưu được {dataPath}: {e.Message}"); }
        }
    }

    /// <summary>
    /// Áp dữ liệu CSV đã đọc (CsvImport.Parse) theo chế độ Merge / Replace rồi lưu.
    /// Replace đổi sang StudentService mới, mọi tab trình duyệt dùng chung bản mới.
    /// </summary>
    public CsvImportResult ImportCsv(CsvParseResult parsed, ImportMode mode)
    {
        var result = CsvImport.Apply(Service, parsed, mode);
        if (result.Service != Service) Prepare(result.Service);
        Service = result.Service;
        Save();
        return result;
    }
}
