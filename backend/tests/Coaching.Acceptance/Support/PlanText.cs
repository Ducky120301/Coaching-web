namespace Coaching.Acceptance.Support;

/// <summary>Chữ của living doc giáo án: thứ trong tuần ↔ số Weekday (0 = Thứ Hai … 6 = Chủ nhật).</summary>
public static class PlanText
{
    public const string WeekdayPattern = "thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật";

    private static readonly IReadOnlyDictionary<string, int> Weekdays = new Dictionary<string, int>
    {
        ["thứ Hai"] = 0,
        ["thứ Ba"] = 1,
        ["thứ Tư"] = 2,
        ["thứ Năm"] = 3,
        ["thứ Sáu"] = 4,
        ["thứ Bảy"] = 5,
        ["Chủ nhật"] = 6,
    };

    public static int Weekday(string label) => Weekdays[label];

    public static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;
}
