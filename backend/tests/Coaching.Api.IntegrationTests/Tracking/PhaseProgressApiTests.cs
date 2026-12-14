using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Audit;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class PhaseProgressApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Phase Đang chạy 7 buổi/tuần (mỗi ngày một buổi, chưa có bài), chỉ theo dõi cân nặng, bắt đầu <paramref name="start"/>.</summary>
    private async Task<PhaseDetailDto> RunningAsync(HttpClient coach, Guid studentId, string name, DateOnly start)
    {
        var draft = await PhaseRequests.CreateAsync(coach, studentId, PhaseRequests.Command(name, new DateOnly(2030, 1, 7), 4, 7));
        await PhaseRequests.SaveOkAsync(coach, draft, c => c with
        {
            Sessions = Enumerable.Range(0, 7).Select(d => new SessionDraft(null, $"Buổi {d}", null, null, null, null, d, [])).ToList(),
            CheckInMetrics = ["Weight"],
        });
        await DashboardRequests.SetPhaseAsync(factory, draft.Id, PhaseStatus.Running, start);
        return draft;
    }

    // @ADR-f08-dashboard-tien-do-005: tiến độ tính khi đọc từ nhật ký + check-in trong DB — tuần đã bắt đầu, buổi dự kiến tới hôm qua, trung bình, volume
    [Fact]
    public async Task ADR005_Progress_is_computed_on_read_from_tracking_rows()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var exercise = await ExerciseRequests.CreateAsync(coach, ExerciseRequests.UniqueName("Lat pulldown"));
        var start = Today.AddDays(-8); // hôm nay = ngày 2 của tuần 2
        var phase = await RunningAsync(coach, student.Id, "Phase 2", start);
        var at = DateTimeOffset.UtcNow;
        await DashboardRequests.SeedAsync(factory, db =>
        {
            db.SessionLogs.Add(SessionLog.Record(student.Id, phase.Id, start, "Buổi 0", SessionLogStatus.Completed,
                [new SetEntry(exercise.Id, exercise.Name, 20m, 10)], at));
            db.SessionLogs.Add(SessionLog.Record(student.Id, phase.Id, start.AddDays(1), "Buổi 1", SessionLogStatus.Draft, [], at));
            db.CheckIns.Add(CheckIn.Record(student.Id, start, new CheckInValues(72.5m, null, null, null, null, null), at));
            db.CheckIns.Add(CheckIn.Record(student.Id, start.AddDays(1), new CheckInValues(72.7m, null, null, null, null, null), at));
        });

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, phase.Id);

        Assert.Equal(("Phase 2", "Running"), (progress.Phase.Name, progress.Phase.Status));
        Assert.Equal(new[] { 1, 2 }, progress.Weeks.Select(w => w.Number));
        var first = progress.Weeks[0];
        Assert.Equal((7, 1, false, 7), (first.Sessions.Planned, first.Sessions.Completed, first.Partial, first.DaysPassed));
        var weight = Assert.Single(first.Metrics);
        Assert.Equal(("weight", (decimal?)72.6m, 2), (weight.Code, weight.Average, weight.Days));
        Assert.Equal(200m, Assert.Single(first.Volume).Kg);
        Assert.Equal((1, true, 2), (progress.Weeks[1].Sessions.Planned, progress.Weeks[1].Partial, progress.Weeks[1].DaysPassed));
        Assert.Equal((8, 1), (progress.Summary.Sessions.Planned, progress.Summary.Sessions.Completed));
        Assert.Null(progress.Previous);
        Assert.Empty(progress.Comparison);
    }

    // NFR-f08-dashboard-tien-do-002: học viên gọi tiến độ trong khu vực coach → 403
    [Fact]
    public async Task NFR002_Student_cannot_read_progress()
    {
        var admin = await factory.AdminClientAsync();
        var target = await StudentRequests.CreateAsync(admin, "Hoàng Minh Đức");
        var phase = await PhaseRequests.CreateAsync(admin, target.Id);
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.ProgressUrl(target.Id, phase.Id))).StatusCode);
    }

    // NFR-f08-dashboard-tien-do-002: học viên của coach khác → 404 student.not_found; phase không thuộc học viên đó → 404 phase.not_found
    [Fact]
    public async Task NFR002_Other_coach_or_mismatched_phase_is_not_found()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var own = await StudentRequests.CreateAsync(first, "Hoàng Minh Đức");
        var other = await StudentRequests.CreateAsync(first, "Nguyễn Thu Trang");
        var phase = await PhaseRequests.CreateAsync(first, own.Id);

        await PhaseRequests.AssertProblemAsync(await second.GetAsync(DashboardRequests.ProgressUrl(own.Id, phase.Id)), HttpStatusCode.NotFound,
            "student.not_found");
        await PhaseRequests.AssertProblemAsync(await first.GetAsync(DashboardRequests.ProgressUrl(other.Id, phase.Id)), HttpStatusCode.NotFound,
            "phase.not_found");
    }

    // @BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027: phase 3 đang chạy so với phase 2 (kết thúc gần nhất trước nó); thay đổi cân nặng −0,8
    [Fact]
    public async Task BR026_Running_phase_is_compared_with_the_latest_phase_ended_before_it()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var third = await RunningAsync(coach, student.Id, "Phase 3", Today.AddDays(-7));
        var first = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 3, 4)));
        var second = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 6, 3)));
        await PhaseRequests.SaveOkAsync(coach, second, c => c with { CheckInMetrics = ["Weight"] });
        await DashboardRequests.SetPhaseAsync(factory, first.Id, PhaseStatus.Ended, Today.AddDays(-63), Today.AddDays(-36));
        await DashboardRequests.SetPhaseAsync(factory, second.Id, PhaseStatus.Ended, Today.AddDays(-35), Today.AddDays(-8));
        var at = DateTimeOffset.UtcNow;
        await DashboardRequests.SeedAsync(factory, db =>
        {
            db.CheckIns.Add(CheckIn.Record(student.Id, Today.AddDays(-20), new CheckInValues(73.4m, null, null, null, null, null), at));
            db.CheckIns.Add(CheckIn.Record(student.Id, Today.AddDays(-3), new CheckInValues(72.6m, null, null, null, null, null), at));
        });

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, third.Id);

        Assert.Equal("Phase 2", progress.Previous!.Name);
        var weight = progress.Comparison.Single(c => c.Code == "weight");
        Assert.Equal((73.4m, 72.6m, -0.8m, "kg"), (weight.Previous!.Value, weight.Current!.Value, weight.Change!.Value, weight.Unit));
    }

    // @BR-f08-dashboard-tien-do-028: học viên + coach + hệ thống, mới nhất trước, giờ Việt Nam
    [Fact]
    public async Task BR028_Activities_merge_student_coach_and_system_newest_first()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var phase = await RunningAsync(coach, student.Id, "Phase 2", Today.AddDays(-14));
        var vn = TimeSpan.FromHours(7);
        var started = new DateTimeOffset(2026, 11, 10, 0, 0, 0, vn);
        var responded = new DateTimeOffset(2026, 11, 17, 20, 15, 0, vn);
        var submitted = new DateTimeOffset(2026, 11, 23, 7, 30, 0, vn);
        await DashboardRequests.SeedAsync(factory, db =>
        {
            var week1 = WeeklyReview.SubmitLegacy(student.Id, phase.Id, 1, responded.AddHours(-20));
            week1.LegacyTransition(WeeklyReviewStatus.Responded, responded);
            db.WeeklyReviews.Add(week1);
            db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(student.Id, phase.Id, 2, submitted));
            db.AuditLogs.Add(new AuditLogEntry
            {
                OccurredAt = started, Action = PhaseAudit.Activated, EntityType = PhaseAudit.EntityType, EntityId = phase.Id.ToString(),
                Details = PhaseAudit.Details(new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, Today.AddDays(-14), null)),
            });
        });

        var activities = await DashboardRequests.GetActivitiesAsync(coach, student.Id);

        Assert.Equal(new[] { ("reviewSubmitted", "student"), ("reviewResponded", "coach"), ("reviewSubmitted", "student"), ("phase", "system") },
            activities.Select(a => (a.Kind, a.Actor)));
        Assert.Equal((2, TimeSpan.FromHours(7)), (activities[0].Week!.Value, activities[0].At.Offset));
        Assert.Equal(("Phase 2", PhaseAudit.Activated), (activities[3].PhaseName, activities[3].Action));
    }

    // NFR-f08-dashboard-tien-do-002: học viên → 403; học viên của coach khác → 404 student.not_found
    [Fact]
    public async Task NFR002_Activities_are_admin_only_and_scoped_to_the_coach()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var own = await StudentRequests.CreateAsync(first, "Hoàng Minh Đức");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.ActivitiesUrl(own.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await second.GetAsync(DashboardRequests.ActivitiesUrl(own.Id)), HttpStatusCode.NotFound,
            "student.not_found");
    }

    private async Task<PhaseDetailDto> OtherPhaseAsync(HttpClient coach, Guid studentId, string name, PhaseStatus status, DateOnly start, DateOnly? endedOn)
    {
        var phase = await PhaseRequests.CreateAsync(coach, studentId, PhaseRequests.Command(name, new DateOnly(2030, 1, 7)));
        if (status != PhaseStatus.Draft)
            await DashboardRequests.SetPhaseAsync(factory, phase.Id, status, start, endedOn);
        return phase;
    }

    // @BR-f08-dashboard-tien-do-026: phase kết thúc đúng ngày phase hiện tại bắt đầu (F06a cho cùng ngày) vẫn là phase liền trước
    [Fact]
    public async Task BR026_Phase_ended_on_the_day_the_current_one_starts_is_the_previous_phase()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var current = await RunningAsync(coach, student.Id, "Phase 2", Today.AddDays(-7));
        await OtherPhaseAsync(coach, student.Id, "Phase 1", PhaseStatus.Ended, Today.AddDays(-35), Today.AddDays(-7));

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, current.Id);

        Assert.Equal("Phase 1", progress.Previous!.Name);
    }

    // @BR-f08-dashboard-tien-do-026: phase kết thúc sau ngày bắt đầu phase hiện tại (chồng lấn, chỉ dựng được thẳng trong DB) không được chọn
    [Fact]
    public async Task BR026_Phase_ended_after_the_current_start_is_not_the_previous_phase()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var current = await RunningAsync(coach, student.Id, "Phase 2", Today.AddDays(-7));
        await OtherPhaseAsync(coach, student.Id, "Phase 1", PhaseStatus.Ended, Today.AddDays(-35), Today.AddDays(-6));

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, current.Id);

        Assert.Null(progress.Previous);
        Assert.Empty(progress.Comparison);
    }

    // @BR-f08-dashboard-tien-do-026: nhiều phase đã kết thúc → phase có ngày kết thúc gần nhất
    [Fact]
    public async Task BR026_Latest_ended_phase_wins_among_several_candidates()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var current = await RunningAsync(coach, student.Id, "Phase 3", Today.AddDays(-7));
        await OtherPhaseAsync(coach, student.Id, "Phase 1", PhaseStatus.Ended, Today.AddDays(-60), Today.AddDays(-33));
        await OtherPhaseAsync(coach, student.Id, "Phase 2", PhaseStatus.Ended, Today.AddDays(-32), Today.AddDays(-9));

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, current.Id);

        Assert.Equal("Phase 2", progress.Previous!.Name);
    }

    // @BR-f08-dashboard-tien-do-026: phase Nháp / Đã lên lịch (phase Đang chạy khác không thể cùng tồn tại: UX_Phases_ProgramId_Running) không bao giờ là phase liền trước
    [Fact]
    public async Task BR026_Phases_that_are_not_ended_are_never_the_previous_phase()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var student = await StudentRequests.CreateAsync(coach, "Hoàng Minh Đức");
        var current = await RunningAsync(coach, student.Id, "Phase 4", Today.AddDays(-7));
        await OtherPhaseAsync(coach, student.Id, "Nháp", PhaseStatus.Draft, Today.AddDays(-40), null);
        await OtherPhaseAsync(coach, student.Id, "Lên lịch", PhaseStatus.Scheduled, Today.AddDays(-40), null);

        var progress = await DashboardRequests.GetProgressAsync(coach, student.Id, current.Id);

        Assert.Null(progress.Previous);
    }
}
