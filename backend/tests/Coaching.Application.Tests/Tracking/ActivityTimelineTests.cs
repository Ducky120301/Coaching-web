using Coaching.Application.Tracking;

namespace Coaching.Application.Tests.Tracking;

public sealed class ActivityTimelineTests
{
    private static ActivityItem Item(string key, string kind, int day, int hour, int minute, string actor = "student") =>
        new(key, new ActivityDto(new DateTimeOffset(2026, 11, day, hour, minute, 0, TimeSpan.FromHours(7)), kind, actor, null, null, null, null,
            null, null, null, null, null));

    // @BR-f08-dashboard-tien-do-028: mới nhất trước; hai hoạt động cùng thời điểm luôn cùng thứ tự dù thứ tự đầu vào khác
    [Fact]
    public void BR028_Newest_first_and_the_same_instant_keeps_one_order()
    {
        ActivityItem[] items =
        [
            Item("p1:phase.activated", "phase", 10, 0, 0, "system"),
            Item("r1:responded", "reviewResponded", 17, 20, 15, "coach"),
            Item("r2", "reviewSubmitted", 23, 7, 30),
            Item("c9", "checkIn", 23, 7, 30),
        ];

        var forward = ActivityTimeline.Order(items, 20).Select(a => a.Kind).ToList();
        var backward = ActivityTimeline.Order(Enumerable.Reverse(items), 20).Select(a => a.Kind).ToList();

        Assert.Equal(new[] { "checkIn", "reviewSubmitted", "reviewResponded", "phase" }, forward);
        Assert.Equal(forward, backward);
        Assert.Equal(2, ActivityTimeline.Order(items, 2).Count);
    }
}
