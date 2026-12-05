using System.Text.Json;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class CreatePhaseVersionHandlerTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly DateOnly Today = new(2026, 11, 23);
    private const string AnyVersion = "AQ==";

    private readonly VersionHandlers _h = new();
    private readonly Student _student;

    public CreatePhaseVersionHandlerTests()
    {
        _student = PlanFakes.Student(_h.Coach.CoachId);
        _h.Students.Students.Add(_student);
    }

    private Phase Running()
    {
        var phase = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start, name: "Phase 2");
        phase.Publish(Today, programHasRunning: false, startToday: false);
        _h.Phases.Phases.Add(phase);
        return phase;
    }

    private static SavePhaseCommand Body(Phase p, string? goal = "Giảm tải vai") =>
        new(p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, goal, p.ScheduleNote, null, AnyVersion);

    private Task<Result<PhaseDetailDto>> CreateAsync(Phase phase, DateOnly effective, SavePhaseCommand? body = null,
        string? reason = "vai trái mỏi") =>
        _h.Create(Today).HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, effective, reason, body ?? Body(phase)));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _h.UnitOfWork.SaveCount);
        Assert.Empty(_h.Audit.Entries);
    }

    // thiếu version / ngày hiệu lực / nội dung → 400 trước khi mở transaction
    [Fact]
    public async Task BR001_Missing_parts_of_the_body_are_rejected_before_anything()
    {
        var phase = Running();
        var handler = _h.Create(Today);

        Assert.Equal(PhaseErrors.VersionRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(null, Today, "x", Body(phase)))).Error);
        Assert.Equal(PhaseErrors.VersionEffectiveRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, null, "x", Body(phase)))).Error);
        Assert.Equal(PhaseErrors.VersionContentRequired,
            (await handler.HandleAsync(phase.Id, new PhaseVersionCommand(AnyVersion, Today, "x", null))).Error);
        Assert.Equal(0, _h.UnitOfWork.Transactions);
    }

    // NFR-f06b-phien-ban-giao-an-003: phase không thuộc coach → 404 phase.not_found
    [Fact]
    public async Task NFR003_A_phase_of_another_coach_is_not_found()
    {
        var phase = PlanFakes.PublishablePhase(Guid.NewGuid(), Guid.NewGuid(), _student.Id, Start);
        _h.Phases.Phases.Add(phase);

        Assert.Equal(PhaseErrors.NotFound, (await CreateAsync(phase, Today.AddDays(1))).Error);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-004: phase Nháp → 409 phase.version_not_running, không ghi gì
    [Fact]
    public async Task BR004_A_draft_phase_is_rejected_with_409()
    {
        var draft = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start);
        _h.Phases.Phases.Add(draft);

        var error = (await CreateAsync(draft, Today.AddDays(1))).Error!;

        Assert.Equal(("phase.version_not_running", ErrorKind.Conflict), (error.Code, error.Kind));
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-005: học viên đã kết thúc coaching → 409 phase.student_ended; tạm dừng vẫn chỉnh được
    [Fact]
    public async Task BR005_Ended_coaching_blocks_but_paused_does_not()
    {
        var phase = Running();
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);
        Assert.Equal(PhaseErrors.StudentEnded, (await CreateAsync(phase, Today.AddDays(1))).Error);
        AssertNothingSaved();

        PlanFakes.WithCoaching(_student, CoachingStatus.Paused);
        Assert.True((await CreateAsync(phase, Today.AddDays(1))).IsSuccess);
    }

    // @BR-f06b-phien-ban-giao-an-027: nội dung phiên bản phải đủ điều kiện phát hành — không buổi nào xếp thứ / buổi đã xếp thứ không có bài / buổi chưa
    // xếp thứ → 400 phase.not_publishable nêu buổi, không ghi gì
    [Fact]
    public async Task BR027_A_version_that_is_not_publishable_is_rejected_with_the_issues()
    {
        var phase = Running();

        var none = (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { Sessions = [] })).Error!;
        Assert.Equal((PhaseStateCodes.NotPublishable, ErrorKind.Validation), (none.Code, none.Kind));
        Assert.Single(Issues(none, PublishBlocker.NoSessions));

        var emptySession = new SessionDraft(null, "Push", null, null, null, null, 0, []);
        var without = (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { Sessions = [emptySession] })).Error!;
        Assert.Equal(["Push"], Assert.Single(Issues(without, PublishBlocker.SessionWithoutExercises)).Sessions);

        var unscheduled = (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { Sessions = [emptySession with { Weekday = null, Name = "Cardio" }] })).Error!;
        Assert.Equal(["Cardio"], Assert.Single(Issues(unscheduled, PublishBlocker.SessionUnscheduled)).Sessions);
        AssertNothingSaved();
    }

    private static IEnumerable<PublishBlocker> Issues(Error error, string code) =>
        ((IReadOnlyList<PublishIssueDto>)error.Extensions!["issues"]!).Where(i => i.Code == code)
            .Select(i => new PublishBlocker(i.Code, i.Text, i.Sessions));

    // @BR-f06b-phien-ban-giao-an-003: thân đổi ngày bắt đầu hoặc số tuần → 400 phase.version_dates_fixed
    [Fact]
    public async Task BR003_Changing_start_or_weeks_is_rejected()
    {
        var phase = Running();

        Assert.Equal(PhaseErrors.VersionDatesFixed, (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { Weeks = 6 })).Error);
        Assert.Equal(PhaseErrors.VersionDatesFixed,
            (await CreateAsync(phase, Today.AddDays(1), Body(phase) with { StartDate = new DateOnly(2026, 11, 12) })).Error);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-007: tạo bản chờ — khoá chương trình, một transaction, một lần lưu, một dòng
    // lịch sử phase.version_created của coach {"number","effectiveDate","reason"}; phase hôm nay giữ nội dung cũ
    [Fact]
    public async Task BR001_Creating_a_pending_version_saves_once_with_one_history_line()
    {
        var phase = Running();

        var result = await CreateAsync(phase, new DateOnly(2026, 11, 24));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", 1, 1), (result.Value.Goal, _h.UnitOfWork.Transactions, _h.UnitOfWork.SaveCount));
        Assert.Equal(phase.ProgramId, Assert.Single(_h.Phases.Locks));
        var entry = Assert.Single(_h.Audit.Entries);
        Assert.Equal((PhaseAudit.VersionCreated, false, phase.Id.ToString()), (entry.Action, entry.System, entry.EntityId));
        using var details = JsonDocument.Parse(entry.Details!);
        Assert.Equal((2, "2026-11-24", "vai trái mỏi"), (details.RootElement.GetProperty("number").GetInt32(),
            details.RootElement.GetProperty("effectiveDate").GetString(), details.RootElement.GetProperty("reason").GetString()));
        Assert.Equal(("Giảm tải vai", PhaseVersionStatus.Pending), (phase.PendingVersion!.Content.Goal, phase.PendingVersion.Status));
    }

    // @BR-f06b-phien-ban-giao-an-008: hiệu lực hôm nay → áp dụng ngay, hai dòng lịch sử (tạo + áp dụng) của coach
    [Fact]
    public async Task BR008_A_version_for_today_applies_now()
    {
        var phase = Running();

        var result = await CreateAsync(phase, Today);

        Assert.Equal("Giảm tải vai", result.Value.Goal);
        Assert.Equal(new[] { (PhaseAudit.VersionCreated, false), (PhaseAudit.VersionApplied, false) },
            _h.Audit.Entries.Select(e => (e.Action, e.System)));
    }

    // @BR-f06b-phien-ban-giao-an-006: thiếu lý do → DomainException (400), không lưu
    [Fact]
    public async Task BR006_A_missing_reason_is_rejected_without_saving()
    {
        var phase = Running();

        var error = await Assert.ThrowsAsync<DomainException>(() => CreateAsync(phase, Today.AddDays(1), reason: "  "));

        Assert.Equal(PhaseStateCodes.VersionReasonRequired, error.Code);
        AssertNothingSaved();
    }

    // @BR-f06b-phien-ban-giao-an-012: đã có bản chờ → 409 phase.version_pending_exists
    [Fact]
    public async Task BR012_A_second_pending_version_is_rejected_with_409()
    {
        var phase = Running();
        Assert.True((await CreateAsync(phase, new DateOnly(2026, 11, 28))).IsSuccess);

        var error = (await CreateAsync(phase, new DateOnly(2026, 12, 1), Body(phase, "Khác"))).Error!;

        Assert.Equal((PhaseStateCodes.VersionPendingExists, ErrorKind.Conflict), (error.Code, error.Kind));
    }

    // @BR-f06b-phien-ban-giao-an-007 NFR-f06b-phien-ban-giao-an-001: người tạo = coach đang đăng nhập, thời điểm = đồng hồ hệ thống (giờ khác 00:00)
    [Fact]
    public async Task BR007_Creator_and_time_come_from_the_logged_in_coach_and_the_clock()
    {
        var phase = Running();
        var coach = (await _h.Coach.Coach.GetAsync())!;

        Assert.True((await CreateAsync(phase, new DateOnly(2026, 11, 24))).IsSuccess);

        var v2 = phase.PendingVersion!;
        Assert.Equal((coach.UserId, new FakeClock(Today, VersionHandlers.Morning).UtcNow), (v2.CreatedByUserId!.Value, v2.CreatedAt));
    }

    // @BR-f06b-phien-ban-giao-an-006 @BR-f06b-phien-ban-giao-an-020: phase Đang chạy chưa có phiên bản mà bị từ chối (thiếu lý do) → không Bản 1,
    // không dòng lịch sử, không lưu (kiểm hết rồi mới ghi)
    [Fact]
    public async Task BR006_A_rejected_create_on_a_phase_without_versions_leaves_no_trace()
    {
        var phase = PlanFakes.PublishablePhase(_h.Coach.CoachId, Guid.NewGuid(), _student.Id, Start, name: "Phase 2");
        typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, PhaseStatus.Running);
        _h.Phases.Phases.Add(phase);
        Assert.Empty(phase.Versions);

        await Assert.ThrowsAsync<DomainException>(() => CreateAsync(phase, Today.AddDays(1), reason: "  "));

        Assert.Empty(phase.Versions);
        AssertNothingSaved();
    }
}
