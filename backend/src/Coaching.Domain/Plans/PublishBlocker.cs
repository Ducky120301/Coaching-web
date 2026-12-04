namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-002: một điều kiện CHẶN phát hành. <see cref="Sessions"/> = tên các buổi liên quan (theo thứ tự buổi), rỗng
/// khi lỗi không về buổi. Câu chữ là câu web hiện trong "Kiểm tra trước khi phát hành" và trong issues của phase.not_publishable.
/// </summary>
public sealed record PublishBlocker(string Code, string Message, IReadOnlyList<string> Sessions)
{
    public const string NoSessions = "no_sessions";
    public const string SessionWithoutExercises = "session_without_exercises";
    public const string SessionUnscheduled = "session_unscheduled";

    // @BR-f06a-phat-hanh-vong-doi-003
    internal static PublishBlocker NoScheduledSessions() =>
        new(NoSessions, "Phase chưa có buổi tập nào được xếp vào lịch tuần.", []);

    // @BR-f06a-phat-hanh-vong-doi-004: nêu MỌI buổi thiếu bài
    internal static PublishBlocker WithoutExercises(IReadOnlyList<string> sessions) =>
        new(SessionWithoutExercises, $"Buổi {string.Join(", ", sessions)} chưa có bài.", sessions);

    // @BR-f06a-phat-hanh-vong-doi-005
    internal static PublishBlocker Unscheduled(IReadOnlyList<string> sessions) =>
        new(SessionUnscheduled, $"Buổi {string.Join(", ", sessions)} chưa xếp vào thứ nào.", sessions);

    // @BR-f06a-phat-hanh-vong-doi-006 (OQ-04): không có điều kiện chặn theo ngày kết thúc dự kiến — phase đã qua toàn bộ ngày dự kiến vẫn
    // phát hành được (Đang chạy nếu chương trình không có phase chạy), coach tự kết thúc
}

/// <summary>@ADR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-008: cùng một định nghĩa "đủ buổi để phát hành" cho lưu phase Đã lên lịch.</summary>
public static class PhaseBlockers
{
    // @BR-f06a-phat-hanh-vong-doi-031: không buổi nào xếp thứ / buổi đã xếp thứ thiếu bài / buổi chưa xếp thứ — không xét ngày
    public static IReadOnlyList<PublishBlocker> ForScheduledSave(Phase phase)
    {
        ArgumentNullException.ThrowIfNull(phase);
        return phase.SessionBlockers();
    }
}
