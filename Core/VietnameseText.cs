// Core/VietnameseText.cs
// =============================================================================
// XỬ LÝ TIẾNG VIỆT — chuẩn hóa để tìm kiếm và so sánh theo bảng chữ cái tiếng Việt
// =============================================================================
// 1) Unicode NFC: chữ "ễ" có thể được gõ thành 1 ký tự (dạng dựng sẵn) hoặc
//    "e" + dấu mũ + dấu ngã rời (dạng tổ hợp), tùy bộ gõ. Hai dạng nhìn giống
//    nhau nhưng khác mã => phải đưa về MỘT dạng (NFC) trước khi so sánh.
//
// 2) Fold (bỏ dấu): "Nguyễn Đức" -> "nguyen duc". Dùng làm khóa của Trie để
//    gõ có dấu hay không dấu đều ra kết quả.
//
// 3) So sánh theo bảng chữ cái tiếng Việt:
//      a ă â b c d đ e ê g h i k l m n o ô ơ p q r s t u ư v x y
//    So mã Unicode (Ordinal) sẽ xếp "Đ", "Á", "Ư"... SAU chữ "z" => sai.
//    Ở đây mỗi chữ được tách thành (chữ cái gốc, thanh điệu):
//      - So chữ cái trước theo bảng trên ("Dũng" < "Đạt" < "Em").
//      - Chữ cái giống hệt thì mới so thanh: ngang < huyền < hỏi < ngã < sắc < nặng.
//
// 4) Sắp theo TÊN: người Việt sắp theo tên (từ cuối) rồi mới tới họ và tên đệm.
// =============================================================================
using System.Globalization;
using System.Text;
namespace StudentIndex.Core;

public static class VietnameseText
{
    // Bảng chữ cái tiếng Việt (thêm f, j, w, z cho tên nước ngoài), đã chữ thường.
    private const string Alphabet = "aăâbcdđeêfghijklmnoôơpqrstuưvwxyz";

    /// <summary>NFC + chữ thường + bỏ khoảng trắng đầu/cuối + gộp khoảng trắng. Giữ dấu.</summary>
    public static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return CollapseLower(s.Normalize(NormalizationForm.FormC), keepMarks: true);
    }

    /// <summary>Như <see cref="Clean"/> nhưng BỎ DẤU và đổi đ -> d: "Nguyễn Đức" -> "nguyen duc".</summary>
    public static string Fold(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        // Tách mỗi chữ thành chữ gốc + các dấu rời (NFD), rồi bỏ các dấu rời đó.
        return CollapseLower(s.Normalize(NormalizationForm.FormD), keepMarks: false);
    }

    private static string CollapseLower(string s, bool keepMarks)
    {
        var buf = new char[s.Length];
        int n = 0;
        bool pendingSpace = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { pendingSpace = n > 0; continue; }
            if (!keepMarks)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (c == 'đ' || c == 'Đ') c = 'd';
            }
            if (pendingSpace) { buf[n++] = ' '; pendingSpace = false; }
            buf[n++] = char.ToLowerInvariant(c);
        }
        return new string(buf, 0, n);
    }

    /// <summary>
    /// So sánh hai chuỗi theo bảng chữ cái tiếng Việt: chữ cái trước, thanh điệu sau,
    /// cuối cùng mới tới hoa/thường. O(L).
    /// </summary>
    public static int Compare(string? a, string? b) => CompareKeys(MakeKey(a), MakeKey(b));

    /// <summary>
    /// Khóa so sánh tính sẵn của một chuỗi. Dùng khi cùng một chuỗi phải so sánh nhiều lần
    /// (vd. sắp xếp): tính khóa O(L) một lần, sau đó mỗi phép so sánh chỉ là so hai dãy số.
    /// </summary>
    public sealed class Key
    {
        internal readonly int[] Letters, Tones;
        internal readonly string? Text;   // chuỗi gốc (có thể null) để phân xử cuối cùng, như Compare
        internal Key(int[] letters, int[] tones, string? text) => (Letters, Tones, Text) = (letters, tones, text);
    }

    /// <summary>Tính khóa so sánh cho <paramref name="s"/>. O(L).</summary>
    public static Key MakeKey(string? s)
    {
        var (letters, tones) = SortKey(s ?? "");
        return new Key(letters, tones, s);
    }

    /// <summary>So sánh hai khóa — cho đúng kết quả như <see cref="Compare"/> trên hai chuỗi gốc.</summary>
    public static int CompareKeys(Key x, Key y)
    {
        int c = CompareArrays(x.Letters, y.Letters);
        if (c != 0) return c;
        c = CompareArrays(x.Tones, y.Tones);
        return c != 0 ? c : string.CompareOrdinal(x.Text, y.Text);
    }

    /// <summary>
    /// So sánh họ tên kiểu Việt Nam: TÊN (từ cuối) trước, rồi tới họ + tên đệm.
    /// "Vũ An" &lt; "Đỗ Bình";  "Lê Anh" &lt; "Nguyễn Anh".
    /// </summary>
    public static int CompareNames(string? a, string? b) => string.CompareOrdinal(MakeNameKey(a), MakeNameKey(b));

    private const char EndOfPart = (char)1;

    /// <summary>
    /// Khóa so sánh họ tên, tính O(L) một lần: so <c>string.CompareOrdinal</c> hai khóa cho
    /// cùng kết quả (cùng dấu) với <see cref="CompareNames"/> trên hai tên gốc. Khi sắp n người,
    /// mỗi phép so sánh chỉ còn là MỘT lần so hai chuỗi thay vì chuẩn hóa lại hai tên.
    /// </summary>
    /// <remarks>
    /// Các dãy cần so lần lượt (chữ cái, thanh, chuỗi của TÊN; rồi của họ + đệm; cuối cùng
    /// chuỗi gốc) được nối thành một chuỗi:
    ///   - mỗi số được mã hóa thành ký tự sao cho số nhỏ hơn => ký tự nhỏ hơn;
    ///   - sau mỗi dãy là ký tự kết thúc (char)1, nhỏ hơn mọi mã, nên dãy ngắn là tiền tố
    ///     của dãy dài vẫn đứng trước — đúng như so sánh từng dãy riêng.
    /// </remarks>
    public static string MakeNameKey(string? name)
    {
        var (rest, given) = SplitGivenName(Clean(name));
        var (givenLetters, givenTones) = SortKey(given);
        var (restLetters, restTones) = SortKey(rest);
        var sb = new StringBuilder(2 * (given.Length + rest.Length) + (name?.Length ?? 0) + 6);
        // Đúng thứ tự phân xử của CompareKeys(tên) rồi CompareKeys(họ + đệm): chữ cái, thanh, chuỗi.
        AppendPart(sb, givenLetters);
        AppendPart(sb, givenTones);
        sb.Append(given).Append(EndOfPart);   // họ tên đã qua Clean/Validate: không có ký tự điều khiển
        AppendPart(sb, restLetters);
        AppendPart(sb, restTones);
        sb.Append(rest).Append(EndOfPart);
        // Phân xử cuối bằng chuỗi gốc (như CompareOrdinal(a, b)); null đứng trước mọi chuỗi.
        if (name != null) sb.Append(EndOfPart).Append(name);
        return sb.ToString();
    }

    // Mã hóa giữ thứ tự: hạng < 1000 -> 1 ký tự (2..1001); ký tự lạ (hạng 1000 + c) -> 2 ký tự
    // bắt đầu bằng 0x80xx, lớn hơn mọi mã 1 ký tự. Không mã nào là tiền tố của mã khác.
    private static void AppendPart(StringBuilder sb, int[] values)
    {
        foreach (int v in values)
        {
            if (v < 1000) sb.Append((char)(v + 2));
            else
            {
                int c = v - 1000;
                sb.Append((char)(0x8000 + (c >> 8))).Append((char)(2 + (c & 0xFF)));
            }
        }
        sb.Append(EndOfPart);
    }

    // "nguyễn văn an" -> ("nguyễn văn", "an")
    private static (string FamilyAndMiddle, string Given) SplitGivenName(string name)
    {
        int sp = -1;
        for (int i = name.Length - 1; i >= 0; i--) if (name[i] == ' ') { sp = i; break; }
        return sp < 0 ? ("", name) : (name.Substring(0, sp), name.Substring(sp + 1));
    }

    // Khóa sắp xếp: mỗi chữ -> (hạng chữ cái, thanh điệu).
    private static (int[] Letters, int[] Tones) SortKey(string s)
    {
        string d = s.Normalize(NormalizationForm.FormD);
        var letters = new int[d.Length];
        var tones = new int[d.Length];
        int n = 0;
        for (int i = 0; i < d.Length; i++)
        {
            char c = char.ToLowerInvariant(d[i]);   // 'Đ' -> 'đ' (đ không tách dấu trong NFD)
            int tone = 0;
            // Gom các dấu rời đứng sau chữ gốc: dấu mũ/trăng/móc đổi CHỮ CÁI, còn lại là THANH.
            while (i + 1 < d.Length && CharUnicodeInfo.GetUnicodeCategory(d[i + 1]) == UnicodeCategory.NonSpacingMark)
            {
                char m = d[++i];
                switch (m)
                {
                    case '̆': if (c == 'a') c = 'ă'; break;                 // dấu trăng
                    case '̂': c = c switch { 'a' => 'â', 'e' => 'ê', 'o' => 'ô', _ => c }; break; // dấu mũ
                    case '̛': c = c switch { 'o' => 'ơ', 'u' => 'ư', _ => c }; break;              // dấu móc
                    case '̀': tone = 1; break;   // huyền
                    case '̉': tone = 2; break;   // hỏi
                    case '̃': tone = 3; break;   // ngã
                    case '́': tone = 4; break;   // sắc
                    case '̣': tone = 5; break;   // nặng
                }
            }
            letters[n] = Rank(c);
            tones[n] = tone;
            n++;
        }
        return (Trim(letters, n), Trim(tones, n));
    }

    // Hạng của một ký tự: khoảng trắng < chữ số < chữ cái tiếng Việt < ký tự khác.
    private static int Rank(char c)
    {
        if (c == ' ') return 0;
        if (c >= '0' && c <= '9') return 1 + (c - '0');
        int idx = Alphabet.IndexOf(c);
        return idx >= 0 ? 100 + idx : 1000 + c;
    }

    private static int[] Trim(int[] a, int n)
    {
        if (a.Length == n) return a;
        var r = new int[n];
        for (int i = 0; i < n; i++) r[i] = a[i];
        return r;
    }

    // So sánh từ điển hai dãy số; dãy là tiền tố của dãy kia thì dãy ngắn đứng trước.
    private static int CompareArrays(int[] x, int[] y)
    {
        int len = x.Length < y.Length ? x.Length : y.Length;
        for (int i = 0; i < len; i++)
            if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
        return x.Length.CompareTo(y.Length);
    }
}
