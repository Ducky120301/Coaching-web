using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Audit;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: dựng dữ liệu phía học viên (nhật ký, check-in, review, dời buổi) và trạng thái tài khoản / lịch sử bằng cách ghi
/// thẳng DB qua AppDbContext của host — F12/F09/F11 chưa có API ghi. Giống PhaseStateSeeder: KHÔNG gọi API, không kích hoạt "tính lại khi đọc".
/// </summary>
public sealed class TrackingSeeder(AcceptanceContext ctx)
{
    /// <summary>Thời điểm giờ Việt Nam của một ngày (mặc định 20:00 — giờ học viên hay check-in buổi tối).</summary>
    public static DateTimeOffset Vn(DateOnly day, int hour = 20, int minute = 0) =>
        new(day.ToDateTime(new TimeOnly(hour, minute)), StepText.VietnamOffset);

    /// <summary>Tài khoản Đã kích hoạt (học viên tạo qua API là Chờ kích hoạt).</summary>
    public async Task ActivateAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = ctx.Clock.GetUtcNow();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.AccountStatus, AccountStatus.Activated)
            .SetProperty(x => x.ActivatedAt, now));
        Assert.Equal(1, rows);
    }

    /// <summary>@BR-f08-dashboard-tien-do-016: lần gửi thông tin đăng nhập gần nhất.</summary>
    public async Task CredentialsSentAsync(Guid studentId, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CredentialsSentAt, at));
        Assert.Equal(1, rows);
    }

    /// <summary>@BR-f08-dashboard-tien-do-017: dời dòng "→ Tạm dừng" mới nhất của lịch sử coaching về <paramref name="at"/>.</summary>
    public async Task PausedFromAsync(Guid studentId, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [StudentCoachingStatusChanges] SET [At] = {at} WHERE [Id] = (SELECT TOP 1 [Id] FROM [StudentCoachingStatusChanges] WHERE [StudentId] = {studentId} AND [ToStatus] = 'Paused' ORDER BY [At] DESC)");
        Assert.Equal(1, rows);
    }

    public async Task CheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset? at = null)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CheckIns.Add(CheckIn.Record(studentId, date, values, at ?? Vn(date)));
        await db.SaveChangesAsync();
    }

    /// <summary>@BR-f08-dashboard-tien-do-016: học viên sửa check-in của <paramref name="date"/> lúc <paramref name="at"/>.</summary>
    public async Task CorrectCheckInAsync(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var checkIn = await db.CheckIns.SingleAsync(c => c.StudentId == studentId && c.Date == date);
        checkIn.Correct(values, at);
        await db.SaveChangesAsync();
    }

    public async Task<int> CheckInCountAsync(Guid studentId, DateOnly date)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.CheckIns.CountAsync(c => c.StudentId == studentId && c.Date == date);
    }

    /// <summary>Mọi check-in của học viên (ngày, cân nặng) theo ngày — bước Then tự tính kỳ vọng từ DB.</summary>
    public async Task<IReadOnlyList<(DateOnly Date, decimal? WeightKg)>> WeightsAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.CheckIns.AsNoTracking().Where(c => c.StudentId == studentId).OrderBy(c => c.Date)
            .Select(c => new { c.Date, c.WeightKg }).ToListAsync();
        return rows.Select(r => (r.Date, r.WeightKg)).ToList();
    }

    public async Task LogAsync(Guid studentId, Guid phaseId, DateOnly date, string session, SessionLogStatus status,
        IReadOnlyList<SetEntry>? sets = null, DateTimeOffset? at = null)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, date, session, status, sets ?? [], at ?? Vn(date, 19)));
        await db.SaveChangesAsync();
    }

    public async Task<Guid> ReviewAsync(Guid studentId, Guid phaseId, int week, DateTimeOffset submittedAt)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var review = WeeklyReview.SubmitLegacy(studentId, phaseId, week, submittedAt);
        db.WeeklyReviews.Add(review);
        await db.SaveChangesAsync();
        return review.Id;
    }

    /// <summary>Đổi trạng thái review F08 bằng LegacyTransition (bỏ qua invariant F09, chỉ dùng cho dữ liệu dashboard).</summary>
    public async Task ChangeReviewAsync(Guid reviewId, Action<WeeklyReview> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(await db.WeeklyReviews.SingleAsync(r => r.Id == reviewId));
        await db.SaveChangesAsync();
    }

    public async Task MoveAsync(Guid phaseId, DateOnly from, DateOnly to)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionMoves.Add(SessionMove.Create(phaseId, from, to));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Phiên bản hiệu lực <paramref name="effectiveDate"/> của phase Đang chạy (dựng bằng PhaseStateSeeder — chưa có phiên bản): gọi
    /// Phase.CreateVersion với "hôm nay" = ngày hiệu lực → lần đầu sinh Bản 1 (nội dung hiện tại, hiệu lực ngày bắt đầu — OQ-T3 của F06b) rồi Bản mới
    /// áp dụng ngay. Không ghi lịch sử phase.
    /// </summary>
    public async Task VersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        phase.CreateVersion(change(phase.CaptureContent()), effectiveDate, "Kịch bản F08", effectiveDate, Guid.NewGuid(), Vn(effectiveDate, 0));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>@BR-f08-dashboard-tien-do-028: một dòng lịch sử phase (AuditLogs) — actor null = Hệ thống.</summary>
    public async Task PhaseAuditAsync(Guid phaseId, string action, PhaseTransition transition, DateTimeOffset at, Guid? actorUserId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AuditLogs.Add(new AuditLogEntry
        {
            OccurredAt = at,
            ActorUserId = actorUserId,
            Action = action,
            EntityType = PhaseAudit.EntityType,
            EntityId = phaseId.ToString(),
            Details = PhaseAudit.Details(transition),
        });
        await db.SaveChangesAsync();
    }
}
