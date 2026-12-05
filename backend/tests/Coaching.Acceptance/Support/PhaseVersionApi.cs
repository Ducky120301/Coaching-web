using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06b: dựng phase có phiên bản và đọc phiên bản qua API bằng phiên coach. Đọc (List/Version/Detail/ContentOn) KHÔNG ghi ctx.LastResponse; lệnh
/// Try… (Task 3, 4) ghi. Phase Đang chạy được phát hành thật (Bản 1 — BR-f06b-phien-ban-giao-an-021).
/// </summary>
public sealed class PhaseVersionApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PlanExerciseApi planExercises, PhaseStateSeeder seeder)
{
    /// <summary>NFR-f06b-phien-ban-giao-an-001: ngày giờ VN của đồng hồ scenario.</summary>
    public DateOnly Today => lifecycle.Today;

    /// <summary>Phase Nháp 1 buổi/tuần ("Push", thứ của ngày bắt đầu) có một bài <paramref name="exercise"/> <paramref name="sets"/> set; ngày bắt đầu đặt bằng DB.</summary>
    public async Task<Guid> CreateDraftWithExerciseAsync(string student, string phase, DateOnly start, int weeks, string exercise, int sets)
    {
        await students.EnsureAsync(student);
        phases.CurrentStudent = student;
        await phases.CreateOkAsync(student,
            new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, 1, PhaseLifecycleApi.Goal, null));
        lifecycle.Owners[phase] = student;
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        await lifecycle.SaveSessionsAsync(phase,
            [PhaseSessionApi.NewSession("Push", PhaseSession.WeekdayOf(start), exercises: [PlanExerciseApi.NewRow(exerciseId, sets)])]);
        await seeder.SetStartAsync(phases.IdOf(phase), start);
        return phases.IdOf(phase);
    }

    /// <summary>
    /// Phase Đang chạy từ <paramref name="start"/> có Bản 1 (phát hành thật). Học viên đã kết thúc coaching: tạm cho coaching lại để dựng (F05/F06a chặn
    /// tạo / phát hành) rồi trả về Đã kết thúc.
    /// </summary>
    public async Task<Guid> CreateRunningAsync(string student, string phase, DateOnly start, int weeks, string exercise, int sets)
    {
        await students.EnsureAsync(student);
        var ended = (await students.GetAsync(student)).CoachingStatus == "Ended";
        if (ended)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Active", "Dựng kịch bản")).StatusCode);
        var id = await CreateDraftWithExerciseAsync(student, phase, start, weeks, exercise, sets);
        Assert.Equal("Running", (await lifecycle.PublishOkAsync(phase)).Status);
        if (ended)
            Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Ended", "Dựng kịch bản")).StatusCode);
        return id;
    }

    /// <summary>Phase Đã lên lịch (4 tuần) có một bài <paramref name="exercise"/> <paramref name="sets"/> set — đặt trạng thái bằng DB (không qua API).</summary>
    public async Task<Guid> CreateScheduledAsync(string student, string phase, DateOnly start, string exercise, int sets)
    {
        var id = await CreateDraftWithExerciseAsync(student, phase, start, 4, exercise, sets);
        await seeder.ScheduledAsync(id, start);
        return id;
    }

    public Task<IReadOnlyList<PhaseVersionDto>> ListAsync(string phase) => ListAsync(phases.IdOf(phase));

    public async Task<IReadOnlyList<PhaseVersionDto>> ListAsync(Guid phaseId) =>
        (await GetOkAsync<List<PhaseVersionDto>>($"{PhaseApi.Url}/{phaseId}/versions"))!;

    public async Task<PhaseVersionDto> VersionAsync(string phase, int number) =>
        Assert.Single(await ListAsync(phase), v => v.Number == number);

    public async Task<PhaseVersionDetailDto> DetailAsync(string phase, int number)
    {
        var version = await VersionAsync(phase, number);
        return (await GetOkAsync<PhaseVersionDetailDto>($"{PhaseApi.Url}/{phases.IdOf(phase)}/versions/{version.Id}"))!;
    }

    public async Task<PhaseContentOnDto> ContentOnAsync(string phase, DateOnly date) =>
        (await GetOkAsync<PhaseContentOnDto>(
            $"{PhaseApi.Url}/{phases.IdOf(phase)}/content?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"))!;

    /// <summary>Buổi hiện có (giữ Id) với mọi dòng bài <paramref name="exercise"/> đổi thành <paramref name="sets"/> set.</summary>
    public static List<SessionDraft> SessionsWithSets(PhaseDetailDto phase, string exercise, int sets) =>
        PlanExerciseApi.Drafts(phase, s => PlanExerciseApi.Ordered(s)
                .Select(r => r.Name == exercise ? PlanExerciseApi.Keep(r) with { Sets = sets } : PlanExerciseApi.Keep(r)))
            .ToList();

    /// <summary>Dòng bài duy nhất tên <paramref name="exercise"/>.</summary>
    public static SessionExerciseDto Row(PhaseDetailDto phase, string exercise) =>
        Assert.Single(phase.Sessions.SelectMany(s => s.Exercises), e => e.Name == exercise);

    private async Task<T?> GetOkAsync<T>(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<T>();
    }
}
