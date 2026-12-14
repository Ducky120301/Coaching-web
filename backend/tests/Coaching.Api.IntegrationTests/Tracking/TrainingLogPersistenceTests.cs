using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

/// <summary>F12 Task 5: schema Liquibase v0.13.0 + EF mapping + ISessionLogRepository / ICheckInRepository.</summary>
[Collection(ApiCollection.Name)]
public sealed class TrainingLogPersistenceTests(ApiFactory factory)
{
    private static readonly DateOnly Nov16 = new(2026, 11, 16);
    private static readonly DateOnly Nov23 = new(2026, 11, 23);

    private static DateTimeOffset At(DateOnly day) => new(day.ToDateTime(new TimeOnly(19, 0)), TimeSpan.FromHours(7));

    private async Task<(Guid StudentId, Guid PhaseId, Guid ExerciseA, Guid ExerciseB)> SeedAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên Nhật ký");
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 1, 7)));
        var a = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Incline press"));
        var b = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Pec deck"));
        return (student.Id, phase.Id, a.Id, b.Id);
    }

    private static SessionContent Content(Guid a, Guid b) => new(Guid.NewGuid(), "Push", null, "Ngực", 75, null, 0,
    [
        new SessionExerciseContent(Guid.NewGuid(), a, new ExerciseSnapshot("Incline press", "Ngực", "Tạ", "https://drive.google.com/x"),
            new PlanDose(3, "8-10", "1-2", 120), null),
        new SessionExerciseContent(Guid.NewGuid(), b, new ExerciseSnapshot("Pec deck", "Ngực", "Máy", null),
            new PlanDose(2, "12-15", "0-1", 90), "giữ ngực mở"),
    ]);

    private async Task SaveAsync(Action<IServiceProvider> act)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        act(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private async Task<Guid> StartLoggedAsync(Guid studentId, Guid phaseId, Guid a, Guid b, DateOnly day)
    {
        var log = SessionLog.Start(studentId, phaseId, day, day, Content(a, b), At(day));
        log.RecordSet(1, 1, 26m, 10, At(day));
        log.SetActualRir(1, ActualRir.One, At(day));
        log.SetNote(1, "vai hơi đau", At(day));
        await SaveAsync(sp => sp.GetRequiredService<ISessionLogRepository>().Add(log));
        return log.Id;
    }

    // @ADR-f12-nhat-ky-checkin-001 @ADR-f12-nhat-ky-checkin-002: bản chụp bài + set theo khoá (bài, số set) lưu và đọc lại đúng
    [Fact]
    public async Task ADR001_SessionLogWithSnapshot_RoundTrips()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        await using var scope = factory.Services.CreateAsyncScope();
        var log = await scope.ServiceProvider.GetRequiredService<ISessionLogRepository>().GetAsync(studentId, Nov23);

        Assert.NotNull(log);
        Assert.Equal(2, log.Exercises.Count);
        Assert.Equal(Nov23, log.OriginDate);
        Assert.True(log.HasSnapshot);
        var first = log.ExerciseAt(1);
        Assert.Equal((a, "Incline press", 3, "8-10", "1-2", 120), (first.ExerciseId, first.ExerciseName, first.PlannedSets, first.PlannedReps, first.PlannedRir, first.RestSeconds));
        Assert.Equal(ActualRir.One, first.ActualRir);
        Assert.Equal("vai hơi đau", first.Note);
        Assert.Equal("giữ ngực mở", log.ExerciseAt(2).CoachNote);
        var set = Assert.Single(log.SetsOf(first));
        Assert.Equal((1, 26m, 10, first.Id), (set.SetNumber, set.Kg, set.Reps, set.ExerciseLogId));
        Assert.Empty(log.SetsOf(log.ExerciseAt(2)));
    }

    // @BR-f12-nhat-ky-checkin-013: xoá set xoá dòng SetLogs
    [Fact]
    public async Task BR013_RemoveSet_DeletesRow()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        var logId = await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        Guid exerciseLogId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<ISessionLogRepository>();
            var log = await repo.GetForUpdateAsync(studentId, Nov23);
            Assert.NotNull(log);
            exerciseLogId = log.ExerciseAt(1).Id;
            log.RemoveSet(1, 1, At(Nov23));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var db = read.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Set<SetLog>().CountAsync(s => s.ExerciseLogId == exerciseLogId));
        Assert.Equal(2, await db.Set<ExerciseLog>().CountAsync(e => EF.Property<Guid>(e, "SessionLogId") == logId));
    }

    // @BR-f12-nhat-ky-checkin-020: bỏ buổi xoá dòng set
    [Fact]
    public async Task BR020_Skip_DeletesSetRows()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        var logId = await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var log = await scope.ServiceProvider.GetRequiredService<ISessionLogRepository>().GetForUpdateAsync(studentId, Nov23);
            Assert.NotNull(log);
            log.Skip(At(Nov23));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        await using var read = factory.Services.CreateAsyncScope();
        var db = read.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.Set<SetLog>().CountAsync(s => EF.Property<Guid>(s, "SessionLogId") == logId));
        var reloaded = await read.ServiceProvider.GetRequiredService<ISessionLogRepository>().GetAsync(studentId, Nov23);
        Assert.Equal(SessionLogStatus.Skipped, reloaded!.Status);
        Assert.Null(reloaded.ExerciseAt(1).ActualRir);
        Assert.Equal("vai hơi đau", reloaded.ExerciseAt(1).Note);
    }

    // @ADR-f12-nhat-ky-checkin-002: xoá dòng SessionLogs kéo theo ExerciseLogs + SetLogs, không vướng multiple cascade paths
    [Fact]
    public async Task DeleteSessionLog_CascadesExercisesAndSets()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        var logId = await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM SessionLogs WHERE Id = {logId}");

        Assert.Equal(0, await db.Set<ExerciseLog>().CountAsync(e => EF.Property<Guid>(e, "SessionLogId") == logId));
        Assert.Equal(0, await db.Set<SetLog>().CountAsync(s => EF.Property<Guid>(s, "SessionLogId") == logId));
    }

    // F08 không đổi: nhật ký cũ không bản chụp vẫn đọc được qua ITrackingRepository
    [Fact]
    public async Task LegacyF08Log_StillReadable()
    {
        var (studentId, phaseId, a, _) = await SeedAsync();
        await SaveAsync(sp => sp.GetRequiredService<AppDbContext>().SessionLogs.Add(
            SessionLog.Record(studentId, phaseId, Nov16, "Pull", SessionLogStatus.Completed, [new SetEntry(a, "Incline press", 20m, 10)], At(Nov16))));

        await using var scope = factory.Services.CreateAsyncScope();
        var logs = await scope.ServiceProvider.GetRequiredService<ITrackingRepository>().ListLogsAsync([phaseId]);
        var log = Assert.Single(logs);
        var set = Assert.Single(log.Sets);
        Assert.Equal((20m, 10, (int?)null), (set.Kg, set.Reps, set.SetNumber));
        Assert.False(log.HasSnapshot);
        Assert.Null(log.OriginDate);
    }

    // @ADR-f09-review-tuan-004 NFR-f09-review-tuan-006: review chỉ đọc nhật ký trong khoảng tuần n−1…n, kèm bài (tiến độ ghi); ListLogsAsync chỉ kèm set
    [Fact]
    public async Task ADR004_ListLogsWithExercises_OnlyRange_WithExercises()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        await StartLoggedAsync(studentId, phaseId, a, b, Nov16);
        await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        await using var scope = factory.Services.CreateAsyncScope();
        var tracking = scope.ServiceProvider.GetRequiredService<ITrackingRepository>();
        var log = Assert.Single(await tracking.ListLogsWithExercisesAsync(phaseId, Nov23, Nov23.AddDays(6)));
        Assert.Equal(Nov23, log.Date);
        Assert.Equal((1, 2), log.Progress);
        Assert.Single(log.Sets);
        Assert.Empty(await tracking.ListLogsWithExercisesAsync(Guid.NewGuid(), Nov16, Nov23));

        var lean = await tracking.ListLogsAsync([phaseId]);
        Assert.Equal([Nov16, Nov23], lean.Select(l => l.Date));
        Assert.All(lean, l => Assert.Empty(l.Exercises));
    }

    // @BR-f12-nhat-ky-checkin-025: chỉ set của ngày trước ngày hỏi
    [Fact]
    public async Task ListPastSetsAsync_ReturnsSetsBeforeDate()
    {
        var (studentId, phaseId, a, b) = await SeedAsync();
        await StartLoggedAsync(studentId, phaseId, a, b, Nov16);
        await StartLoggedAsync(studentId, phaseId, a, b, Nov23);

        await using var scope = factory.Services.CreateAsyncScope();
        var past = await scope.ServiceProvider.GetRequiredService<ISessionLogRepository>().ListPastSetsAsync(studentId, Nov23, [a]);

        var set = Assert.Single(past);
        Assert.Equal((a, Nov16, 26m, 10), (set.ExerciseId, set.Date, set.Kg, set.Reps));
    }

    // @ADR-f12-nhat-ky-checkin-006: ghi chú lưu/đọc lại; CHECK tuân thủ 1–10 chặn 0 ở mức DB
    [Fact]
    public async Task CheckIn_NoteRoundTrip_And_ADR006_AdherenceCheckConstraint()
    {
        var (studentId, _, _, _) = await SeedAsync();
        await SaveAsync(sp => sp.GetRequiredService<ICheckInRepository>().Add(
            CheckIn.Record(studentId, Nov23, new CheckInValues(72.5m, null, null, 8, 9, null, "ăn ngoài"), At(Nov23))));

        await using var scope = factory.Services.CreateAsyncScope();
        var checkIn = await scope.ServiceProvider.GetRequiredService<ICheckInRepository>().GetForUpdateAsync(studentId, Nov23);
        Assert.NotNull(checkIn);
        Assert.Equal("ăn ngoài", checkIn.Note);
        Assert.Equal((byte?)8, checkIn.TrainingAdherence);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE CheckIns SET TrainingAdherence = 0 WHERE StudentId = {studentId} AND [Date] = {Nov23}"));
    }
}
