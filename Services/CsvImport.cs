// Services/CsvImport.cs
// =============================================================================
// NHẬP DANH SÁCH SINH VIÊN TỪ FILE CSV — hai chế độ
// =============================================================================
//   Merge   (gộp)       : MSSV đã có -> cập nhật tên/GPA; MSSV mới -> thêm;
//                         sinh viên không có trong file -> giữ nguyên.
//   Replace (thay thế)  : danh sách mới = đúng các sinh viên hợp lệ trong file.
//
// Làm hai bước để không bao giờ để ba chỉ mục ở trạng thái sửa dở:
//   1. Parse: đọc CSV, dựng một StudentService TẠM qua Insert (kiểm tra hợp lệ,
//      phát hiện trùng MSSV trong file). Dòng lỗi bị bỏ qua và ghi lý do.
//   2. Apply: chỉ dùng dữ liệu ĐÃ hợp lệ ở bước 1, nên Insert/Update không thể lỗi.
//
// Chấp nhận file xuất từ Excel:
//   - Dấu phân cách ',' ';' hoặc tab (tự nhận ra), kể cả dòng "sep=;" ở đầu.
//   - Ô bọc "..." (có thể chứa dấu phân cách, xuống dòng, "" = một dấu ").
//   - GPA "3.45" hoặc "3,45".
//   - UTF-8 (có hoặc không BOM); nếu không phải UTF-8 thì đọc theo Windows-1258.
//   - Dòng tiêu đề tùy chọn: mssv / họ tên / gpa (có dấu hay không, thứ tự bất kỳ),
//     thêm cột lớp/ngành nếu có. Không có tiêu đề thì hiểu là cột 1 = MSSV,
//     cột 2 = họ tên, cột 3 = GPA, cột 4 (nếu có) = lớp/ngành.
//   - File KHÔNG có cột lớp/ngành thì lớp/ngành đang có được giữ nguyên.
// =============================================================================
using System.Globalization;
using System.Text;
using StudentIndex.Core;
using StudentIndex.Models;
namespace StudentIndex.Services;

/// <summary>Cách áp dữ liệu CSV vào danh sách hiện tại.</summary>
public enum ImportMode
{
    /// <summary>Thêm MSSV mới, cập nhật MSSV đã có, giữ nguyên phần còn lại.</summary>
    Merge,
    /// <summary>Thay toàn bộ danh sách bằng các sinh viên hợp lệ trong file.</summary>
    Replace,
}

/// <summary>Kết quả đọc file CSV (bước 1), chưa đụng tới danh sách hiện tại.</summary>
/// <param name="Incoming">Các sinh viên hợp lệ trong file (không trùng MSSV).</param>
/// <param name="Skipped">Lý do bỏ qua từng dòng lỗi, kèm số dòng trong file.</param>
/// <param name="HasMajor">File có cột lớp/ngành không (không có thì giữ lớp/ngành cũ).</param>
public record CsvParseResult(StudentService Incoming, DynamicArray<string> Skipped, bool HasMajor = false)
{
    /// <summary>Cho phép viết <c>var (incoming, skipped) = CsvImport.Parse(...)</c>.</summary>
    public void Deconstruct(out StudentService incoming, out DynamicArray<string> skipped) =>
        (incoming, skipped) = (Incoming, Skipped);
}

/// <summary>Kết quả sau khi áp vào danh sách (bước 2).</summary>
/// <param name="Service">Danh sách sau khi nhập (Merge: chính đối tượng cũ; Replace: đối tượng mới).</param>
public record CsvImportResult(
    StudentService Service, ImportMode Mode,
    int Added, int Updated, int Unchanged, int Removed,
    DynamicArray<string> Skipped);

/// <summary>Đọc CSV và nhập vào StudentService theo chế độ Merge hoặc Replace.</summary>
public static class CsvImport
{
    /// <summary>Đọc + áp trong một lần gọi.</summary>
    public static CsvImportResult Import(StudentService current, string csvText, ImportMode mode) =>
        Apply(current, Parse(csvText), mode);

    // ---------------------------------------------------------------- Bước 1

    /// <summary>
    /// Đọc nội dung CSV thành một StudentService tạm. Không ném lỗi vì dòng hỏng
    /// (chỉ ghi vào Skipped); ném ArgumentException nếu tiêu đề thiếu cột.
    /// </summary>
    public static CsvParseResult Parse(string csvText)
    {
        var incoming = new StudentService();
        var skipped = new DynamicArray<string>();
        var records = ReadRecords(csvText);
        if (records.Count == 0) return new CsvParseResult(incoming, skipped);

        // Mặc định không có tiêu đề: MSSV, họ tên, GPA, (lớp/ngành) theo thứ tự.
        int idCol = 0, nameCol = 1, gpaCol = 2, majorCol = 3, first = 0;
        bool hasMajor;
        if (TryReadHeader(records[0].Fields, out int hId, out int hName, out int hGpa, out int hMajor))
        {
            (idCol, nameCol, gpaCol, majorCol, first) = (hId, hName, hGpa, hMajor, 1);
            hasMajor = hMajor >= 0;
        }
        else
        {
            hasMajor = false; // không tiêu đề: có cột lớp/ngành nếu một dòng nào đó có ô thứ 4 không rỗng
            for (int i = 0; i < records.Count && !hasMajor; i++)
                hasMajor = records[i].Fields.Length > 3 && !string.IsNullOrWhiteSpace(records[i].Fields[3]);
        }
        int needed = Math.Max(idCol, Math.Max(nameCol, gpaCol)) + 1;

        for (int i = first; i < records.Count; i++)
        {
            var (line, f) = records[i];
            if (IsBlank(f)) continue; // dòng trống (thường ở cuối file) bỏ qua lặng lẽ
            try
            {
                if (f.Length < needed)
                    throw new ArgumentException($"Thiếu cột (có {f.Length}, cần {needed}).");
                string? major = hasMajor && majorCol < f.Length ? f[majorCol] : null;
                incoming.Insert(f[idCol], f[nameCol], ParseGpa(f[gpaCol]), major);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                skipped.Add($"Dòng {line}: {FirstLine(e.Message)}");
            }
        }
        return new CsvParseResult(incoming, skipped, hasMajor);
    }

    /// <summary>
    /// Giải mã bytes của file: UTF-8 (bỏ BOM) nếu hợp lệ, nếu không thì Windows-1258
    /// (mã hóa tiếng Việt mặc định khi Excel lưu "CSV" thường).
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        try
        {
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1258).GetString(bytes).Normalize(NormalizationForm.FormC);
        }
    }

    // ---------------------------------------------------------------- Bước 2

    /// <summary>
    /// Áp dữ liệu đã đọc vào danh sách hiện tại.
    /// Replace mà file không có dòng hợp lệ nào -> ArgumentException (tránh xóa sạch nhầm).
    /// </summary>
    public static CsvImportResult Apply(StudentService current, CsvParseResult parsed, ImportMode mode)
    {
        var incoming = parsed.Incoming;
        int added = 0, updated = 0, unchanged = 0, removed = 0;

        if (mode == ImportMode.Replace)
        {
            if (incoming.Count == 0)
                throw new ArgumentException("File không có dòng hợp lệ nào — không thay thế để tránh xóa hết danh sách.");
            foreach (var s in incoming.ListAll())
            {
                var old = current.FindById(s.Sid);
                if (old == null) { added++; continue; }
                if (!parsed.HasMajor) incoming.Update(s.Sid, major: old.Major); // file không có cột lớp/ngành: giữ lớp cũ
                if (SameData(old, s, parsed.HasMajor)) unchanged++;
                else updated++;
            }
            removed = current.Count - updated - unchanged; // ai có trong danh sách cũ mà không có trong file
            return new CsvImportResult(incoming, mode, added, updated, unchanged, removed, parsed.Skipped);
        }

        // Merge: mọi dòng ở đây đã hợp lệ và không trùng nhau => Insert/Update không thể ném lỗi.
        foreach (var s in incoming.ListAll())
        {
            var old = current.FindById(s.Sid);
            string? major = parsed.HasMajor ? s.Major : null; // null = giữ lớp/ngành đang có
            if (old == null) { current.Insert(s.Sid, s.HoTen, s.Gpa, major); added++; }
            else if (SameData(old, s, parsed.HasMajor)) unchanged++;
            else { current.Update(s.Sid, s.HoTen, s.Gpa, major); updated++; }
        }
        return new CsvImportResult(current, mode, added, updated, unchanged, removed, parsed.Skipped);
    }

    private static bool SameData(Student a, Student b, bool compareMajor) =>
        a.HoTen == b.HoTen && a.Gpa == b.Gpa && (!compareMajor || a.Major == b.Major);

    // ---------------------------------------------------------------- Đọc CSV

    /// <summary>Tách văn bản CSV thành các bản ghi, mỗi bản ghi nhớ số dòng bắt đầu.</summary>
    internal static DynamicArray<(int Line, string[] Fields)> ReadRecords(string text)
    {
        var records = new DynamicArray<(int, string[])>();
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];

        int pos = 0, line = 1;
        char sep;
        // Excel có thể ghi "sep=;" ở dòng đầu để báo dấu phân cách.
        if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4 && text[4] is not ('\r' or '\n'))
        {
            sep = text[4];
            pos = 5;
            while (pos < text.Length && text[pos] is not ('\r' or '\n')) pos++;
            pos = SkipNewline(text, pos, ref line);
        }
        else sep = DetectSeparator(text);

        var fields = new DynamicArray<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;
        int recordLine = line;

        while (pos < text.Length)
        {
            char c = text[pos];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (pos + 1 < text.Length && text[pos + 1] == '"') { cell.Append('"'); pos += 2; continue; } // "" -> "
                    inQuotes = false; pos++; continue;
                }
                if (c == '\n') line++;
                cell.Append(c); pos++;
            }
            else if (c == '"' && cell.Length == 0) { inQuotes = true; pos++; }
            else if (c == sep) { fields.Add(cell.ToString()); cell.Clear(); pos++; }
            else if (c is '\r' or '\n')
            {
                fields.Add(cell.ToString()); cell.Clear();
                records.Add((recordLine, fields.ToArray()));
                fields = new DynamicArray<string>();
                pos = SkipNewline(text, pos, ref line);
                recordLine = line;
            }
            else { cell.Append(c); pos++; }
        }
        // Bản ghi cuối không có xuống dòng
        if (cell.Length > 0 || fields.Count > 0 || inQuotes)
        {
            fields.Add(cell.ToString());
            records.Add((recordLine, fields.ToArray()));
        }
        return records;
    }

    // Bỏ qua "\r\n", "\r" hoặc "\n" và tăng số dòng.
    private static int SkipNewline(string text, int pos, ref int line)
    {
        if (pos < text.Length && text[pos] == '\r') pos++;
        if (pos < text.Length && text[pos] == '\n') pos++;
        line++;
        return pos;
    }

    /// <summary>Đếm ',', ';', tab ở dòng đầu (ngoài ngoặc kép); chọn ký tự nhiều nhất, hòa thì ','.</summary>
    private static char DetectSeparator(string text)
    {
        int comma = 0, semi = 0, tab = 0;
        bool inQuotes = false;
        foreach (char c in text)
        {
            if (c == '"') inQuotes = !inQuotes;
            else if (inQuotes) continue;
            else if (c is '\r' or '\n') break;
            else if (c == ',') comma++;
            else if (c == ';') semi++;
            else if (c == '\t') tab++;
        }
        if (semi > comma && semi >= tab) return ';';
        if (tab > comma && tab > semi) return '\t';
        return ',';
    }

    /// <summary>
    /// Dòng đầu là tiêu đề nếu có ít nhất một ô là tên cột đã biết. Khi đó phải có đủ
    /// MSSV, họ tên, GPA (lớp/ngành không bắt buộc, -1 nếu thiếu), nếu không ném ArgumentException.
    /// </summary>
    private static bool TryReadHeader(string[] cells, out int id, out int name, out int gpa, out int major)
    {
        id = name = gpa = major = -1;
        for (int i = 0; i < cells.Length; i++)
        {
            switch (HeaderKey(cells[i]))
            {
                case "id": if (id < 0) id = i; break;
                case "name": if (name < 0) name = i; break;
                case "gpa": if (gpa < 0) gpa = i; break;
                case "major": if (major < 0) major = i; break;
            }
        }
        if (id < 0 && name < 0 && gpa < 0) return false;
        if (id < 0 || name < 0 || gpa < 0)
        {
            var missing = new DynamicArray<string>();
            if (id < 0) missing.Add("MSSV");
            if (name < 0) missing.Add("Họ tên");
            if (gpa < 0) missing.Add("GPA");
            throw new ArgumentException($"Dòng tiêu đề thiếu cột: {string.Join(", ", missing.ToArray())}.");
        }
        return true;
    }

    // "Họ và tên" -> "hovaten" -> "name"; "Mã SV" -> "masv" -> "id" ...
    private static string? HeaderKey(string cell)
    {
        var sb = new StringBuilder();
        foreach (char c in VietnameseText.Fold(cell))
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString() switch
        {
            "sid" or "mssv" or "masv" or "masosinhvien" or "maso" or "id" or "studentid" => "id",
            "hoten" or "hovaten" or "ten" or "name" or "fullname" or "tensinhvien" => "name",
            "gpa" or "diem" or "diemtb" or "diemtrungbinh" => "gpa",
            "major" or "class" or "classmajor" or "lop" or "nganh" or "lopnganh" or "malop" or "khoa" => "major",
            _ => null,
        };
    }

    // Nhận "3.45" và "3,45"; ô trống hay chữ -> ArgumentException.
    private static double ParseGpa(string text)
    {
        var t = text.Trim();
        if (t.Length == 0) throw new ArgumentException("GPA rỗng.");
        if (double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return v;
        throw new ArgumentException($"GPA không phải là số: \"{t}\".");
    }

    private static bool IsBlank(string[] fields)
    {
        foreach (var f in fields) if (!string.IsNullOrWhiteSpace(f)) return false;
        return true;
    }

    // ArgumentException thêm " (Parameter 'x')" vào Message — chỉ giữ phần đầu cho dễ đọc.
    private static string FirstLine(string msg)
    {
        int i = msg.IndexOf(" (Parameter", StringComparison.Ordinal);
        return i >= 0 ? msg[..i] : msg;
    }
}
