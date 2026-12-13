using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Application.Tracking;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: dữ liệu màn tổng kết — kết quả so với chỉ tiêu (cùng số liệu tiến độ F08),
/// kết luận, lý do / mục tiêu phase tiếp theo, phase kế tiếp, lịch sử trạng thái. NFR-f10-chuyen-phase-001: phase coach khác → 404.
/// </summary>
public sealed class GetPhaseSummaryHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    ITrackingRepository tracking,
    IPhaseHistoryReader history,
    ICoachRepository coaches,
    IClock clock)
{
    public async Task<Result<PhaseSummaryDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var today = clock.Today; // giờ Việt Nam
        var progress = await PhaseProgressLoader.LoadAsync(tracking, phase, today, ct);
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        var next = programPhases
            .Where(p => p.Id != phase.Id && p.Status is PhaseStatus.Draft or PhaseStatus.Scheduled && p.StartDate > phase.StartDate)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name, StringComparer.Ordinal)
            .FirstOrDefault();
        var updatedBy = phase.ConclusionUpdatedByUserId is { } userId ? (await coaches.GetByUserIdAsync(userId, ct))?.DisplayName : null;
        // @ADR-f10-chuyen-phase-002: khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời
        var timeline = phase.TimelineOn(today);
        int? week = phase.Status switch
        {
            PhaseStatus.Running => timeline.WeekOf(today),
            PhaseStatus.Paused => timeline.WeekOf(phase.PausedSince!.Value.AddDays(-1)) ?? 1,
            _ => null,
        };

        return new PhaseSummaryDto(phase.Id, student.Id, student.FullName, student.CoachingStatus.ToString(), phase.Name, phase.Status.ToString(),
            StudentVersion.Format(phase.Version), today, phase.StartDate, timeline.EndDate, phase.Weeks,
            week is { } w ? Math.Min(w, phase.Weeks) : null, phase.PausedSince, phase.EndedOn,
            PhaseResultEvaluator.Evaluate(progress).Select(PhaseSummaryViews.Result).ToList(),
            phase.Conclusion is { } text
                ? new PhaseConclusionDto(text, phase.ConclusionUpdatedAt is { } at ? clock.ToVietnamTime(at) : null, updatedBy)
                : null,
            phase.NextPhaseNote,
            next is null ? null : new NextPhaseSummaryDto(next.Id, next.Name, next.Status.ToString(), next.StartDate, next.Weeks, next.SessionsPerWeek),
            await history.ListAsync(phase.Id, ct));
    }
}
