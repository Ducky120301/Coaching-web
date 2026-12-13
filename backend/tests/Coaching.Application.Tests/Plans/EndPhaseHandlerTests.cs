using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class EndPhaseHandlerTests
{
    private const string AnyVersion = "AQ=="; // base64 hợp lệ; LifecyclePhaseRepository không so version

    private readonly LifecyclePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeAuditLog _audit = new();
    private readonly Coaching.Application.Coaches.CurrentCoach _coach;
    private readonly Student _student;
    private readonly Program _program;

    public EndPhaseHandlerTests()
    {
        (_coach, var coachId) = PlanFakes.CurrentCoach();
        _student = PlanFakes.Student(coachId, "Hoàng Minh Đức");
        _students.Students.Add(_student);
        _program = Program.Create(coachId, _student.Id);
    }

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private Phase Add(Phase phase)
    {
        _phases.Program.Add(phase);
        return phase;
    }

    private Task<Result<EndPhaseResultDto>> EndAsync(Phase phase, DateOnly today, string? nextStart = null, string? version = AnyVersion,
        string? reason = null) =>
        new EndPhaseHandler(_coach, _students, _phases, _unitOfWork, _audit, new FakeClock(today))
            .HandleAsync(phase.Id, new EndPhaseCommand(version, nextStart, reason, "Hoàn thành phase"));

    private void AssertNothingSaved()
    {
        Assert.Equal(0, _unitOfWork.SaveCount);
        Assert.Empty(_audit.Entries);
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-023: kết thúc phase đang chạy (không lý do)
    // → Kết thúc từ hôm nay; một dòng "phase.ended" do coach, không có lý do; khoá chương trình; trả phase vừa kết thúc, không phase kế tiếp
    [Fact]
    public async Task BR019_Ending_a_running_phase()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(("Ended", phase2.Id), (result.Value.Phase.Status, result.Value.Phase.Id));
        Assert.Null(result.Value.Next);
        Assert.Equal((PhaseStatus.Ended, D(12, 9)), (phase2.Status, phase2.EndedOn));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.ended", phase2.Id.ToString(), false), (entry.Action, entry.EntityId, entry.System));
        Assert.Null(PhaseAudit.ParseDetails(entry.Details)!.Reason);
        Assert.Equal((1, 1), (_unitOfWork.SaveCount, _phases.LockCalls));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn — trim rồi lưu vào Details.reason của dòng phase.ended; rỗng / khoảng trắng /
    // không gửi → không có lý do
    [Theory]
    [InlineData("  Học viên chấn thương vai  ", "Học viên chấn thương vai")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task BR023_Reason_is_optional_and_saved_with_the_ended_row(string? reason, string? saved)
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9), reason: reason);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(("phase.ended", saved), (entry.Action, PhaseAudit.ParseDetails(entry.Details)!.Reason));
    }

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do > 500 ký tự (sau trim) → 400 phase.end_reason_too_long TRƯỚC khi khoá/đổi gì
    [Fact]
    public async Task BR023_Reason_over_500_characters_is_rejected()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        var result = await EndAsync(phase2, D(12, 9), reason: new string('a', 501));

        Assert.Equal(("phase.end_reason_too_long", "Lý do kết thúc tối đa 500 ký tự.", ErrorKind.Validation),
            (result.Error!.Code, result.Error.Message, result.Error.Kind));
        Assert.Equal(PhaseStatus.Running, phase2.Status);
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-019 @BR-f06a-phat-hanh-vong-doi-022 @ADR-f06a-phat-hanh-vong-doi-001: Nháp / Đã lên lịch / Đã kết thúc →
    // 409 phase.end_not_running, không lưu, không lịch sử
    [Theory]
    [InlineData("draft")]
    [InlineData("scheduled")]
    [InlineData("ended")]
    public async Task BR019_Only_a_running_phase_can_be_ended(string state)
    {
        var phase3 = Add(state switch
        {
            "draft" => LifecyclePhases.Draft(_program, "Phase 3", D(12, 8)),
            "scheduled" => LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)),
            _ => LifecyclePhases.Running(_program, "Phase 3", D(11, 3)),
        });
        if (state == "ended")
            phase3.End(D(12, 1), "Hoàn thành phase");

        var result = await EndAsync(phase3, D(12, 4));

        Assert.Equal(("phase.end_not_running", ErrorKind.Conflict), (result.Error!.Code, result.Error.Kind));
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-024 @BR-f06a-phat-hanh-vong-doi-025 @ADR-f06a-phat-hanh-vong-doi-010: phase kế tiếp quá hẹn chạy ngay
    // trong cùng lần kết thúc; coach không chọn → bắt đầu hôm nay; hai dòng lịch sử do coach (OQ-T3)
    [Fact]
    public async Task BR024_Overdue_next_phase_runs_from_today_by_default()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(PhaseStatus.Ended, phase2.Status);
        Assert.Equal((PhaseStatus.Running, D(12, 10)), (phase3.Status, phase3.StartDate));
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 10), false, null), result.Value.Next);
        Assert.Equal(
            new[] { ("phase.ended", phase2.Id.ToString(), false), ("phase.activated", phase3.Id.ToString(), false) },
            _audit.Entries.Select(e => (e.Action, e.EntityId, e.System)));
        Assert.Equal(2, _unitOfWork.SaveCount); // C1: phase vừa End được lưu trước, rồi mới kích hoạt phase kế tiếp
    }

    // @BR-f06a-phat-hanh-vong-doi-025: "today" và null cùng nghĩa; "scheduled" giữ ngày đã hẹn
    [Theory]
    [InlineData("today", 10)]
    [InlineData("scheduled", 8)]
    public async Task BR025_Coach_picks_today_or_the_scheduled_date(string nextStart, int startDay)
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        Assert.True((await EndAsync(phase2, D(12, 10), nextStart)).IsSuccess);

        Assert.Equal((PhaseStatus.Running, D(12, startDay)), (phase3.Status, phase3.StartDate));
    }

    // @BR-f06a-phat-hanh-vong-doi-025: ngày khác hôm nay và ngày đã hẹn → 400 phase.next_start_invalid TRƯỚC khi khoá/đổi gì
    [Fact]
    public async Task BR025_Other_next_start_is_rejected_before_anything_changes()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));

        var result = await EndAsync(phase2, D(12, 10), "2026-12-09");

        Assert.Equal(("phase.next_start_invalid", ErrorKind.Validation), (result.Error!.Code, result.Error.Kind));
        Assert.Equal((PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
        Assert.Equal(0, _phases.LockCalls);
        AssertNothingSaved();
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08) @ADR-f06a-phat-hanh-vong-doi-010: phase 3 bắt đầu hôm nay (04/12–31/12) sẽ chồng phase 4 (29/12)
    // → KHÔNG từ chối: phase 3 chạy theo ngày đã hẹn 01/12, kết quả báo giữ ngày hẹn vì chồng phase 4; phase 4 giữ Đã lên lịch; hai dòng lịch
    // sử do coach. Phase vừa kết thúc (03/11–30/11) và chính phase 3 không bị tính là chồng ngày
    [Fact]
    public async Task BR026_Starting_next_today_into_another_scheduled_phase_keeps_the_booked_start()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", D(12, 29)));

        var result = await EndAsync(phase2, D(12, 4), "today");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status, phase4.Status));
        Assert.Equal(D(12, 1), phase3.StartDate);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 1), true, "Phase 4"), result.Value.Next);
        Assert.Equal(new[] { "phase.ended", "phase.activated" }, _audit.Entries.Select(e => e.Action));
        Assert.Equal(2, _unitOfWork.SaveCount); // C1: phase vừa End được lưu trước, rồi mới kích hoạt phase kế tiếp
    }

    // @BR-f06a-phat-hanh-vong-doi-026 (OQ-08): khoảng ngày bắt đầu hôm nay (04/12–31/12) không chồng phase 4 (05/01/2027) → bắt đầu hôm nay,
    // không báo giữ ngày hẹn
    [Fact]
    public async Task BR026_Starting_next_today_without_a_clash_starts_today()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        Add(LifecyclePhases.Scheduled(_program, "Phase 4", new DateOnly(2027, 1, 5)));

        var result = await EndAsync(phase2, D(12, 4), "today");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Running, D(12, 4)), (phase3.Status, phase3.StartDate));
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 4), false, null), result.Value.Next);
    }

    // @BR-f06a-phat-hanh-vong-doi-025 @BR-f06a-phat-hanh-vong-doi-026 @ADR-f06a-phat-hanh-vong-doi-010: coach chọn giữ ngày đã hẹn → chạy từ
    // ngày hẹn, không phải "hệ thống giữ ngày hẹn" (keptScheduledStart = false); phase vừa kết thúc không bị tính là chồng ngày
    [Fact]
    public async Task BR026_Keeping_the_scheduled_date_ends_fine()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 3)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 1)));
        var phase4 = Add(LifecyclePhases.Scheduled(_program, "Phase 4", D(12, 29)));

        var result = await EndAsync(phase2, D(12, 4), "scheduled");

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Running, PhaseStatus.Scheduled), (phase2.Status, phase3.Status, phase4.Status));
        Assert.Equal(D(12, 1), phase3.StartDate);
        Assert.Equal(new EndPhaseNextDto(phase3.Id, "Phase 3", D(12, 1), false, null), result.Value.Next);
    }

    // @BR-f06a-phat-hanh-vong-doi-027: phase hẹn sau hôm nay giữ Đã lên lịch và ngày hẹn; chỉ một dòng lịch sử (kết thúc)
    [Fact]
    public async Task BR027_Future_scheduled_phase_keeps_waiting()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 15)));

        Assert.True((await EndAsync(phase2, D(12, 10))).IsSuccess);

        Assert.Equal((PhaseStatus.Scheduled, D(12, 15)), (phase3.Status, phase3.StartDate));
        Assert.Equal("phase.ended", Assert.Single(_audit.Entries).Action);
    }

    // @ADR-f06a-phat-hanh-vong-doi-010 (ADR-f06a-phat-hanh-vong-doi-009, OQ-T1): học viên đã kết thúc coaching → kết thúc được phase đang
    // chạy, phase kế tiếp quá hẹn KHÔNG chạy
    [Fact]
    public async Task ADR010_Ended_student_phase_ends_without_starting_the_next()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));
        var phase3 = Add(LifecyclePhases.Scheduled(_program, "Phase 3", D(12, 8)));
        _student.ChangeCoachingStatus(CoachingStatus.Ended, "Hết gói", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.True((await EndAsync(phase2, D(12, 10))).IsSuccess);

        Assert.Equal((PhaseStatus.Ended, PhaseStatus.Scheduled), (phase2.Status, phase3.Status));
    }

    // @ADR-f06a-phat-hanh-vong-doi-010: thiếu version → 400 phase.version_required; lưu đụng rowversion → 409 phase.version_conflict;
    // đụng UX_Phases_ProgramId_Running → 409 phase.conflict
    [Fact]
    public async Task ADR010_Version_and_write_conflicts()
    {
        var phase2 = Add(LifecyclePhases.Running(_program, "Phase 2", D(11, 10)));

        Assert.Equal("phase.version_required", (await EndAsync(phase2, D(12, 4), version: null)).Error!.Code);

        _unitOfWork.Throw = new ConcurrencyConflictException(new InvalidOperationException("rowversion"));
        Assert.Equal("phase.version_conflict", (await EndAsync(phase2, D(12, 4))).Error!.Code);

        var other = Add(LifecyclePhases.Running(_program, "Phase khác", D(11, 10)));
        _unitOfWork.Throw = new UniqueConstraintException(new InvalidOperationException("2601"));
        Assert.Equal("phase.conflict", (await EndAsync(other, D(12, 4))).Error!.Code);
    }
}
