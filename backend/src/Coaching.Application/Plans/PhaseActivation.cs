using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-004 @ADR-f06a-phat-hanh-vong-doi-005: tự chuyển Đã lên lịch → Đang chạy. Hai lối vào cùng gọi
/// <see cref="PhaseSchedule.NextToActivate"/>: (a) <see cref="ActivateDue"/> trong transaction + khoá của lệnh gọi; (b)
/// <see cref="RunAsync"/> tự mở transaction + khoá (worker, đọc danh sách/chi tiết). "Hôm nay" luôn là IClock.Today (giờ Việt Nam —
/// NFR-f06a-phat-hanh-vong-doi-004).
/// </summary>
public sealed class PhaseActivation(
    IClock clock,
    IUnitOfWork unitOfWork,
    IProgramRepository programs,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit)
{
    /// <summary>
    /// Lối vào (a): chuyển phase đến hạn trong <paramref name="programPhases"/> (đã nạp, sau khoá của lệnh gọi; thấy cả thay đổi chưa
    /// lưu). Ghi "phase.activated" do Hệ thống. Không lưu — lệnh gọi SaveChanges. null = không phase nào chuyển.
    /// </summary>
    public Phase? ActivateDue(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus)
    {
        // @BR-f06a-phat-hanh-vong-doi-018: học viên đã kết thúc coaching → phase Đã lên lịch không tự chạy; Tạm dừng vẫn chạy
        if (coachingStatus == CoachingStatus.Ended)
            return null;

        // @BR-f06a-phat-hanh-vong-doi-015 @BR-f06a-phat-hanh-vong-doi-016 @BR-f06a-phat-hanh-vong-doi-017
        if (PhaseSchedule.NextToActivate(programPhases, today) is not { } next)
            return null;

        // tự chuyển giữ ngày đã hẹn; @BR-f06b-phien-ban-giao-an-021: Bản 1 do Hệ thống, thời điểm theo đồng hồ hệ thống
        var transition = next.Activate(today, next.StartDate, clock.UtcNow);
        PhaseAudit.RecordSystem(audit, PhaseAudit.Activated, next, transition); // @ADR-f06a-phat-hanh-vong-doi-007
        return next;
    }

    /// @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-021: như <see cref="ActivateDue"/>, nạp trọn nội dung phase sắp chạy trước (danh sách
    /// sau khoá chỉ có dòng Phases) để Bản 1 chụp đúng nội dung lúc chuyển. Lệnh ghi và RunAsync dùng method này.
    /// </summary>
    public async Task<Phase?> ActivateDueAsync(IReadOnlyList<Phase> programPhases, DateOnly today, CoachingStatus coachingStatus,
        CancellationToken ct = default)
    {
        if (coachingStatus == CoachingStatus.Ended || PhaseSchedule.NextToActivate(programPhases, today) is not { } next)
            return null;
        await phases.LoadContentAsync(next, ct);
        return ActivateDue(programPhases, today, coachingStatus);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-005: đọc một phase — phase Đã lên lịch đã tới hẹn thì tính lại tự chuyển cho cả chương trình rồi nạp lại bằng
    /// <paramref name="reload"/> (Task 4 thêm: phase Đang chạy có bản chờ tới hạn). Không tới hạn → trả chính phase đã nạp.
    /// </summary>
    public async Task<Phase?> CatchUpAsync(Phase phase, Func<CancellationToken, Task<Phase?>> reload, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(reload);
        if (!(phase.Status == PhaseStatus.Scheduled && phase.StartDate <= clock.Today))
            return phase;
        await RunAsync(phase.ProgramId, ct);
        return await reload(ct);
    }

    /// <summary>
    /// Lối vào (b): transaction riêng → khoá chương trình → nạp phase của chương trình → <see cref="ActivateDue"/> → lưu. true = vừa
    /// chuyển một phase. NFR-f06a-phat-hanh-vong-doi-001: lần chạy lặp/đồng thời chờ khoá rồi thấy không còn phase đến hạn → false,
    /// không ghi lịch sử lần hai.
    /// </summary>
    public async Task<bool> RunAsync(Guid programId, CancellationToken ct = default)
    {
        try
        {
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            var result = await unitOfWork.ExecuteInTransactionAsync<bool>(async token =>
            {
                if (await programs.GetAsync(programId, token) is not { } program)
                    return false;
                if (await students.GetAsync(program.StudentId, program.CoachId, token) is not { } student)
                    return false;

                await phases.LockProgramAsync(program.Id, token); // @ADR-f06a-phat-hanh-vong-doi-003
                var programPhases = await phases.ListInProgramForUpdateAsync(program.Id, token);
                if (await ActivateDueAsync(programPhases, clock.Today, student.CoachingStatus, token) is null)
                    return false;

                await unitOfWork.SaveChangesAsync(token);
                return true;
            }, ct);
            return result.IsSuccess && result.Value;
        }
        catch (Exception ex) when (ex is UniqueConstraintException or ConcurrencyConflictException)
        {
            // NFR-f06a-phat-hanh-vong-doi-002: lệnh khác vừa đổi chương trình (UX_Phases_ProgramId_Running / rowversion) — bỏ lượt này,
            // lần đọc/vòng worker sau tính lại
            return false;
        }
    }
}
