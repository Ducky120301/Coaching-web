using Coaching.Application.Abstractions;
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

    /// <summary>F10 @BR-f10-chuyen-phase-032: phase đã được gia hạn <paramref name="added"/> tuần (ghi thẳng Weeks, không ghi lịch sử).</summary>
    public async Task WeeksAsync(Guid phaseId, int added)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Weeks, p => p.Weeks + added));
        Assert.Equal(1, rows);
    }

    /// <summary>
    /// F10 @BR-f10-chuyen-phase-020: một khoảng dừng ĐÃ ĐÓNG [<paramref name="pausedOn"/>, <paramref name="pausedOn"/> + <paramref name="days"/>) của phase
    /// (giữ trạng thái phase). Không ghi lịch sử.
    /// </summary>
    public async Task PastPauseAsync(Guid phaseId, DateOnly pausedOn, int days)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, {pausedOn.AddDays(days).ToDateTime(TimeOnly.MinValue)})");
    }

    /// <summary>
    /// F10 @BR-f10-chuyen-phase-022: phiên bản (đổi mục tiêu) của phase Đang chạy hiệu lực <paramref name="effectiveDate"/>, tạo ngày
    /// <paramref name="createdOn"/> qua Phase.CreateVersion — sau ngày tạo → Chờ; cùng ngày → Áp dụng ngay. Phase dựng bằng DB chưa có Bản 1 thì Domain tự
    /// dựng Bản 1 (OQ-T3 F06b). Không ghi lịch sử.
    /// </summary>
    public async Task VersionAsync(Guid phaseId, DateOnly effectiveDate, DateOnly createdOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        phase.CreateVersion(phase.CaptureContent() with { Goal = $"Bản hiệu lực {effectiveDate:dd/MM}" }, effectiveDate, "Kịch bản F10", createdOn,
            Guid.NewGuid(), TrackingSeeder.Vn(createdOn, 8));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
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

    /// <summary>F10 @ADR-f10-chuyen-phase-004: kết luận / lý do và mục tiêu phase tiếp theo của phase (Đã kết thúc) ghi thẳng DB.</summary>
    public async Task ConclusionAsync(Guid phaseId, string? conclusion, string? nextPhaseNote)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTimeOffset? at = conclusion is null ? null : ctx.Clock.GetUtcNow();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Conclusion, conclusion)
            .SetProperty(p => p.NextPhaseNote, nextPhaseNote)
            .SetProperty(p => p.ConclusionUpdatedAt, at));
        Assert.Equal(1, rows);
    }

    /// <summary>F10 @BR-f10-chuyen-phase-027: chỉ tiêu ngủ "từ <paramref name="from"/> giờ" (cột SleepKind/SleepFrom/SleepTo — ADR-f05b-thuc-don-chi-tieu-009).</summary>
    public async Task SleepTargetAsync(Guid phaseId, decimal from)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [SleepKind] = 'AtLeast', [SleepFrom] = {from}, [SleepTo] = NULL WHERE [Id] = {phaseId}"));
    }

    /// <summary>F10 @BR-f10-chuyen-phase-028: chỉ tiêu cân nặng dạng chữ của coach.</summary>
    public async Task WeightTargetAsync(Guid phaseId, string text)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [WeightTarget] = {text} WHERE [Id] = {phaseId}"));
    }

    /// <summary>F10 @BR-f10-chuyen-phase-028: số check-in của học viên (đọc thẳng DB).</summary>
    public async Task<int> CheckInCountAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().CheckIns.CountAsync(c => c.StudentId == studentId);
    }
}
