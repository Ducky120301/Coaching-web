using System.Diagnostics;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Tracking;

/// <summary>
/// NFR-f08-dashboard-tien-do-001 (@manual trong living doc): 1000 học viên → p95 của 20 lần GET /api/admin/dashboard dưới 1 giây. Chạy tay
/// (`--filter "FullyQualifiedName~DashboardLoadTests"`) trên máy đủ RAM; CI bỏ qua nhờ `Category!=manual`.
/// </summary>
[Collection(ApiCollection.Name)]
[Trait("Category", "manual")]
public sealed class DashboardLoadTests(ApiFactory factory)
{
    [Fact]
    public async Task NFR001_Dashboard_with_1000_students_loads_under_one_second()
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await DashboardAccessTests.SeedStudentsAsync(factory, coach, 1000, PhaseLifecycleRequests.Today(factory));
        await DashboardRequests.GetAsync(coach); // làm nóng

        var times = new List<TimeSpan>();
        for (var i = 0; i < 20; i++)
        {
            var started = Stopwatch.GetTimestamp();
            Assert.Equal(1000, (await DashboardRequests.GetAsync(coach)).Rows.Count);
            times.Add(Stopwatch.GetElapsedTime(started));
        }
        var p95 = times.Order().ElementAt((int)Math.Ceiling(0.95 * times.Count) - 1);

        Assert.True(p95 < TimeSpan.FromSeconds(1), $"p95 = {p95.TotalMilliseconds:F0} ms");
    }
}
