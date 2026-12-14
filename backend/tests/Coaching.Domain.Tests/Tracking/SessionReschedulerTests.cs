using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: dời buổi — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), Push thứ Hai, Pull thứ Ba, Legs thứ Năm, Upper thứ Bảy. "Hôm
/// nay" mặc định 30/11.
/// </summary>
public sealed class SessionReschedulerTests
{
    private static readonly IReadOnlySet<DateOnly> NoLogs = new HashSet<DateOnly>();

    private static SessionMoveChange Plan(Phase phase, DateOnly today, DateOnly from, DateOnly to, List<SessionMove>? moves = null,
        IReadOnlySet<DateOnly>? logged = null, CoachingStatus coaching = CoachingStatus.Active)
    {
        var list = moves ?? [];
        return SessionRescheduler.Plan(StudentSchedule.Of(phase, list, today), list, logged ?? NoLogs, coaching, from, to);
    }

    private static string Rejected(Phase phase, DateOnly today, DateOnly from, DateOnly to, List<SessionMove>? moves = null,
        IReadOnlySet<DateOnly>? logged = null, CoachingStatus coaching = CoachingStatus.Active) =>
        Assert.Throws<DomainException>(() => Plan(phase, today, from, to, moves, logged, coaching)).Code;

    /// <summary>Áp kết quả như handler (Task 6): Create → thêm dòng, Retarget → sửa ngày mới, Cancel → xoá dòng.</summary>
    private static void Apply(List<SessionMove> moves, SessionMoveChange change)
    {
        switch (change)
        {
            case SessionMoveChange.Create create:
                moves.Add(SessionMove.Create(create.PhaseId, create.Origin, create.To));
                break;
            case SessionMoveChange.Retarget retarget:
                retarget.Move.Retarget(retarget.To);
                break;
            case SessionMoveChange.Cancel cancel:
                moves.Remove(cancel.Move);
                break;
        }
    }

    private static List<SessionMove> Moved(Phase phase, DateOnly from, DateOnly to) => [SessionMove.Create(phase.Id, from, to)];

    // @BR-f11-hom-nay-lich-dinh-duong-011: phase Đang chạy, dời Push thứ Hai sang thứ Tư cùng tuần → được (lần dời mới từ ngày gốc)
    [Fact]
    public void BR011_Session_of_a_running_phase_can_be_moved()
    {
        var phase = Running();

        var change = Plan(phase, D(11, 30), D(11, 30), D(12, 2));

        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(11, 30), D(12, 2)), change);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-011: phase Tạm dừng hoặc Đã kết thúc → từ chối
    [Fact]
    public void BR011_Paused_or_ended_phase_rejects_moves()
    {
        var paused = Running();
        paused.Pause(D(12, 1));
        var ended = Running();
        ended.End(D(11, 30), "Đạt mục tiêu");

        Assert.Equal(SessionMoveCodes.PhaseNotRunning, Rejected(paused, D(12, 1), D(11, 30), D(12, 2)));
        Assert.Equal(SessionMoveCodes.PhaseNotRunning, Rejected(ended, D(11, 30), D(11, 30), D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: Push thứ Hai đã có nhật ký (hoàn thành, lưu dở hay bỏ buổi — mọi trạng thái đều là "có nhật ký") → từ chối
    [Fact]
    public void BR012_Session_with_a_log_cannot_be_moved()
    {
        var logged = new HashSet<DateOnly> { D(11, 30) };

        Assert.Equal(SessionMoveCodes.Logged, Rejected(Running(), D(12, 1), D(11, 30), D(12, 2), logged: logged));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: dời Push từ thứ Hai 30/11 sang Chủ nhật 06/12 (ngày cuối tuần 1) → được
    [Fact]
    public void BR013_Move_to_the_last_day_of_the_same_week()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 6)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: dời Upper thứ Bảy 05/12 sang thứ Hai 07/12 (tuần 2) → từ chối, báo liên hệ coach
    [Fact]
    public void BR013_Move_to_another_week_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() => Plan(Running(), D(12, 5), D(12, 5), D(12, 7)));

        Assert.Equal(SessionMoveCodes.OtherWeek, error.Code);
        Assert.Equal("Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach.", error.Message);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-013: phase bắt đầu thứ Tư 02/12 → tuần 1 là 02/12–08/12; Legs thứ Sáu 04/12 sang thứ Ba 08/12 → được
    [Fact]
    public void BR013_Week_of_a_phase_starting_midweek_runs_to_the_next_tuesday()
    {
        var phase = Running(D(12, 2), ("Legs", 4));

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(12, 4), D(12, 4), D(12, 8)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-014: Push thứ Hai 30/11 bị lỡ (chưa có nhật ký), hôm nay thứ Tư 02/12 → dời sang hôm nay được
    [Fact]
    public void BR014_Missed_session_can_be_moved_to_today()
    {
        var phase = Running();

        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(11, 30), D(12, 2)), Plan(phase, D(12, 2), D(11, 30), D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-014: hôm nay 02/12, dời Legs thứ Năm 03/12 sang thứ Ba 01/12 → từ chối
    [Fact]
    public void BR014_Move_to_a_past_day_is_rejected()
    {
        Assert.Equal(SessionMoveCodes.PastDay, Rejected(Running(), D(12, 2), D(12, 3), D(12, 1)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-015: tuần cuối 21/12–27/12, dời Upper thứ Bảy 26/12 sang Chủ nhật 27/12 (ngày kết thúc dự kiến) → được
    [Fact]
    public void BR015_Move_up_to_the_planned_end_day()
    {
        Assert.IsType<SessionMoveChange.Create>(Plan(Running(), D(12, 26), D(12, 26), D(12, 27)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-015: phase đã quá ngày kết thúc dự kiến 27/12, hôm nay 28/12, dời Push sang 29/12 → từ chối
    [Fact]
    public void BR015_Move_after_the_planned_end_is_rejected()
    {
        Assert.Equal(SessionMoveCodes.AfterEnd, Rejected(Running(), D(12, 28), D(12, 28), D(12, 29)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: dời Push sang thứ Tư (ngày nghỉ) → được; Push đã dời sang thứ Tư, dời Pull thứ Ba sang thứ Hai (đã trống) → được
    [Fact]
    public void BR016_Move_to_a_free_day()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 2)));
        Assert.Equal(new SessionMoveChange.Create(phase.Id, D(12, 1), D(11, 30)),
            Plan(phase, D(11, 30), D(12, 1), D(11, 30), Moved(phase, D(11, 30), D(12, 2))));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: Pull vào thứ Năm đã có Legs → "ngày đó đã có buổi"; Pull vào thứ Tư đã có Push dời tới → cũng từ chối
    [Fact]
    public void BR016_Move_to_a_day_with_a_session_is_rejected()
    {
        var phase = Running();
        var error = Assert.Throws<DomainException>(() => Plan(phase, D(11, 30), D(12, 1), D(12, 3)));

        Assert.Equal((SessionMoveCodes.DayTaken, "Ngày này đã có buổi."), (error.Code, error.Message));
        Assert.Equal(SessionMoveCodes.DayTaken, Rejected(phase, D(11, 30), D(12, 1), D(12, 2), Moved(phase, D(11, 30), D(12, 2))));
    }

    // @BR-f14-chinh-hanh-vi-nho-007: dời vào ngày đã có buổi → "Ngày này đã có buổi."
    [Fact]
    public void BR007_Day_taken_message()
    {
        var phase = Running();
        var error = Assert.Throws<DomainException>(() => Plan(phase, D(11, 30), D(12, 1), D(12, 3)));

        Assert.Equal((SessionMoveCodes.DayTaken, "Ngày này đã có buổi."), (error.Code, error.Message));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-016: ngày nghỉ thứ Tư 02/12 đã có nhật ký → từ chối
    [Fact]
    public void BR016_Move_to_a_rest_day_with_a_log_is_rejected()
    {
        var error = Assert.Throws<DomainException>(() =>
            Plan(Running(), D(12, 2), D(12, 1), D(12, 2), logged: new HashSet<DateOnly> { D(12, 2) }));

        Assert.Equal((SessionMoveCodes.DayLogged, "Ngày đó đã có nhật ký."), (error.Code, error.Message));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017: dời Push thứ Hai sang thứ Tư → tuần 1 vẫn 4 buổi, thứ Hai nghỉ, thứ Tư có Push
    [Fact]
    public void BR017_Move_keeps_the_number_of_sessions_in_the_week()
    {
        var phase = Running();
        var moves = new List<SessionMove>();

        Apply(moves, Plan(phase, D(11, 30), D(11, 30), D(12, 2), moves));

        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal(4, schedule.Sessions(D(11, 30), D(12, 6)).Count);
        Assert.Null(NameOn(schedule, D(11, 30)));
        Assert.Equal("Push", NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017: Push đã dời sang thứ Tư, dời tiếp sang thứ Sáu → sửa lần dời cũ (một dòng từ ngày gốc), đúng một Push ở thứ Sáu
    [Fact]
    public void BR017_Moving_a_moved_session_again_keeps_a_single_session()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        var change = Plan(phase, D(11, 30), D(12, 2), D(12, 4), moves);
        Apply(moves, change);

        var retarget = Assert.IsType<SessionMoveChange.Retarget>(change);
        Assert.Equal(D(12, 4), retarget.To);
        var move = Assert.Single(moves);
        Assert.Equal((D(11, 30), D(12, 4)), (move.FromDate, move.ToDate));
        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal(D(12, 4), Assert.Single(schedule.Sessions(D(11, 30), D(12, 6)), s => s.Content.Name == "Push").Date);
        Assert.Null(NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018: Push đã dời sang thứ Tư, dời về thứ Hai → huỷ lần dời, lịch như ban đầu
    [Fact]
    public void BR018_Moving_back_to_the_origin_cancels_the_move()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        var change = Plan(phase, D(11, 30), D(12, 2), D(11, 30), moves);
        Apply(moves, change);

        Assert.IsType<SessionMoveChange.Cancel>(change);
        Assert.Empty(moves);
        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));
        Assert.Equal("Push", NameOn(schedule, D(11, 30)));
        Assert.Null(NameOn(schedule, D(12, 2)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018 @BR-f11-hom-nay-lich-dinh-duong-014: Push đã dời từ thứ Hai 30/11 sang thứ Tư 02/12, hôm nay thứ Ba 01/12 → dời về
    // ngày gốc đã qua bị từ chối như mọi ngày đã qua (không huỷ lần dời)
    [Fact]
    public void BR018_Moving_back_to_a_past_origin_is_rejected()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        Assert.Equal(SessionMoveCodes.PastDay, Rejected(phase, D(12, 1), D(12, 2), D(11, 30), moves));
        Assert.Single(moves);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018 @BR-f11-hom-nay-lich-dinh-duong-016: Push đã dời từ thứ Hai 30/11 sang thứ Tư 02/12, ngày gốc 30/11 đã có nhật ký →
    // dời về ngày gốc bị từ chối (ngày đó đã có nhật ký)
    [Fact]
    public void BR018_Moving_back_to_an_origin_with_a_log_is_rejected()
    {
        var phase = Running();
        var moves = Moved(phase, D(11, 30), D(12, 2));

        Assert.Equal(SessionMoveCodes.DayLogged,
            Rejected(phase, D(11, 30), D(12, 2), D(11, 30), moves, logged: new HashSet<DateOnly> { D(11, 30) }));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Tạm dừng coaching vẫn dời được; Đã kết thúc coaching → từ chối
    [Fact]
    public void BR020_Ended_coaching_rejects_moves()
    {
        var phase = Running();

        Assert.IsType<SessionMoveChange.Create>(Plan(phase, D(11, 30), D(11, 30), D(12, 2), coaching: CoachingStatus.Paused));
        Assert.Equal(SessionMoveCodes.CoachingEnded, Rejected(phase, D(11, 30), D(11, 30), D(12, 2), coaching: CoachingStatus.Ended));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: ngày không có buổi → no_session; ngày mới trùng ngày hiện tại → same_day
    [Fact]
    public void ADR003_Rejects_a_day_without_session_and_the_same_day()
    {
        var phase = Running();

        Assert.Equal(SessionMoveCodes.NoSession, Rejected(phase, D(11, 30), D(12, 2), D(12, 4)));
        Assert.Equal(SessionMoveCodes.SameDay, Rejected(phase, D(11, 30), D(11, 30), D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-003: lần dời sửa ngày mới về đúng ngày gốc → từ chối (dời về gốc là xoá dòng, không phải Retarget)
    [Fact]
    public void ADR003_Retarget_to_the_origin_is_rejected()
    {
        var move = SessionMove.Create(Guid.NewGuid(), D(11, 30), D(12, 2));

        Assert.Equal(SessionMoveCodes.SameDay, Assert.Throws<DomainException>(() => move.Retarget(D(11, 30))).Code);
        move.Retarget(D(12, 4));
        Assert.Equal(D(12, 4), move.ToDate);
    }
}
