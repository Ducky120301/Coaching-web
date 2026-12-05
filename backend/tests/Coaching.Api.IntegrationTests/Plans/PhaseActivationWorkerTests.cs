using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005: worker tự chuyển. Host test tắt worker nền (PhaseActivation:Enabled=false); test gọi
/// RunOnceAsync của bản trong DI, hoặc tự dựng worker với FakeTimeProvider. Trạng thái đọc thẳng DB — KHÔNG qua GET (GET tự tính lại).
/// RunOnceAsync quét mọi chương trình của DB dùng chung → chỉ kiểm phase của chính test.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseActivationWorkerTests(ApiFactory factory)
{
    private DateOnly Today => factory.Services.GetRequiredService<IClock>().Today;

    private async Task<Guid> DueScheduledAsync(HttpClient admin)
    {
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", Today));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, "Scheduled");
        return phase.Id;
    }

    private async Task<string> StatusInDbAsync(Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<string>($"SELECT [Status] AS [Value] FROM [Phases] WHERE [Id] = {phaseId}").SingleAsync();
    }

    private Task<int> ActivatedBySystemAsync(Guid phaseId) => PhaseRequests.CountAsync(factory,
        $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()} AND [Action] = 'phase.activated' AND [ActorUserId] IS NULL");

    private PhaseActivationWorker NewWorker(TimeProvider time, bool enabled) =>
        new(factory.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new PhaseActivationOptions { Enabled = enabled, IntervalMinutes = 15 }), time,
            NullLogger<PhaseActivationWorker>.Instance);

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition())
                return;
            await Task.Delay(50);
        }
        Assert.Fail("Hết 5 giây mà worker chưa chuyển phase.");
    }

    // NFR-f06a-phat-hanh-vong-doi-001: một vòng quét chuyển phase đến hạn; vòng thứ hai không chuyển lại, không ghi lịch sử lần hai
    [Fact]
    public async Task NFR001_Two_passes_activate_once()
    {
        var admin = await factory.AdminClientAsync();
        var phaseId = await DueScheduledAsync(admin);
        var worker = factory.Services.GetRequiredService<PhaseActivationWorker>();

        await worker.RunOnceAsync();
        await worker.RunOnceAsync();

        Assert.Equal("Running", await StatusInDbAsync(phaseId));
        Assert.Equal(1, await ActivatedBySystemAsync(phaseId));
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: bật → chạy một vòng ngay lúc khởi động (máy vừa thức dậy qua
    // 00:00), rồi mỗi IntervalMinutes (PeriodicTimer theo TimeProvider)
    [Fact]
    public async Task ADR005_Enabled_worker_runs_at_startup_then_every_interval()
    {
        var admin = await factory.AdminClientAsync();
        var first = await DueScheduledAsync(admin);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var worker = NewWorker(time, enabled: true);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await WaitUntilAsync(async () => await StatusInDbAsync(first) == "Running");

            var second = await DueScheduledAsync(admin);
            await WaitUntilAsync(async () =>
            {
                time.Advance(TimeSpan.FromMinutes(15)); // lặp: tick có thể tới trước khi timer được tạo xong
                return await StatusInDbAsync(second) == "Running";
            });
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: PhaseActivation:Enabled=false (tắt khẩn cấp / test) → không vòng nào chạy
    [Fact]
    public async Task ADR005_Disabled_worker_does_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var phaseId = await DueScheduledAsync(admin);
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        using var worker = NewWorker(time, enabled: false);

        await worker.StartAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromHours(1));
        await Task.Delay(200);

        Assert.True(worker.ExecuteTask!.IsCompleted);
        Assert.Equal("Scheduled", await StatusInDbAsync(phaseId));
        await worker.StopAsync(CancellationToken.None);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005: lỗi ở một chương trình (ở đây: một phase có Status hỏng làm EF không đọc được) chỉ log Warning,
    // vòng quét vẫn chuyển phase của chương trình khác
    [Fact]
    public async Task ADR005_One_broken_program_does_not_stop_the_pass()
    {
        var admin = await factory.AdminClientAsync();
        var brokenStudent = await StudentRequests.CreateAsync(admin);
        var broken = await PhaseRequests.CreateAsync(admin, brokenStudent.Id, PhaseRequests.Command("Hỏng", Today));
        var sibling = await PhaseRequests.CreateAsync(admin, brokenStudent.Id,
            PhaseRequests.Command("Phase hỏng", Today.AddDays(60)));
        var healthy = await DueScheduledAsync(admin);
        await PhaseRequests.SetStatusAsync(factory, broken.Id, "Scheduled");
        await PhaseRequests.SetStatusAsync(factory, sibling.Id, "Broken");
        try
        {
            await factory.Services.GetRequiredService<PhaseActivationWorker>().RunOnceAsync();

            Assert.Equal("Running", await StatusInDbAsync(healthy));
            Assert.Equal("Scheduled", await StatusInDbAsync(broken.Id));
        }
        finally
        {
            // DB dùng chung cả collection: trả phase hỏng về Nháp để test khác (tìm phase, liệt kê) đọc được
            await PhaseRequests.SetStatusAsync(factory, sibling.Id, "Draft");
        }
    }
}
