using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Coaching.Infrastructure.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-001: chạy một vòng quét lúc khởi động rồi mỗi IntervalMinutes
/// (PeriodicTimer theo TimeProvider — test thay bằng FakeTimeProvider). Mỗi vòng: chương trình có phase Đã lên lịch đến hạn (theo
/// IClock.Today — giờ Việt Nam, NFR-f06a-phat-hanh-vong-doi-004) → PhaseActivation.RunAsync trong scope riêng, dưới danh nghĩa Hệ
/// thống; không bao giờ kết thúc phase (@BR-f06a-phat-hanh-vong-doi-021). Worker chỉ là "tới sớm": máy ngủ qua 00:00 thì tính lại khi coach đọc vẫn cho cùng kết quả.
/// </summary>
public sealed class PhaseActivationWorker(
    IServiceScopeFactory scopes,
    IOptions<PhaseActivationOptions> options,
    TimeProvider time,
    ILogger<PhaseActivationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        await RunSafelyAsync(stoppingToken); // vòng khởi động
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes)), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunSafelyAsync(stoppingToken);
    }

    /// <summary>Một vòng quét; trả số chương trình vừa kích hoạt phase / áp dụng phiên bản. Lỗi của một chương trình chỉ log Warning, quét tiếp.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct = default)
    {
        IReadOnlyList<Guid> programIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var today = scope.ServiceProvider.GetRequiredService<IClock>().Today;
            var repository = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();
            // @ADR-f06b-phien-ban-giao-an-003: cả chương trình có phiên bản chờ tới hạn (một cơ chế thời gian cho trạng thái và phiên bản)
            programIds = (await repository.ListProgramsWithDueScheduledAsync(today, ct))
                .Union(await repository.ListProgramsWithDueVersionsAsync(today, ct))
                .ToList();
        }

        var activated = 0;
        foreach (var programId in programIds)
        {
            try
            {
                // scope riêng mỗi chương trình: DbContext sạch, lỗi một chương trình không làm bẩn chương trình sau
                await using var scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<PhaseActivation>().RunAsync(programId, ct))
                    activated++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Không tự chuyển được phase của chương trình {ProgramId}", programId);
            }
        }

        if (activated > 0)
            logger.LogInformation("Đã kích hoạt phase / áp dụng phiên bản ở {Count} chương trình", activated);
        return activated;
    }

    private async Task RunSafelyAsync(CancellationToken ct)
    {
        try
        {
            await RunOnceAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // lỗi cả vòng (DB tạm mất kết nối…) không dừng worker — vòng sau thử lại
            logger.LogWarning(ex, "Vòng tự chuyển phase lỗi");
        }
    }
}
