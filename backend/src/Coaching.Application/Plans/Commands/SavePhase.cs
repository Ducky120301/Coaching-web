using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003 @ADR-f05b-thuc-don-chi-tieu-002: "Lưu nháp" gửi trọn phase + version lúc mở. null ở thông tin = coach
/// chưa nhập (Domain báo lỗi theo mã); <see cref="Sessions"/> / <see cref="Meals"/> null = giữ nguyên phần đó (thân F05a vẫn hợp lệ —
/// NFR-f05b-thuc-don-chi-tieu-003).
/// </summary>
public sealed record SavePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    IReadOnlyList<SessionDraft>? Sessions,
    string? Version,
    IReadOnlyList<MealCommand?>? Meals = null,
    // @ADR-f05b-thuc-don-chi-tieu-006: true = chốt thực đơn (sau khi thay) làm thực đơn gốc; null/false = không chốt
    bool? PinOriginalMenu = null,
    // @ADR-f05b-thuc-don-chi-tieu-002: null = giữ nguyên; có = thay trọn danh sách
    IReadOnlyList<SupplementCommand?>? Supplements = null,
    // @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010: null = giữ nguyên; có = thay trọn
    TargetsCommand? Targets = null,
    IReadOnlyList<string?>? CheckInMetrics = null)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

/// <summary>Bữa trong thân PUT. Giờ "HH:mm" hoặc null; <see cref="Id"/> null = bữa mới.</summary>
public sealed record MealCommand(
    Guid? Id,
    Guid? OriginalMealId,
    string? Name,
    string? StartTime,
    string? EndTime,
    IReadOnlyList<MealItemCommand?>? Items);

/// <summary>Món trong thân PUT. <see cref="Id"/> null = món mới (server chụp bản thư viện — Task 2).</summary>
public sealed record MealItemCommand(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity);

/// <summary>@ADR-f05b-thuc-don-chi-tieu-011: một thực phẩm bổ sung gửi lên — không Id; <see cref="Group"/> = "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient".</summary>
public sealed record SupplementCommand(string? Name, string? Dose, string? Group, string? Timing);

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: một chỉ tiêu dạng cấu trúc — Kind "Exact" | "Range" | "AtLeast"; cả ba null = không đặt
/// (@BR-f05b-thuc-don-chi-tieu-035).
/// </summary>
public sealed record TargetCommand(string? Kind, decimal? From, decimal? To);

/// <summary>@ADR-f05b-thuc-don-chi-tieu-002: chỉ tiêu của phase, gửi thì thay trọn; chỉ tiêu con null = chưa đặt.</summary>
public sealed record TargetsCommand(TargetCommand? Steps, TargetCommand? Sleep, TargetCommand? Water, TargetCommand? Salt, string? Weight)
{
    // @BR-f05b-thuc-don-chi-tieu-035 … @BR-f05b-thuc-don-chi-tieu-042: Domain kiểm từng luật, lỗi DomainException mang field
    internal ActivityTargets ToTargets() => ActivityTargets.Create(
        Target(TargetType.Steps, Steps), Target(TargetType.Sleep, Sleep), Target(TargetType.Water, Water),
        Target(TargetType.Salt, Salt), Weight);

    private static ActivityTarget? Target(TargetType type, TargetCommand? command) =>
        command is null ? null : ActivityTarget.Create(type, command.Kind, command.From, command.To);
}

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003 @ADR-f06a-phat-hanh-vong-doi-008: lưu phase theo trạng thái — Nháp như F05 (không khoá, không lịch sử);
/// Đã lên lịch: khoá chương trình, kết quả phải còn đủ buổi để phát hành (@BR-f06a-phat-hanh-vong-doi-031) và không chồng ngày, ghi lịch
/// sử (@BR-f06a-phat-hanh-vong-doi-035), tính lại tự chạy (@BR-f06a-phat-hanh-vong-doi-015); Đang chạy / Kết thúc: 409 phase.not_editable
/// (@BR-f06a-phat-hanh-vong-doi-032, @BR-f06a-phat-hanh-vong-doi-033).
/// </summary>
public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    PhaseContentWriter writer,
    IUnitOfWork unitOfWork,
    IClock clock,
    IAuditLog audit,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bắt buộc version lúc mở — GetForUpdateAsync luôn ghi dòng Phases
        // nên bản cũ bị từ chối cả khi chỉ thực đơn, gốc, bổ sung, chỉ tiêu hay check-in đổi
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @ADR-f06a-phat-hanh-vong-doi-003: trạng thái chỉ biết sau khi nạp → mọi lần lưu chạy trong transaction, nạp trong delegate
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => SaveAsync(id, coach.Id, version, command, innerCt), ct);
    }

    private async Task<Result<PhaseDetailDto>> SaveAsync(Guid id, Guid coachId, byte[] version, SavePhaseCommand command,
        CancellationToken ct)
    {
        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-032 @BR-f06a-phat-hanh-vong-doi-033 @ADR-f06a-phat-hanh-vong-doi-001: Đang chạy / Kết thúc → 409
        // phase.not_editable trước mọi kiểm khác (bảng lỗi tech-design: not_editable trên student_ended)
        if (PhaseLifecycle.Check(phase.EnsureEditable) is { } locked)
            return locked;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007 @BR-f05b-thuc-don-chi-tieu-048 @ADR-f06a-phat-hanh-vong-doi-009: học
        // viên đã kết thúc coaching → không sửa phase nào (kiểm TRƯỚC mọi phần mới); Tạm dừng vẫn soạn được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f06a-phat-hanh-vong-doi-030 @ADR-f06a-phat-hanh-vong-doi-008: phase Đã lên lịch sửa được như nháp, dưới khoá chương trình
        var scheduled = phase.Status == PhaseStatus.Scheduled;
        if (scheduled)
            await phases.LockProgramAsync(phase.ProgramId, ct);

        // @ADR-f06b-phien-ban-giao-an-005: áp nội dung qua PhaseContentWriter (dùng chung với phiên bản F06b) — thân hỏng → 400,
        // lỗi nội dung → DomainException 400; chưa SaveChanges nên phase giữ nguyên
        var written = await writer.ApplyAsync(phase, command, coachId, ct);
        if (!written.IsSuccess)
            return written.Error!;

        // @BR-f06a-phat-hanh-vong-doi-031 @ADR-f06a-phat-hanh-vong-doi-002: kết quả phải còn đủ buổi để phát hành — 400
        // phase.not_publishable nêu mọi buổi vi phạm; chưa SaveChanges nên phase giữ nội dung cũ
        if (scheduled && PhaseBlockers.ForScheduledSave(phase) is { Count: > 0 } blockers)
            return PhaseErrors.NotPublishable(blockers);

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @BR-f06a-phat-hanh-vong-doi-007: không chồng phase Đã lên lịch / Đang
        // chạy khác của chương trình (với phase Đã lên lịch: đọc sau khoá)
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        if (scheduled)
        {
            // @BR-f06a-phat-hanh-vong-doi-035 @ADR-f06a-phat-hanh-vong-doi-007: một dòng "sửa phase đã lên lịch" của coach
            PhaseAudit.RecordScheduledEdit(audit, phase);

            // @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005 @BR-f06a-phat-hanh-vong-doi-015: đổi ngày bắt đầu về hôm
            // nay khi chương trình không có phase chạy → Đang chạy ngay trong lần lưu này (cùng khoá, cùng transaction)
            var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, ct);
            await activation.ActivateDueAsync(programPhases, clock.Today, student.CoachingStatus, ct);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // @BR-f05a-phase-buoi-tap-029
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Live
        }
        catch (ReferenceConstraintException e)
        {
            // @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f05c-nhan-ban-phase-006: bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (FK SQL 547)
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }

        return PhaseDetailDto.From(phase, clock);
    }
}
