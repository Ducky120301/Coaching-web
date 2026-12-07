using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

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
}
