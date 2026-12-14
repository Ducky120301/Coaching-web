using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Sửa nội dung phase Đang chạy cho kịch bản (F12 nhật ký, F09 số liệu tuần của review) — phase của Background chỉ có một bài mỗi buổi ("Bench press"); bài nêu trong câu step
/// (Incline dumbbell press, Lat pulldown…) hoặc số bài của buổi (3 trong 5 bài) được thêm vào cuối buổi. Sửa như SessionLogSteps: đưa phase về Nháp
/// (ghi DB), lưu buổi qua API coach ở ngày an toàn, trả về Đang chạy đúng ngày bắt đầu cũ — không tạo phiên bản.
/// </summary>
public sealed class RunningPhaseSetup(AcceptanceContext ctx, PhaseApi phases, PhaseSessionApi sessionApi, PlanExerciseApi planExercises,
    PhaseStateSeeder seeder)
{
    /// <summary>Bài lấp buổi (như SessionLogSteps.MoreExercises) khi câu step nêu số bài của buổi.</summary>
    private static readonly string[] Fillers =
        ["Machine shoulder press", "Cable lateral raise", "Pec deck", "Overhead cable triceps extension", "Leg extension", "Seated cable row"];

    /// <summary>Thêm <paramref name="exercise"/> vào cuối buổi <paramref name="session"/> nếu buổi chưa có (buổi null = buổi đầu của phase).</summary>
    public async Task AddExerciseAsync(string? session, string exercise)
    {
        var detail = await sessionApi.GetAsync(PhaseId);
        var name = session ?? PhaseSessionApi.Ordered(detail).First().Name;
        if (PlanExerciseApi.Rows(detail, name).Any(r => r.Name == exercise))
            return;
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await EditAsync(d => PlanExerciseApi.Drafts(d, s => s.Name != name
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep)
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(exerciseId))));
    }

    /// <summary>Buổi <paramref name="session"/> có đúng <paramref name="count"/> bài (thêm bài lấp vào cuối; buổi đã đủ thì giữ).</summary>
    public async Task FillSessionAsync(string session, int count)
    {
        var detail = await sessionApi.GetAsync(PhaseId);
        var rows = PlanExerciseApi.Rows(detail, session);
        if (rows.Count >= count)
        {
            Assert.Equal(count, rows.Count);
            return;
        }
        var extra = new List<SessionExerciseDraft>();
        foreach (var name in Fillers.Where(f => rows.All(r => r.Name != f)).Take(count - rows.Count))
            extra.Add(PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(name)));
        Assert.Equal(count - rows.Count, extra.Count);
        await EditAsync(d => PlanExerciseApi.Drafts(d, s => s.Name != session
            ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep)
            : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Concat(extra)));
    }

    /// <summary>Phase không theo dõi chỉ số check-in hằng ngày nào — chỉ còn vòng eo (hằng tuần). Ghi DB (phase dựng bằng DB chưa có phiên bản).</summary>
    public async Task WeeklyMetricsOnlyAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CheckInMetrics, CheckInMetric.Waist));
        Assert.Equal(1, rows);
    }

    private Guid PhaseId => phases.IdOf(phases.Phase);

    /// <summary>
    /// Chỉ tiêu của nội dung phase (phase dựng bằng DB chưa có phiên bản → nội dung này hiệu lực mọi ngày của phase, gồm ngày nêu trong câu step).
    /// Lưu qua API coach như buổi — không tạo phiên bản, nên một phiên bản sau đó vẫn hiệu lực được từ hôm nay.
    /// </summary>
    public Task SetTargetsAsync(Func<TargetsCommand?, TargetsCommand> change) =>
        EditPhaseAsync(async () =>
        {
            var response = await phases.TrySaveAsync(phases.Phase, c => c with { Targets = change(c.Targets) });
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        });

    private Task EditAsync(Func<PhaseDetailDto, IReadOnlyList<SessionDraft>> drafts) => EditSessionsAsync(d => Task.FromResult(drafts(d)));

    /// <summary>
    /// Đưa phase hiện tại (Đang chạy) về Nháp (ghi DB), lưu lại các buổi do <paramref name="drafts"/> dựng qua API coach ở ngày an toàn rồi trả về Đang
    /// chạy đúng ngày bắt đầu cũ — không tạo phiên bản. Dùng chung cho F12 (SessionLogSteps) và F09.
    /// </summary>
    public Task EditSessionsAsync(Func<PhaseDetailDto, Task<IReadOnlyList<SessionDraft>>> drafts) =>
        EditPhaseAsync(async () =>
        {
            var detail = await sessionApi.GetAsync(PhaseId);
            var response = await sessionApi.TrySaveAsync(detail, await drafts(detail));
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        });

    private async Task EditPhaseAsync(Func<Task> save)
    {
        var phaseId = PhaseId;
        DateOnly start;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Phases.Where(p => p.Id == phaseId).Select(p => new { p.StartDate, p.Status }).SingleAsync();
            Assert.Equal(PhaseStatus.Running, row.Status);
            start = row.StartDate;
            await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft));
        }
        await seeder.SetStartAsync(phaseId, PhaseLifecycleApi.SafeStart);
        await save();
        await seeder.RunningAsync(phaseId, start);
    }
}
