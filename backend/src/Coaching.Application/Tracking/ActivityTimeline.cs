namespace Coaching.Application.Tracking;

/// <summary>Một hoạt động kèm khoá ổn định (Id dòng gốc) để xếp các hoạt động cùng thời điểm.</summary>
public sealed record ActivityItem(string Key, ActivityDto Activity);

public static class ActivityTimeline
{
    /// <summary>@BR-f08-dashboard-tien-do-028: mới nhất trước; cùng thời điểm → theo Kind rồi Key (luôn cùng một thứ tự); lấy <paramref name="take"/> dòng đầu.</summary>
    public static IReadOnlyList<ActivityDto> Order(IEnumerable<ActivityItem> items, int take)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items
            .OrderByDescending(i => i.Activity.At)
            .ThenBy(i => i.Activity.Kind, StringComparer.Ordinal)
            .ThenBy(i => i.Key, StringComparer.Ordinal)
            .Take(take)
            .Select(i => i.Activity)
            .ToList();
    }
}
