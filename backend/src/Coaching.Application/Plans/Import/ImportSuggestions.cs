using System.Globalization;
using System.Text.RegularExpressions;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// Kết quả đọc một giá trị trong file: <see cref="IsValid"/> = hệ thống nhận nguyên giá trị (<see cref="Value"/>); không thì
/// <see cref="Value"/> là gợi ý (null = không có gợi ý / để trống) và coach phải xác nhận hoặc sửa.
/// </summary>
public sealed record ImportReading(bool IsValid, string? Value)
{
    public static ImportReading Ok(string? value) => new(true, value);

    public static ImportReading Suggest(string? value) => new(false, value);
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-008: đọc + gợi ý giá trị (hàm thuần, tất định, dùng hằng số domain). Liều: mức hợp lệ gần nhất (khoảng →
/// so trung điểm; hoà → mức nhỏ hơn); RIR trống/lạ → RIR mặc định của bài thư viện; mã buổi → bỏ hậu tố số; ghi chú gộp &gt; 500 → cắt 500.
/// Phần thực đơn / chỉ tiêu / nhóm bổ sung ở ImportSuggestions.Nutrition.cs.
/// </summary>
public static partial class ImportSuggestions
{
    private static readonly Regex Number = new(@"\d+(?:[.,]\d+)?", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex Range = new(@"^\s*(\d+(?:[.,]\d+)?)\s*[-–—]\s*(\d+(?:[.,]\d+)?)", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex RestText = new(@"^(\d+)\s*(s|sec|giây|m|min|phút)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        MatchTimeout);
    private static readonly Regex TypeSuffix = new(@"\s+\d+$", RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>Property (không phải field) — field static của partial ở file khác có thể khởi tạo trước.</summary>
    private static TimeSpan MatchTimeout => TimeSpan.FromSeconds(1);

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    public static ImportReading Sets(string? text, int fallback)
    {
        var value = text?.Trim();
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var sets) && PlanDose.SetsAllowed.Contains(sets))
            return ImportReading.Ok(Invariant(sets));
        return ImportReading.Suggest(Invariant(Midpoint(value) is { } target ? Nearest(PlanDose.SetsAllowed, target) : fallback));
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017
    public static ImportReading Reps(string? text, string fallback)
    {
        var code = DoseCode(text);
        if (code is not null && PlanDose.RepsAllowed.Contains(code))
            return ImportReading.Ok(code);
        return ImportReading.Suggest(Midpoint(code) is { } target
            ? NearestCode(PlanDose.RepsAllowed.Where(r => Midpoint(r) is not null), target)
            : fallback);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: trống → RIR mặc định của bài thư viện (fallback)
    public static ImportReading Rir(string? text, string fallback)
    {
        var code = DoseCode(text);
        if (code is not null && PlanDose.RirAllowed.Contains(code))
            return ImportReading.Ok(code);
        return ImportReading.Suggest(Midpoint(code) is { } target ? NearestCode(PlanDose.RirAllowed, target) : fallback);
    }

    // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: "120s" / "120" / "2 phút" → giây
    public static ImportReading Rest(string? text, int fallback)
    {
        var match = RestText.Match(text?.Trim() ?? "");
        if (!match.Success)
            return ImportReading.Suggest(Invariant(fallback));
        var unit = match.Groups[2].Value.ToLowerInvariant();
        var seconds = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * (unit is "m" or "min" or "phút" ? 60 : 1);
        return PlanDose.RestAllowed.Contains(seconds)
            ? ImportReading.Ok(Invariant(seconds))
            : ImportReading.Suggest(Invariant(Nearest(PlanDose.RestAllowed, seconds)));
    }

    // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021: trùng kiểu → nhận; không → bỏ hậu tố số, không ra kiểu → không kiểu
    public static ImportReading SessionType(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return ImportReading.Ok(null);
        var normalized = string.Join(' ', code.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (KnownType(normalized) is { } exact)
            return ImportReading.Ok(exact);
        return ImportReading.Suggest(KnownType(TypeSuffix.Replace(normalized, "")));
    }

    // @BR-f15-import-giao-an-claude-027: ghế → kiểu cầm → ghi chú, ngăn bởi " · "; cả ba trống → null
    public static string? CombinedNote(string? bench, string? grip, string? note)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(bench))
            parts.Add($"Bench {bench.Trim()}");
        if (!string.IsNullOrWhiteSpace(grip))
            parts.Add($"Grip {grip.Trim()}");
        if (!string.IsNullOrWhiteSpace(note))
            parts.Add(note.Trim());
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    // @BR-f15-import-giao-an-claude-027: tối đa 500 ký tự; dài hơn → gợi ý 500 ký tự đầu, coach xác nhận
    public static ImportReading ExerciseNote(string? combined) =>
        combined is null || combined.Length <= SessionExercise.NoteMaxLength
            ? ImportReading.Ok(combined)
            : ImportReading.Suggest(combined[..SessionExercise.NoteMaxLength]);

    /// <summary>Mã liều như PlanDose: bỏ khoảng trắng, "–"/"—" → "-", chữ in hoa. Trống → null.</summary>
    internal static string? DoseCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).Replace('–', '-').Replace('—', '-').ToUpperInvariant();
    }

    private static string? KnownType(string code) =>
        SessionTypes.AllCodes.FirstOrDefault(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));

    /// <summary>"a-b" → (a+b)/2; số đầu tiên đọc được; không có số → null.</summary>
    private static decimal? Midpoint(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var range = Range.Match(text);
        if (range.Success)
            return (Parse(range.Groups[1].Value) + Parse(range.Groups[2].Value)) / 2;
        var first = Number.Match(text);
        return first.Success ? Parse(first.Value) : null;
    }

    // @ADR-f15-import-giao-an-claude-008: gần nhất; hoà → mức nhỏ hơn
    private static int Nearest(IEnumerable<int> options, decimal target) =>
        options.OrderBy(o => Math.Abs(o - target)).ThenBy(o => o).First();

    private static string NearestCode(IEnumerable<string> codes, decimal target) => codes
        .Select(c => (Code: c, Mid: Midpoint(c)!.Value))
        .OrderBy(c => Math.Abs(c.Mid - target))
        .ThenBy(c => c.Mid)
        .First()
        .Code;

    private static decimal Parse(string number) =>
        decimal.Parse(number.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private static string Format(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
}
