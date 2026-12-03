using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCloneTests
{
    /// <summary>Thứ Ba 03/11/2026 — ngày bắt đầu của phase nguồn.</summary>
    private static readonly DateOnly SourceStart = new(2026, 11, 3);

    /// <summary>Thứ Ba 08/12/2026 — ngày coach nhập khi nhân bản.</summary>
    private static readonly DateOnly CloneStart = new(2026, 12, 8);

    private static readonly Guid TargetProgram = Guid.NewGuid();
    private static readonly Guid TargetCoach = Guid.NewGuid();
    private static readonly Guid TargetStudent = Guid.NewGuid();

    private static Phase Source(string? goal = "Recomp · giảm mỡ, tăng cơ", string? note = "Nghỉ Thứ 4 và Chủ nhật.") =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", SourceStart, 4, 4, goal, note));

    private static Phase CloneOf(Phase source, DateOnly? start = null) =>
        source.CloneTo(TargetProgram, TargetCoach, TargetStudent, start ?? CloneStart);

    // @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-009: bản nhân bản là phase mới (Id mới), Nháp, thuộc chương trình +
    // học viên đích (tham số), chưa có version
    [Fact]
    public void BR009_Clone_is_a_new_draft_owned_by_the_target()
    {
        var source = Source();

        var clone = CloneOf(source);

        Assert.NotEqual(source.Id, clone.Id);
        Assert.NotEqual(Guid.Empty, clone.Id);
        Assert.Equal((TargetProgram, TargetCoach, TargetStudent), (clone.ProgramId, clone.CoachId, clone.StudentId));
        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Empty(clone.Version);
    }

    // @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-011: ngày bắt đầu là ngày coach nhập, không phải ngày của nguồn;
    // ngày kết thúc tính lại theo số tuần chép từ nguồn
    [Fact]
    public void BR011_Clone_starts_on_the_entered_date_not_the_source_date()
    {
        var clone = CloneOf(Source());

        Assert.Equal(CloneStart, clone.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 4), clone.EndDate);
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public void BR010_Clone_may_start_in_the_past()
    {
        var past = new DateOnly(2026, 10, 31);

        Assert.Equal(past, CloneOf(Source(), past).StartDate);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → phase.start_required, nguồn không đổi
    [Fact]
    public void BR010_Clone_without_start_date_is_rejected()
    {
        var source = Source();

        var error = Assert.Throws<DomainException>(() => source.CloneTo(TargetProgram, TargetCoach, TargetStudent, null));

        Assert.Equal("phase.start_required", error.Code);
        Assert.Equal("Chọn ngày bắt đầu phase.", error.Message);
        Assert.Equal(SourceStart, source.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: tên, số tuần, số buổi mỗi tuần, mục tiêu, ghi chú lịch tuần bằng nguồn
    [Fact]
    public void BR015_Clone_keeps_name_weeks_sessions_goal_and_schedule_note()
    {
        var clone = CloneOf(Source());

        Assert.Equal(("PPL + Upper", 4, 4), (clone.Name, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015: nguồn không có mục tiêu / ghi chú → bản cũng không có
    [Fact]
    public void BR015_Clone_of_source_without_goal_has_no_goal()
    {
        var clone = CloneOf(Source(goal: null, note: null));

        Assert.Null(clone.Goal);
        Assert.Null(clone.ScheduleNote);
    }

    // @BR-f05c-nhan-ban-phase-008 @ADR-f05c-nhan-ban-phase-001: nhân bản không đổi nguồn (kể cả khi đích là chính chủ nguồn)
    [Fact]
    public void BR008_Cloning_leaves_the_source_unchanged()
    {
        var source = Source();
        var before = (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status);

        var clone = source.CloneTo(source.ProgramId, source.CoachId, source.StudentId, CloneStart);

        Assert.Equal(before, (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status));
        Assert.Equal((source.ProgramId, source.StudentId, source.Name), (clone.ProgramId, clone.StudentId, clone.Name));
        Assert.NotEqual(source.Id, clone.Id);
    }

    // @BR-f05c-nhan-ban-phase-007: mỗi lần gọi là một phase mới, hai lần → hai Id khác nhau
    [Fact]
    public void BR007_Each_clone_is_a_separate_phase()
    {
        var source = Source();

        Assert.NotEqual(CloneOf(source).Id, CloneOf(source).Id);
    }
}
