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
    public static ImportReading Quantity(string? text, FoodUnit unit)
    {
        var match = QuantityText.Match(text?.Trim() ?? "");
        // khác đơn vị thư viện (hoặc không ghi đơn vị) → không gợi ý số, coach nhập lượng
        if (!match.Success || UnitOf(match.Groups[3].Value, unit) != unit)
            return ImportReading.Suggest(null);

        var low = Parse(match.Groups[1].Value);
        if (match.Groups[2].Success)
            return ImportReading.Suggest(Format(RoundFor(unit, (low + Parse(match.Groups[2].Value)) / 2)));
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
    public static ImportReading Target(string? text, TargetType type)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ImportReading.Ok(null);
        var clear = TargetClear.Match(text);
        if (clear.Success)
        {
            var value = TargetText(clear);
            return IsValidTarget(type, value) ? ImportReading.Ok(value) : ImportReading.Suggest(null);
        }
        var first = TargetFirst.Match(text);
        if (!first.Success)
            return ImportReading.Suggest(null);
        var suggestion = TargetText(first);
        return ImportReading.Suggest(IsValidTarget(type, suggestion) ? suggestion : null);
    }

    /// <summary>Giá trị chỉ tiêu ("từ" | "từ-đến", null = để trống) thoả luật chỉ tiêu của domain.</summary>
    public static bool IsValidTarget(TargetType type, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;
        if (!TargetValue.IsMatch(value.Trim()))
            return false;
        var command = ToTargetCommand(value)!;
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
        var parts = value.Trim().Split('-');
        return parts.Length == 2
            ? new TargetCommand("Range", Parse(parts[0]), Parse(parts[1]))
            : new TargetCommand("Exact", Parse(parts[0]), null);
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

    // @BR-f15-import-giao-an-claude-028: "7:00" / "07:00" → "07:00"; trống → null (bữa không có giờ)
    public static string? MealTime(string? text) =>
        TimeOnly.TryParse(text?.Trim(), CultureInfo.InvariantCulture, out var time)
            ? time.ToString("HH:mm", CultureInfo.InvariantCulture)
            : null;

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

    private static string TargetText(Match match) => match.Groups[2].Success
        ? $"{Format(TargetNumberOf(match.Groups[1].Value))}-{Format(TargetNumberOf(match.Groups[2].Value))}"
        : Format(TargetNumberOf(match.Groups[1].Value));

    private static decimal TargetNumberOf(string text) => ThousandGroups.IsMatch(text)
        ? decimal.Parse(text.Replace(",", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal), NumberStyles.None,
            CultureInfo.InvariantCulture)
        : Parse(text);
}
