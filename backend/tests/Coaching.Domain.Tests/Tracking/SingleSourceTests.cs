using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>NFR-f08-dashboard-tien-do-004: dashboard và tiến độ dùng chung một cách tính.</summary>
public sealed class SingleSourceTests
{
    private static readonly Guid Coach = Guid.NewGuid();

    /// <summary>Phase từ thứ Hai 09/11 (T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower), Bản 2 từ 18/11 bỏ thứ Sáu, buổi thứ Hai 23/11 dời sang thứ Ba 24/11.</summary>
    private static (Phase Phase, IReadOnlyList<SessionMove> Moves) Scenario()
    {
        var phase = PhaseFixtures.Publishable(D(11, 9), name: "Phase 2");
        phase.Publish(D(11, 18), programHasRunning: false, startToday: false, null, Coach);
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, DateTimeOffset.UnixEpoch);
        return (phase, [SessionMove.Create(phase.Id, D(11, 23), D(11, 24))]);
    }

    // NFR-f08-dashboard-tien-do-004 @ADR-f08-dashboard-tien-do-003: số buổi thiếu nhật ký của dashboard (hôm kia + hôm qua) = số buổi dự kiến tiến độ đếm cho
    // đúng hai ngày đó = PlannedSchedule.Sessions — cùng phiên bản, cùng dời buổi
    [Fact]
    public void NFR004_Dashboard_and_progress_count_the_same_planned_sessions()
    {
        var (phase, moves) = Scenario();
        var today = D(11, 25); // hôm kia 23/11 (Push dời đi), hôm qua 24/11 (Push dời tới)
        var schedule = PlannedSchedule.Of(phase, moves, today);
        var snapshot = Student([new PhaseSnapshot(phase.Id, phase.Name, PhaseStatus.Running, phase.StartDate, phase.Weeks, null)]) with
        {
            RunningSchedule = schedule,
            CheckInDays = new HashSet<DateOnly> { D(11, 23), D(11, 24) },
        };

        var missing = CoachTaskRules.Evaluate(snapshot, today).Tasks.Single(t => t.Kind == CoachTaskKind.MissingLog).Sessions;
        var week3 = PhaseProgressCalculator.Calculate(phase, moves, [], [], today).Weeks.Single(w => w.Number == 3);

        Assert.Equal(schedule.Sessions(D(11, 23), D(11, 24)).Count, missing);
        Assert.Equal(missing, week3.Sessions.Planned);
    }

    // NFR-f08-dashboard-tien-do-004: trung bình và volume của tiến độ đúng bằng ProgressMath trên cùng dữ liệu
    [Fact]
    public void NFR004_Progress_averages_and_volume_come_from_ProgressMath()
    {
        var (phase, moves) = Scenario();
        var exercise = Guid.NewGuid();
        decimal[] weights = [73.1m, 72.9m, 72.0m];
        var checkIns = weights.Select((kg, i) => CheckIn.Record(phase.StudentId, D(11, 9).AddDays(i), new CheckInValues(kg, null, null, null, null, null),
            DateTimeOffset.UnixEpoch)).ToList();
        var log = SessionLog.Record(phase.StudentId, phase.Id, D(11, 9), "Push", SessionLogStatus.Completed,
            [new SetEntry(exercise, "Bench press", 60m, 8), new SetEntry(exercise, "Bench press", 60m, null)], DateTimeOffset.UnixEpoch);

        var week = PhaseProgressCalculator.Calculate(phase, moves, [log], checkIns, D(11, 25)).Weeks[0];

        Assert.Equal(ProgressMath.Average(weights), week.Metrics.Single(m => m.Metric == TrackedMetric.Weight).Average);
        Assert.Equal(ProgressMath.Volume(log.Sets), Assert.Single(week.Volume).Kg);
        Assert.Equal(ProgressMath.Completed([log]), week.Sessions.Completed);
    }
}
