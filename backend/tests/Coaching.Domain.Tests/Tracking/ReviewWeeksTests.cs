using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewWeeksTests
{
    // @BR-f09-review-tuan-001: tuần 1…4 của phase Đang chạy
    [Fact]
    public void BR001_Running_phase_has_weeks_one_to_last()
    {
        var weeks = ReviewWeeks.Of(Phase2(), D(11, 23));

        Assert.Equal([1, 2, 3, 4], weeks.Select(w => w.Number));
        Assert.Equal((D(11, 17), D(11, 23), 7), (weeks[1].Start, weeks[1].LastDay, weeks[1].TrainingDays));
    }

    // @BR-f09-review-tuan-001: phase quá hạn không sinh tuần 5
    [Fact]
    public void BR001_Overdue_running_phase_has_no_extra_week()
    {
        Assert.Null(ReviewWeeks.Find(Phase2(), 5, D(12, 15)));
        Assert.Equal(4, ReviewWeeks.Of(Phase2(), D(12, 15)).Count);
    }

    // @BR-f09-review-tuan-001: phase Nháp / Đã lên lịch không có review
    [Fact]
    public void BR001_Draft_phase_has_no_review_week()
    {
        var draft = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(12, 8), 4, 1, "Phase 3"), ("Push", 0, 1));

        Assert.Empty(ReviewWeeks.Of(draft, D(12, 20)));
    }

    // @BR-f09-review-tuan-002: kết thúc 03/12 giữa tuần 4 (01–07/12) → ngày cuối tuần 4 là 03/12
    [Fact]
    public void BR002_Week_containing_end_date_ends_on_end_date()
    {
        var phase = Phase2();
        phase.End(D(12, 3), "Kết thúc sớm.");

        var week4 = ReviewWeeks.Find(phase, 4, D(12, 3))!;

        Assert.Equal((D(12, 1), D(12, 3), 3), (week4.Start, week4.LastDay, week4.TrainingDays));
    }

    // @BR-f09-review-tuan-003: kết thúc 20/11 → chỉ tuần 1, 2
    [Fact]
    public void BR003_Weeks_after_end_date_have_no_review()
    {
        var phase = Phase2();
        phase.End(D(11, 20), "Kết thúc sớm.");

        Assert.Equal([1, 2], ReviewWeeks.Of(phase, D(11, 30)).Select(w => w.Number));
        Assert.Null(ReviewWeeks.Find(phase, 3, D(11, 30)));
    }

    // @BR-f09-review-tuan-004: tạm dừng 19–20/11 (tiếp tục 21/11) → tuần 2 kết thúc 25/11
    [Fact]
    public void BR004_Pause_pushes_week_last_day()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 21));

        var week2 = ReviewWeeks.Find(phase, 2, D(11, 25))!;

        Assert.Equal((D(11, 25), 2, 7), (week2.LastDay, week2.PausedDays, week2.TrainingDays));
    }

    // @BR-f09-review-tuan-004 @ADR-f09-review-tuan-003: tạm dừng từ đúng ngày cuối gốc (23/11) và còn đang dừng → tuần 2 chưa kết thúc
    [Fact]
    public void ADR003_Open_pause_on_original_last_day_keeps_week_open()
    {
        var phase = Phase2();
        phase.Pause(D(11, 23));

        var week = ReviewWeeks.Find(phase, 2, D(11, 24))!;
        Assert.True(week.LastDay > D(11, 24));
        Assert.Equal((D(11, 25), 2, 7), (week.LastDay, week.PausedDays, week.TrainingDays));
        Assert.DoesNotContain(ReviewWeeks.Ended(phase, D(11, 24)), w => w.Number == 2);
    }

    // @BR-f09-review-tuan-004: tuần đã trọn trước khi tạm dừng vẫn kết thúc
    [Fact]
    public void BR004_Week_ended_before_pause_stays_ended()
    {
        var phase = Phase2();
        phase.Pause(D(11, 26));

        Assert.Equal([2, 1], ReviewWeeks.Ended(phase, D(11, 27)).Select(w => w.Number));
    }
}
