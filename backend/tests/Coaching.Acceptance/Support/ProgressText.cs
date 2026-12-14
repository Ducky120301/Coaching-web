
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

    /// <summary>@BR-f14-chinh-hanh-vi-nho-020: giá trị một chữ số thập phân ("79,5 cm", "80,0 cm").</summary>
    public static string OneDecimal(string code, decimal? value) => value is not { } v
        ? "—"
        : code switch
        {
            "weight" => $"{Number(v, "#,##0.0")} kg",
            "sleep" => $"{Number(v, "#,##0.0")} giờ",
            "waist" => $"{Number(v, "#,##0.0")} cm",
            _ => Number(v, "#,##0.0"),
        };

    /// <summary>@BR-f14-chinh-hanh-vi-nho-021: chỉ tiêu ngủ "từ 7 giờ" / "7–8 giờ".</summary>
    public static string SleepTarget(ProgressMetricDto metric) => metric.Target switch
    {
        null => "—",
        { Kind: "AtLeast" } t => $"từ {Number(t.From)} giờ",
        { Kind: "Range" } t => $"{Number(t.From)}–{Number(t.To!.Value)} giờ",
        var t => $"{Number(t.From)} giờ",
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

    /// <summary>"+830", "−0,8 kg", "+10,7%" (dấu trừ U+2212), thay đổi 0 → "0"; không có → "—".</summary>
    public static string Change(decimal? change, string? unit)
    {
        if (change is not { } c)
            return "—";
        var sign = c < 0 ? "−" : "+";
        var number = Number(Math.Abs(c), unit == "steps" ? "#,##0" : "#,##0.#");
        if (number == "0")
            return "0"; // như UI: không dấu, không "−0"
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

    /// <summary>@BR-f08-dashboard-tien-do-028: câu hoạt động như frontend (student-activities.component.ts), không kèm thời điểm.</summary>
    public static string Activity(ActivityDto a) => a.Kind switch
    {
        "reviewSubmitted" => $"Nộp review tuần {a.Week}",
        "reviewResponded" => $"Coach phản hồi review tuần {a.Week}",
        "reviewMoreInfo" => $"Coach yêu cầu bổ sung review tuần {a.Week}",
        "checkIn" => $"Check-in ngày {a.Date!.Value.ToString("dd'/'MM", CultureInfo.InvariantCulture)}",
        "sessionLogged" => a.SessionStatus switch
        {
            "Completed" => $"Hoàn thành buổi {a.Session}",
            "Skipped" => $"Bỏ buổi {a.Session}",
            _ => $"Lưu dở buổi {a.Session}",
        },
        "phase" when a.Action == "phase.activated" || (a.Action == "phase.published" && a.To == "Running") => $"{a.PhaseName} bắt đầu chạy",
        "phase" => $"{a.Label} {a.PhaseName}",
        "account" => a.AccountEvent switch
        {
            "CredentialsSent" => "Gửi thông tin đăng nhập",
            "CredentialsResent" => "Gửi lại thông tin đăng nhập",
            "EmailChanged" => "Sửa email đăng nhập",
            "ResetLinkSent" => "Gửi link đặt lại mật khẩu",
            _ => "Học viên kích hoạt tài khoản",
        },
        _ => throw new ArgumentOutOfRangeException(nameof(a), a.Kind, null),
    };
}
