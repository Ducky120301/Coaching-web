using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F12 Task 6 — nhật ký buổi tập phía học viên: dựng nội dung buổi, xem nhật ký theo ngày, trạng thái "Chưa ghi", cô lập ghi chú nội bộ
/// (@BR-f12-nhat-ky-checkin-017, NFR-f12-nhat-ky-checkin-002). @ADR-f12-nhat-ky-checkin-004.
/// </summary>
[Binding]
public sealed class SessionLogSteps(AcceptanceContext ctx, MyPlanApi myPlan, MyTrackingApi tracking, PhaseApi phases, PhaseSessionApi sessionApi,
    PlanExerciseApi planExercises, PhaseStateSeeder seeder)
{
    private const string Q = @"""([^""]*)""";

    /// <summary>Bài thứ 2…5 của buổi dựng ở Background (sau bài đầu do scenario nêu).</summary>
    private static readonly string[] MoreExercises =
        ["Machine shoulder press", "Cable lateral raise", "Pec deck", "Overhead cable triceps extension"];

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    /// <summary>"Chưa ghi" / "Lưu dở" / "Hoàn thành" / "Bỏ buổi" ↔ mã trạng thái API.</summary>
    internal static string StatusCode(string text) => text switch
    {
        "Chưa ghi" => "NotStarted",
        "Lưu dở" => "Draft",
        "Hoàn thành" => "Completed",
        "Bỏ buổi" => "Skipped",
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, "Trạng thái buổi không có trong living doc."),
    };

    // ---------- Given: nội dung buổi ----------

    /// <summary>
    /// Sửa nội dung buổi của phase đã dựng cho "học viên đó": đưa phase về Nháp (ghi DB, như OriginalMenuAndRevisionAsync), lưu buổi qua API coach ở ngày
    /// an toàn rồi trả về Đang chạy đúng ngày bắt đầu cũ — không tạo phiên bản.
    /// </summary>
    [Given("^buổi " + Q + @" của phase đó có (\d+) bài, bài đầu là " + Q + @" (\d+) set (\d+)–(\d+) reps$")]
    public async Task SessionHasExercises(string session, int count, string first, int sets, int repsFrom, int repsTo)
    {
        Assert.InRange(count, 1, MoreExercises.Length + 1);
        var phaseId = phases.IdOf(phases.Phase);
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

        var rows = new List<SessionExerciseDraft>
        {
            PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(first), sets, $"{repsFrom}-{repsTo}"),
        };
        foreach (var name in MoreExercises.Take(count - 1))
            rows.Add(PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(name)));

        var detail = await sessionApi.GetAsync(phaseId);
        var drafts = PlanExerciseApi.Drafts(detail, s => s.Name == session ? rows : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep));
        var response = await sessionApi.TrySaveAsync(detail, drafts);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        await seeder.RunningAsync(phaseId, start);
    }

    // @NFR-f12-nhat-ky-checkin-002: phiên bản 2 (hiệu lực sau hôm nay) có lý do sửa + người sửa — học viên không bao giờ thấy
    [Given("^phase " + Q + " có Bản 2 với lý do sửa " + Q + "$")]
    public Task SecondVersionWithReason(string phase, string reason) =>
        myPlan.CreateVersionAsync(phases.IdOf(phase), myPlan.Today.AddDays(7), content => content with { Goal = "Mục tiêu bản 2" }, reason);

    // ---------- When ----------

    // @ADR-f12-nhat-ky-checkin-004
    [When("^học viên xem nhật ký buổi " + Q + " ngày " + Q + "$")]
    public async Task ViewLog(string session, string date)
    {
        var log = await tracking.SessionLogAsync(Date(date));
        Assert.Equal(session, log.SessionName);
    }

    // ---------- Then ----------

    // @BR-f12-nhat-ky-checkin-017: buổi dự kiến chưa có nhật ký ở trạng thái Chưa ghi
    [Then("^buổi " + Q + " ngày " + Q + " ở trạng thái " + Q + "$")]
    public async Task SessionIsInStatus(string session, string date, string status)
    {
        var log = tracking.LastLog ?? await tracking.SessionLogAsync(Date(date));
        Assert.Equal((Date(date), session, StatusCode(status)), (log.Date, log.SessionName, log.Status));
    }

    // NFR-f12-nhat-ky-checkin-002 @ADR-f12-nhat-ky-checkin-008: mọi body học viên nhận — so trên chuỗi đã giải mã
    [Then("^dữ liệu học viên nhận không chứa " + Q + ", " + Q + " hay người sửa phiên bản$")]
    public void NoInternalNotes(string first, string second)
    {
        var strings = myPlan.Received.SelectMany(MyPlanApi.Strings).ToList();
        Assert.Contains(phases.Phase, strings); // đối chứng: đã nhận nội dung phase
        foreach (var hidden in new[] { first, second, AcceptanceContext.AdminName })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "reason", "createdBy", "createdByUserId", "updatedBy", "nextPhaseNote", "internalNote" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }
}
