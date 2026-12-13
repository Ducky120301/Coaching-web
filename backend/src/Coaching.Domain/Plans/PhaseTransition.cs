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

    // F10 — tổng kết, gia hạn, tạm dừng (tech-design §3 API Contracts)
    public const string PauseNotRunning = "phase.pause_not_running"; // @BR-f10-chuyen-phase-014 — 409
    public const string ResumeNotPaused = "phase.resume_not_paused"; // @BR-f10-chuyen-phase-018 — 409
    public const string ShiftNotScheduled = "phase.shift_not_scheduled"; // @BR-f10-chuyen-phase-013 — phòng thủ (handler chỉ lùi theo ScheduleShift)
    public const string ExtendNotRunning = "phase.extend_not_running"; // @BR-f10-chuyen-phase-008 — 409
    public const string ExtendWeeksInvalid = "phase.extend_weeks_invalid"; // @BR-f10-chuyen-phase-009
    public const string ExtendOverMax = "phase.extend_over_max"; // @BR-f10-chuyen-phase-009
    public const string ExtendEndPast = "phase.extend_end_past"; // @BR-f10-chuyen-phase-011
    public const string ConclusionRequired = "phase.conclusion_required"; // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006
    public const string ConclusionTooLong = "phase.conclusion_too_long"; // @BR-f10-chuyen-phase-002
    public const string NextNoteTooLong = "phase.next_note_too_long"; // @BR-f10-chuyen-phase-007
    public const string ConclusionNotEnded = "phase.conclusion_not_ended"; // @BR-f10-chuyen-phase-006 — 409 (suy ra)

    // F06b — phiên bản giáo án (tech-design §3 API Contracts)
    public const string VersionNotRunning = "phase.version_not_running"; // @BR-f06b-phien-ban-giao-an-004 — 409
    public const string VersionReasonRequired = "phase.version_reason_required"; // @BR-f06b-phien-ban-giao-an-006
    public const string VersionReasonTooLong = "phase.version_reason_too_long"; // @BR-f06b-phien-ban-giao-an-006
    public const string VersionEffectivePast = "phase.version_effective_past"; // @BR-f06b-phien-ban-giao-an-008
    public const string VersionEffectiveAfterEnd = "phase.version_effective_after_end"; // @BR-f06b-phien-ban-giao-an-009
    public const string VersionEffectiveOverdueTodayOnly = "phase.version_effective_overdue_today_only"; // @BR-f06b-phien-ban-giao-an-010
    public const string VersionDateTaken = "phase.version_date_taken"; // @BR-f06b-phien-ban-giao-an-011 — 409
    public const string VersionPendingExists = "phase.version_pending_exists"; // @BR-f06b-phien-ban-giao-an-012 — 409
    public const string VersionNoChange = "phase.version_no_change"; // @BR-f06b-phien-ban-giao-an-026
    public const string VersionLocked = "phase.version_locked"; // @BR-f06b-phien-ban-giao-an-015 — 409
    public const string VersionNotFound = "phase.version_not_found"; // handler kiểm trước (404); Domain phòng thủ
}
