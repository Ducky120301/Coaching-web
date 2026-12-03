using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Chỉ tiêu hoạt động và chỉ số check-in của phase — F05b Task 6. "phase đó" = <see cref="PhaseApi.Phase"/>; mọi lần lưu đi qua
/// <see cref="PhaseApi.TrySaveAsync"/> (ghi ctx.LastResponse) nên câu "phase không được lưu vì …" đọc đúng lần lưu vừa rồi.
/// </summary>
[Binding]
public sealed class PhaseTargetSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases)
{
    private const string Field = TargetText.FieldPattern;
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private static readonly TargetsDto NoTargets = new(null, null, null, null, null);

    /// <summary>Ô vừa đặt ở câu When (bước/ngủ/nước/muối/cân nặng) — câu lỗi kiểm <c>extensions.field</c> theo ô này.</summary>
    private string? _field;

    // @BR-f05b-thuc-don-chi-tieu-035
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa có chỉ tiêu$")]
    public async Task DraftWithoutTargets(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        var created = await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
        Assert.Equal(NoTargets, created.Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-046
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với chỉ số check-in mặc định$")]
    public async Task DraftWithDefaultCheckIn(string fullName, string phaseName)
    {
        await students.EnsureAsync(fullName);
        var created = await phases.CreateOkAsync(fullName, PhaseApi.Command(phaseName));
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, created.CheckInMetrics.Select(m => m.Code));
    }

    // @BR-f05b-thuc-don-chi-tieu-035: chỉ gửi chỉ tiêu bước, các ô khác null
    [When(@"^coach chỉ đặt chỉ tiêu bước ([\d.]+–[\d.]+) cho phase đó$")]
    public Task OnlyStepsTarget(string range)
    {
        _field = "bước";
        return phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = new TargetsCommand(TargetText.Parse("bước", range), null, null, null, null) });
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-039
    // @BR-f05b-thuc-don-chi-tieu-040 @BR-f05b-thuc-don-chi-tieu-041 (BR-f05b-thuc-don-chi-tieu-048 dùng lại): đổi đúng một ô, giữ các ô khác
    [When(@"^coach đặt chỉ tiêu " + Field + @" là ""([^""]*)"" cho phase đó$")]
    public Task SetTarget(string field, string text) => SaveTargetAsync(field, TargetText.Parse(field, text));

    // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000" → Kind null, From null
    [When(@"^coach đặt chỉ tiêu bước chỉ có ""([^""]*)"" cho phase đó$")]
    public Task SetOnlyTo(string text) => SaveTargetAsync("bước", TargetText.Parse("bước", text));

    // @BR-f05b-thuc-don-chi-tieu-042
    [When(@"^coach đặt chỉ tiêu cân nặng ""([^""]*)"" cho phase đó$")]
    public Task SetWeight(string text) => SaveWeightAsync(text);

    // @BR-f05b-thuc-don-chi-tieu-042
    [When(@"^coach đặt chỉ tiêu cân nặng dài (\d+) ký tự cho phase đó$")]
    public Task SetLongWeight(int length) => SaveWeightAsync(new string('k', length));

    // @BR-f05b-thuc-don-chi-tieu-035
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu bước ([\d.]+–[\d.]+) và các chỉ tiêu khác để trống$")]
    public async Task HasOnlySteps(string phaseName, string range)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(NoTargets with { Steps = TargetText.Expected("bước", range) }, (await phases.GetAsync(phaseName)).Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-035
    [Then(@"^phase ""([^""]*)"" được lưu không có chỉ tiêu hoạt động nào$")]
    public async Task SavedWithoutTargets(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(NoTargets, (await phases.GetAsync(phaseName)).Targets);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-037 @BR-f05b-thuc-don-chi-tieu-038 @BR-f05b-thuc-don-chi-tieu-040
    // @BR-f05b-thuc-don-chi-tieu-041: GET trả đúng dạng cấu trúc của chữ (Kind, From, To)
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu " + Field + @" ""([^""]*)""$")]
    public async Task HasTarget(string phaseName, string field, string text)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(TargetText.Expected(field, text), TargetText.Of((await phases.GetAsync(phaseName)).Targets, field));
    }

    // @BR-f05b-thuc-don-chi-tieu-042
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu cân nặng ""([^""]*)""$")]
    public async Task HasWeight(string phaseName, string text)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Equal(text, (await phases.GetAsync(phaseName)).Targets.Weight);
    }

    // @BR-f05b-thuc-don-chi-tieu-036: "đến 12.000" — khoảng thiếu "từ"
    [Then(@"^phase không được lưu vì chỉ tiêu dạng khoảng phải có giá trị ""từ""$")]
    public Task ValueRequired() => RejectedAsync("target.value_required");

    // @BR-f05b-thuc-don-chi-tieu-037
    [Then(@"^phase không được lưu vì chỉ tiêu không được âm$")]
    public Task Negative() => RejectedAsync("target.negative");

    // @BR-f05b-thuc-don-chi-tieu-038
    [Then(@"^phase không được lưu vì giá trị ""từ"" lớn hơn giá trị ""đến""$")]
    public Task RangeReversed() => RejectedAsync("target.range_reversed");

    // @BR-f05b-thuc-don-chi-tieu-039
    [Then(@"^phase không được lưu vì chỉ tiêu bước phải là số nguyên$")]
    public Task NotInteger() => RejectedAsync("target.not_integer");

    // @BR-f05b-thuc-don-chi-tieu-040
    [Then(@"^phase không được lưu vì chỉ tiêu chỉ được tối đa 1 chữ số thập phân$")]
    public Task Precision() => RejectedAsync("target.precision");

    // @BR-f05b-thuc-don-chi-tieu-042
    [Then(@"^phase không được lưu vì chỉ tiêu cân nặng quá 200 ký tự$")]
    public Task WeightTooLong() => RejectedAsync("target.weight_too_long");

    // @BR-f05b-thuc-don-chi-tieu-043
    [When(@"^coach chọn chỉ số check-in của phase đó là ""([^""]*)"" và ""([^""]*)""$")]
    public Task ChooseTwo(string first, string second) => SaveMetricsAsync([TargetText.Metrics[first], TargetText.Metrics[second]]);

    // @BR-f05b-thuc-don-chi-tieu-043: [] = không chỉ số nào (khác null = giữ nguyên)
    [When(@"^coach bỏ chọn mọi chỉ số check-in của phase đó$")]
    public Task ChooseNone() => SaveMetricsAsync([]);

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045: chọn thêm một chỉ số vào các chỉ số đang có
    [When(@"^coach chọn chỉ số check-in ""([^""]*)"" cho phase đó$")]
    public async Task ChooseOne(string label)
    {
        var codes = await CurrentMetricsAsync();
        await SaveMetricsAsync([.. codes.Append(TargetText.Metrics[label]).Distinct()]);
    }

    // @BR-f05b-thuc-don-chi-tieu-046: bỏ một chỉ số mặc định, chọn thêm một chỉ số khác
    [When(@"^coach lưu phase đó với ""([^""]*)"" bỏ chọn và ""([^""]*)"" được chọn thêm$")]
    public async Task SwapMetric(string removed, string added)
    {
        var codes = await CurrentMetricsAsync();
        await SaveMetricsAsync([.. codes.Where(c => c != TargetText.Metrics[removed]).Append(TargetText.Metrics[added])]);
    }

    // @BR-f05b-thuc-don-chi-tieu-043
    [Then(@"^học viên phải check-in đúng hai chỉ số ""([^""]*)"" và ""([^""]*)"" trong phase ""([^""]*)""$")]
    public async Task MustCheckInExactly(string first, string second, string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var codes = (await phases.GetAsync(phaseName)).CheckInMetrics.Select(m => m.Code).ToHashSet();
        Assert.True(codes.SetEquals([TargetText.Metrics[first], TargetText.Metrics[second]]), string.Join(", ", codes));
    }

    // @BR-f05b-thuc-don-chi-tieu-043
    [Then(@"^phase ""([^""]*)"" được lưu và học viên không phải check-in chỉ số nào$")]
    public async Task NoCheckIn(string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        Assert.Empty((await phases.GetAsync(phaseName)).CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045 @ADR-f05b-thuc-don-chi-tieu-010: tần suất suy ra từ chỉ số
    [Then(@"^học viên check-in ""([^""]*)"" mỗi (ngày|tuần) của phase ""([^""]*)""$")]
    public async Task ChecksInEvery(string label, string period, string phaseName)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var metric = Assert.Single((await phases.GetAsync(phaseName)).CheckInMetrics, m => m.Code == TargetText.Metrics[label]);
        Assert.Equal(period == "ngày" ? "Daily" : "Weekly", metric.Frequency);
    }

    // @BR-f05b-thuc-don-chi-tieu-046: đúng các chỉ số, theo thứ tự cố định Cân nặng, Bước, Ngủ, Tuân thủ, Vòng eo
    // (câu trước có thể là tạo phase 201 hoặc lưu 200)
    [Then(@"^chỉ số check-in của phase ""([^""]*)"" là " + QuotedList + "$")]
    public async Task MetricsAre(string phaseName, string list)
    {
        Assert.True(ctx.LastResponse!.IsSuccessStatusCode, ctx.LastResponse.StatusCode.ToString());
        Assert.Equal(StepText.Quoted(list).Select(label => TargetText.Metrics[label]),
            (await phases.GetAsync(phaseName)).CheckInMetrics.Select(m => m.Code));
    }

    private async Task<HttpResponseMessage> SaveTargetAsync(string field, TargetCommand target)
    {
        _field = field;
        var opened = await phases.GetAsync(phases.Phase);
        return await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = TargetText.With(TargetText.ToCommand(opened.Targets), field, target) }, opened);
    }

    private async Task<HttpResponseMessage> SaveWeightAsync(string weight)
    {
        _field = "cân nặng";
        var opened = await phases.GetAsync(phases.Phase);
        return await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = TargetText.ToCommand(opened.Targets) with { Weight = weight } }, opened);
    }

    private async Task<IReadOnlyList<string>> CurrentMetricsAsync() =>
        (await phases.GetAsync(phases.Phase)).CheckInMetrics.Select(m => m.Code).ToList();

    private Task<HttpResponseMessage> SaveMetricsAsync(List<string?> codes) =>
        phases.TrySaveAsync(phases.Phase, c => c with { CheckInMetrics = codes });

    /// <summary>400 đúng mã, mang ô gây lỗi của câu When (@ADR-f05b-thuc-don-chi-tieu-009); phase không đổi.</summary>
    private async Task RejectedAsync(string code)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, code);
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal(TargetText.ApiField(_field!), json.RootElement.GetProperty("field").GetString());
        Assert.Equal(NoTargets, (await phases.GetAsync(phases.Phase)).Targets);
    }
}
