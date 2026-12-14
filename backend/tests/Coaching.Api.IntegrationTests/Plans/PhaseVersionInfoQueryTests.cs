using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F13 Task 4: meta phiên bản theo phase, không nạp Content — @ADR-f13-tien-do-hoc-vien-007 (không schema mới, đọc PhaseVersions sẵn có).</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseVersionInfoQueryTests(ApiFactory factory)
{
    // @ADR-f13-tien-do-hoc-vien-007 NFR-f13-tien-do-hoc-vien-004: một truy vấn, chỉ phase được hỏi, đủ meta (ngày hiệu lực, ngày tạo) của mọi bản
    [Fact]
    public async Task ADR007_Lists_version_meta_of_the_requested_phases()
    {
        var admin = await factory.AdminClientAsync();
        var (_, studentId) = await Client.ClientRequests.StudentAsync(factory);
        var (_, otherId) = await Client.ClientRequests.StudentAsync(factory);
        var running = await Client.ClientRequests.RunningTodayAsync(factory, admin, studentId, "Accumulation 2");
        var other = await Client.ClientRequests.RunningTodayAsync(factory, admin, otherId, "Accumulation khác");
        await Client.ClientRequests.CreateVersionAsync(factory, running.Id, "đổi mục tiêu");
        var today = PhaseLifecycleRequests.Today(factory);

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();

        var infos = (await repository.ListVersionInfosAsync([running.Id, other.Id])).OrderBy(i => i.PhaseId == other.Id).ThenBy(i => i.Number).ToList();
        var none = await repository.ListVersionInfosAsync([Guid.NewGuid()]);

        Assert.Equal(3, infos.Count);
        var (first, second, third) = (infos[0], infos[1], infos[2]);
        Assert.Equal((running.Id, 1, PhaseVersionStatus.Applied, today), (first.PhaseId, first.Number, first.Status, first.EffectiveDate));
        Assert.Equal([PhaseVersion.InitialReason], first.Changes);
        // CreateVersionAsync: hiệu lực ngày mai (bản chờ), tạo lúc 08:00 giờ Việt Nam hôm nay
        Assert.Equal((running.Id, 2, PhaseVersionStatus.Pending, today.AddDays(1)), (second.PhaseId, second.Number, second.Status, second.EffectiveDate));
        Assert.Equal(new DateTimeOffset(today.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(7)), second.CreatedAt);
        Assert.Equal((other.Id, 1), (third.PhaseId, third.Number));
        Assert.Empty(none);
    }
}
