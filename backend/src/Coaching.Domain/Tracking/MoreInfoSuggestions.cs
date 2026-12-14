using System.Globalization;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f09-review-tuan-007: gợi ý mục cần bổ sung tính trên dữ liệu HIỆN TẠI của tuần, theo thứ tự check-in thiếu → buổi chưa ghi → buổi Lưu dở
/// còn bài → link Chưa cấp quyền của bản mới nhất. Câu chữ là chuỗi coach gửi đi nguyên văn.
/// </summary>
public static class MoreInfoSuggestions
{
    private static readonly string[] Weekdays = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];

    public static IReadOnlyList<string> For(Phase phase, IReadOnlyList<SessionMove> moves, ReviewWeek week, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, ReviewSubmission latest, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(week);
        ArgumentNullException.ThrowIfNull(latest);
        var items = new List<string>();
        var planned = PlannedSchedule.Of(phase, moves, today);
        var schedule = StudentSchedule.Of(phase, moves, today);
        var checkInDays = checkIns.Select(c => c.Date).ToHashSet();

        // @BR-f09-review-tuan-048
        for (var day = week.Start; day <= week.LastDay && day <= today; day = day.AddDays(1))
        {
            if (!schedule.IsPausedOn(day) && planned.DailyMetricsOn(day) != CheckInMetric.None && !checkInDays.Contains(day))
                items.Add($"Thêm check-in {DayLabel(day)}");
        }

        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        foreach (var session in schedule.Sessions(week.Start, week.LastDay).Where(s => s.Date <= today))
        {
            if (!byDay.TryGetValue(session.Date, out var log))
            {
                items.Add($"Ghi nhật ký buổi {session.Content.Name} {DayLabel(session.Date)}"); // @BR-f09-review-tuan-049
                continue;
            }
            var (logged, total) = log.Progress;
            if (log.Status == SessionLogStatus.Draft && logged < total)
                items.Add($"Ghi nốt {total - logged} bài {session.Content.Name}"); // @BR-f09-review-tuan-050
        }

        // @BR-f09-review-tuan-051
        if (latest.PhotoUrl is not null && latest.PhotoMark == LinkMark.NoAccess)
            items.Add("Cấp quyền xem ảnh bốn góc");
        items.AddRange(latest.Videos.Where(v => v.Mark == LinkMark.NoAccess).Select(v => $"Cấp quyền xem video form {v.ExerciseName}"));
        return items;
    }

    /// <summary>"thứ Sáu 20/11", "Chủ nhật 22/11".</summary>
    public static string DayLabel(DateOnly day) => $"{Weekdays[((int)day.DayOfWeek + 6) % 7]} {day.ToString("dd/MM", CultureInfo.InvariantCulture)}";
}
