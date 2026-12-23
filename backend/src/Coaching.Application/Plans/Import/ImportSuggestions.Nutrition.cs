using System.Globalization;
using System.Text.RegularExpressions;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>@ADR-f15-import-giao-an-claude-008 (phần thực đơn): lượng, chỉ tiêu, nhóm bổ sung, giờ ăn.</summary>
public static partial class ImportSuggestions
{
    /// <summary>Số trong chỉ tiêu: nhóm nghìn "10,000" / "13.500" hoặc số thập phân "3.5".</summary>
    private const string TargetNumber = @"(?:\d{1,3}(?:[.,]\d{3})+(?!\d)|\d+(?:[.,]\d+)?)";

    private static readonly Regex QuantityText = new(@"^(\d+(?:[.,]\d+)?)(?:\s*[-–—]\s*(\d+(?:[.,]\d+)?))?\s*(\p{L}*)$",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetClear = new(@"^\s*(" + TargetNumber + @")(?:\s*[-–—]\s*(" + TargetNumber + @"))?\s*\p{L}*\s*$",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetFirst = new("(" + TargetNumber + @")(?:\s*[-–—]\s*(" + TargetNumber + "))?",
        RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex ThousandGroups = new(@"^\d{1,3}(?:[.,]\d{3})+$", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex TargetValue = new(@"^\d+(?:\.\d+)?(?:-\d+(?:\.\d+)?)?$", RegexOptions.CultureInvariant, MatchTimeout);

    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019
    public static ImportReading Quantity(string? text, FoodUnit unit) => Guarded(() => QuantityOf(text, unit), ImportReading.Suggest(null));

    private static ImportReading QuantityOf(string? text, FoodUnit unit)
    {
        var match = QuantityText.Match(text?.Trim() ?? "");
        // khác đơn vị thư viện (hoặc không ghi đơn vị) → không gợi ý số, coach nhập lượng
        if (!match.Success || UnitOf(match.Groups[3].Value, unit) != unit)
            return ImportReading.Suggest(null);

        // số quá lớn (vượt khả năng lưu của lượng) → không gợi ý số
        if (Parse(match.Groups[1].Value) is not { } low || low > FoodQuantity.StorageMax)
            return ImportReading.Suggest(null);
        if (match.Groups[2].Success)
            return Parse(match.Groups[2].Value) is { } high && high <= FoodQuantity.StorageMax
                ? ImportReading.Suggest(Format(RoundFor(unit, (low + high) / 2)))
                : ImportReading.Suggest(null);
        return TryQuantity(Format(low), unit) is not null
            ? ImportReading.Ok(Format(low))
            : ImportReading.Suggest(Format(RoundFor(unit, low)));
    }

    /// <summary>@BR-f15-import-giao-an-claude-019: lượng coach xác nhận ("85", "2.5", "2,5") hợp lệ với đơn vị → số; không thì null.</summary>
    public static decimal? TryQuantity(string? value, FoodUnit unit)
    {
        if (string.IsNullOrWhiteSpace(value)
            || !decimal.TryParse(value.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
            return null;
        try
        {
            return FoodQuantity.Create(unit, amount).Value;
        }
        catch (DomainException)
        {
            return null;
        }
    }

    // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: rõ một khoảng / một số hợp lệ → nhận; không → gợi ý khoảng/số đầu
    // tiên đọc được, không có → gợi ý để trống
    public static ImportReading Target(string? text, TargetType type) => Guarded(() => TargetOf(text, type), ImportReading.Suggest(null));

    private static ImportReading TargetOf(string? text, TargetType type)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ImportReading.Ok(null);
        var clear = TargetClear.Match(text);
        if (clear.Success)
        {
            var value = TargetText(clear);
            return value is not null && IsValidTarget(type, value) ? ImportReading.Ok(value) : ImportReading.Suggest(null);
        }
        var first = TargetFirst.Match(text);
        if (!first.Success || TargetText(first) is not { } suggestion)
            return ImportReading.Suggest(null);
        return ImportReading.Suggest(IsValidTarget(type, suggestion) ? suggestion : null);
    }

    /// <summary>Giá trị chỉ tiêu ("từ" | "từ-đến", null = để trống) thoả luật chỉ tiêu của domain.</summary>
    public static bool IsValidTarget(TargetType type, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;
        if (!Guarded(() => TargetValue.IsMatch(value.Trim()), false) || ToTargetCommand(value) is not { } command)
            return false;
        try
        {
            ActivityTarget.Create(type, command.Kind, command.From, command.To);
            return true;
        }
        catch (DomainException)
        {
            return false;
        }
    }

    /// <summary>@BR-f15-import-giao-an-claude-022: "a-b" → chỉ tiêu trong khoảng; "a" → đúng mức; trống → không đặt.</summary>
    public static TargetCommand? ToTargetCommand(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        // số quá lớn / không đọc được → không có chỉ tiêu dùng được (IsValidTarget = false)
        var parts = value.Trim().Split('-');
        if (Parse(parts[0]) is not { } from)
            return null;
        if (parts.Length != 2)
            return new TargetCommand("Exact", from, null);
        return Parse(parts[1]) is { } to ? new TargetCommand("Range", from, to) : null;
    }

    // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: Pre-workout / Post-workout / "Vitamin…" / "Vi chất…"; lạ → null
    public static SupplementGroup? SupplementGroupOf(string? title)
    {
        var key = LibraryNameKey.For(title);
        if (key is "pre-workout" or "pre workout" or "preworkout")
            return SupplementGroup.PreWorkout;
        if (key is "post-workout" or "post workout" or "postworkout")
            return SupplementGroup.PostWorkout;
        if (key.StartsWith("vitamin", StringComparison.Ordinal))
            return SupplementGroup.Vitamin;
        if (key.StartsWith("vi chat", StringComparison.Ordinal))
            return SupplementGroup.Micronutrient;
        return null;
    }

    // @BR-f15-import-giao-an-claude-028: "7:00" / "07:00" → "07:00"; trống → không giờ; ghi mà không đọc được ("sáng", "07:00-08:00") → coach
    // nhập giờ hoặc xác nhận để trống (không gợi ý)
    public static ImportReading MealTime(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ImportReading.Ok(null);
        return TimeOnly.TryParse(text.Trim(), CultureInfo.InvariantCulture, out var time)
            ? ImportReading.Ok(time.ToString("HH:mm", CultureInfo.InvariantCulture))
            : ImportReading.Suggest(null);
    }

    /// <summary>@BR-f15-import-giao-an-claude-028: giờ coach xác nhận — "HH:mm" (hoặc "H:mm") hoặc để trống.</summary>
    public static bool IsValidMealTime(string? value) =>
        string.IsNullOrWhiteSpace(value) || TryClock(value, out _);

    /// <summary>"HH:mm" / "H:mm" → giờ.</summary>
    internal static bool TryClock(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value?.Trim(), ClockFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static readonly string[] ClockFormats = ["HH:mm", "H:mm"];

    // @ADR-f15-import-giao-an-claude-008: đồng nghĩa đơn vị — gram/g, quả/piece, muỗng/spoon/scoop theo đơn vị thư viện, thìa/teaspoon
    private static FoodUnit? UnitOf(string word, FoodUnit libraryUnit) => LibraryNameKey.For(word) switch
    {
        "gram" or "g" or "gr" or "gam" => FoodUnit.Gram,
        "qua" or "piece" or "pieces" or "pcs" => FoodUnit.Piece,
        "muong" or "spoon" or "scoop" => libraryUnit is FoodUnit.Spoon or FoodUnit.Scoop ? libraryUnit : FoodUnit.Spoon,
        "thia" or "teaspoon" or "tsp" => FoodUnit.Teaspoon,
        _ => null,
    };

    // @BR-f15-import-giao-an-claude-019: gram → số nguyên (nửa lên, ≥ 1); đơn vị khác → bội 0,5 (≥ 0,5)
    private static decimal RoundFor(FoodUnit unit, decimal value) => unit == FoodUnit.Gram
        ? Math.Max(1m, Math.Round(value, MidpointRounding.AwayFromZero))
        : Math.Max(FoodQuantity.MinCount, Math.Round(value * 2, MidpointRounding.AwayFromZero) / 2);

    /// <summary>"từ" | "từ-đến"; số quá lớn → null (không đọc được).</summary>
    private static string? TargetText(Match match)
    {
        if (TargetNumberOf(match.Groups[1].Value) is not { } from)
            return null;
        if (!match.Groups[2].Success)
            return Format(from);
        return TargetNumberOf(match.Groups[2].Value) is { } to ? $"{Format(from)}-{Format(to)}" : null;
    }

    private static decimal? TargetNumberOf(string text) => ThousandGroups.IsMatch(text)
        ? decimal.TryParse(text.Replace(",", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal), NumberStyles.None,
            CultureInfo.InvariantCulture, out var grouped) ? grouped : null
        : Parse(text);
}
