
using System.Globalization;
using Coaching.Application.Tracking;

namespace Coaching.Acceptance.Support;

/// <summary>Ghép câu số liệu tiến độ như frontend (progress-format.ts): số kiểu Việt ("9.620", "72,7"), "—" khi không có.</summary>
public static class ProgressText
{
    private static readonly NumberFormatInfo Vi = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NegativeSign = "-" };

    /// <summary>Tên chỉ số trong living doc → mã API.</summary>
    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>
    {
        ["cân nặng"] = "weight",
        ["bước"] = "steps",
        ["ngủ"] = "sleep",
        ["Cân nặng TB"] = "weight",
        ["Bước TB"] = "steps",
        ["Ngủ TB"] = "sleep",
        ["Tuân thủ tập"] = "trainingAdherence",
        ["Tuân thủ ăn"] = "dietAdherence",
    };

    public static string Number(decimal value, string format = "#,##0.#") => value.ToString(format, Vi);

    public static string Value(string code, decimal? value) => value is not { } v
        ? "—"
        : code switch
        {
            "weight" => $"{Number(v)} kg",
            "steps" => Number(v, "#,##0"),
            "sleep" => $"{Number(v)} giờ",
            "waist" => $"{Number(v)} cm",
            _ => Number(v),
        };

    public static string Days(ProgressMetricDto metric, ProgressWeekDto week) => $"{metric.Days}/{week.DaysPassed} ngày";

    /// <summary>Chỉ tiêu: chữ cân nặng nguyên văn; bước "10.000–12.000"; không có → "—".</summary>
    public static string Target(ProgressMetricDto metric)
    {
        if (metric.TargetText is { } text)
            return text;
        if (metric.Target is not { } t)
            return "—";
        var whole = metric.Code == "steps" ? "#,##0" : "#,##0.#";
        return t.Kind switch
        {
            "Range" => $"{Number(t.From, whole)}–{Number(t.To!.Value, whole)}",
            "AtLeast" => $"Từ {Number(t.From, whole)}",
            _ => Number(t.From, whole),
        };
    }

    public static string Kg(decimal kg) => $"{Number(kg)} kg";

    /// <summary>"+830", "−0,8 kg", "+10,7%" (dấu trừ U+2212); không có → "—".</summary>
    public static string Change(decimal? change, string? unit)
    {
        if (change is not { } c)
            return "—";
        var sign = c < 0 ? "−" : "+";
        var number = Number(Math.Abs(c), unit == "steps" ? "#,##0" : "#,##0.#");
        var suffix = unit switch
        {
            "kg" => " kg",
            "hours" => " giờ",
            "cm" => " cm",
            "%" => "%",
            _ => "",
        };
        return $"{sign}{number}{suffix}";
    }

    public static string Ratio(SessionCountDto sessions) => $"{sessions.Completed}/{sessions.Planned}";
}
