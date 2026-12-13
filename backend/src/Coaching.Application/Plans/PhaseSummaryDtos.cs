using Coaching.Domain.Tracking;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: một dòng "Kết quả so với chỉ tiêu". Metric: weight | waist | steps | sleep | trainingAdherence |
/// dietAdherence | sessions. Target (bước / ngủ) hoặc TargetText (cân nặng nguyên văn); Start/End = TB tuần đầu / tuần cuối có số liệu; Planned/Completed
/// chỉ ở "sessions". Verdict: Met | NotMet | NotEvaluated | NoData.
/// </summary>
public sealed record PhaseResultDto(string Metric, TargetDto? Target, string? TargetText, decimal? Start, decimal? End, int? Planned, int? Completed,
    string Verdict);

/// <summary>Phase kế tiếp (Nháp / Đã lên lịch bắt đầu sớm nhất sau phase này).</summary>
public sealed record NextPhaseSummaryDto(Guid Id, string Name, string Status, DateOnly StartDate, int Weeks, int SessionsPerWeek);

/// <summary>
/// @ADR-f10-chuyen-phase-006: GET …/summary — dữ liệu màn AD07 "Tổng kết và chuyển phase". EndDate = ngày kết thúc dự kiến tính tới hôm qua nếu đang dừng
/// (ADR-f10-chuyen-phase-002); WeekOf = tuần hiện tại (Đang chạy) / tuần lúc dừng (Tạm dừng), tối đa số tuần; null khi chưa / đã hết chạy. Version =
/// rowversion cho các lệnh F10. Chỉ admin (NFR-f10-chuyen-phase-001) — có NextPhaseNote (@BR-f10-chuyen-phase-005).
/// </summary>
public sealed record PhaseSummaryDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string CoachingStatus,
    string Name,
    string Status,
    string Version,
    DateOnly Today,
    DateOnly StartDate,
    DateOnly EndDate,
    int Weeks,
    int? WeekOf,
    DateOnly? PausedSince,
    DateOnly? EndedOn,
    IReadOnlyList<PhaseResultDto> Results,
    PhaseConclusionDto? Conclusion,
    string? NextPhaseNote,
    NextPhaseSummaryDto? NextPhase,
    IReadOnlyList<PhaseHistoryItemDto> History);

internal static class PhaseSummaryViews
{
    public static PhaseResultDto Result(PhaseResult r) => new(
        r.Metric is { } metric ? TrackedMetrics.Code(metric) : "sessions",
        TargetDto.Of(r.Target.Range), r.Target.Text, r.Start, r.End, r.Sessions?.Planned, r.Sessions?.Completed, r.Verdict.ToString());
}
