using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi dời buổi (tech-design §3 — Application map ra 400/404/409).</summary>
public static class SessionMoveCodes
{
    public const string CoachingEnded = "session_move.coaching_ended";
    public const string PhaseNotRunning = "session_move.phase_not_running";
    public const string NoSession = "session_move.no_session";
    public const string Logged = "session_move.logged";
    public const string PastDay = "session_move.past_day";
    public const string AfterEnd = "session_move.after_end";
    public const string OtherWeek = "session_move.other_week";
    public const string DayTaken = "session_move.day_taken";
    public const string DayLogged = "session_move.day_logged";
    public const string SameDay = "session_move.same_day";
}

/// <summary>@ADR-f11-hom-nay-lich-dinh-duong-003: thay đổi cần ghi sau một lần dời hợp lệ — mỗi ngày gốc tối đa một dòng SessionMoves.</summary>
public abstract record SessionMoveChange
{
    private SessionMoveChange() { }

    /// <summary>Buổi chưa dời lần nào → dòng mới từ ngày gốc.</summary>
    public sealed record Create(Guid PhaseId, DateOnly Origin, DateOnly To) : SessionMoveChange;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-017: buổi đã dời → sửa ngày mới của dòng sẵn có (không thêm dòng).</summary>
    public sealed record Retarget(SessionMove Move, DateOnly To) : SessionMoveChange;

    /// <summary>@BR-f11-hom-nay-lich-dinh-duong-018: dời về đúng ngày gốc → xoá dòng, buổi về lịch ban đầu.</summary>
    public sealed record Cancel(SessionMove Move) : SessionMoveChange;
}

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-003: kiểm một lần học viên dời buổi đang ở ngày <c>from</c> (ngày mới nếu đã dời) sang ngày <c>to</c>, theo thứ tự cố
/// định; không hợp lệ → <see cref="DomainException"/> mã <see cref="SessionMoveCodes"/>. Không đổi gì — handler áp <see cref="SessionMoveChange"/>.
/// <c>schedule</c> phải dựng từ chính <c>moves</c> (StudentSchedule.Of(phase, moves, today)).
/// </summary>
public static class SessionRescheduler
{
    public static SessionMoveChange Plan(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
        CoachingStatus coaching, DateOnly from, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(loggedDays);

        if (from == to)
            throw new DomainException(SessionMoveCodes.SameDay, "Ngày mới phải khác ngày hiện tại của buổi.");

        // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching không dời được (Tạm dừng coaching không ảnh hưởng)
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(SessionMoveCodes.CoachingEnded, "Bạn đã kết thúc coaching nên không dời được buổi.");

        // @BR-f11-hom-nay-lich-dinh-duong-011: chỉ phase Đang chạy
        if (schedule.Phase.Status != PhaseStatus.Running)
            throw new DomainException(SessionMoveCodes.PhaseNotRunning, "Chỉ dời được buổi của phase đang chạy.");

        var sessions = schedule.SessionsOn(from);
        if (sessions.Count != 1)
            throw new DomainException(SessionMoveCodes.NoSession, "Ngày này không có buổi để dời.");
        var session = sessions[0];

        // @BR-f11-hom-nay-lich-dinh-duong-012: nhật ký gắn ngày — buổi đã có nhật ký ở bất kỳ trạng thái nào không dời được
        if (loggedDays.Contains(from))
            throw new DomainException(SessionMoveCodes.Logged, "Buổi đã có nhật ký nên không dời được.");

        // @BR-f11-hom-nay-lich-dinh-duong-014: ngày mới không trước hôm nay (buổi đã lỡ vẫn dời được sang hôm nay hoặc sau)
        if (to < schedule.Today)
            throw new DomainException(SessionMoveCodes.PastDay, "Không dời buổi vào ngày đã qua.");

        // @BR-f11-hom-nay-lich-dinh-duong-015: ngày mới không sau ngày kết thúc dự kiến (đã tính ngày tạm dừng)
        if (to > schedule.Timeline.EndDate)
            throw new DomainException(SessionMoveCodes.AfterEnd, "Không dời buổi sang sau ngày kết thúc dự kiến của phase.");

        // @BR-f11-hom-nay-lich-dinh-duong-013: cùng tuần phase (tuần theo PhaseTimeline — lùi theo ngày dừng)
        if (schedule.Timeline.WeekOf(from) is not { } week || schedule.Timeline.WeekOf(to) != week)
            throw new DomainException(SessionMoveCodes.OtherWeek, "Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach.");

        // @BR-f11-hom-nay-lich-dinh-duong-016: ngày mới chưa có buổi (theo lịch hoặc đã dời tới) và chưa có nhật ký
        if (schedule.SessionsOn(to).Count > 0)
            throw new DomainException(SessionMoveCodes.DayTaken, "Ngày này đã có buổi."); // @BR-f14-chinh-hanh-vi-nho-007
        if (loggedDays.Contains(to))
            throw new DomainException(SessionMoveCodes.DayLogged, "Ngày đó đã có nhật ký.");

        // @BR-f11-hom-nay-lich-dinh-duong-017 @BR-f11-hom-nay-lich-dinh-duong-018: mỗi ngày gốc một dòng — dời tiếp sửa dòng cũ, dời về gốc xoá dòng
        var existing = moves.SingleOrDefault(m => m.PhaseId == schedule.Phase.Id && m.FromDate == session.Origin);
        if (existing is null)
            return new SessionMoveChange.Create(schedule.Phase.Id, session.Origin, to);
        return to == existing.FromDate ? new SessionMoveChange.Cancel(existing) : new SessionMoveChange.Retarget(existing, to);
    }

    /// <summary>
    /// @ADR-f11-hom-nay-lich-dinh-duong-005: các ngày của tuần chứa <paramref name="from"/> mà <see cref="Plan"/> chấp nhận dời buổi tới — lịch tuần trả sẵn để
    /// web không nhân đôi luật dời; lệnh dời vẫn kiểm lại. Ngày ngoài tuần phase (trước ngày bắt đầu, sau số tuần) → không có ngày nào.
    /// </summary>
    public static IReadOnlyList<DateOnly> TargetsFor(StudentSchedule schedule, IReadOnlyList<SessionMove> moves, IReadOnlySet<DateOnly> loggedDays,
        CoachingStatus coaching, DateOnly from)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        if (schedule.WeekOf(from) is not { } number)
            return [];
        var week = schedule.Week(number);
        var targets = new List<DateOnly>();
        for (var day = week.Start; day <= week.End; day = day.AddDays(1))
        {
            if (day == from)
                continue;
            try
            {
                Plan(schedule, moves, loggedDays, coaching, from, day);
                targets.Add(day);
            }
            catch (DomainException)
            {
                // ngày bị từ chối — không là ngày dời
            }
        }
        return targets;
    }
}
