using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>@BR-f10-chuyen-phase-006: thân PUT …/conclusion.</summary>
public sealed record ReviseConclusionCommand(string? Conclusion);

/// <summary>
/// @BR-f10-chuyen-phase-006 @ADR-f10-chuyen-phase-004: sửa / bổ sung kết luận phase Đã kết thúc — người sửa = coach đang đăng nhập, thời điểm = IClock.
/// Không ghi lịch sử (ADR-f10-chuyen-phase-005). NFR-f10-chuyen-phase-001: phase coach khác → 404.
/// </summary>
public sealed class ReviseConclusionHandler(CurrentCoach currentCoach, IPhaseRepository phases, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<PhaseConclusionDto>> HandleAsync(Guid id, ReviseConclusionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        var conclusion = command.Conclusion?.Trim();
        if (string.IsNullOrEmpty(conclusion))
            return PhaseErrors.ConclusionRequired;
        if (conclusion.Length > Phase.ConclusionMaxLength)
            return PhaseErrors.ConclusionTooLong;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;

        var now = clock.UtcNow;
        if (PhaseLifecycle.Check(() => phase.ReviseConclusion(conclusion, coach.UserId, now)) is { } notEnded)
            return notEnded;
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        return new PhaseConclusionDto(phase.Conclusion!, clock.ToVietnamTime(now), coach.DisplayName);
    }
}
