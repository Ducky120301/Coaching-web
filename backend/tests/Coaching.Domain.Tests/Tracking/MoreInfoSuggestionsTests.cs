using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class MoreInfoSuggestionsTests
{
    private static readonly Phase Phase = Phase2();
    private static readonly ReviewWeek Week2 = ReviewWeeks.Find(Phase, 2, D(11, 23))!;

    private static SessionLog Log(DateOnly day, SessionLogStatus status, int exercisesWithSets)
    {
        var session = StudentSchedule.Of(Phase, [], day).SessionsOn(day).Single();
        var log = SessionLog.Start(Phase.StudentId, Phase.Id, day, session.Origin, session.Content, Vn(day, 18));
        for (var slot = 1; slot <= exercisesWithSets; slot++)
            log.RecordSet(slot, 1, 20m, 10, Vn(day, 18));
        if (status == SessionLogStatus.Completed) log.Complete(Vn(day, 19));
        if (status == SessionLogStatus.Skipped) log.Skip(Vn(day, 19));
        return log;
    }

    private static IReadOnlyList<CheckIn> CheckInsExcept(params DateOnly[] missing) =>
        Enumerable.Range(0, 7).Select(i => D(11, 17).AddDays(i)).Where(d => !missing.Contains(d))
            .Select(d => CheckIn.Record(Phase.StudentId, d, new CheckInValues(72m, null, null, null, null, null), Vn(d, 7))).ToList();

    private static IReadOnlyList<SessionLog> AllDone() =>
        [Log(D(11, 17), SessionLogStatus.Completed, 2), Log(D(11, 18), SessionLogStatus.Completed, 2), Log(D(11, 19), SessionLogStatus.Completed, 2),
         Log(D(11, 21), SessionLogStatus.Completed, 2), Log(D(11, 22), SessionLogStatus.Completed, 2)];

    private static ReviewSubmission Latest(LinkMark photo = LinkMark.Unchecked, LinkMark video = LinkMark.Unchecked)
    {
        var incline = new WeekExercise(Guid.NewGuid(), "Incline dumbbell press");
        var review = WeeklyReview.Submit(Phase.StudentId, Phase.Id, 2, ReviewDeadline.Default.DeadlineFor(D(11, 23)),
            ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [(incline.ExerciseId, "https://drive.google.com/file/d/1/view")], [incline]),
            "{}", Vn(D(11, 23), 7));
        if (photo != LinkMark.Unchecked) review.MarkLink(1, null, photo);
        if (video != LinkMark.Unchecked) review.MarkLink(1, incline.ExerciseId, video);
        return review.Latest;
    }

    private static IReadOnlyList<string> Suggest(IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewSubmission? latest = null) =>
        MoreInfoSuggestions.For(Phase, [], Week2, logs, checkIns, latest ?? Latest(), D(11, 23));

    // @BR-f09-review-tuan-048
    [Fact]
    public void BR048_Missing_check_in_day() =>
        Assert.Equal(["Thêm check-in thứ Sáu 20/11"], Suggest(AllDone(), CheckInsExcept(D(11, 20))));

    // @BR-f09-review-tuan-049 @BR-f09-review-tuan-050
    [Fact]
    public void BR049_BR050_Unlogged_and_draft_sessions()
    {
        IReadOnlyList<SessionLog> logs = [Log(D(11, 17), SessionLogStatus.Completed, 1), Log(D(11, 18), SessionLogStatus.Completed, 2),
            Log(D(11, 19), SessionLogStatus.Skipped, 0), Log(D(11, 22), SessionLogStatus.Draft, 1)];

        Assert.Equal(["Ghi nhật ký buổi Pull 2 thứ Bảy 21/11", "Ghi nốt 1 bài Push 2"], Suggest(logs, CheckInsExcept()));
    }

    // @BR-f09-review-tuan-051
    [Fact]
    public void BR051_No_access_links() =>
        Assert.Equal(["Cấp quyền xem ảnh bốn góc", "Cấp quyền xem video form Incline dumbbell press"],
            Suggest(AllDone(), CheckInsExcept(), Latest(LinkMark.NoAccess, LinkMark.NoAccess)));

    // @BR-f09-review-tuan-048 … 051: tuần đủ dữ liệu → không gợi ý
    [Fact]
    public void Complete_week_has_no_suggestion() =>
        Assert.Empty(Suggest(AllDone(), CheckInsExcept(), Latest(LinkMark.Ok, LinkMark.Ok)));

    // @BR-f09-review-tuan-048: phase không theo dõi chỉ số hằng ngày → không gợi ý check-in
    [Fact]
    public void BR048_No_daily_metric_no_check_in_suggestion()
    {
        var phase = PhaseWithoutDailyMetrics();
        var week = ReviewWeeks.Find(phase, 2, D(11, 23))!;
        var suggestions = MoreInfoSuggestions.For(phase, [], week, [], [], Latest(LinkMark.Ok, LinkMark.Ok), D(11, 23));
        Assert.DoesNotContain(suggestions, s => s.StartsWith("Thêm check-in", StringComparison.Ordinal));
    }

    // @BR-f09-review-tuan-048: ngày tạm dừng không gợi ý
    [Fact]
    public void BR048_Paused_day_not_suggested()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 20));
        var week = ReviewWeeks.Find(phase, 2, D(11, 24))!;
        var checkIns = Enumerable.Range(0, 8).Select(i => D(11, 17).AddDays(i)).Where(d => d != D(11, 19))
            .Select(d => CheckIn.Record(phase.StudentId, d, new CheckInValues(72m, null, null, null, null, null), Vn(d, 7))).ToList();

        var suggestions = MoreInfoSuggestions.For(phase, [], week, [], checkIns, Latest(LinkMark.Ok, LinkMark.Ok), D(11, 24));

        Assert.DoesNotContain(suggestions, s => s.StartsWith("Thêm check-in", StringComparison.Ordinal));
    }

    // @BR-f09-review-tuan-048 @BR-f09-review-tuan-049: ngày tương lai trong tuần không bị gợi ý
    [Fact]
    public void BR048_BR049_Future_days_not_suggested()
    {
        var suggestions = MoreInfoSuggestions.For(Phase, [], Week2, [], [], Latest(LinkMark.Ok, LinkMark.Ok), D(11, 18));

        Assert.DoesNotContain(suggestions, s => s.Contains("20/11") || s.Contains("21/11") || s.Contains("22/11") || s.Contains("23/11"));
    }

    // @BR-f09-review-tuan-049: nhật ký của phase khác bị bỏ qua
    [Fact]
    public void BR049_Logs_of_other_phase_ignored()
    {
        var other = Phase2();
        var session = StudentSchedule.Of(other, [], D(11, 17)).SessionsOn(D(11, 17)).Single();
        var foreign = SessionLog.Start(other.StudentId, other.Id, D(11, 17), session.Origin, session.Content, Vn(D(11, 17), 18));
        foreign.RecordSet(1, 1, 20m, 10, Vn(D(11, 17), 18));
        foreign.Complete(Vn(D(11, 17), 19));

        var suggestions = Suggest([foreign], CheckInsExcept());

        Assert.Contains(suggestions, s => s.StartsWith("Ghi nhật ký buổi", StringComparison.Ordinal) && s.EndsWith("17/11", StringComparison.Ordinal));
    }

    [Fact]
    public void DayLabel_sunday() => Assert.Equal("Chủ nhật 22/11", MoreInfoSuggestions.DayLabel(D(11, 22)));

    private static Phase PhaseWithoutDailyMetrics()
    {
        var phase = Coaching.Domain.Tests.Plans.PhaseFixtures.WithSessions(Coaching.Domain.Tests.Plans.PhaseFixtures.Draft(D(11, 10), 4, 1, "Phase 2"), ("Pull", 1, 1));
        phase.SetCheckInMetrics(CheckInMetric.None);
        phase.Publish(D(11, 10), programHasRunning: false, startToday: false, Vn(D(11, 9), 8), Guid.NewGuid());
        return phase;
    }
}
