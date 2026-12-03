using System.Globalization;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: chữ chỉ tiêu của living doc ↔ dạng cấu trúc của API. "3 lít" = Exact; "10.000–12.000" = Range;
/// "từ 7 giờ" = AtLeast; "đến 12.000" = thiếu "từ" (Kind null, From null, To 12000). Dấu "." phân cách nghìn, "," thập phân;
/// chữ đơn vị cuối (bước/giờ/lít/gram) không bắt buộc. Tên chỉ số check-in (nhãn living doc) ↔ mã API.
/// </summary>
public static class TargetText
{
    /// <summary>Nhóm regex cho tên chỉ tiêu số — KHÔNG gồm "cân nặng" để không đè câu chỉ tiêu cân nặng.</summary>
    public const string FieldPattern = "(bước|ngủ|nước|muối)";

    private static readonly IReadOnlyDictionary<string, string> Units = new Dictionary<string, string>
    {
        ["bước"] = "bước", ["ngủ"] = "giờ", ["nước"] = "lít", ["muối"] = "gram",
    };

    private static readonly IReadOnlyDictionary<string, string> ApiFields = new Dictionary<string, string>
    {
        ["bước"] = "steps", ["ngủ"] = "sleep", ["nước"] = "water", ["muối"] = "salt", ["cân nặng"] = "weight",
    };

    /// <summary>@BR-f05b-thuc-don-chi-tieu-043: nhãn chỉ số check-in trong living doc → mã API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Metrics = new Dictionary<string, string>
    {
        ["Cân nặng"] = "Weight", ["Bước"] = "Steps", ["Ngủ"] = "Sleep", ["Tuân thủ tập và ăn"] = "Adherence", ["Vòng eo"] = "Waist",
    };

    /// <summary>Tên ô trong <c>extensions.field</c> của ProblemDetails (steps|sleep|water|salt|weight).</summary>
    public static string ApiField(string field) => ApiFields[field];

    public static TargetCommand Parse(string field, string text)
    {
        var value = text.Trim();
        var unit = Units[field];
        if (value.EndsWith(unit, StringComparison.Ordinal))
            value = value[..^unit.Length].TrimEnd();

        if (value.StartsWith("từ ", StringComparison.OrdinalIgnoreCase))
            return new TargetCommand("AtLeast", Number(value[3..]), null);
        if (value.StartsWith("đến ", StringComparison.OrdinalIgnoreCase))
            return new TargetCommand(null, null, Number(value[4..])); // @BR-f05b-thuc-don-chi-tieu-036: thiếu "từ"

        var dash = value.IndexOf('–'); // gạch nối en dash của khoảng; "-1" (dấu trừ) vẫn là một số
        return dash > 0
            ? new TargetCommand("Range", Number(value[..dash]), Number(value[(dash + 1)..]))
            : new TargetCommand("Exact", Number(value), null);
    }

    public static decimal Number(string text) =>
        decimal.Parse(text.Trim().Replace(".", "", StringComparison.Ordinal).Replace(',', '.'),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    /// <summary>Chỉ tiêu API mong đợi cho chữ hợp lệ của living doc.</summary>
    public static TargetDto Expected(string field, string text)
    {
        var command = Parse(field, text);
        return new TargetDto(command.Kind!, command.From!.Value, command.To);
    }

    public static TargetDto? Of(TargetsDto targets, string field) => field switch
    {
        "bước" => targets.Steps,
        "ngủ" => targets.Sleep,
        "nước" => targets.Water,
        "muối" => targets.Salt,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>Chỉ tiêu đang lưu thành lệnh gửi lại nguyên vẹn (để "đặt chỉ tiêu X" chỉ đổi đúng một ô).</summary>
    public static TargetsCommand ToCommand(TargetsDto t) =>
        new(Command(t.Steps), Command(t.Sleep), Command(t.Water), Command(t.Salt), t.Weight);

    public static TargetsCommand With(TargetsCommand targets, string field, TargetCommand target) => field switch
    {
        "bước" => targets with { Steps = target },
        "ngủ" => targets with { Sleep = target },
        "nước" => targets with { Water = target },
        "muối" => targets with { Salt = target },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    private static TargetCommand? Command(TargetDto? d) => d is null ? null : new TargetCommand(d.Kind, d.From, d.To);
}
