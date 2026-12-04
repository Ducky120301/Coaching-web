namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-007: kết quả một lần đổi trạng thái — handler ghi lịch sử (from, to, ngày
/// bắt đầu, ngày kết thúc thực tế) từ đây.
/// </summary>
public sealed record PhaseTransition(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn);

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001: mã lỗi vòng đời phase do Domain ném. Application liệt kê 5 mã "sai trạng thái" trong
/// PhaseErrors.StateConflictCodes để map 409; mã còn lại ra 400.
/// </summary>
public static class PhaseStateCodes
{
    public const string PublishNotDraft = "phase.publish_not_draft";
    public const string PublishRunningExists = "phase.publish_running_exists"; // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05)
    public const string EndNotRunning = "phase.end_not_running";
    public const string UnscheduleNotScheduled = "phase.unschedule_not_scheduled";
    public const string NotEditable = "phase.not_editable";
    public const string NotPublishable = "phase.not_publishable";
    public const string NextStartInvalid = "phase.next_start_invalid";
}
