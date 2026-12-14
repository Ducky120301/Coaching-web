using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class TrainingLogPolicyTests
{
    private static Phase Phase1() => Running(D(11, 16), ("Push", 0), ("Pull", 1), ("Legs", 3), ("Upper", 5));

    private static StudentSchedule Schedule(Phase phase, DateOnly today, params SessionMove[] moves) => StudentSchedule.Of(phase, moves, today);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_PlannedSessionOfDay_CanStart()
    {
        var session = TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 16), CoachingStatus.Active);
        Assert.Equal(("Push", D(11, 16)), (session.Content.Name, session.Origin));
    }

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_MovedSession_LoggedOnNewDay_NotOnOrigin()
    {
        var phase = Phase1();
        var move = SessionMove.Create(phase.Id, D(11, 23), D(11, 25));
        var schedule = Schedule(phase, D(11, 25), move);

        var session = TrainingLogPolicy.CheckStart(schedule, D(11, 25), CoachingStatus.Active);
        Assert.Equal(("Push", D(11, 23)), (session.Content.Name, session.Origin));
        Assert.Equal(TrainingLogCodes.NoSession, Rejected(() => TrainingLogPolicy.CheckStart(schedule, D(11, 23), CoachingStatus.Active)));
    }

    // @BR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR001_RestDay_Rejected() =>
        Assert.Equal(TrainingLogCodes.NoSession,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 18), CoachingStatus.Active)));

    // @BR-f12-nhat-ky-checkin-002
    [Fact]
    public void BR002_FutureDay_Rejected_PastDay_Allowed()
    {
        var schedule = Schedule(Phase1(), D(11, 23));
        Assert.Equal(TrainingLogCodes.FutureDay, Rejected(() => TrainingLogPolicy.CheckStart(schedule, D(11, 24), CoachingStatus.Active)));
        Assert.Equal("Push", TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 17)), D(11, 16), CoachingStatus.Active).Content.Name);
    }

    // @BR-f12-nhat-ky-checkin-003
    [Fact]
    public void BR003_PausedOrEndedPhase_CannotStart()
    {
        var paused = Phase1();
        paused.Pause(D(11, 20));
        Assert.Equal(TrainingLogCodes.PhaseNotRunning,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(paused, D(11, 23)), D(11, 16), CoachingStatus.Active)));

        var ended = Phase1();
        ended.End(D(11, 21), "Đạt mục tiêu");
        Assert.Equal(TrainingLogCodes.PhaseEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Active)));
    }

    // @BR-f14-chinh-hanh-vi-nho-002: phase Đã kết thúc có lý do riêng; tạm dừng giữ lý do cũ; coaching Đã kết thúc thắng
    [Fact]
    public void BR002_EndedPhase_RejectsWithPhaseEnded_CoachingEndedWins()
    {
        var ended = Phase1();
        ended.End(D(11, 21), "Đạt mục tiêu");
        var error = Assert.Throws<DomainException>(() =>
            TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Active));
        Assert.Equal((TrainingLogCodes.PhaseEnded, "Phase đã kết thúc, không ghi được buổi mới."), (error.Code, error.Message));

        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 16), CoachingStatus.Ended)));
    }

    // @ADR-f12-nhat-ky-checkin-005: phase kiểm trước ngày tương lai
    [Fact]
    public void ADR005_PausedPhaseAndFutureDay_RejectsPhaseNotRunning()
    {
        var paused = Phase1();
        paused.Pause(D(11, 20));
        Assert.Equal(TrainingLogCodes.PhaseNotRunning,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(paused, D(11, 23)), D(11, 24), CoachingStatus.Active)));

        var ended = Phase1();
        ended.End(D(11, 21), "Đạt mục tiêu");
        Assert.Equal(TrainingLogCodes.PhaseEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(ended, D(11, 23)), D(11, 24), CoachingStatus.Active)));
    }

    // @BR-f12-nhat-ky-checkin-005
    [Fact]
    public void BR005_ExistingLog_EditableWhileCoachingActiveOrPaused()
    {
        var log = TrainingLogFixtures.Started(D(11, 16));
        TrainingLogPolicy.CheckEdit(log, CoachingStatus.Active);
        TrainingLogPolicy.CheckEdit(log, CoachingStatus.Paused);
    }

    // @BR-f12-nhat-ky-checkin-005
    [Fact]
    public void BR005_CoachingEnded_CannotStartNorEdit()
    {
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckStart(Schedule(Phase1(), D(11, 23)), D(11, 23), CoachingStatus.Ended)));
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Rejected(() => TrainingLogPolicy.CheckEdit(TrainingLogFixtures.Started(), CoachingStatus.Ended)));
    }

    // @ADR-f12-nhat-ky-checkin-001
    [Fact]
    public void ADR001_LegacyLogWithoutSnapshot_NotEditable()
    {
        var legacy = SessionLog.Record(Guid.NewGuid(), Guid.NewGuid(), D(11, 16), "Push", SessionLogStatus.Completed, [], Now(D(11, 16)));
        Assert.Equal(TrainingLogCodes.NotEditable, Rejected(() => TrainingLogPolicy.CheckEdit(legacy, CoachingStatus.Active)));
    }
}
