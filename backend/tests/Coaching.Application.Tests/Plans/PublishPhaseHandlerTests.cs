using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class PublishPhaseHandlerTests
{
    /// <summary>Thứ Sáu 04/12/2026 — "hôm nay" của spec F06a (giờ VN).</summary>
    private static readonly DateOnly Today = new(2026, 12, 4);

    private static readonly string Version = Convert.ToBase64String(new byte[] { 0, 0, 0, 0, 0, 0, 7, 209 });

    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeAuditLog _audit = new();
    private readonly FakeExerciseRepository _exercises = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Student _student;

    public PublishPhaseHandlerTests()
    {
        _student = PlanFakes.Student(_coach.CoachId);
        _students.Students.Add(_student);
    }

    // Task 2 thêm IExerciseRepository, Task 3 thêm PhaseActivation — sửa đúng factory này
    private PublishPhaseHandler Handler() =>
        new(_coach.Coach, _students, _phases, _exercises, _audit, new FakeClock(Today), _unitOfWork,
            new PhaseActivation(new FakeClock(Today), _unitOfWork, new FakeProgramRepository(), _students, _phases, _audit));

    /// <summary>Phase của chương trình (có trong ListInProgramForUpdateAsync); <paramref name="target"/> = phase được nạp để phát hành.</summary>
    private Phase InProgram(DateOnly start, string name = "Phase 3", bool target = true, int weeks = 4)
    {
        var phase = PlanFakes.PublishablePhase(_coach.CoachId, _programId, _student.Id, start, weeks, name);
        _phases.InProgram.Add(phase);
        if (target)
            _phases.Phases.Add(phase);
        return phase;
    }

    private Task<Result<PhaseDetailDto>> PublishAsync(Phase phase, bool? startToday = null, string? version = null) =>
        Handler().HandleAsync(phase.Id, new PublishPhaseCommand(version ?? Version, startToday));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @ADR-f06a-phat-hanh-vong-doi-011: thiếu version → 400 phase.version_required, không mở transaction
    [Fact]
    public async Task ADR011_Missing_version_is_rejected_before_anything()
    {
        var phase = InProgram(Today);

        var result = await Handler().HandleAsync(phase.Id, new PublishPhaseCommand(null, null));

        Assert.Equal("phase.version_required", result.Error!.Code);
        Assert.Equal(0, _unitOfWork.Transactions);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
    }

    // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác → 404 phase.not_found
    [Fact]
    public async Task NFR005_Phase_of_another_coach_is_not_found()
    {
        var foreign = PlanFakes.PublishablePhase(Guid.NewGuid(), _programId, _student.Id, Today);
        _phases.Phases.Add(foreign);

        var result = await PublishAsync(foreign);

        Assert.Equal((ErrorKind.NotFound, "phase.not_found"), (result.Error!.Kind, result.Error.Code));
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-003: bắt đầu hôm nay, chương trình chưa có
    // phase chạy → Đang chạy; khoá chương trình trong transaction; đúng một dòng phase.published của coach; một SaveChanges
    [Fact]
    public async Task BR012_Draft_starting_today_runs_with_one_history_row_by_the_coach()
    {
        var phase = InProgram(Today);

        var result = await PublishAsync(phase);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("Running", result.Value.Status);
        Assert.Equal(new[] { _programId }, _phases.Locks);
        Assert.Equal((1, 1), (_unitOfWork.Transactions, _unitOfWork.SaveCount));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal((PhaseAudit.Published, PhaseAudit.EntityType, phase.Id.ToString(), false),
            (entry.Action, entry.EntityType, entry.EntityId, entry.System));
        Assert.Equal(new PhaseAuditDetails("Draft", "Running", Today, null), PhaseAudit.ParseDetails(entry.Details));
    }

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): phase 2 Đang chạy (03/11–30/11, quá hạn); phase 3 bắt đầu 01/12 ≤ hôm nay, hoặc 08/12 với
    // "Phát hành ngay" (→ 04/12) → 409 phase.running_exists nêu phase 2; phase 3 vẫn Nháp, ngày giữ nguyên, không ghi gì
    [Theory]
    [InlineData(1, false)]
    [InlineData(8, true)]
    public async Task BR013_Start_from_today_while_phase_2_runs_is_rejected(int startDay, bool startToday)
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 3), "Phase 2", target: false);
        phase2.Publish(new DateOnly(2026, 11, 3), programHasRunning: false, startToday: false); // Đang chạy, quá hạn 30/11
        var phase3 = InProgram(new DateOnly(2026, 12, startDay));

        var result = await PublishAsync(phase3, startToday);

        Assert.Equal((ErrorKind.Conflict, "phase.running_exists",
                "Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal((PhaseStatus.Draft, new DateOnly(2026, 12, startDay)), (phase3.Status, phase3.StartDate));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013: phase 3 bắt đầu 01/12 chồng phase 2 Đang chạy 10/11–07/12 → báo
    // chồng ngày (409 phase.overlaps) trước "đang có phase chạy"
    [Fact]
    public async Task BR007_Overlap_is_reported_before_the_running_phase()
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 10), "Phase 2", target: false);
        phase2.Publish(Today, false, false);
        var phase3 = InProgram(new DateOnly(2026, 12, 1));

        var result = await PublishAsync(phase3);

        Assert.Equal((ErrorKind.Conflict, "phase.overlaps", "Trùng ngày với phase Phase 2 (10/11–07/12)."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal(PhaseStatus.Draft, phase3.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-014: bắt đầu 08/12 > hôm nay → Đã lên lịch, giữ ngày
    [Fact]
    public async Task BR014_Future_start_is_scheduled()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal(("Scheduled", new DateOnly(2026, 12, 8)), (result.Value.Status, result.Value.StartDate));
        Assert.Equal(new PhaseAuditDetails("Draft", "Scheduled", new DateOnly(2026, 12, 8), null),
            PhaseAudit.ParseDetails(Assert.Single(_audit.Entries).Details));
    }

    // @ADR-f06a-phat-hanh-vong-doi-011 (ADR-f06a-phat-hanh-vong-doi-013, OQ-T4): startToday = true với ngày tương lai → bắt đầu hôm nay, Đang chạy
    [Fact]
    public async Task ADR011_Start_today_publishes_a_future_phase_from_today()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase, startToday: true);

        Assert.Equal(("Running", Today), (result.Value.Status, result.Value.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-001: phase đã lên lịch → 409 phase.publish_not_draft, không ghi gì
    [Fact]
    public async Task BR001_Publishing_a_scheduled_phase_is_a_conflict()
    {
        var phase = InProgram(new DateOnly(2026, 12, 8));
        phase.Publish(Today, false, false);

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, "phase.publish_not_draft", "Chỉ phát hành được phase Nháp."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        Assert.Equal(PhaseStatus.Scheduled, phase.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên đã kết thúc coaching → 409 phase.student_ended, phase vẫn Nháp, không khoá, không ghi
    [Fact]
    public async Task BR002_Phase_of_an_ended_student_is_not_published()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, "phase.student_ended"), (result.Error!.Kind, result.Error.Code));
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Empty(_phases.Locks);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-002: học viên tạm dừng coaching vẫn phát hành được (học viên Chờ kích hoạt: mọi test khác — PlanFakes.Student
    // chưa kích hoạt)
    [Fact]
    public async Task BR002_Paused_student_can_be_published()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Paused);
        var phase = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase);

        Assert.Equal("Scheduled", result.Value.Status);
    }

    // @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-002: phase chưa có buổi → 400
    // phase.not_publishable kèm issues; không đổi trạng thái, không có dòng lịch sử
    [Fact]
    public async Task BR003_Blocked_publish_returns_issues_and_writes_no_history()
    {
        var phase = Phase.CreateDraft(_programId, _coach.CoachId, _student.Id,
            new PhaseInfo("Phase 1", new DateOnly(2026, 12, 9), 4, 5, null, null));
        _phases.InProgram.Add(phase);
        _phases.Phases.Add(phase);

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Validation, "phase.not_publishable", "Phase chưa đủ điều kiện phát hành."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        var issue = Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<PublishIssueDto>>(result.Error.Extensions!["issues"]));
        Assert.Equal(PublishBlocker.NoSessions, issue.Code);
        Assert.Equal(PhaseStatus.Draft, phase.Status);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-007: 3A đã lên lịch 08/12–04/01; phát hành 3B cùng ngày → 409 phase.overlaps nêu 3A + khoảng ngày
    [Fact]
    public async Task BR007_Overlapping_a_scheduled_phase_is_rejected()
    {
        var phase3A = InProgram(new DateOnly(2026, 12, 8), "Phase 3A", target: false);
        phase3A.Publish(Today, false, false);
        var phase3B = InProgram(new DateOnly(2026, 12, 8), "Phase 3B");

        var result = await PublishAsync(phase3B);

        Assert.Equal((ErrorKind.Conflict, "phase.overlaps", "Trùng ngày với phase Phase 3A (08/12–04/01)."),
            (result.Error!.Kind, result.Error.Code, result.Error.Message));
        AssertNothingSaved(); // transaction thật rollback (ExecuteInTransactionAsync) — trạng thái trong bộ nhớ không được lưu
    }

    // @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013: phase 3 bắt đầu 08/12 nối tiếp phase 2 Đang chạy 10/11–07/12 → được
    // (Đã lên lịch)
    [Fact]
    public async Task BR007_Phase_right_after_the_running_one_is_published()
    {
        var phase2 = InProgram(new DateOnly(2026, 11, 10), "Phase 2", target: false);
        phase2.Publish(Today, false, false);
        var phase3 = InProgram(new DateOnly(2026, 12, 8));

        var result = await PublishAsync(phase3);

        Assert.Equal("Scheduled", result.Value.Status);
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: lưu đụng rowversion → 409 phase.version_conflict; đụng UX_Phases_ProgramId_Running → 409 phase.conflict
    [Theory]
    [InlineData(false, "phase.version_conflict")]
    [InlineData(true, "phase.conflict")]
    public async Task ADR003_Write_conflicts_map_to_409(bool unique, string code)
    {
        var phase = InProgram(Today);
        _unitOfWork.Throw = unique
            ? new UniqueConstraintException(new InvalidOperationException("2601"))
            : new ConcurrencyConflictException(new InvalidOperationException("rowversion"));

        var result = await PublishAsync(phase);

        Assert.Equal((ErrorKind.Conflict, code), (result.Error!.Kind, result.Error.Code));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: phát hành điền video thư viện vào bản chụp thiếu video rồi mới lưu
    [Fact]
    public async Task ADR006_Publish_fills_missing_snapshot_videos_from_the_library()
    {
        var landmine = Exercise.Create(_coach.CoachId, "Landmine press", Guid.NewGuid(), Guid.NewGuid());
        landmine.SetVideo("https://www.youtube.com/watch?v=landmine");
        _exercises.Exercises.Add(landmine);
        var phase = Phase.CreateDraft(_programId, _coach.CoachId, _student.Id,
            new PhaseInfo("Phase 3", new DateOnly(2026, 12, 8), 4, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", null, null, null, null, 0, [new SessionExerciseDraft(null, landmine.Id, null, null, null, null, null, null)])],
            _ => new ExerciseSnapshot("Landmine press", "Vai", "Barbell", null), _ => PlanDose.Default);
        _phases.InProgram.Add(phase);
        _phases.Phases.Add(phase);

        var result = await PublishAsync(phase);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("https://www.youtube.com/watch?v=landmine", Assert.Single(Assert.Single(result.Value.Sessions).Exercises).VideoUrl);
    }
}
