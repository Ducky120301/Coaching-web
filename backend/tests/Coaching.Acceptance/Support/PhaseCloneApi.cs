using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Nhân bản phase qua POST /api/admin/students/{studentId}/phases/clone (F05c). Nguồn tra theo TÊN phase; bản nhân bản tra theo
/// học viên đích (<see cref="Clones"/>) — KHÔNG ghi vào <see cref="PhaseApi.Ids"/> vì nguồn và bản có thể cùng tên, cùng học viên
/// (BR-f05c-nhan-ban-phase-008/014). Chỉ lần POST nhân bản (và PUT bản nhân bản) ghi ctx.LastResponse; đọc thì không.
/// </summary>
public sealed class PhaseCloneApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    /// <summary>Thứ Ba 08/12/2026 — ngày bắt đầu cho Given "coach đã nhân bản phase đó cho học viên …".</summary>
    public static readonly DateOnly DefaultStart = new(2026, 12, 8);

    /// <summary>Học viên đích → Id bản nhân bản gần nhất.</summary>
    public Dictionary<string, Guid> Clones { get; } = new();

    /// <summary>Học viên đích → số phase ngay trước lần nhân bản gần nhất (BR-f05c-nhan-ban-phase-006/010 "không có thêm phase nào").</summary>
    public Dictionary<string, int> CountsBefore { get; } = new();

    /// <summary>@ADR-f05c-nhan-ban-phase-005: kết quả lần tìm gần nhất của scenario.</summary>
    public IReadOnlyList<PhaseSearchItemDto> LastSearch { get; private set; } = [];

    /// <summary>Hôm qua theo giờ Việt Nam của đồng hồ scenario — như PhaseSteps (BR-f05c-nhan-ban-phase-010).</summary>
    public DateOnly Yesterday => StepText.VietnamDate(ctx.Clock.GetUtcNow()).AddDays(-1);

    /// <summary>
    /// Id phase nguồn theo tên: <see cref="PhaseApi.Ids"/> trước; phase dựng bằng step F05a/F05b khác (PhaseSessionApi,
    /// PlanExerciseApi, MenuApi…) không có ở đó → tìm trong mọi phase của các học viên scenario, trừ bản nhân bản — đúng một phase.
    /// </summary>
    public async Task<Guid> SourceIdAsync(string sourcePhase)
    {
        if (phases.Ids.TryGetValue(sourcePhase, out var id))
            return id;
        var found = new List<Guid>();
        foreach (var student in students.Ids.Keys)
            found.AddRange((await phases.ListAsync(student))
                .Where(p => p.Name == sourcePhase && !Clones.ContainsValue(p.Id))
                .Select(p => p.Id));
        return Assert.Single(found);
    }

    /// <summary>"phase đó": <see cref="PhaseApi.CurrentPhase"/>, không có thì phase duy nhất không phải bản nhân bản của scenario.</summary>
    public async Task<string> ThatSourceAsync()
    {
        if (phases.CurrentPhase is { } name)
            return name;
        var names = new List<string>();
        foreach (var student in students.Ids.Keys)
            names.AddRange((await phases.ListAsync(student)).Where(p => !Clones.ContainsValue(p.Id)).Select(p => p.Name));
        return Assert.Single(names);
    }

    // @BR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-004: đọc — không ghi ctx.LastResponse (như mọi lần đọc của lớp này)
    public async Task<IReadOnlyList<PhaseSearchItemDto>> SearchAsync(string q)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/phases?q={Uri.EscapeDataString(q)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        LastSearch = (await response.Content.ReadFromJsonAsync<List<PhaseSearchItemDto>>())!;
        return LastSearch;
    }

    // @ADR-f05c-nhan-ban-phase-003: POST sau cùng để ctx.LastResponse là kết quả nhân bản
    public async Task<HttpResponseMessage> TryCloneAsync(string sourcePhase, string targetStudent, DateOnly? startDate)
    {
        var sourceId = await SourceIdAsync(sourcePhase);
        var targetId = await students.EnsureAsync(targetStudent);
        CountsBefore[targetStudent] = (await phases.ListAsync(targetStudent)).Count;
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{targetId}/phases/clone",
            new ClonePhaseCommand(sourceId, startDate), students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        if (response.StatusCode == HttpStatusCode.Created)
            Clones[targetStudent] = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!.Id;
        return response;
    }

    public async Task<PhaseDetailDto> CloneOkAsync(string sourcePhase, string targetStudent, DateOnly? startDate = null)
    {
        var response = await TryCloneAsync(sourcePhase, targetStudent, startDate ?? DefaultStart);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await CloneOfAsync(targetStudent);
    }

    /// <summary>Bản nhân bản gần nhất của <paramref name="targetStudent"/>, bản mới nhất trong DB.</summary>
    public async Task<PhaseDetailDto> CloneOfAsync(string targetStudent)
    {
        if (!Clones.TryGetValue(targetStudent, out var id))
            throw new InvalidOperationException($"Scenario chưa nhân bản phase nào cho học viên \"{targetStudent}\".");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{PhaseApi.Url}/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>PUT bản nhân bản của <paramref name="targetStudent"/> từ bản mới nhất, áp <paramref name="change"/>. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TrySaveCloneAsync(string targetStudent, Func<SavePhaseCommand, SavePhaseCommand> change)
    {
        var current = await CloneOfAsync(targetStudent);
        return await ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{current.Id}", change(PhaseApi.ToCommand(current)),
            students.AdminToken);
    }

    /// <summary>Buổi <paramref name="sessionName"/> trong bản nhân bản gần nhất của <paramref name="targetStudent"/>.</summary>
    public async Task<PhaseSessionDto> CloneSessionAsync(string targetStudent, string sessionName) =>
        Assert.Single((await CloneOfAsync(targetStudent)).Sessions, s => s.Name == sessionName);

    /// <summary>@BR-f05c-nhan-ban-phase-020: bữa theo tên trong bản nhân bản gần nhất của <paramref name="targetStudent"/> (không ghi ctx.LastResponse).</summary>
    public async Task<MealDto> CloneMealAsync(string targetStudent, string mealName) =>
        (await CloneOfAsync(targetStudent)).Menu.Meals.Single(m => m.Name == mealName);

    /// <summary>
    /// DELETE phase nguồn <paramref name="sourcePhase"/> (Nháp), Assert 204. Ghi ctx.LastResponse. Id cũ vẫn ở PhaseApi.Ids (GET → 404).
    /// </summary>
    public async Task DeleteSourceAsync(string sourcePhase)
    {
        var id = await SourceIdAsync(sourcePhase);
        var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PhaseApi.Url}/{id}", null, students.AdminToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>DELETE mọi bản nhân bản của scenario (Nháp), Assert 204.</summary>
    public async Task DeleteClonesAsync()
    {
        foreach (var id in Clones.Values.Distinct().ToList())
        {
            var response = await ctx.SendJsonAsync(HttpMethod.Delete, $"{PhaseApi.Url}/{id}", null, students.AdminToken);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }
}
