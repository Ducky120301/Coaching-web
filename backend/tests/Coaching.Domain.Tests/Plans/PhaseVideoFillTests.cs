using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseVideoFillTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly Guid Landmine = Guid.NewGuid();
    private static readonly Guid Bench = Guid.NewGuid();

    private static readonly ExerciseSnapshot LandmineSnapshot = new("Landmine press", "Vai", "Barbell", null);
    private static readonly ExerciseSnapshot BenchSnapshot = new("Bench press", "Ngực", "Barbell", "https://www.youtube.com/watch?v=old");

    /// <summary>Phase 3 buổi: Landmine press (không video) ở cả 3 buổi, Bench press (có video) ở buổi đầu.</summary>
    private static Phase PhaseWithLandmineInThreeSessions()
    {
        var phase = PhaseFixtures.Draft(new DateOnly(2026, 12, 8), sessionsPerWeek: 3);
        SessionExerciseDraft Row(Guid id) => new(null, id, null, null, null, null, null, null);
        phase.ReplaceSessions(
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [Row(Bench), Row(Landmine)]),
            new SessionDraft(null, "Upper", null, null, null, null, 2, [Row(Landmine)]),
            new SessionDraft(null, "Full", null, null, null, null, 4, [Row(Landmine)]),
        ], id => id == Landmine ? LandmineSnapshot : BenchSnapshot, _ => PlanDose.Default);
        return phase;
    }

    private static IEnumerable<SessionExercise> Rows(Phase phase, Guid exerciseId) =>
        phase.Sessions.SelectMany(s => s.Exercises).Where(e => e.ExerciseId == exerciseId);

    // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: bản chụp thiếu video nhận video thư viện ở MỌI buổi; chỉ đổi VideoUrl
    // (tên, nhóm cơ, dụng cụ giữ nguyên); bản chụp đã có video không bị thay
    [Fact]
    public void ADR006_Only_empty_snapshot_videos_are_filled_from_the_library()
    {
        var phase = PhaseWithLandmineInThreeSessions();

        phase.FillMissingVideos(_ => "https://www.youtube.com/watch?v=new");

        Assert.All(Rows(phase, Landmine), row =>
            Assert.Equal(LandmineSnapshot with { VideoUrl = "https://www.youtube.com/watch?v=new" }, row.Snapshot));
        Assert.Equal(BenchSnapshot, Assert.Single(Rows(phase, Bench)).Snapshot);
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: bài không còn trong thư viện / thư viện chưa có video → bản chụp giữ nguyên (rỗng)
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ADR006_Missing_library_video_keeps_the_snapshot(string? libraryVideo)
    {
        var phase = PhaseWithLandmineInThreeSessions();

        phase.FillMissingVideos(_ => libraryVideo);

        Assert.All(Rows(phase, Landmine), row => Assert.Equal(LandmineSnapshot, row.Snapshot));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: chỉ gọi được ở Nháp (trước Publish) — phase đã phát hành → phase.publish_not_draft, không đổi
    [Fact]
    public void ADR006_Only_a_draft_can_take_library_videos()
    {
        var phase = PhaseWithLandmineInThreeSessions();
        phase.Publish(Today, programHasRunning: false, startToday: false);

        var error = Assert.Throws<DomainException>(() => phase.FillMissingVideos(_ => "https://www.youtube.com/watch?v=new"));

        Assert.Equal(PhaseStateCodes.PublishNotDraft, error.Code);
        Assert.All(Rows(phase, Landmine), row => Assert.Null(row.Snapshot.VideoUrl));
    }
}
