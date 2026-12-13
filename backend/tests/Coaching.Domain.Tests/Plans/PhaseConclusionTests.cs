using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseConclusionTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 4, 9, 0, 0, TimeSpan.FromHours(7));

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007 @ADR-f10-chuyen-phase-004: kết thúc kèm kết luận (trim) + lý do / mục tiêu phase tiếp theo, người và lúc lưu
    [Fact]
    public void BR002_Ending_saves_the_conclusion_with_the_end()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        var transition = phase2.End(D(12, 4), "  Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt  ", "Chuyển sang Lean bulk 6 tuần, +150 kcal", Coach, At);

        Assert.Equal(new PhaseTransition(PhaseStatus.Running, PhaseStatus.Ended, D(11, 10), D(12, 4)), transition);
        Assert.Equal(("Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt", "Chuyển sang Lean bulk 6 tuần, +150 kcal", (DateTimeOffset?)At, (Guid?)Coach),
            (phase2.Conclusion, phase2.NextPhaseNote, phase2.ConclusionUpdatedAt, phase2.ConclusionUpdatedByUserId));
    }

    // @BR-f10-chuyen-phase-001: phase Tạm dừng từ 01/12 kết thúc hôm nay 05/12 → Đã kết thúc 05/12, khoảng dừng đóng ở ngày kết thúc
    [Fact]
    public void BR001_A_paused_phase_can_be_ended()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        phase2.Pause(D(12, 1));

        var transition = phase2.End(D(12, 5), "Học viên nghỉ hẳn vì chấn thương");

        Assert.Equal((PhaseStatus.Paused, PhaseStatus.Ended), (transition.From, transition.To));
        Assert.Equal((PhaseStatus.Ended, (DateOnly?)D(12, 5), (DateOnly?)null), (phase2.Status, phase2.EndedOn, phase2.PausedSince));
        Assert.Equal((DateOnly?)D(12, 5), Assert.Single(phase2.Pauses).ResumedOn);
    }

    // @BR-f10-chuyen-phase-001: Nháp / Đã lên lịch / Đã kết thúc → phase.end_not_running, phase giữ nguyên, không lưu kết luận
    [Fact]
    public void BR001_Only_running_or_paused_phases_can_be_ended()
    {
        var draft = PhaseLifecycleFixtures.Draft("Phase 3", D(12, 8));
        var scheduled = PhaseLifecycleFixtures.Scheduled("Phase 3", D(12, 8));
        var ended = PhaseLifecycleFixtures.Running("Phase 1", D(11, 3));
        ended.End(D(12, 1), "Hoàn thành phase");

        Assert.Equal("phase.end_not_running", ErrorOf(() => draft.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal("phase.end_not_running", ErrorOf(() => scheduled.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal("phase.end_not_running", ErrorOf(() => ended.End(D(12, 4), "Chưa bắt đầu")));
        Assert.Equal((PhaseStatus.Draft, (string?)null), (draft.Status, draft.Conclusion));
        Assert.Equal(("Hoàn thành phase", (DateOnly?)D(12, 1)), (ended.Conclusion, ended.EndedOn));
    }

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-003: kết luận trống / chỉ khoảng trắng / 2001 ký tự → từ chối, phase vẫn Đang chạy, chưa có kết luận
    [Theory]
    [InlineData(null, "phase.conclusion_required")]
    [InlineData("", "phase.conclusion_required")]
    [InlineData("   ", "phase.conclusion_required")]
    [InlineData("2001", "phase.conclusion_too_long")]
    public void BR002_Conclusion_is_required_and_at_most_2000_characters(string? conclusion, string code)
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var text = conclusion == "2001" ? new string('x', 2001) : conclusion;

        Assert.Equal(code, ErrorOf(() => phase2.End(D(12, 4), text)));
        Assert.Equal((PhaseStatus.Running, (string?)null, (DateOnly?)null), (phase2.Status, phase2.Conclusion, phase2.EndedOn));
    }

    // @BR-f10-chuyen-phase-007: lý do và mục tiêu tuỳ chọn (trống → không lưu), tối đa 2000 ký tự
    [Fact]
    public void BR007_Next_phase_note_is_optional_and_at_most_2000_characters()
    {
        var withoutNote = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var tooLong = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));

        withoutNote.End(D(12, 4), "Đạt mục tiêu", "   ");

        Assert.Equal((PhaseStatus.Ended, (string?)null), (withoutNote.Status, withoutNote.NextPhaseNote));
        Assert.Equal("phase.next_note_too_long", ErrorOf(() => tooLong.End(D(12, 4), "Đạt mục tiêu", new string('x', 2001))));
        Assert.Equal(PhaseStatus.Running, tooLong.Status);
    }

    // @BR-f10-chuyen-phase-006: sửa / bổ sung kết luận phase đã kết thúc — lưu người sửa và thời điểm; trống → từ chối, giữ kết luận cũ; phase chưa kết thúc → 409
    [Fact]
    public void BR006_Conclusion_of_an_ended_phase_can_be_revised()
    {
        var phase2 = PhaseLifecycleFixtures.Running("Phase 2", D(11, 10));
        var running = PhaseLifecycleFixtures.Running("Phase 3", D(11, 10));
        phase2.End(D(12, 4), "Đạt cân nặng");
        var revisedAt = new DateTimeOffset(2026, 12, 10, 8, 30, 0, TimeSpan.FromHours(7));

        phase2.ReviseConclusion("Đạt cân nặng và vòng eo", Coach, revisedAt);

        Assert.Equal(("Đạt cân nặng và vòng eo", (DateTimeOffset?)revisedAt, (Guid?)Coach),
            (phase2.Conclusion, phase2.ConclusionUpdatedAt, phase2.ConclusionUpdatedByUserId));
        Assert.Equal("phase.conclusion_required", ErrorOf(() => phase2.ReviseConclusion("  ", Coach, At)));
        Assert.Equal("Đạt cân nặng và vòng eo", phase2.Conclusion);
        Assert.Equal("phase.conclusion_not_ended", ErrorOf(() => running.ReviseConclusion("Kết luận", Coach, At)));
    }
}
