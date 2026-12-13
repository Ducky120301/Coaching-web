using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>
/// Final review F06b I1: hệ thống áp bản tới hạn (worker / đọc) chỉ đổi dòng con, không tăng rowversion của Phases. Lệnh của coach phải khoá chương trình
/// TRƯỚC khi nạp phase, nếu không nó chạy trên đồ thị cũ (áp dụng lại bản đã Applied → lịch sử trùng / 409 giả). Test chèn lần áp dụng của hệ thống ngay
/// trước điểm khoá của lệnh (<see cref="HookedPhaseRepository"/>) — với thứ tự cũ (nạp rồi mới khoá) đó chính là "giữa lúc đọc và lúc ghi".
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseVersionRaceTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task MakeDueAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [PhaseVersions] SET [EffectiveDate] = {Today.ToDateTime(TimeOnly.MinValue)} WHERE [PhaseId] = {phaseId} AND [Status] = 'Pending'");
    }

    private Task<int> VersionAppliedRowsAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = {PhaseAudit.VersionApplied}");

    /// <summary>Host thứ hai (cùng DB) mà lần khoá chương trình ĐẦU TIÊN của một lệnh được chèn thêm một lần chạy hệ thống (<c>PhaseActivation.RunAsync</c>).</summary>
    private (WebApplicationFactory<Program> Host, HttpClient Client) HostWithSystemApplyBeforeLock(HttpClient admin)
    {
        WebApplicationFactory<Program>? host = null;
        var fired = 0;
        host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(IPhaseRepository));
            services.Remove(original);
            services.AddScoped<IPhaseRepository>(sp =>
            {
                var inner = (IPhaseRepository)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
                var proxy = DispatchProxy.Create<IPhaseRepository, HookedPhaseRepository>();
                ((HookedPhaseRepository)(object)proxy).Attach(inner, async programId =>
                {
                    if (Interlocked.Exchange(ref fired, 1) != 0)
                        return;
                    await using var scope = host!.Services.CreateAsyncScope();
                    Assert.True(await scope.ServiceProvider.GetRequiredService<PhaseActivation>().RunAsync(programId));
                });
                return proxy;
            });
        }));
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = admin.DefaultRequestHeaders.Authorization;
        return (host, client);
    }

    // NFR-f06b-phien-ban-giao-an-002 @ADR-f06b-phien-ban-giao-an-003: hệ thống áp Bản 2 sau khi coach mở form, trước khi lệnh tạo Bản 3 khoá chương trình →
    // 201 (không 409 giả), đúng MỘT dòng "phase.version_applied" cho Bản 2, Bản 2 Applied, Bản 3 chờ
    [Fact]
    public async Task NFR002_A_system_apply_before_the_create_lock_applies_the_version_only_once()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, v2) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id); // KHÔNG đọc phase qua API ở đây (đọc sẽ tự áp dụng)
        var (host, client) = HostWithSystemApplyBeforeLock(admin);
        await using var _ = host;

        var response = await PhaseVersionRequests.CreateAsync(client, phase, Today.AddDays(3), "tăng liều", PhaseVersionRequests.WithSets(phase, 5));

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var versions = await PhaseVersionRequests.ListAsync(admin, phase.Id);
        Assert.Equal(new[] { (3, PhaseVersionStatuses.Pending), (2, PhaseVersionStatuses.Applied), (1, PhaseVersionStatuses.Superseded) },
            versions.Select(v => (v.Number, v.Status)));
        Assert.Equal(1, await VersionAppliedRowsAsync(phase.Id));
        Assert.Equal(v2, versions[1].Id);
    }

    // NFR-f06b-phien-ban-giao-an-002 @BR-f06b-phien-ban-giao-an-024: như trên cho "Kết thúc" — phase Ended, Bản 2 áp dụng đúng một lần (một dòng lịch sử)
    [Fact]
    public async Task NFR002_A_system_apply_before_the_end_lock_applies_the_version_only_once()
    {
        var admin = await factory.AdminClientAsync();
        var (phase, _) = await PhaseVersionRequests.RunningWithPendingAsync(admin, Today, Today.AddDays(2));
        await MakeDueAsync(phase.Id);
        var (host, client) = HostWithSystemApplyBeforeLock(admin);
        await using var _ = host;

        var response = await client.PostAsJsonAsync($"{PhaseRequests.PhaseUrl(phase.Id)}/end", new { version = phase.Version, conclusion = "Hoàn thành phase" });

        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Assert.Equal("Ended", (await PhaseRequests.GetAsync(admin, phase.Id)).Status);
        Assert.Equal(1, await VersionAppliedRowsAsync(phase.Id));
        Assert.Equal(PhaseVersionStatuses.Applied, (await PhaseVersionRequests.ListAsync(admin, phase.Id))[0].Status);
    }
}

/// <summary>DispatchProxy của <see cref="IPhaseRepository"/>: chạy <c>beforeLock</c> ngay trước <c>LockProgramAsync</c> rồi chuyển tiếp mọi lời gọi.</summary>
public class HookedPhaseRepository : DispatchProxy
{
    private IPhaseRepository _inner = null!;
    private Func<Guid, Task> _beforeLock = _ => Task.CompletedTask;

    public void Attach(IPhaseRepository inner, Func<Guid, Task> beforeLock)
    {
        _inner = inner;
        _beforeLock = beforeLock;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        if (targetMethod.Name == nameof(IPhaseRepository.LockProgramAsync))
            return LockAsync(targetMethod, args!);
        try
        {
            return targetMethod.Invoke(_inner, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    private async Task LockAsync(MethodInfo method, object?[] args)
    {
        await _beforeLock((Guid)args[0]!);
        await (Task)method.Invoke(_inner, args)!;
    }
}
