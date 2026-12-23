using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Application.Common;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-003 NFR-f15-import-giao-an-claude-001: đọc file như văn bản UTF-8, lấy nội dung thẻ
/// &lt;script type="application/json" id="plan"&gt; đầu tiên bằng tìm chuỗi (không parse HTML, không chạy script, không tải tài nguyên nào ghi
/// trong file) rồi System.Text.Json → <see cref="ClaudePlanFile"/>; trường lạ bỏ qua.
/// </summary>
public static class ClaudePlanReader
{
    public const long MaxBytes = 5 * 1024 * 1024; // @BR-f15-import-giao-an-claude-002

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Thẻ mở dài hơn mức này bị bỏ qua (thẻ thật &lt;script type="application/json" id="plan"&gt; chỉ vài chục ký tự).</summary>
    private const int MaxTagLength = 4 * 1024;
    private static readonly Regex OpeningTag = new(@"<script\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex PlanId = new(@"(?<![\w-])id\s*=\s*[""']plan[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex JsonType = new(@"(?<![\w-])type\s*=\s*[""']application/json[""']", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        MatchTimeout);
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        MaxDepth = 64,
    };

    public static Result<ClaudePlanFile> Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        // @BR-f15-import-giao-an-claude-002
        if (content.Length > MaxBytes)
            return PlanImportErrors.FileTooLarge;

        // @BR-f15-import-giao-an-claude-001: không phải văn bản UTF-8 (.xlsx, .pdf…) / không có khối / JSON hỏng / không có phase → từ chối
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return PlanImportErrors.FileInvalid;
        }

        if (PlanJson(text) is not { } json)
            return PlanImportErrors.FileInvalid;

        ClaudePlanFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ClaudePlanFile>(json, Options);
        }
        catch (JsonException)
        {
            return PlanImportErrors.FileInvalid;
        }

        if (file?.Phases is not { Count: > 0 } phases || phases.Any(p => p is null))
            return PlanImportErrors.FileInvalid;

        // @BR-f15-import-giao-an-claude-003: một phase thiếu phần hoặc lịch trỏ sai → từ chối toàn bộ file
        for (var i = 0; i < phases.Count; i++)
        {
            if (Incomplete(phases[i]) is { } reason)
                return PlanImportErrors.PhaseIncomplete(i + 1, phases[i].Name, reason);
        }

        return file;
    }

    /// <summary>
    /// Nội dung giữa thẻ mở script đầu tiên có id="plan" + type="application/json" và "&lt;/script" kế tiếp. Thẻ mở tìm bằng IndexOf (tuyến tính,
    /// không regex trên cả file — NFR-f15-import-giao-an-claude-001); regex chỉ chạy trên từng thẻ, quá giờ → coi như không đọc được.
    /// </summary>
    private static string? PlanJson(string text)
    {
        const string open = "<script";
        try
        {
            var from = 0;
            while (from < text.Length && text.IndexOf(open, from, StringComparison.OrdinalIgnoreCase) is var at and >= 0)
            {
                var after = at + open.Length;
                if (after < text.Length && (char.IsLetterOrDigit(text[after]) || text[after] == '_'))
                {
                    from = after; // "<scripts", "<script_x": không phải thẻ script
                    continue;
                }
                var close = text.IndexOf('>', after);
                if (close < 0)
                    return null; // không còn ">" nào phía sau → không thẻ nào kế tiếp đóng được
                // "<script" nằm trước ">" của thẻ này là chữ trong thuộc tính, không phải thẻ mới → tìm tiếp sau ">" (mỗi ký tự quét một lần)
                from = close + 1;
                if (close - at > MaxTagLength)
                    continue; // thẻ dài bất thường: không cắt chuỗi, không chạy regex
                var tag = text[at..(close + 1)];
                if (!PlanId.IsMatch(tag) || !JsonType.IsMatch(tag))
                    continue;
                var end = text.IndexOf("</script", close + 1, StringComparison.OrdinalIgnoreCase);
                return end < 0 ? null : text[(close + 1)..end];
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
        return null;
    }

    // @BR-f15-import-giao-an-claude-003: tên, số tuần, số buổi mỗi tuần, lịch tuần 7 ngày, danh sách buổi; lịch chỉ trỏ tới buổi của phase
    private static string? Incomplete(ClaudePhase phase)
    {
        if (string.IsNullOrWhiteSpace(phase.Name))
            return PhaseIncompleteReasons.Name;
        if (phase.Weeks is null)
            return PhaseIncompleteReasons.Weeks;
        if (phase.N is null)
            return PhaseIncompleteReasons.SessionsPerWeek;
        if (phase.Schedule?.Days is not { } days)
            return PhaseIncompleteReasons.Schedule;
        if (days.Count != 7)
            return PhaseIncompleteReasons.ScheduleDays;
        if (phase.Sessions is not { Count: > 0 } sessions || sessions.Any(s => s is null))
            return PhaseIncompleteReasons.Sessions;
        // mục null trong danh sách (System.Text.Json không gọi converter cho null) → từ chối thay vì lỗi 500 khi phân tích
        if (HasEmptyEntry(phase))
            return PhaseIncompleteReasons.EmptyEntry;

        var keys = sessions.Select(s => s.Key).OfType<string>().Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);
        return days.Any(d => !string.IsNullOrEmpty(d) && !keys.Contains(d)) ? PhaseIncompleteReasons.UnknownSession : null;
    }

    private static bool HasEmptyEntry(ClaudePhase phase) =>
        phase.Sessions!.Any(s => s.Exercises?.Any(e => e is null) == true)
        || phase.Nutrition?.Meals?.Any(m => m is null || m.Items?.Any(i => i is null) == true) == true
        || phase.Nutrition?.SuppGroups?.Any(g => g is null || g.Items?.Any(i => i is null) == true) == true;
}
