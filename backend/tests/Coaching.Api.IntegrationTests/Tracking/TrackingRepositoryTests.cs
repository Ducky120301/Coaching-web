using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class TrackingRepositoryTests(ApiFactory factory)
{
    private static readonly DateOnly Day = new(2026, 12, 6);
    private static readonly DateTimeOffset At = new(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(7));

    private async Task<(Guid StudentId, Guid PhaseId, Guid ExerciseId)> SeedOwnersAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Tracking");
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2", new DateOnly(2030, 1, 7)));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Lat pulldown"));
        return (student.Id, phase.Id, exercise.Id);
    }

    // @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: 5 bảng v0.11.0 lưu và đọc lại đúng qua ITrackingRepository
    [Fact]
    public async Task ADR001_Tracking_rows_round_trip_through_the_repository()
    {
        var (studentId, phaseId, exerciseId) = await SeedOwnersAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Pull", SessionLogStatus.Completed,
                [new SetEntry(exerciseId, "Lat pulldown", 20m, 10), new SetEntry(exerciseId, "Lat pulldown", 22.5m, null)], At));
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.5m, 0, 7.25m, 8, 9, null), At));
            db.WeeklyReviews.Add(WeeklyReview.SubmitLegacy(studentId, phaseId, 2, At));
            db.SessionMoves.Add(SessionMove.Create(phaseId, Day, Day.AddDays(1)));
            await db.SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var tracking = read.ServiceProvider.GetRequiredService<ITrackingRepository>();
        var log = Assert.Single(await tracking.ListLogsAsync([phaseId]));
        Assert.Equal(("Pull", SessionLogStatus.Completed, Day), (log.SessionName, log.Status, log.Date));
        Assert.Equal(new decimal?[] { 20m, 22.5m }, log.Sets.Select(s => s.Kg));
        Assert.Equal(new int?[] { 10, null }, log.Sets.Select(s => s.Reps));
        var checkIn = Assert.Single(await tracking.ListCheckInsAsync(studentId, Day, Day));
        Assert.Equal(72.5m, checkIn.WeightKg);
        Assert.Equal(0, checkIn.Steps);
        Assert.Equal(7.25m, checkIn.SleepHours);
        Assert.Equal(At, checkIn.UpdatedAt);
        Assert.Empty(await tracking.ListCheckInsAsync(studentId, Day.AddDays(1), Day.AddDays(3)));
        var review = Assert.Single(await tracking.ListReviewEventsAsync(studentId));
        Assert.Equal((2, "reviewSubmitted", 1, At), (review.Week, review.Kind, review.Number, review.At));
        var move = Assert.Single(await tracking.ListMovesAsync([phaseId]));
        Assert.Equal((Day, Day.AddDays(1)), (move.FromDate, move.ToDate));
    }

    // @ADR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-002: một check-in mỗi ngày, một nhật ký mỗi phase mỗi ngày — DB chặn trùng
    [Fact]
    public async Task ADR002_Database_rejects_a_second_check_in_or_log_on_the_same_day()
    {
        var (studentId, phaseId, _) = await SeedOwnersAsync();
        await using (var first = factory.Services.CreateAsyncScope())
        {
            var db = first.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.5m, null, null, null, null, null), At));
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Pull", SessionLogStatus.Draft, [], At));
            await db.SaveChangesAsync();
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.CheckIns.Add(CheckIn.Record(studentId, Day, new CheckInValues(72.4m, null, null, null, null, null), At));
            await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, Day, "Push", SessionLogStatus.Draft, [], At));
            await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
        }
    }
}
