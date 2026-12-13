using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11: học viên đăng nhập + phase Đang chạy của chính học viên đó, gọi lệnh dời (Task 6) và đọc bảng SessionMoves.</summary>
internal static class SessionMoveRequests
{
    public static string Url(Guid phaseId) => $"/api/client/me/phases/{phaseId}/session-moves";

    /// <summary>Học viên Đã kích hoạt (coach admin) đăng nhập web học viên; trả client mang token học viên và Id hồ sơ Student.</summary>
    public static async Task<(HttpClient Client, Guid StudentId)> StudentAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        Guid studentId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mail = Email.Create(email);
            studentId = await db.Students.Where(s => s.Email == mail).Select(s => s.Id).SingleAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (client, studentId);
    }

    /// <summary>
    /// Phase "Phase 1" Đang chạy từ <paramref name="start"/> (4 tuần, không phiên bản): "Push" vào thứ của <paramref name="start"/>, "Pull" vào thứ của
    /// ngày hôm sau, còn lại nghỉ — mỗi buổi 1 bài mới trong thư viện. Trạng thái đặt thẳng DB.
    /// </summary>
    public static async Task<PhaseDetailDto> RunningAsync(ApiFactory factory, HttpClient admin, Guid studentId, DateOnly start)
    {
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", start, 4, 2));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Chest press"));
        await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Push", null, null, null, null, PhaseSession.WeekdayOf(start), [SessionExerciseRequests.Row(exercise.Id)]),
            new SessionDraft(null, "Pull", null, null, null, null, PhaseSession.WeekdayOf(start.AddDays(1)), [SessionExerciseRequests.Row(exercise.Id)]),
        ]);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        return await PhaseRequests.GetAsync(admin, draft.Id);
    }

    public static Task<HttpResponseMessage> MoveAsync(HttpClient client, Guid phaseId, DateOnly from, DateOnly to) =>
        client.PostAsJsonAsync(Url(phaseId), new { from, to });

    /// <summary>Các lần dời đang lưu của phase (ngày gốc, ngày mới), theo ngày gốc.</summary>
    public static async Task<List<(DateOnly From, DateOnly To)>> MovesAsync(ApiFactory factory, Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.SessionMoves.AsNoTracking().Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate)
            .Select(m => new { m.FromDate, m.ToDate }).ToListAsync();
        return rows.Select(r => (r.FromDate, r.ToDate)).ToList();
    }

    /// <summary>Ghi thẳng một lần dời (tiền đề có lần dời đã qua).</summary>
    public static async Task SeedMoveAsync(ApiFactory factory, Guid phaseId, DateOnly from, DateOnly to)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionMoves.Add(SessionMove.Create(phaseId, from, to));
        await db.SaveChangesAsync();
    }

    /// <summary>Nhật ký Hoàn thành ngày <paramref name="date"/> (F12 chưa có lệnh ghi — dựng thẳng DB).</summary>
    public static async Task LogAsync(ApiFactory factory, Guid studentId, Guid phaseId, DateOnly date)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.SessionLogs.Add(SessionLog.Record(studentId, phaseId, date, "Push", SessionLogStatus.Completed, [], DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }
}
