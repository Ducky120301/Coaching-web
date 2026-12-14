using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewContentTests
{
    private static readonly WeekExercise Incline = new(Guid.NewGuid(), "Incline dumbbell press");
    private static readonly WeekExercise Lat = new(Guid.NewGuid(), "Lat pulldown");
    private static readonly IReadOnlyList<WeekExercise> Week = [Incline, Lat];
    private const string Video = "https://drive.google.com/file/d/7Qp/view";

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-010
    [Fact]
    public void BR010_Stress_only_is_submittable()
    {
        var content = ReviewContent.Create(4, null, null, [], Week);
        content.EnsureSubmittable();
        Assert.Equal(4, content.Stress);
    }

    // @BR-f09-review-tuan-010
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void BR010_Stress_outside_1_to_10_is_rejected(int stress) =>
        Assert.Equal(ReviewCodes.StressInvalid, Rejected(() => ReviewContent.Create(stress, null, null, [], Week)));

    // @BR-f09-review-tuan-010: nộp không có stress
    [Fact]
    public void BR010_Missing_stress_is_not_submittable() =>
        Assert.Equal(ReviewCodes.StressRequired, Rejected(() => ReviewContent.Create(null, "Ok", null, [], Week).EnsureSubmittable()));

    // @BR-f09-review-tuan-011
    [Fact]
    public void BR011_Note_up_to_2000_chars()
    {
        Assert.Equal(2000, ReviewContent.Create(4, new string('a', 2000), null, [], Week).Note!.Length);
        Assert.Equal(ReviewCodes.NoteTooLong, Rejected(() => ReviewContent.Create(4, new string('a', 2001), null, [], Week)));
    }

    // @BR-f09-review-tuan-012: link ảnh không phải Drive
    [Fact]
    public void BR012_Photo_link_must_be_drive() =>
        Assert.Equal(ReviewCodes.LinkInvalid, Rejected(() => ReviewContent.Create(4, null, "https://facebook.com/abc", [], Week)));

    // @BR-f09-review-tuan-014
    [Fact]
    public void BR014_Video_only_for_exercises_of_the_week()
    {
        var content = ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video)], Week);
        Assert.Equal("Incline dumbbell press", Assert.Single(content.Videos).ExerciseName);
        Assert.Equal(ReviewCodes.ExerciseNotInWeek, Rejected(() => ReviewContent.Create(4, null, null, [(Guid.NewGuid(), Video)], Week)));
    }

    // @BR-f09-review-tuan-015
    [Fact]
    public void BR015_One_video_per_exercise()
    {
        Assert.Equal(2, ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video), (Lat.ExerciseId, Video)], Week).Videos.Count);
        Assert.Equal(ReviewCodes.DuplicateExercise,
            Rejected(() => ReviewContent.Create(4, null, null, [(Incline.ExerciseId, Video), (Incline.ExerciseId, Video)], Week)));
    }

    [Fact]
    public void Blank_note_becomes_null() => Assert.Null(ReviewContent.Create(4, "   ", null, [], Week).Note);

    // @BR-f09-review-tuan-014: bài của tuần = bài của các buổi dự kiến trong tuần, không trùng
    [Fact]
    public void BR014_Week_exercises_come_from_planned_sessions()
    {
        var phase = ReviewFixtures.Phase2();
        var schedule = StudentSchedule.Of(phase, [], ReviewFixtures.D(11, 23));
        var week = ReviewWeeks.Find(phase, 2, ReviewFixtures.D(11, 23))!;

        var exercises = WeekExercises.Of(schedule, week);

        Assert.Equal(10, exercises.Count); // 5 buổi × 2 bài, Id thư viện khác nhau
        Assert.Equal(exercises.Count, exercises.Select(e => e.ExerciseId).Distinct().Count());
    }

    // @BR-f09-review-tuan-014: cùng một bài thư viện ở hai buổi của tuần → một dòng, theo thứ tự xuất hiện
    [Fact]
    public void BR014_Shared_exercise_appears_once_in_order_of_appearance()
    {
        var shared = Guid.NewGuid();
        var other = Guid.NewGuid();
        static SessionExerciseDraft Ex(Guid id) => new(null, id, null, null, null, null, null, null);
        var phase = PhaseFixtures.Draft(ReviewFixtures.D(11, 10), 4, 2, "Phase 2");
        phase.ReplaceSessions(
        [
            new SessionDraft(null, "Push", null, null, null, null, 1, [Ex(shared)]),
            new SessionDraft(null, "Pull", null, null, null, null, 2, [Ex(other), Ex(shared)]),
        ], _ => PhaseFixtures.Snapshot, _ => PlanDose.Default);
        phase.Publish(ReviewFixtures.D(11, 10), programHasRunning: false, startToday: false, ReviewFixtures.Vn(ReviewFixtures.D(11, 9), 8), Guid.NewGuid());
        var schedule = StudentSchedule.Of(phase, [], ReviewFixtures.D(11, 23));
        var week = ReviewWeeks.Find(phase, 2, ReviewFixtures.D(11, 23))!;

        Assert.Equal([shared, other], WeekExercises.Of(schedule, week).Select(e => e.ExerciseId));
    }
}
