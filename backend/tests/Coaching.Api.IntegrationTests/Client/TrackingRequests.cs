using Coaching.Application.Abstractions;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F12: URL API nhật ký / check-in của học viên + dựng nhật ký hôm nay trực tiếp qua Domain + repository.</summary>
internal static class TrackingRequests
{
    public static string SessionLogUrl(DateOnly date) => $"/api/client/me/session-logs/{date:yyyy-MM-dd}";

    public static string SetUrl(DateOnly date, int slot, int number) => $"{SessionLogUrl(date)}/exercises/{slot}/sets/{number}";

    public static string ExerciseUrl(DateOnly date, int slot) => $"{SessionLogUrl(date)}/exercises/{slot}";

    public static string StatusUrl(DateOnly date) => $"{SessionLogUrl(date)}/status";

    public static string CheckInUrl(DateOnly date) => $"/api/client/me/check-ins/{date:yyyy-MM-dd}";

    /// <summary>Nhật ký Lưu dở của buổi hôm nay (bài 1, set 1) của <paramref name="studentId"/> trong phase Đang chạy <paramref name="phaseId"/>.</summary>
    public static async Task StartTodayLogAsync(ApiFactory factory, Guid studentId, Guid phaseId, decimal kg, int reps)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        var clock = sp.GetRequiredService<IClock>();
        var today = clock.Today;
        var session = StudentSchedule.Of(phase, [], today).SessionsOn(today).First();
        var log = SessionLog.Start(studentId, phaseId, today, session.Origin, session.Content, clock.UtcNow);
        log.RecordSet(1, 1, kg, reps, clock.UtcNow);
        sp.GetRequiredService<ISessionLogRepository>().Add(log);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }
}
