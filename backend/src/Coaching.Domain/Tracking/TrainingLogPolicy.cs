using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi ghi nhật ký / check-in (tech-design §3).</summary>
public static class TrainingLogCodes
{
    public const string CoachingEnded = "training_log.coaching_ended";
    public const string PhaseNotRunning = "training_log.phase_not_running";
    // @ADR-f14-chinh-hanh-vi-nho-001
    public const string PhaseEnded = "training_log.phase_ended";
    public const string FutureDay = "training_log.future_day";
    public const string NoSession = "training_log.no_session";
    public const string ExerciseNotFound = "training_log.exercise_not_found";
    public const string NotEditable = "training_log.not_editable";
}

/// <summary>
/// @ADR-f12-nhat-ky-checkin-005: học viên tạo / sửa được nhật ký (và check-in — Task 4) hay không. Thứ tự kiểm cố định để mã lỗi ổn định:
/// coaching Đã kết thúc → phase Đã kết thúc → phase Đang chạy → ngày ≤ hôm nay → đúng một buổi dự kiến.
/// </summary>
public static class TrainingLogPolicy
{
    public static StudentSession CheckStart(StudentSchedule schedule, DateOnly date, CoachingStatus coaching)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        // @BR-f12-nhat-ky-checkin-005
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        // @BR-f14-chinh-hanh-vi-nho-002 @ADR-f14-chinh-hanh-vi-nho-001: phase Đã kết thúc có lý do riêng (tạm dừng giữ lý do cũ)
        if (schedule.Phase.Status == PhaseStatus.Ended)
            throw new DomainException(TrainingLogCodes.PhaseEnded, "Phase đã kết thúc, không ghi được buổi mới.");
        // @BR-f12-nhat-ky-checkin-003
        if (schedule.Phase.Status != PhaseStatus.Running)
            throw new DomainException(TrainingLogCodes.PhaseNotRunning, "Phase không đang chạy, không ghi được buổi mới.");
        // @BR-f12-nhat-ky-checkin-002
        if (date > schedule.Today)
            throw new DomainException(TrainingLogCodes.FutureDay, "Chưa tới ngày này.");
        // @BR-f12-nhat-ky-checkin-001: buổi dự kiến của ngày (đã tính buổi dời — ngày gốc của buổi dời không còn buổi)
        return schedule.SessionsOn(date).FirstOrDefault()
               ?? throw new DomainException(TrainingLogCodes.NoSession, "Ngày này không có buổi tập.");
    }

    /// <summary>@BR-f12-nhat-ky-checkin-004: trạng thái phase không chặn sửa; @BR-f12-nhat-ky-checkin-005 coaching Đã kết thúc thì chặn.</summary>
    public static void CheckEdit(SessionLog log, CoachingStatus coaching)
    {
        ArgumentNullException.ThrowIfNull(log);
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        // @ADR-f12-nhat-ky-checkin-001: nhật ký F08 cũ không có bản chụp
        if (!log.HasSnapshot)
            throw new DomainException(TrainingLogCodes.NotEditable, "Nhật ký này không sửa được.");
    }

    /// <summary>@BR-f12-nhat-ky-checkin-006 @BR-f12-nhat-ky-checkin-028: check-in không phụ thuộc phase (BR-f12-nhat-ky-checkin-037).</summary>
    public static void CheckCheckIn(DateOnly date, DateOnly today, CoachingStatus coaching)
    {
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(TrainingLogCodes.CoachingEnded, "Bạn đã kết thúc coaching, không ghi thêm được.");
        if (date > today)
            throw new DomainException(TrainingLogCodes.FutureDay, "Chưa tới ngày này.");
    }
}
