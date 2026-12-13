using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class ClonePhaseHandlerTests
{
    private static readonly DateOnly Start = new(2026, 12, 8);

    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _coachId;
    private readonly ClonePhaseHandler _handler;

    public ClonePhaseHandlerTests()
    {
        var (coach, coachId) = PlanFakes.CurrentCoach();
        _coachId = coachId;
        _handler = new ClonePhaseHandler(coach, _students, _programs, _phases, _unitOfWork, new FakeClock(new DateOnly(2026, 12, 1)));
    }

    private Student Target()
    {
        var student = PlanFakes.Student(_coachId);
        _students.Students.Add(student);
        return student;
    }

    private Phase Source(string name = "PPL + Upper")
    {
        var phase = PlanFakes.Phase(_coachId, name);
        _phases.Phases.Add(phase);
        return phase;
    }

    private Task<Result<Coaching.Application.Plans.PhaseDetailDto>> CloneAsync(Guid studentId, Guid? sourceId, DateOnly? start = null) =>
        _handler.HandleAsync(studentId, new ClonePhaseCommand(sourceId, start ?? Start));

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: Version vừa nạp bằng Version đang lưu → nạp nguồn đúng một lần, tạo bản
    [Fact]
    public async Task ADR006_Same_version_loads_the_source_once_and_creates_the_clone()
    {
        var target = Target();
        var source = Source();

        var result = await CloneAsync(target.Id, source.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(1, _phases.GetCalls);
        Assert.Equal(1, _unitOfWork.SaveCount);
        var clone = Assert.Single(_phases.Added);
        Assert.Equal((target.Id, "PPL + Upper", PhaseStatus.Draft), (clone.StudentId, clone.Name, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: nguồn vừa được lưu ở nơi khác giữa lúc nạp (Version khác) → nạp lại
    // một lần; Version bằng sau khi nạp lại → bản nhân bản dựng từ lần nạp thứ hai (nội dung đã lưu gần nhất)
    [Fact]
    public async Task BR026_Changed_version_reloads_once_and_clones_the_latest_saved_source()
    {
        var target = Target();
        var first = Source("PPL + Upper");
        Source("PPL + Upper (lưu lần 2)");
        _phases.Versions.Enqueue([1]);
        _phases.Versions.Enqueue([]);

        var result = await CloneAsync(target.Id, first.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(2, _phases.GetCalls);
        Assert.Equal("PPL + Upper (lưu lần 2)", Assert.Single(_phases.Added).Name);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: Version vẫn khác sau khi nạp lại → 409, không tạo gì
    [Fact]
    public async Task BR026_Version_still_changing_after_reload_returns_conflict_and_creates_nothing()
    {
        var target = Target();
        var source = Source();
        _phases.Versions.Enqueue([1]);
        _phases.Versions.Enqueue([2]);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("phase.version_conflict", result.Error!.Code);
        Assert.Equal(ErrorKind.Conflict, result.Error.Kind);
        Assert.Equal(2, _phases.GetCalls);
        Assert.Empty(_phases.Added);
        Assert.Empty(_programs.Programs);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @ADR-f05c-nhan-ban-phase-006: nguồn vừa bị xoá (không còn Version) → 404 phase.not_found
    [Fact]
    public async Task ADR006_Source_deleted_after_loading_returns_not_found()
    {
        var target = Target();
        var source = Source();
        _phases.Versions.Enqueue(null);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("phase.not_found", result.Error!.Code);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @ADR-f05c-nhan-ban-phase-006 NFR-f05c-nhan-ban-phase-004: thực phẩm bị xoá giữa lúc đọc và lúc ghi (FK …_Foods_FoodId) → 400
    // plan.food_unavailable (lần lưu duy nhất bị huỷ trọn)
    [Fact]
    public async Task ADR006_Food_reference_violation_maps_to_food_unavailable()
    {
        var target = Target();
        var source = Source();
        _unitOfWork.Throw = new ReferenceConstraintException(new InvalidOperationException("547"), "FK_PhaseMealItems_Foods_FoodId");

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("plan.food_unavailable", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-006: FK khác (bài tập) hoặc không đọc được tên FK → plan.exercise_unavailable
    [Theory]
    [InlineData("FK_PhaseSessionExercises_Exercises_ExerciseId")]
    [InlineData(null)]
    public async Task ADR006_Other_reference_violation_maps_to_exercise_unavailable(string? constraint)
    {
        var target = Target();
        var source = Source();
        _unitOfWork.Throw = new ReferenceConstraintException(new InvalidOperationException("547"), constraint);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.Equal("plan.exercise_unavailable", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-003: học viên lạ báo trước nguồn lạ
    [Fact]
    public async Task ADR003_Unknown_student_is_reported_before_unknown_source()
    {
        var result = await CloneAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal("student.not_found", result.Error!.Code);
    }

    // @ADR-f05c-nhan-ban-phase-003: nguồn lạ (kể cả sourcePhaseId null) báo trước học viên đã kết thúc
    [Fact]
    public async Task ADR003_Unknown_source_is_reported_before_ended_student()
    {
        var target = Target();
        target.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc chương trình", Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.Equal("phase.not_found", (await CloneAsync(target.Id, Guid.NewGuid())).Error!.Code);
        Assert.Equal("phase.not_found", (await _handler.HandleAsync(target.Id, new ClonePhaseCommand(null, Start))).Error!.Code);
    }

    // @BR-f05c-nhan-ban-phase-006 @ADR-f05c-nhan-ban-phase-003: học viên đích đã kết thúc báo trước Version nguồn đang đổi
    // (409 phase.student_ended, không phải phase.version_conflict) — không so Version, không nạp lại nguồn
    [Fact]
    public async Task BR006_Ended_student_is_reported_before_source_version_conflict()
    {
        var ended = Target();
        ended.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc chương trình", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var source = Source();
        _phases.Versions.Enqueue([1]);
        _phases.Versions.Enqueue([2]);

        var result = await CloneAsync(ended.Id, source.Id);

        Assert.Equal("phase.student_ended", result.Error!.Code);
        Assert.Equal(1, _phases.GetCalls);
        Assert.Empty(_phases.Added);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @ADR-f05c-nhan-ban-phase-003: học viên đã kết thúc báo trước thiếu ngày bắt đầu; thiếu ngày → DomainException phase.start_required
    [Fact]
    public async Task ADR003_Ended_student_is_reported_before_missing_start_date()
    {
        var ended = Target();
        ended.ChangeCoachingStatus(CoachingStatus.Ended, "Kết thúc chương trình", Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var active = Target();
        var source = Source();

        var endedResult = await _handler.HandleAsync(ended.Id, new ClonePhaseCommand(source.Id, null));
        var missing = await Assert.ThrowsAsync<DomainException>(() =>
            _handler.HandleAsync(active.Id, new ClonePhaseCommand(source.Id, null)));

        Assert.Equal("phase.student_ended", endedResult.Error!.Code);
        Assert.Equal("phase.start_required", missing.Code);
        Assert.Empty(_phases.Added);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }
    // @BR-f06b-phien-ban-giao-an-025: nguồn có bản chờ → bản nhân bản mang nội dung bản chờ, không mang phiên bản; nguồn không đổi
    [Fact]
    public async Task BR025_A_source_with_a_pending_version_is_cloned_from_that_version()
    {
        var target = Target();
        var source = PlanFakes.PublishablePhase(_coachId, Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 10), name: "Phase 2");
        source.Publish(new DateOnly(2026, 11, 23), programHasRunning: false, startToday: false);
        source.CreateVersion(source.CaptureContent() with { Goal = "Giảm tải vai" }, new DateOnly(2026, 11, 28), "vai trái mỏi",
            new DateOnly(2026, 11, 23), Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        _phases.Phases.Add(source);

        var result = await CloneAsync(target.Id, source.Id);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var clone = Assert.Single(_phases.Added);
        Assert.Equal(("Giảm tải vai", PhaseStatus.Draft), (clone.Goal, clone.Status));
        Assert.Empty(clone.Versions);
        Assert.Equal("Recomp · giảm mỡ, tăng cơ", source.Goal);
    }
}
