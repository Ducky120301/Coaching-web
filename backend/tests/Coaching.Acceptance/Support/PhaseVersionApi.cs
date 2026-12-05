using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06b: dựng phase có phiên bản và đọc phiên bản qua API bằng phiên coach. Đọc (List/Version/Detail/ContentOn) KHÔNG ghi ctx.LastResponse; lệnh
/// Try… (Task 3, 4) ghi. Phase Đang chạy được phát hành thật (Bản 1 — BR-f06b-phien-ban-giao-an-021).
/// </summary>
public sealed class PhaseVersionApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PlanExerciseApi planExercises, PhaseStateSeeder seeder, MenuApi menus)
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

    /// <summary>Số phiên bản ngay trước lệnh Try… gần nhất (Then "không thêm phiên bản nào").</summary>
    public int CountBefore { get; private set; }

    /// <summary>Số dòng lịch sử phase ngay trước lệnh Try… gần nhất (Task 4: "lịch sử … không thêm dòng nào").</summary>
    public int HistoryBefore { get; private set; }

    /// <summary>Phase của lệnh phiên bản gần nhất (Then "tóm tắt thay đổi của Bản …" không nêu tên phase).</summary>
    public string? LastPhase { get; private set; }

    /// <summary>
    /// POST …/versions { version, effectiveDate, reason, content } — nội dung dựng từ bản đang áp dụng (GET phase) bằng <paramref name="content"/>.
    /// Ghi ctx.LastResponse. <paramref name="accessToken"/> null = phiên coach.
    /// </summary>
    public async Task<HttpResponseMessage> TryCreateAsync(string phase, Func<PhaseDetailDto, Task<SavePhaseCommand>> content,
        DateOnly effectiveDate, string? reason, string? accessToken = null)
    {
        var current = await phases.GetAsync(phase);
        CountBefore = (await ListAsync(phase)).Count;
        HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;
        LastPhase = phase;
        var body = new PhaseVersionCommand(current.Version, effectiveDate, reason, await content(current));
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions", body,
            accessToken ?? students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }
    /// <summary>Mã HTTP của lần tạo đồng thời gần nhất (NFR-f06b-phien-ban-giao-an-002).</summary>
    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses { get; private set; } = [];

    /// <summary>
    /// PUT …/versions/{id} — nội dung dựng từ bản chụp của Bản <paramref name="number"/> (như editor nạp bản chờ); ngày hiệu lực / lý do mặc định giữ
    /// như cũ. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> TryUpdateAsync(string phase, int number, Func<PhaseDetailDto, SavePhaseCommand> change,
        DateOnly? effectiveDate = null)
    {
        var current = await phases.GetAsync(phase);
        var target = await VersionAsync(phase, number);
        var detail = await DetailAsync(phase, number);
        LastPhase = phase;
        var body = new PhaseVersionCommand(current.Version, effectiveDate ?? target.EffectiveDate, target.Reason, change(detail.Phase));
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{current.Id}/versions/{target.Id}", body, students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }

    /// <summary>POST …/versions/{id}/cancel { version }. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TryCancelAsync(string phase, int number)
    {
        var current = await phases.GetAsync(phase);
        var target = await VersionAsync(phase, number);
        HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;
        LastPhase = phase;
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions/{target.Id}/cancel",
            new CancelPhaseVersionCommand(current.Version), students.AdminToken);
        await response.Content.LoadIntoBufferAsync();
        return response;
    }

    /// <summary>NFR-f06b-phien-ban-giao-an-002: tạo song song (cùng version đọc trước) với các ngày hiệu lực khác nhau.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> CreateConcurrentlyAsync(string phase, string exercise, int sets,
        params DateOnly[] effectiveDates)
    {
        var current = await phases.GetAsync(phase);
        var content = await WithSetsAsync(current, exercise, sets);
        var statuses = await Task.WhenAll(effectiveDates.Select(async date =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/versions")
            {
                Content = JsonContent.Create(new PhaseVersionCommand(current.Version, date, "chỉnh đồng thời", content)),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
        ConcurrentStatuses = statuses;
        return statuses;
    }

    public static SavePhaseCommand WithSets(PhaseDetailDto content, string exercise, int sets) =>
        PhaseApi.ToCommand(content) with { Sessions = SessionsWithSets(content, exercise, sets) };


    /// <summary>
    /// Given "phase … có Bản N hiệu lực D": tạo qua API; D trước hôm nay → tua lùi đồng hồ về 00:00 giờ VN ngày D (dựng lại host), tạo, rồi tua
    /// tiến về thời điểm cũ. Assert 201 và đúng số bản.
    /// </summary>
    public async Task GivenVersionAsync(string phase, int number, DateOnly effectiveDate, Func<PhaseDetailDto, Task<SavePhaseCommand>> content)
    {
        var resume = ctx.Clock.GetUtcNow();
        var rewind = effectiveDate < Today;
        if (rewind)
            await students.MoveClockToAsync(new DateTimeOffset(effectiveDate.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
        var response = await TryCreateAsync(phase, content, effectiveDate, $"Dựng Bản {number}");
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        if (rewind)
            await students.MoveClockToAsync(resume);
        Assert.Contains(await ListAsync(phase), v => v.Number == number && v.EffectiveDate == effectiveDate);
    }

    /// <summary>
    /// BR-f06b-phien-ban-giao-an-025 ví dụ 2: phase Kết thúc hôm nay có Bản 1 → 3 đều đã áp dụng (Bản 3 = <paramref name="finalSets"/> set). Dựng thật
    /// qua API bằng tua lùi đồng hồ: phát hành ngày bắt đầu (hôm nay − 21), Bản 2 / Bản 3 hiệu lực ngày kế tiếp (áp dụng ngay), về hôm nay rồi kết thúc.
    /// </summary>
    public async Task CreateEndedWithThreeVersionsAsync(string student, string phase, string exercise, int finalSets)
    {
        var resume = ctx.Clock.GetUtcNow();
        var start = Today.AddDays(-21);
        await students.MoveClockToAsync(new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
        await CreateRunningAsync(student, phase, start, 4, exercise, finalSets - 2);
        for (var number = 2; number <= 3; number++)
        {
            var day = start.AddDays(number - 1);
            var sets = finalSets - 3 + number;
            await students.MoveClockToAsync(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), StepText.VietnamOffset));
            var response = await TryCreateAsync(phase, current => WithSetsAsync(current, exercise, sets), day, $"Dựng Bản {number}");
            Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        }
        await students.MoveClockToAsync(resume);
        var ended = await lifecycle.TryEndAsync(phase, null);
        Assert.True(ended.StatusCode == HttpStatusCode.OK, await ended.Content.ReadAsStringAsync());
        Assert.Equal(new[] { 3, 2, 1 }, (await ListAsync(phase)).Select(v => v.Number));
    }

    /// <summary>Đổi mọi dòng <paramref name="exercise"/> thành <paramref name="sets"/> set; phase chưa có bài đó → thêm một dòng vào buổi đầu.</summary>
    public async Task<SavePhaseCommand> WithSetsAsync(PhaseDetailDto current, string exercise, int sets)
    {
        var drafts = SessionsWithSets(current, exercise, sets);
        if (!current.Sessions.SelectMany(s => s.Exercises).Any(e => e.Name == exercise))
        {
            var row = PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise), sets);
            if (drafts.Count == 0)
                drafts.Add(PhaseSessionApi.NewSession("Push", 0, exercises: [row]));
            else
                drafts[0] = drafts[0] with { Exercises = [.. drafts[0].Exercises, row] };
        }
        return PhaseApi.ToCommand(current) with { Sessions = drafts };
    }

    /// <summary>"thực đơn ngày tập thêm món "Ức gà 150 g"": thêm bữa "Bữa trưa" có món đó (thực đơn dùng chung mọi ngày — F05b).</summary>
    public async Task<SavePhaseCommand> WithMealItemAsync(PhaseDetailDto current, string item)
    {
        var (food, quantity) = ParseMealItem(item);
        var foodId = await menus.EnsureFoodAsync(food, "gram");
        var meals = MenuApi.ToCommands(current.Menu).ToList();
        meals.Add(MenuApi.NewMeal("Bữa trưa", "12:00", "13:00", MenuApi.NewItem(foodId, quantity)));
        return PhaseApi.ToCommand(current) with { Meals = meals };
    }

    /// <summary>"10.000" bước mỗi ngày → chỉ tiêu bước Exact (giữ các chỉ tiêu khác).</summary>
    public static SavePhaseCommand WithSteps(PhaseDetailDto current, decimal steps) =>
        PhaseApi.ToCommand(current) with
        {
            Targets = new TargetsCommand(new TargetCommand("Exact", steps, null), Target(current.Targets.Sleep), Target(current.Targets.Water),
                Target(current.Targets.Salt), current.Targets.Weight),
        };

    public static decimal ParseSteps(string text) => decimal.Parse(text.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    public static (string Food, decimal Quantity) ParseMealItem(string item)
    {
        var match = Regex.Match(item, @"^(.+) (\d+) g$");
        Assert.True(match.Success, $"Không đọc được món \"{item}\" (dạng \"Tên 150 g\").");
        return (match.Groups[1].Value, decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    private static TargetCommand? Target(TargetDto? target) => target is null ? null : new TargetCommand(target.Kind, target.From, target.To);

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
