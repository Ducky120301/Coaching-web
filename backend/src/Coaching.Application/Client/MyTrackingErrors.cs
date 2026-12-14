using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

/// <summary>Lỗi API nhật ký / check-in (tech-design §3): mã Domain → 400 / 404 / 409.</summary>
public static class MyTrackingErrors
{
    public static readonly Error SlotInvalid = new("training_log.exercise_not_found", "Bài không có trong buổi này.", ErrorKind.NotFound);

    public static readonly Error StatusInvalid = new("session_log.status_invalid", "Trạng thái buổi không hợp lệ.", ErrorKind.Validation);

    public static readonly Error NoSession = new(TrainingLogCodes.NoSession, "Ngày này không có buổi tập.", ErrorKind.NotFound);

    private static readonly IReadOnlyDictionary<string, ErrorKind> Kinds = new Dictionary<string, ErrorKind>
    {
        [TrainingLogCodes.CoachingEnded] = ErrorKind.Conflict,
        [TrainingLogCodes.PhaseNotRunning] = ErrorKind.Conflict,
        [TrainingLogCodes.PhaseEnded] = ErrorKind.Conflict, // @ADR-f14-chinh-hanh-vi-nho-001
        [TrainingLogCodes.FutureDay] = ErrorKind.Validation,
        [TrainingLogCodes.NoSession] = ErrorKind.NotFound,
        [TrainingLogCodes.ExerciseNotFound] = ErrorKind.NotFound,
        [TrainingLogCodes.NotEditable] = ErrorKind.Conflict,
        ["session_log.no_sets"] = ErrorKind.Conflict,
    };

    /// <summary>Lỗi Domain → Error giữ mã + câu báo; mã không có trong bảng (set_log.*, exercise_log.*, checkin.*) → 400.</summary>
    public static Error From(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new Error(e.Code, e.Message, Kinds.TryGetValue(e.Code, out var kind) ? kind : ErrorKind.Validation);
    }
}
