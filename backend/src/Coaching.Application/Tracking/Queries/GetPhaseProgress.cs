
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: chỉ tiêu và thực tế của một phase tính khi đọc, kèm phase liền trước và thay đổi (@BR-f08-dashboard-tien-do-026,
/// @BR-f08-dashboard-tien-do-027). NFR-f08-dashboard-tien-do-002: học viên / phase của coach khác (hoặc phase không thuộc học viên đó) → 404.
/// </summary>
public sealed class GetPhaseProgressHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, IClock clock)
{
    public async Task<Result<PhaseProgressDto>> HandleAsync(Guid studentId, Guid phaseId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is null)
            return StudentErrors.NotFound;
        if (await phases.GetAsync(phaseId, coach.Id, ct) is not { } phase || phase.StudentId != studentId)
            return PhaseErrors.NotFound;

        // NFR-f08-dashboard-tien-do-003: "hôm nay" theo giờ Việt Nam
        var today = clock.Today;
        var progress = await ProgressOfAsync(phase, today, ct);
        if (await PreviousOfAsync(phase, coach.Id, ct) is not { } previous)
            return PhaseProgressViews.ToDto(phase, progress);

        var previousProgress = await ProgressOfAsync(previous, today, ct);
        return PhaseProgressViews.ToDto(phase, progress, previous, previousProgress,
            PhaseProgressCalculator.Compare(previousProgress.Summary, progress.Summary));
    }

    /// <summary>
    /// @BR-f08-dashboard-tien-do-026: phase liền trước = phase Đã kết thúc của cùng học viên có ngày kết thúc thực tế gần nhất, không sau ngày bắt đầu của
    /// phase đang xem (EndedOn &lt;= StartDate: F06a cho kết thúc và bắt đầu cùng ngày). Phase đầu tiên → null.
    /// </summary>
    private async Task<Phase?> PreviousOfAsync(Phase phase, Guid coachId, CancellationToken ct)
    {
        var candidate = (await phases.ListByStudentAsync(phase.StudentId, coachId, ct))
            .Where(p => p.Id != phase.Id && p.Status == PhaseStatus.Ended && p.EndedOn is { } endedOn && endedOn <= phase.StartDate)
            .OrderByDescending(p => p.EndedOn)
            .ThenByDescending(p => p.StartDate)
            .FirstOrDefault();
        return candidate is null ? null : await phases.GetAsync(candidate.Id, coachId, ct);
    }

    private async Task<PhaseProgress> ProgressOfAsync(Phase phase, DateOnly today, CancellationToken ct)
    {
        // Calculator chỉ có tuần cho phase Đang chạy / Đã kết thúc — các trạng thái khác không cần đọc dữ liệu theo dõi
        // @BR-f10-chuyen-phase-023: phase Tạm dừng vẫn có tiến độ (ngày dừng không có buổi dự kiến)
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return PhaseProgressCalculator.Calculate(phase, [], [], [], today);
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.TimelineOn(today), phase.EndedOn, today);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var checkIns = await tracking.ListCheckInsAsync(phase.StudentId, phase.StartDate, lastDay, ct);
        return PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today);
    }
}
