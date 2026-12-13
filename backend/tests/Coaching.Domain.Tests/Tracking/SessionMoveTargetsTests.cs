using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-005: ngày dời hợp lệ của một buổi = mọi ngày của tuần chứa buổi mà SessionRescheduler.Plan chấp nhận. Phase 1 từ thứ Hai
/// 30/11, 4 tuần: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower — thứ Tư 02/12 và Chủ nhật 06/12 nghỉ.
/// </summary>
public sealed class SessionMoveTargetsTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    private static readonly IReadOnlySet<DateOnly> NoLogs = new HashSet<DateOnly>();

    private static Phase Running()
    {
        var phase = PhaseFixtures.Publishable(D(11, 30), name: "Phase 1");
        phase.Publish(D(11, 30), programHasRunning: false, startToday: false, new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.FromHours(7)), Coach);
        return phase;
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005: Push thứ Hai → các ngày trống từ hôm nay trong tuần 1
    [Fact]
    public void ADR005_Targets_are_the_free_days_of_the_same_week()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal(new[] { D(12, 2), D(12, 6) }, SessionRescheduler.TargetsFor(schedule, [], NoLogs, CoachingStatus.Active, D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-018: buổi đã dời (Push 30/11 → 02/12) dời về được ngày gốc
    [Fact]
    public void ADR005_A_moved_session_can_go_back_to_its_origin()
    {
        var phase = Running();
        var move = SessionMove.Create(phase.Id, D(11, 30), D(12, 2));
        var schedule = StudentSchedule.Of(phase, [move], D(11, 30));

        Assert.Equal(new[] { D(11, 30), D(12, 6) }, SessionRescheduler.TargetsFor(schedule, [move], NoLogs, CoachingStatus.Active, D(12, 2)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-016: ngày nghỉ đã có nhật ký không là ngày dời
    [Fact]
    public void ADR005_A_logged_rest_day_is_not_a_target()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal(new[] { D(12, 6) },
            SessionRescheduler.TargetsFor(schedule, [], new HashSet<DateOnly> { D(12, 2) }, CoachingStatus.Active, D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-005 @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching → không có ngày nào
    [Fact]
    public void ADR005_No_targets_when_moving_is_refused()
    {
        var phase = Running();
        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Empty(SessionRescheduler.TargetsFor(schedule, [], NoLogs, CoachingStatus.Ended, D(11, 30)));
    }
}
