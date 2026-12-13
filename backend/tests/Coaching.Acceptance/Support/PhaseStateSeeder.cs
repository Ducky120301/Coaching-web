using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06a: dựng trạng thái phase mà API không đi được ở "hôm nay" của scenario (phase Đang chạy đã quá ngày dự kiến, phase Đã lên lịch quá
/// hẹn khi còn phase chạy, phase đã kết thúc ngày …) bằng cách ghi thẳng dòng Phases qua AppDbContext của host. KHÔNG ghi AuditLogs (scenario
/// lịch sử chỉ thấy dòng do When tạo), KHÔNG gọi API (không kích hoạt "tự chuyển khi đọc" của Task 3). Tôn trọng CK_Phases_EndedOn
/// và UX_Phases_ProgramId_Live (mỗi chương trình tối đa một phase Đang chạy hoặc Tạm dừng — @ADR-f10-chuyen-phase-001).
/// </summary>
public sealed class PhaseStateSeeder(AcceptanceContext ctx)
{
    public async Task SetStartAsync(Guid phaseId, DateOnly start)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.StartDate, start));
        Assert.Equal(1, rows);
    }

    public Task ScheduledAsync(Guid phaseId, DateOnly start) => SetAsync(phaseId, PhaseStatus.Scheduled, start, null);

    public Task RunningAsync(Guid phaseId, DateOnly start) => SetAsync(phaseId, PhaseStatus.Running, start, null);

    public Task EndedAsync(Guid phaseId, DateOnly start, DateOnly endedOn) => SetAsync(phaseId, PhaseStatus.Ended, start, endedOn);

    /// <summary>
    /// F10 @ADR-f10-chuyen-phase-002: phase Đang chạy → Tạm dừng từ <paramref name="pausedOn"/> (một khoảng dừng mở trong PhasePauses). Không ghi
    /// AuditLogs, không gọi API.
    /// </summary>
    public async Task PausedAsync(Guid phaseId, DateOnly pausedOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId && p.Status == PhaseStatus.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Paused));
        Assert.Equal(1, rows);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, NULL)");
    }

    /// <summary>Số phase Đang chạy của học viên, đọc thẳng DB (không qua API → không kích hoạt khi đọc).</summary>
    public async Task<int> RunningCountAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Phases.CountAsync(p => p.StudentId == studentId && p.Status == PhaseStatus.Running);
    }

    private async Task SetAsync(Guid phaseId, PhaseStatus status, DateOnly start, DateOnly? endedOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, status)
            .SetProperty(p => p.StartDate, start)
            .SetProperty(p => p.EndedOn, endedOn));
        Assert.Equal(1, rows);
    }
}
