using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-011: thân POST /api/admin/phases/{id}/publish. <see cref="Version"/> bắt buộc (base64 rowversion lúc mở);
/// <see cref="StartToday"/> true = "Phát hành ngay" (ADR-f06a-phat-hanh-vong-doi-013); null/false = theo ngày bắt đầu đã soạn.
/// </summary>
public sealed record PublishPhaseCommand(string? Version, bool? StartToday);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-003: phát hành phase Nháp — một transaction có khoá chương trình; lỗi ở bất
/// kỳ bước nào → rollback, không đổi trạng thái, không có dòng lịch sử (BR-f06a-phat-hanh-vong-doi-034 ví dụ 4).
/// </summary>
public sealed class PublishPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PublishPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @ADR-f06a-phat-hanh-vong-doi-011: version bắt buộc như PUT
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // @ADR-f06a-phat-hanh-vong-doi-003: mọi bước nạp nằm TRONG delegate (execution strategy có thể chạy lại sau ChangeTracker.Clear)
        return await unitOfWork.ExecuteInTransactionAsync(
            token => PublishAsync(coach.Id, coach.UserId, id, version, command.StartToday == true, token), ct);
    }

    private async Task<Result<PhaseDetailDto>> PublishAsync(Guid coachId, Guid actorUserId, Guid id, byte[] version, bool startToday,
        CancellationToken ct)
    {
        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-001: chỉ Nháp — kiểm trước học viên (thứ tự bảng lỗi); Phase.Publish kiểm lại
        if (phase.Status != PhaseStatus.Draft)
            return PhaseErrors.PublishNotDraft;

        // @BR-f06a-phat-hanh-vong-doi-002 (OQ-06): học viên đã kết thúc coaching → không phát hành; Tạm dừng / Chờ kích hoạt vẫn được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: khoá chương trình rồi mới đọc các phase khác (tracked)
        await phases.LockProgramAsync(phase.ProgramId, ct);
        var programPhases = await phases.ListInProgramForUpdateAsync(phase.ProgramId, ct);

        // NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ Việt Nam, không theo giờ máy chủ
        var today = clock.Today;

        // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005:
        // mọi lỗi chặn trong một lần trả, không đổi gì. @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): ngày kết thúc dự kiến đã qua không chặn
        var blockers = phase.PublishBlockers();
        if (blockers.Count > 0)
            return PhaseErrors.NotPublishable(blockers);

        // @ADR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-008: bản chụp bài thiếu video nhận video hiện tại của thư viện (một truy
        // vấn thư viện), ở Nháp, trước Publish — học viên nhận video coach vừa thêm
        var readiness = await PublishReadiness.LoadAsync(exercises, coachId, phase, ct);
        phase.FillMissingVideos(readiness.LibraryVideo);

        // @ADR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-017: phase Đã lên lịch quá hẹn (chưa ai đọc / worker chưa chạy)
        // chạy TRƯỚC khi tính hasRunning — nếu không, phase vừa phát hành với ngày bắt đầu hôm nay sẽ giành chỗ Đang chạy của phase hẹn
        // sớm hơn (đúng thứ tự: phase hẹn sớm hơn chạy, phát hành bị 409 phase.running_exists — BR-013). Lỗi ở bước sau → transaction
        // rollback, việc chuyển trong bộ nhớ không được lưu.
        await activation.ActivateDueAsync(programPhases, today, student.CoachingStatus, ct);

        // @BR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014: trạng thái theo ngày bắt đầu và
        // việc chương trình đang có phase Đang chạy (đọc sau khoá)
        // @ADR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-017: phase SỐNG khác (Đang chạy hoặc Tạm dừng)
        var running = programPhases.FirstOrDefault(p => p.Id != phase.Id && p.Status.IsLive());
        var hasRunning = running is not null;

        // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): ngày bắt đầu (sau "Phát hành ngay") từ hôm nay trở về trước mà chương trình còn phase
        // Đang chạy → 409 phase.running_exists nêu tên phase đó, không đổi gì. Kiểm SAU chồng ngày (@BR-f06a-phat-hanh-vong-doi-007 báo
        // trước, so trên khoảng ngày phase sẽ có) và TRƯỚC Phase.Publish (Domain ném phase.publish_running_exists cùng điều kiện — phòng thủ)
        var start = phase.StartDateOnPublish(today, startToday);
        if (running is not null && start <= today)
            // @BR-f10-chuyen-phase-017: phase Tạm dừng → luôn báo "đang tạm dừng" (trước cả chồng ngày); phase Đang chạy giữ thứ tự F06a
            return running.Status == PhaseStatus.Paused
                ? PhaseErrors.LiveExists(running)
                : PhaseOverlap.Find(phase, programPhases, start: start) ?? PhaseErrors.LiveExists(running);

        // @BR-f06b-phien-ban-giao-an-021: chạy ngay → Bản 1 do coach phát hành, thời điểm theo đồng hồ hệ thống
        var transition = PhaseLifecycle.Try(() => phase.Publish(today, hasRunning, startToday, clock.UtcNow, actorUserId));
        if (!transition.IsSuccess)
            return transition.Error!;

        // @BR-f06a-phat-hanh-vong-doi-007: khoảng ngày (sau "Phát hành ngay") không chồng phase Đã lên lịch / Đang chạy cùng chương trình;
        // chồng → trả lỗi, transaction rollback nên trạng thái vừa đổi trong bộ nhớ không được lưu
        if (PhaseOverlap.Find(phase, programPhases) is { } overlap)
            return overlap;

        // @BR-f06a-phat-hanh-vong-doi-034 @ADR-f06a-phat-hanh-vong-doi-007: một dòng lịch sử của coach, lưu cùng unit of work
        PhaseAudit.Record(audit, PhaseAudit.Published, phase, transition.Value);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f06a-phat-hanh-vong-doi-002: UX_Phases_ProgramId_Live (@ADR-f10-chuyen-phase-001)
        }

        return PhaseDetailDto.From(phase, clock);
    }
}
