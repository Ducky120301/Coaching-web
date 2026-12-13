using System.Globalization;
using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// Lỗi của soạn phase (mã + câu chữ theo bảng API Contracts của tech-design F05a). Học viên không có / của coach khác dùng
/// <see cref="Students.StudentErrors.NotFound"/> (student.not_found).
/// </summary>
public static class PhaseErrors
{
    public static readonly Error NotFound =
        new("phase.not_found", "Không tìm thấy phase.", ErrorKind.NotFound);

    // @BR-f06b-phien-ban-giao-an-013 … 015 NFR-f06b-phien-ban-giao-an-003: phiên bản không thuộc phase (phase của coach khác đã là phase.not_found)
    public static readonly Error VersionNotFound =
        new("phase.version_not_found", "Không tìm thấy phiên bản.", ErrorKind.NotFound);

    // @BR-f06b-phien-ban-giao-an-017: GET …/content cần ?date=yyyy-MM-dd
    public static readonly Error DateRequired = new("phase.date_required", "Chọn ngày cần xem.");

    // @BR-f06b-phien-ban-giao-an-004: phiên bản chỉ cho phase Đang chạy
    public static readonly Error VersionNotRunning =
        new(PhaseStateCodes.VersionNotRunning, "Chỉ phase đang chạy mới chỉnh được bằng phiên bản.", ErrorKind.Conflict);

    // @BR-f06b-phien-ban-giao-an-003
    public static readonly Error VersionDatesFixed =
        new("phase.version_dates_fixed", "Phiên bản không đổi được ngày bắt đầu và số tuần của phase.");

    public static readonly Error VersionEffectiveRequired = new("phase.version_effective_required", "Chọn ngày hiệu lực.");

    public static readonly Error VersionContentRequired =
        new("phase.version_content_required", "Thiếu nội dung phiên bản. Tải lại phase rồi thử lại.");

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
    public static readonly Error StudentEnded =
        new("phase.student_ended", "Học viên đã kết thúc coaching.", ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-008: "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})."
    public static Error Overlaps(string name, DateOnly from, DateOnly to) =>
        new("phase.overlaps",
            $"Trùng ngày với phase {name} ({from.ToString("dd/MM", CultureInfo.InvariantCulture)}–{to.ToString("dd/MM", CultureInfo.InvariantCulture)}).",
            ErrorKind.Conflict);

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionRequired =
        new("phase.version_required", "Thiếu phiên bản phase. Tải lại phase rồi thử lại.");

    // @BR-f05a-phase-buoi-tap-029
    public static readonly Error VersionConflict =
        new("phase.version_conflict", "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.", ErrorKind.Conflict);

    // Thân lưu có phần tử null trong danh sách buổi hoặc bài
    public static readonly Error SessionsInvalid =
        new("phase.sessions_invalid", "Danh sách buổi tập không hợp lệ. Tải lại phase rồi thử lại.");

    // Thân lưu có phần tử null trong meals / items / supplements (F05b) hoặc giờ ăn không phải "HH:mm"
    public static readonly Error MenuInvalid =
        new("phase.menu_invalid", "Thực đơn không hợp lệ. Tải lại phase rồi thử lại.");

    // Bài vừa bị xoá khỏi thư viện trong lúc lưu (FK SQL 547) — cùng mã với bài ẩn/không có
    public static readonly Error ExerciseUnavailable =
        new("plan.exercise_unavailable", "Bài tập không có trong thư viện hoặc đang ẩn.");

    // @BR-f05b-thuc-don-chi-tieu-008 @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm vừa bị xoá khỏi thư viện trong lúc lưu (FK SQL 547
    // FK_…_Foods_FoodId) — cùng mã với thực phẩm ẩn/không có do Domain báo
    public static readonly Error FoodUnavailable =
        new("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn.");

    // @BR-f05a-phase-buoi-tap-030
    public static readonly Error NotDraft =
        new("phase.not_draft", "Chỉ xoá được phase Nháp.", ErrorKind.Conflict);

    // @BR-f06a-phat-hanh-vong-doi-025: nextStart chỉ là "today" | "scheduled" (null = "today")
    public static readonly Error NextStartInvalid =
        new("phase.next_start_invalid", "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn.");

    // @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do kết thúc tuỳ chọn, tối đa 500 ký tự sau trim
    public static readonly Error EndReasonTooLong =
        new("phase.end_reason_too_long", "Lý do kết thúc tối đa 500 ký tự.");

    // @BR-f06a-phat-hanh-vong-doi-001 @ADR-f06a-phat-hanh-vong-doi-001
    public static readonly Error PublishNotDraft =
        new(PhaseStateCodes.PublishNotDraft, "Chỉ phát hành được phase Nháp.", ErrorKind.Conflict);

    // @ADR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-003 @BR-f06a-phat-hanh-vong-doi-004 @BR-f06a-phat-hanh-vong-doi-005:
    // MỌI lỗi chặn trong extension "issues" = [{ code, text, sessions[] }]
    public static Error NotPublishable(IReadOnlyList<PublishBlocker> blockers) =>
        new(PhaseStateCodes.NotPublishable, "Phase chưa đủ điều kiện phát hành.", ErrorKind.Validation,
            new Dictionary<string, object?>
            {
                ["issues"] = blockers.Select(b => new PublishIssueDto(b.Code, b.Message, b.Sessions)).ToList(),
            });

    // @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: lần ghi vi phạm UX_Phases_ProgramId_Running (lưới an toàn dưới khoá)
    public static readonly Error Conflict =
        new("phase.conflict", "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại.", ErrorKind.Conflict);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): phát hành với ngày bắt đầu từ hôm nay trở về trước khi chương trình còn phase Đang chạy
    public static Error RunningExists(string runningPhaseName) =>
        new("phase.running_exists",
            $"Phase {runningPhaseName} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-017 @ADR-f10-chuyen-phase-001: phase sống khác đang chiếm chương trình — câu theo trạng thái (cùng mã phase.running_exists)
    public static Error LiveExists(Phase live)
    {
        ArgumentNullException.ThrowIfNull(live);
        return live.Status == PhaseStatus.Paused
            ? new Error("phase.running_exists",
                $"Phase {live.Name} đang tạm dừng. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.", ErrorKind.Conflict)
            : RunningExists(live.Name);
    }

    // @BR-f10-chuyen-phase-014
    public static readonly Error PauseNotRunning =
        new(PhaseStateCodes.PauseNotRunning, "Chỉ tạm dừng được phase đang chạy.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-029 (suy ra như lý do kết thúc F06a): lý do tạm dừng / tiếp tục / gia hạn tuỳ chọn, tối đa 500 ký tự sau trim
    public static readonly Error ReasonTooLong = new("phase.reason_too_long", "Lý do tối đa 500 ký tự.");

    // @BR-f10-chuyen-phase-018
    public static readonly Error ResumeNotPaused =
        new(PhaseStateCodes.ResumeNotPaused, "Chỉ tiếp tục được phase đang tạm dừng.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-019
    public static readonly Error ResumeScheduleUnconfirmed =
        new("phase.resume_schedule_unconfirmed", "Xem và xác nhận lịch sau khi lùi trước khi tiếp tục phase.");

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024 @ADR-f10-chuyen-phase-003: thao tác chồng phase Đã lên lịch — chỉ thực hiện khi coach xác nhận
    public static Error ShiftConfirmationRequired(IReadOnlyList<ShiftItemDto> shifts) =>
        new("phase.shift_confirmation_required",
            "Thao tác làm chồng ngày phase đã lên lịch. Xem và xác nhận đề xuất lùi các phase đó.", ErrorKind.Conflict,
            new Dictionary<string, object?> { ["shifts"] = shifts });

    // NFR-f10-chuyen-phase-003: các phase Đã lên lịch đã đổi so với đề xuất coach thấy
    public static Error ShiftStale(IReadOnlyList<ShiftItemDto> shifts) =>
        new("phase.shift_stale", "Lịch các phase đã lên lịch vừa thay đổi. Xem đề xuất lùi mới rồi xác nhận lại.", ErrorKind.Conflict,
            new Dictionary<string, object?> { ["shifts"] = shifts });

    // @BR-f10-chuyen-phase-008
    public static readonly Error ExtendNotRunning =
        new(PhaseStateCodes.ExtendNotRunning, "Chỉ gia hạn được phase đang chạy.", ErrorKind.Conflict);

    // @BR-f10-chuyen-phase-009: thiếu số tuần / không phải 1–52
    public static readonly Error ExtendWeeksInvalid =
        new(PhaseStateCodes.ExtendWeeksInvalid, $"Số tuần gia hạn phải từ {Phase.MinWeeks} đến {Phase.MaxWeeks}.");

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-006
    public static readonly Error ConclusionRequired = new(PhaseStateCodes.ConclusionRequired, "Nhập kết luận phase.");

    // @BR-f10-chuyen-phase-002
    public static readonly Error ConclusionTooLong =
        new(PhaseStateCodes.ConclusionTooLong, $"Kết luận phase tối đa {Phase.ConclusionMaxLength} ký tự.");

    // @BR-f10-chuyen-phase-007
    public static readonly Error NextNoteTooLong =
        new(PhaseStateCodes.NextNoteTooLong, $"Lý do và mục tiêu phase tiếp theo tối đa {Phase.ConclusionMaxLength} ký tự.");

    // @ADR-f06a-phat-hanh-vong-doi-001: mã Domain "sai trạng thái" PhaseLifecycle map 409 — thêm mã mới thì thêm ở đây
    public static readonly IReadOnlySet<string> StateConflictCodes = new HashSet<string>(StringComparer.Ordinal)
    {
        PhaseStateCodes.PublishNotDraft,
        PhaseStateCodes.PublishRunningExists, // @BR-f06a-phat-hanh-vong-doi-013 — phòng thủ (handler kiểm trước)
        PhaseStateCodes.EndNotRunning,
        PhaseStateCodes.UnscheduleNotScheduled,
        PhaseStateCodes.NotEditable,
        PhaseStateCodes.VersionNotRunning, // @BR-f06b-phien-ban-giao-an-004
        PhaseStateCodes.VersionDateTaken, // @BR-f06b-phien-ban-giao-an-011
        PhaseStateCodes.VersionPendingExists, // @BR-f06b-phien-ban-giao-an-012
        PhaseStateCodes.VersionLocked, // @BR-f06b-phien-ban-giao-an-015
        PhaseStateCodes.PauseNotRunning, // @BR-f10-chuyen-phase-014
        PhaseStateCodes.ResumeNotPaused, // @BR-f10-chuyen-phase-018
        PhaseStateCodes.ExtendNotRunning, // @BR-f10-chuyen-phase-008
        PhaseStateCodes.ShiftNotScheduled, // @BR-f10-chuyen-phase-013 — phòng thủ (ShiftConfirmation.Apply)
        PhaseStateCodes.ConclusionNotEnded, // @BR-f10-chuyen-phase-006
    };
}
