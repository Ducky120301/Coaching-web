using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhasePublishBlockerTests
{
    private static readonly DateOnly Dec8 = new(2026, 12, 8);

    // @BR-f06a-phat-hanh-vong-doi-003: phase chưa có buổi nào → chặn no_sessions
    [Fact]
    public void BR003_Phase_without_sessions_is_blocked()
    {
        var blockers = PhaseFixtures.Draft(Dec8).PublishBlockers();

        var blocker = Assert.Single(blockers);
        Assert.Equal(PublishBlocker.NoSessions, blocker.Code);
        Assert.Equal("Phase chưa có buổi tập nào được xếp vào lịch tuần.", blocker.Message);
        Assert.Empty(blocker.Sessions);
    }

    // @BR-f06a-phat-hanh-vong-doi-003: phase 1 tuần chỉ có buổi Full body xếp Chủ nhật, đủ bài → không chặn
    [Fact]
    public void BR003_A_single_sunday_session_with_exercises_is_enough()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(new DateOnly(2026, 12, 9), weeks: 1), ("Full body", 6, 5));

        Assert.Empty(phase.PublishBlockers());
    }

    // @BR-f06a-phat-hanh-vong-doi-004: Pull (Thứ Ba) và Legs (Thứ Sáu) cùng thiếu bài → MỘT lỗi nêu cả hai buổi theo thứ tự buổi
    [Fact]
    public void BR004_Every_scheduled_session_without_exercises_is_named()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8),
            ("Push", 0, 2), ("Pull", 1, 0), ("Upper", 3, 1), ("Legs", 4, 0), ("Lower", 5, 1));

        var blocker = Assert.Single(phase.PublishBlockers());
        Assert.Equal(PublishBlocker.SessionWithoutExercises, blocker.Code);
        Assert.Equal(new[] { "Pull", "Legs" }, blocker.Sessions);
        Assert.Equal("Buổi Pull, Legs chưa có bài.", blocker.Message);
    }

    // @BR-f06a-phat-hanh-vong-doi-005 (OQ-01): buổi Cardio có bài nhưng chưa xếp thứ → chặn, nêu Cardio
    [Fact]
    public void BR005_Unscheduled_session_is_blocked_and_named()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8), ("Push", 0, 1), ("Cardio", null, 2));

        var blocker = Assert.Single(phase.PublishBlockers());
        Assert.Equal(PublishBlocker.SessionUnscheduled, blocker.Code);
        Assert.Equal(new[] { "Cardio" }, blocker.Sessions);
        Assert.Equal("Buổi Cardio chưa xếp vào thứ nào.", blocker.Message);
    }

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến 07/12, đúng hôm nay 04/12 hay đã qua (28/10) đều KHÔNG chặn —
    // phase đủ buổi và bài phát hành được, coach tự kết thúc sau
    [Theory]
    [InlineData(2026, 11, 10)] // 10/11–07/12
    [InlineData(2026, 11, 7)]  // 07/11–04/12 (đúng hôm nay)
    [InlineData(2026, 10, 1)]  // 01/10–28/10 (đã qua toàn bộ)
    public void BR006_Phase_ending_before_today_is_not_blocked(int year, int month, int day)
    {
        var phase = PhaseFixtures.Publishable(new DateOnly(year, month, day));

        Assert.Empty(phase.PublishBlockers());
    }

    // @ADR-f06a-phat-hanh-vong-doi-002: trả MỌI vi phạm cùng lúc, thứ tự cố định no_sessions → thiếu bài → chưa xếp thứ (phase đã qua
    // ngày kết thúc dự kiến không thêm lỗi nào — BR-f06a-phat-hanh-vong-doi-006)
    [Fact]
    public void ADR002_All_violations_are_reported_together()
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(new DateOnly(2026, 10, 1)), ("Cardio", null, 0));

        Assert.Equal(
            new[] { PublishBlocker.NoSessions, PublishBlocker.SessionUnscheduled },
            phase.PublishBlockers().Select(b => b.Code));
    }

    // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-031: lưu phase Đã lên lịch xét đúng 3 điều kiện về buổi (không xét ngày)
    [Fact]
    public void ADR002_Scheduled_save_blockers_ignore_the_end_date()
    {
        var expired = PhaseFixtures.Publishable(new DateOnly(2026, 10, 1));
        var legsEmpty = PhaseFixtures.WithSessions(PhaseFixtures.Draft(Dec8), ("Push", 0, 1), ("Legs", 4, 0));

        Assert.Empty(PhaseBlockers.ForScheduledSave(expired));
        Assert.Equal(new[] { "Legs" }, Assert.Single(PhaseBlockers.ForScheduledSave(legsEmpty)).Sessions);
    }
}
