using System.Net;
using System.Net.Http.Json;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseChangeAccessTests(ApiFactory factory)
{
    // NFR-f10-chuyen-phase-001: học viên gọi lệnh / xem trước F10 của admin → 403; coach không phụ trách → 404; phase không đổi, không lịch sử
    [Fact]
    public async Task NFR001_Only_the_students_coach_can_change_a_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, PhaseLifecycleRequests.Today(factory).AddDays(-7));
        var student = await PhaseChangeRequests.StudentClientAsync(factory);
        var other = await PhaseChangeRequests.OtherCoachClientAsync(factory);
        var body = new { version = running.Version, conclusion = "Kết luận", weeks = 1, scheduleConfirmed = true, shifts = Array.Empty<object>() };

        foreach (var (client, expected) in new[] { (student, HttpStatusCode.Forbidden), (other, HttpStatusCode.NotFound) })
        {
            foreach (var action in new[] { "end", "pause", "resume", "extend" })
                Assert.Equal(expected, (await client.PostAsJsonAsync(PhaseChangeRequests.Url(running.Id, action), body)).StatusCode);
            Assert.Equal(expected, (await client.PutAsJsonAsync(PhaseChangeRequests.Url(running.Id, "conclusion"), new { conclusion = "x" })).StatusCode);
            Assert.Equal(expected, (await client.GetAsync($"{PhaseChangeRequests.Url(running.Id, "extend-preview")}?weeks=1")).StatusCode);
            Assert.Equal(expected, (await client.GetAsync(PhaseChangeRequests.Url(running.Id, "resume-preview"))).StatusCode);
        }

        var unchanged = await PhaseRequests.GetAsync(admin, running.Id);
        Assert.Equal(("Running", 4, running.Version, (string?)null), (unchanged.Status, unchanged.Weeks, unchanged.Version, unchanged.Conclusion));
        Assert.Equal(0, await PhaseLifecycleRequests.AuditRowsAsync(factory, running.Id));
    }
}
