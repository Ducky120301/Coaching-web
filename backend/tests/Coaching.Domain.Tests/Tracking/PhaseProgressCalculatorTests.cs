using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseProgressCalculatorTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly (string, int)[] TueToSat = [("Push", 1), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];
    private static readonly (string, int)[] MonWedToSat = [("Push", 0), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    private static DateTimeOffset Vn(DateOnly day, int hour = 20) => new(day.ToDateTime(new TimeOnly(hour, 0)), TimeSpan.FromHours(7));

    /// <summary>Phase Nháp đủ buổi (mỗi buổi một bài), chỉ số + chỉ tiêu cho trước, rồi phát hành ngày <paramref name="publishedOn"/> (Đang chạy, Bản 1).</summary>
    private static Phase Running(DateOnly start, (string Name, int Weekday)[] sessions, DateOnly publishedOn, int weeks = 4,
        CheckInMetric metrics = CheckInMetrics.Default, ActivityTargets? targets = null)
    {
        var phase = PhaseFixtures.WithSessions(PhaseFixtures.Draft(start, weeks, sessions.Length, "Phase 2"),
            sessions.Select(s => (s.Name, (int?)s.Weekday, 1)).ToArray());
        phase.SetCheckInMetrics(metrics);
        if (targets is not null)
            phase.SetTargets(targets);
        phase.Publish(publishedOn, programHasRunning: false, startToday: false, Vn(publishedOn, 0), Coach);
        return phase;
    }

    private static IEnumerable<DateOnly> PlannedDays((string Name, int Weekday)[] sessions, DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (sessions.Any(s => s.Weekday == PhaseSession.WeekdayOf(day)))
                yield return day;
        }
    }

    private static SessionLog Log(Phase phase, DateOnly day, SessionLogStatus status = SessionLogStatus.Completed, params SetEntry[] sets) =>
        SessionLog.Record(phase.StudentId, phase.Id, day, "Buổi tập", status, sets, Vn(day, 19));

    private static CheckIn CheckInOn(Phase phase, DateOnly day, CheckInValues values) =>
        CheckIn.Record(phase.StudentId, day, values, Vn(day));

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private static MetricProgress Metric(WeekProgress week, TrackedMetric metric) => week.Metrics.Single(m => m.Metric == metric);

    // @BR-f08-dashboard-tien-do-018: tuần 1 xong với 3 Hoàn thành, 1 Lưu dở, 1 Bỏ buổi → 3 buổi hoàn thành / 5 dự kiến
    [Fact]
    public void BR018_Week_counts_only_completed_logs()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var days = PlannedDays(TueToSat, D(11, 10), D(11, 16)).ToList();
        SessionLog[] logs =
        [
            Log(phase, days[0]), Log(phase, days[1]), Log(phase, days[2]),
            Log(phase, days[3], SessionLogStatus.Draft), Log(phase, days[4], SessionLogStatus.Skipped),
        ];

        var week = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 17)).Weeks[0];

        Assert.Equal(new SessionCount(5, 3), week.Sessions);
    }

    // @BR-f08-dashboard-tien-do-019: buổi dự kiến tới hôm qua (buổi hôm nay chưa tính) → "9/10"
    [Fact]
    public void BR019_Running_phase_counts_planned_sessions_up_to_yesterday()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var logs = PlannedDays(TueToSat, D(11, 10), D(11, 23)).Take(9).Select(d => Log(phase, d)).ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 24));

        Assert.Equal(new SessionCount(10, 9), progress.Summary.Sessions);
        Assert.Equal(0, progress.Weeks[2].Sessions.Planned);
    }

    // BUG-07 @BR-f08-dashboard-tien-do-023: chỉ tiêu buổi tập của một tuần = số buổi dự kiến của cả tuần đó (như review tuần — BR-f09-review-tuan-028),
    // không phải số buổi dự kiến tới hôm qua của tuần đang chạy (ngày đầu tuần 3 → 0)
    [Fact]
    public void BR023_Week_session_target_is_the_planned_sessions_of_the_whole_week()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 24));

        Assert.Equal((0, 5), (progress.Weeks[2].Sessions.Planned, progress.Weeks[2].SessionsTarget));
        Assert.Equal(new[] { 5, 5, 5 }, progress.Weeks.Select(w => w.SessionsTarget));
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-003: Bản 2 từ thứ Tư 18/11 bỏ buổi thứ Sáu → tuần 2 có 4 buổi dự kiến
    [Fact]
    public void BR019_Planned_sessions_follow_the_version_of_each_day()
    {
        var phase = Running(D(11, 10), MonWedToSat, D(11, 18));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Sessions = content.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = 4 },
            D(11, 18), "Bỏ buổi thứ Sáu", D(11, 18), Coach, Vn(D(11, 18), 9));

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 24));

        Assert.Equal(new[] { 5, 4 }, progress.Weeks.Take(2).Select(w => w.Sessions.Planned));
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-002: buổi thứ Hai dời sang thứ Ba vẫn là một buổi
    [Fact]
    public void BR019_A_moved_session_is_still_one_planned_session()
    {
        var phase = Running(D(11, 9), MonWedToSat, D(11, 9));

        var week = PhaseProgressCalculator.Calculate(phase, [SessionMove.Create(phase.Id, D(11, 9), D(11, 10))], [], [], D(11, 24)).Weeks[0];

        Assert.Equal(5, week.Sessions.Planned);
    }

    // @BR-f08-dashboard-tien-do-019 @BR-f08-dashboard-tien-do-023: phase đã kết thúc đếm đủ mọi tuần → "19/20", có tuần 1…4
    [Fact]
    public void BR019_Ended_phase_counts_every_week()
    {
        var phase = Running(D(10, 5), MonWedToSat, D(10, 5));
        phase.End(D(11, 1), "Hoàn thành phase");
        var logs = PlannedDays(MonWedToSat, D(10, 5), D(11, 1)).Take(19).Select(d => Log(phase, d)).ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 1));

        Assert.Equal(new SessionCount(20, 19), progress.Summary.Sessions);
        Assert.Equal(new[] { 1, 2, 3, 4 }, progress.Weeks.Select(w => w.Number));
        Assert.All(progress.Weeks, w => Assert.False(w.Partial));
    }

    // @BR-f08-dashboard-tien-do-020: trung bình tuần trên ngày có giá trị, kèm số ngày có giá trị / số ngày đã qua (tuần đang chạy tính cả hôm nay)
    [Fact]
    public void BR020_Week_average_uses_days_with_values_over_days_passed()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        decimal[] weights = [72.5m, 72.8m, 72.6m, 72.9m, 72.7m];
        var checkIns = weights.Select((kg, i) => CheckInOn(phase, D(11, 10).AddDays(i), new CheckInValues(kg, i < 2 ? 10000 : i == 2 ? 0 : (int?)null, null, null, null, null)))
            .Append(CheckInOn(phase, D(11, 17), Weight(72.4m)))
            .Append(CheckInOn(phase, D(11, 18), Weight(72.2m)))
            .ToList();

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(11, 19));

        var first = progress.Weeks[0];
        Assert.Equal((72.7m, 5, 7), (Metric(first, TrackedMetric.Weight).Average!.Value, Metric(first, TrackedMetric.Weight).Days, first.DaysPassed));
        Assert.Equal((6666.67m, 3), (Metric(first, TrackedMetric.Steps).Average!.Value, Metric(first, TrackedMetric.Steps).Days));
        Assert.Null(Metric(first, TrackedMetric.Sleep).Average);
        var second = progress.Weeks[1];
        Assert.Equal((2, 3, true), (Metric(second, TrackedMetric.Weight).Days, second.DaysPassed, second.Partial));
    }

    // @BR-f08-dashboard-tien-do-021: volume theo bài ở mọi buổi đã có nhật ký (kể cả Lưu dở)
    [Fact]
    public void BR021_Volume_per_exercise_includes_draft_logs()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var incline = Guid.NewGuid();
        var lat = Guid.NewGuid();
        SessionLog[] logs =
        [
            Log(phase, D(11, 10), SessionLogStatus.Completed,
                new SetEntry(incline, "Incline DB press", 26m, 10), new SetEntry(incline, "Incline DB press", 26m, 10),
                new SetEntry(incline, "Incline DB press", 26m, 10), new SetEntry(incline, "Incline DB press", 0m, 12),
                new SetEntry(incline, "Incline DB press", 26m, null)),
            Log(phase, D(11, 11), SessionLogStatus.Draft, new SetEntry(lat, "Lat pulldown", 20m, 10), new SetEntry(lat, "Lat pulldown", 20m, 10)),
        ];

        var week = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 17)).Weeks[0];

        Assert.Equal(new[] { ("Incline DB press", 780m), ("Lat pulldown", 400m) }, week.Volume.Select(v => (v.Name, v.Kg)));
    }

    // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu; chỉ tiêu theo phiên bản hiệu lực trong tuần (Bản 2 đổi bước từ ngày đầu tuần 2)
    [Fact]
    public void BR023_Started_weeks_only_with_the_targets_of_their_version()
    {
        var steps = new ActivityTarget(TargetKind.Range, 8000m, 10000m);
        var phase = Running(D(11, 10), TueToSat, D(11, 17), weeks: 8, targets: ActivityTargets.Create(steps, null, null, null, null));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Targets = content.Targets with { Steps = new ActivityTarget(TargetKind.Range, 10000m, 12000m) } },
            D(11, 17), "Tăng bước", D(11, 17), Coach, Vn(D(11, 17), 9));

        var progress = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25));

        Assert.Equal(new[] { 1, 2, 3 }, progress.Weeks.Select(w => w.Number));
        Assert.Equal(steps, Metric(progress.Weeks[0], TrackedMetric.Steps).Target.Range);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000m, 12000m), Metric(progress.Weeks[1], TrackedMetric.Steps).Target.Range);
        Assert.Equal(2, progress.Weeks[2].DaysPassed);
    }

    // @BR-f08-dashboard-tien-do-024: cân nặng nêu nguyên văn chữ coach ghi; tuân thủ không có chỉ tiêu
    [Fact]
    public void BR024_Weight_target_is_the_coach_text_and_adherence_has_none()
    {
        var targets = ActivityTargets.Create(new ActivityTarget(TargetKind.Range, 10000m, 12000m), null, null, null, "Giảm 0,2–0,4 kg/tuần");
        var phase = Running(D(11, 10), TueToSat, D(11, 10), targets: targets);

        var week = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 17)).Weeks[0];

        Assert.Equal(new MetricTarget(null, "Giảm 0,2–0,4 kg/tuần"), Metric(week, TrackedMetric.Weight).Target);
        Assert.Equal(new MetricTarget(new ActivityTarget(TargetKind.Range, 10000m, 12000m), null), Metric(week, TrackedMetric.Steps).Target);
        Assert.Equal(MetricTarget.None, Metric(week, TrackedMetric.DietAdherence).Target);
    }

    // @BR-f08-dashboard-tien-do-025: chỉ số không theo dõi không có trong tiến độ
    [Fact]
    public void BR025_Untracked_metrics_are_left_out()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var withWaist = Running(D(11, 10), TueToSat, D(11, 10), metrics: CheckInMetrics.Default | CheckInMetric.Waist);

        Assert.Equal(
            new[] { TrackedMetric.Weight, TrackedMetric.Steps, TrackedMetric.Sleep, TrackedMetric.TrainingAdherence, TrackedMetric.DietAdherence },
            PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 17)).Weeks[0].Metrics.Select(m => m.Metric));
        Assert.Contains(TrackedMetric.Waist, PhaseProgressCalculator.Calculate(withWaist, [], [], [], D(11, 17)).Weeks[0].Metrics.Select(m => m.Metric));
    }

    // @BR-f08-dashboard-tien-do-029: phase đang chạy quá hạn có tuần 5 và tính ngày quá hạn; phase đã kết thúc dừng ở ngày kết thúc
    [Fact]
    public void BR029_Overdue_days_belong_to_a_running_phase_until_it_ends()
    {
        var running = Running(D(11, 10), TueToSat, D(11, 10));
        var overdue = PhaseProgressCalculator.Calculate(running, [], [], [CheckInOn(running, D(12, 8), Weight(72m))], D(12, 10));

        Assert.Equal(5, overdue.Weeks.Count);
        Assert.Equal(72m, Metric(overdue.Weeks[4], TrackedMetric.Weight).Average);
        Assert.Equal((72m, 1), (overdue.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Average!.Value,
            overdue.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Days));

        var ended = Running(D(11, 10), TueToSat, D(11, 10));
        ended.End(D(12, 7), "Hoàn thành phase");
        var stopped = PhaseProgressCalculator.Calculate(ended, [], [], [CheckInOn(ended, D(12, 8), Weight(72m))], D(12, 10));

        Assert.Equal(4, stopped.Weeks.Count);
        Assert.Null(stopped.Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight).Average);
    }

    // @BR-f08-dashboard-tien-do-022 @ADR-f08-dashboard-tien-do-005: volume mỗi tuần (dùng để so sánh) = tổng volume / số tuần ĐÃ BẮT ĐẦU, không phải / số tuần của phase
    [Fact]
    public void BR022_Volume_per_week_divides_by_started_weeks_not_phase_weeks()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10), weeks: 4);
        var exercise = Guid.NewGuid();
        var logs = new[] { Log(phase, D(11, 10), SessionLogStatus.Completed, new SetEntry(exercise, "Squat", 10m, 10)) };

        var summary = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 25)).Summary;

        Assert.Equal(3, summary.StartedWeeks);
        Assert.Equal(33.33m, Assert.Single(summary.VolumePerWeek).Kg); // 100 / 3 tuần đã bắt đầu (chia 4 tuần phase sẽ là 25)
    }

    // @BR-f08-dashboard-tien-do-018 @BR-f08-dashboard-tien-do-019: hoàn thành đếm tới hết hôm nay, dự kiến chỉ tới hôm qua → có thể 6/5
    [Fact]
    public void BR019_Completed_counts_through_today_while_planned_stops_yesterday()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var logs = PlannedDays(TueToSat, D(11, 10), D(11, 14)).Append(D(11, 16)).Select(d => Log(phase, d)).ToList();

        var week = PhaseProgressCalculator.Calculate(phase, [], logs, [], D(11, 16)).Weeks[0];

        Assert.Equal(new SessionCount(5, 6), week.Sessions);
    }

    // @BR-f08-dashboard-tien-do-023: chỉ tiêu tuần theo phiên bản hiệu lực vào ngày cuối được tính; phiên bản đổi giữa tuần (20/11 trong tuần 2: 17–23/11)
    [Fact]
    public void BR023_Week_target_uses_version_effective_on_last_counted_day()
    {
        var oldSteps = new ActivityTarget(TargetKind.Range, 8000m, 10000m);
        var newSteps = new ActivityTarget(TargetKind.Range, 10000m, 12000m);
        var phase = Running(D(11, 10), TueToSat, D(11, 10), weeks: 8, targets: ActivityTargets.Create(oldSteps, null, null, null, null));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { Targets = content.Targets with { Steps = newSteps } }, D(11, 20), "Tăng bước", D(11, 18), Coach, Vn(D(11, 18), 9));

        var after = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25));
        var before = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 19));

        Assert.Equal(oldSteps, Metric(after.Weeks[0], TrackedMetric.Steps).Target.Range);
        Assert.Equal(newSteps, Metric(after.Weeks[1], TrackedMetric.Steps).Target.Range); // cả tuần 2 theo bản mới
        Assert.Equal(oldSteps, Metric(before.Weeks[1], TrackedMetric.Steps).Target.Range); // hôm nay 19/11 chưa tới 20/11 → bản cũ
    }

    private static CheckInValues Waist(decimal cm) => new(null, null, null, null, null, cm);

    private static Phase DropWaistFrom(DateOnly effective, DateOnly createdOn)
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10), metrics: CheckInMetrics.All);
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { CheckInMetrics = CheckInMetrics.Default }, effective, "Bỏ vòng eo", createdOn, Coach, Vn(createdOn, 9));
        return phase;
    }

    private static IEnumerable<CheckIn> Daily(Phase phase, DateOnly from, DateOnly to, decimal cm)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
            yield return CheckInOn(phase, day, Waist(cm));
    }

    // @BR-f14-chinh-hanh-vi-nho-019 @BR-f14-chinh-hanh-vi-nho-020: vòng eo theo dõi tuần 1–2 (10–23/11), bỏ từ tuần 3; tuần 3 vẫn nhập 70 → TB 79,5
    [Fact]
    public void BR020_Dropped_metric_averages_over_the_weeks_that_tracked_it()
    {
        var phase = DropWaistFrom(D(11, 24), D(11, 23));
        var checkIns = Daily(phase, D(11, 10), D(11, 16), 80m).Concat(Daily(phase, D(11, 17), D(11, 23), 79m))
            .Concat(Daily(phase, D(11, 24), D(11, 30), 70m)).ToList();

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(12, 1)).Summary;

        var waist = summary.Averages.Single(m => m.Metric == TrackedMetric.Waist);
        Assert.Equal((79.5m, 14), (waist.Average, waist.Days));
    }

    // @BR-f14-chinh-hanh-vi-nho-020: phiên bản bỏ vòng eo hiệu lực giữa tuần 2 (Thứ Năm 19/11) → cả tuần 2 không tính
    [Fact]
    public void BR020_Version_dropping_mid_week_excludes_the_whole_week()
    {
        var phase = DropWaistFrom(D(11, 19), D(11, 18));
        var checkIns = Daily(phase, D(11, 10), D(11, 16), 80m).Concat(Daily(phase, D(11, 17), D(11, 18), 76m)).ToList();

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(11, 25)).Summary;

        Assert.Equal(80m, summary.Averages.Single(m => m.Metric == TrackedMetric.Waist).Average);
    }

    // @BR-f14-chinh-hanh-vi-nho-019 ví dụ 2: vòng eo có theo dõi nhưng không ngày nào có giá trị → có vòng eo, không có giá trị ("—")
    [Fact]
    public void BR019_Tracked_metric_without_values_is_listed_without_average()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10), metrics: CheckInMetrics.Default | CheckInMetric.Waist);
        var summary = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25)).Summary;

        var waist = summary.Averages.Single(m => m.Metric == TrackedMetric.Waist);
        Assert.Equal(((decimal?)null, 0), (waist.Average, waist.Days));
    }

    // @BR-f14-chinh-hanh-vi-nho-019: chưa tuần nào theo dõi vòng eo → không có
    [Fact]
    public void BR019_Never_tracked_metric_is_left_out()
    {
        var phase = Running(D(11, 10), TueToSat, D(11, 10));
        var summary = PhaseProgressCalculator.Calculate(phase, [], [], [], D(11, 25)).Summary;
        Assert.DoesNotContain(summary.Averages, m => m.Metric == TrackedMetric.Waist);
    }

    // @BR-f14-chinh-hanh-vi-nho-021: chỉ tiêu ngủ lấy từ tuần cuối còn theo dõi ngủ
    [Fact]
    public void BR021_Target_of_a_dropped_metric_comes_from_its_last_tracked_week()
    {
        var sleep = new ActivityTarget(TargetKind.AtLeast, 7m, null);
        var phase = Running(D(11, 10), TueToSat, D(11, 10), targets: ActivityTargets.Create(null, sleep, null, null, null));
        var content = phase.CaptureContent();
        phase.CreateVersion(content with { CheckInMetrics = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Adherence,
            Targets = content.Targets with { Sleep = null } }, D(12, 1), "Bỏ ngủ", D(11, 30), Coach, Vn(D(11, 30), 9));

        var summary = PhaseProgressCalculator.Calculate(phase, [], [], [], D(12, 3)).Summary;

        Assert.Equal(sleep, summary.Averages.Single(m => m.Metric == TrackedMetric.Sleep).Target.Range);
    }
}
