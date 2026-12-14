using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F13 Task 4: meta phiên bản theo phase, không nạp Content — @ADR-f13-tien-do-hoc-vien-007 (không schema mới, đọc PhaseVersions sẵn có).</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseVersionInfoQueryTests(ApiFactory factory)
{
    // @ADR-f13-tien-do-hoc-vien-007 NFR-f13-tien-do-hoc-vien-004: một truy vấn, chỉ phase được hỏi
    [Fact]
    public async Task ADR007_Lists_version_meta_of_the_requested_phases()
    {
        var admin = await factory.AdminClientAsync();
        var (_, studentId) = await Client.ClientRequests.StudentAsync(factory);
        var running = await Client.ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();

        var infos = await repository.ListVersionInfosAsync([running.Id]);
        var none = await repository.ListVersionInfosAsync([Guid.NewGuid()]);

        var first = Assert.Single(infos);
        Assert.Equal((running.Id, 1, PhaseVersionStatus.Applied), (first.PhaseId, first.Number, first.Status));
        Assert.Equal([PhaseVersion.InitialReason], first.Changes);
        Assert.Empty(none);
    }
}
