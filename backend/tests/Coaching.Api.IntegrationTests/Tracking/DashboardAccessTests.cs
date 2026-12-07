using System.Data.Common;
using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

[Collection(ApiCollection.Name)]
public sealed class DashboardAccessTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    /// <summary>Học viên mới của coach, mỗi người một phase Đang chạy 10 ngày trước, một check-in hôm qua và một review Đã nộp.</summary>
    internal static async Task SeedStudentsAsync(ApiFactory factory, HttpClient coach, int count, DateOnly today)
    {
        var created = new List<(Guid Student, Guid Phase)>();
        for (var i = 0; i < count; i++)
        {
            var student = await StudentRequests.CreateAsync(coach, $"Học viên tải {i}");
            var phase = await PhaseRequests.CreateAsync(coach, student.Id, PhaseRequests.Command("Phase 1", new DateOnly(2030, 1, 7)));
            await DashboardRequests.SetPhaseAsync(factory, phase.Id, PhaseStatus.Running, today.AddDays(-10));
            created.Add((student.Id, phase.Id));
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (student, phase) in created)
        {
            db.CheckIns.Add(CheckIn.Record(student, today.AddDays(-1), new CheckInValues(72m, null, null, null, null, null), DateTimeOffset.UtcNow));
            db.WeeklyReviews.Add(WeeklyReview.Submit(student, phase, 1, DateTimeOffset.UtcNow));
        }
        await db.SaveChangesAsync();
    }

    private static async Task<int> CountQueriesAsync(HttpClient client, CommandCounter counter, int expectedRows)
    {
        counter.Reset();
        counter.Enabled = true;
        var dashboard = await DashboardRequests.GetAsync(client);
        counter.Enabled = false;
        Assert.Equal(expectedRows, dashboard.Rows.Count);
        return counter.Count;
    }

    // NFR-f08-dashboard-tien-do-001 @ADR-f08-dashboard-tien-do-004: một lần xem dashboard chạy cùng số lệnh SQL với 5 hay 50 học viên
    [Fact]
    public async Task NFR001_Dashboard_runs_the_same_number_of_queries_for_5_and_50_students()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var counter = new CommandCounter();
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.ConfigureDbContext<AppDbContext>((_, options) => options.AddInterceptors(counter))));
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = coach.DefaultRequestHeaders.Authorization;

        await SeedStudentsAsync(factory, coach, 5, Today);
        var five = await CountQueriesAsync(client, counter, 5);
        await SeedStudentsAsync(factory, coach, 45, Today);
        var fifty = await CountQueriesAsync(client, counter, 50);

        Console.WriteLine($"NFR001 SQL commands: 5 students = {five}, 50 students = {fifty}");
        Assert.Equal(five, fifty);
        Assert.InRange(fifty, 1, 20);
    }

    // NFR-f08-dashboard-tien-do-002: học viên gọi /api/admin/dashboard → 403
    [Fact]
    public async Task NFR002_Student_cannot_call_the_dashboard()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync(DashboardRequests.Url)).StatusCode);
    }

    // NFR-f08-dashboard-tien-do-002: mỗi coach chỉ thấy học viên của mình
    [Fact]
    public async Task NFR002_Each_coach_sees_only_own_students()
    {
        var (_, first) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (_, second) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await StudentRequests.CreateAsync(first, "Học viên của coach A");
        await StudentRequests.CreateAsync(second, "Học viên của coach B");

        Assert.Equal(new[] { "Học viên của coach A" }, (await DashboardRequests.GetAsync(first, "?status=all")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Học viên của coach B" }, (await DashboardRequests.GetAsync(second)).Rows.Select(r => r.FullName));
    }

    // giá trị lọc lạ → 400 dashboard.filter_invalid
    [Fact]
    public async Task Unknown_filter_value_returns_400()
    {
        var admin = await factory.AdminClientAsync();

        await PhaseRequests.AssertProblemAsync(await admin.GetAsync($"{DashboardRequests.Url}?phase=xyz"), HttpStatusCode.BadRequest,
            "dashboard.filter_invalid");
    }

    /// <summary>Đếm lệnh đọc (SELECT) của DbContext khi <see cref="Enabled"/>.</summary>
    internal sealed class CommandCounter : DbCommandInterceptor
    {
        private int _count;

        public bool Enabled { get; set; }

        public int Count => _count;

        public void Reset() => Interlocked.Exchange(ref _count, 0);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Enabled)
                Interlocked.Increment(ref _count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
