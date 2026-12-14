using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client;

/// <summary>Lỗi riêng của API học viên (tech-design §3). Phase không thuộc học viên / không có nội dung dùng PhaseErrors.NotFound (phase.not_found).</summary>
public static class MyPlanErrors
{
    /// <summary>Tuần ngoài 1…số tuần của phase → 400.</summary>
    public static readonly Error WeekInvalid = new("plan.week_invalid", "Tuần không thuộc phase này.", ErrorKind.Validation);

    /// <summary>Validator lệnh dời: thiếu ngày của buổi hoặc ngày muốn dời sang → 400.</summary>
    public static readonly Error MoveDatesRequired =
        new("session_move.dates_required", "Chọn ngày của buổi và ngày muốn dời sang.", ErrorKind.Validation);

    // @ADR-f11-hom-nay-lich-dinh-duong-004: tech-design §3 — mã lỗi dời → 400 / 404 / 409
    private static readonly IReadOnlyDictionary<string, ErrorKind> MoveKinds = new Dictionary<string, ErrorKind>
    {
        [SessionMoveCodes.CoachingEnded] = ErrorKind.Conflict,
        [SessionMoveCodes.PhaseNotRunning] = ErrorKind.Conflict,
        [SessionMoveCodes.NoSession] = ErrorKind.NotFound,
        [SessionMoveCodes.Logged] = ErrorKind.Conflict,
        [SessionMoveCodes.PastDay] = ErrorKind.Validation,
        [SessionMoveCodes.AfterEnd] = ErrorKind.Validation,
        [SessionMoveCodes.OtherWeek] = ErrorKind.Validation,
        [SessionMoveCodes.DayTaken] = ErrorKind.Conflict,
        [SessionMoveCodes.DayLogged] = ErrorKind.Conflict,
        [SessionMoveCodes.SameDay] = ErrorKind.Validation,
    };

    /// <summary>Lỗi dời từ Domain (SessionRescheduler / SessionMove) → Error giữ mã và câu báo của Domain.</summary>
    public static Error Move(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new Error(e.Code, e.Message, MoveKinds.TryGetValue(e.Code, out var kind) ? kind : ErrorKind.Validation);
    }

    /// <summary>NFR-f11-hom-nay-lich-dinh-duong-003: lưới an toàn khi UX_SessionMoves_PhaseId_FromDate vẫn bắn (đã khoá nên không xảy ra).</summary>
    // @BR-f14-chinh-hanh-vi-nho-007
    public static readonly Error MoveConflict =
        new(SessionMoveCodes.DayTaken, "Ngày này đã có buổi.", ErrorKind.Conflict);

    // @BR-f14-chinh-hanh-vi-nho-003 @ADR-f14-chinh-hanh-vi-nho-002: xung đột đồng thời phía học viên — câu riêng, không dùng câu của coach
    public static readonly Error ScheduleChanged =
        new("session_move.schedule_changed", "Lịch vừa thay đổi, tải lại để xem mới nhất.", ErrorKind.Conflict);
}
