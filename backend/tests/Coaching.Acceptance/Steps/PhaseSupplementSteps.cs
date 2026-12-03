using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Thực phẩm bổ sung của phase (BR-f05b-thuc-don-chi-tieu-028…034). "Thêm" = nối vào cuối danh sách hiện có rồi lưu.</summary>
[Binding]
public sealed class PhaseSupplementSteps(StudentApi students, PhaseApi phases, MenuApi menus, FoodApi foods)
{
    /// <summary>Nhãn nhóm trong living doc ↔ mã API (@BR-f05b-thuc-don-chi-tieu-030).</summary>
    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout",
        ["Post-workout"] = "PostWorkout",
        ["Vitamin"] = "Vitamin",
        ["Vi chất"] = "Micronutrient",
    };

    private static string? CodeOf(string? label) => label is null ? null : Groups[label];

    private async Task<IReadOnlyList<SupplementCommand>> CurrentAsync() =>
        (await phases.GetAsync(phases.Phase)).Supplements
        .Select(s => new SupplementCommand(s.Name, s.Dose, s.Group, s.Timing))
        .ToList();

    private async Task AddAsync(string? name, string? groupLabel, string? dose = null, string? timing = null) =>
        await menus.TrySaveSupplementsAsync(phases.Phase,
            [.. await CurrentAsync(), new SupplementCommand(name, dose, CodeOf(groupLabel), timing)]);

    private async Task<SupplementDto> SupplementAsync(string name, string? phase = null) =>
        (await phases.GetAsync(phase ?? phases.Phase)).Supplements.Single(s => s.Name == name);

    // @BR-f05b-thuc-don-chi-tieu-028: tên thực phẩm bổ sung không cần có trong thư viện
    [Given(@"^thư viện thực phẩm không có ""([^""]*)""$")]
    public async Task LibraryLacks(string name)
    {
        Assert.DoesNotContain(await foods.ListAsync(name), f => f.Name == name);
        Assert.DoesNotContain(await foods.ListAsync(name, hidden: true), f => f.Name == name);
    }

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031
    // @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)"" vào phase đó$")]
    public Task Add(string name, string group) => AddAsync(name, group);

    // @BR-f05b-thuc-don-chi-tieu-029: liều "" trong Examples = để trống
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)"" với liều ""([^""]*)"" vào phase đó$")]
    public Task AddWithDose(string name, string group, string dose) => AddAsync(name, group, dose: dose);

    // @BR-f05b-thuc-don-chi-tieu-031: thời điểm "" trong Examples = để trống
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)"" dùng lúc ""([^""]*)"" vào phase đó$")]
    public Task AddWithTiming(string name, string group, string timing) => AddAsync(name, group, timing: timing);

    // @BR-f05b-thuc-don-chi-tieu-028
    [When(@"^coach thêm thực phẩm bổ sung với tên trống nhóm ""([^""]*)"" vào phase đó$")]
    public Task AddBlankName(string group) => AddAsync("", group);

    // @BR-f05b-thuc-don-chi-tieu-028
    [When(@"^coach thêm thực phẩm bổ sung có tên dài (\d+) ký tự nhóm ""([^""]*)"" vào phase đó$")]
    public Task AddLongName(int length, string group) => AddAsync(new string('a', length), group);

    // @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" nhóm ""([^""]*)"" với (liều|thời điểm dùng) dài (\d+) ký tự vào phase đó$")]
    public Task AddLongText(string name, string group, string field, int length) =>
        field == "liều"
            ? AddAsync(name, group, dose: new string('d', length))
            : AddAsync(name, group, timing: new string('t', length));

    // @BR-f05b-thuc-don-chi-tieu-030
    [When(@"^coach thêm thực phẩm bổ sung ""([^""]*)"" chưa chọn nhóm vào phase đó$")]
    public Task AddWithoutGroup(string name) => AddAsync(name, null);

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031
    [Then(@"^phase không được lưu vì (thiếu tên thực phẩm bổ sung|tên thực phẩm bổ sung quá 100 ký tự|liều dùng quá 100 ký tự|thiếu nhóm thực phẩm bổ sung|thời điểm dùng quá 100 ký tự)$")]
    public Task Rejected(string reason) => phases.AssertErrorAsync(HttpStatusCode.BadRequest, reason switch
    {
        "thiếu tên thực phẩm bổ sung" => "supplement.name_required",
        "tên thực phẩm bổ sung quá 100 ký tự" => "supplement.name_too_long",
        "liều dùng quá 100 ký tự" => "supplement.dose_too_long",
        "thiếu nhóm thực phẩm bổ sung" => "supplement.group_required",
        _ => "supplement.timing_too_long",
    });

    // @BR-f05b-thuc-don-chi-tieu-028
    [Then(@"^phase ""([^""]*)"" có thực phẩm bổ sung ""([^""]*)""$")]
    public async Task HasSupplement(string phase, string name) =>
        Assert.Contains((await phases.GetAsync(phase)).Supplements, s => s.Name == name);

    // @BR-f05b-thuc-don-chi-tieu-029
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" có liều ""([^""]*)""$")]
    public async Task HasDose(string name, string phase, string dose) =>
        Assert.Equal(dose, (await SupplementAsync(name, phase)).Dose ?? "");

    // @BR-f05b-thuc-don-chi-tieu-030
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" thuộc nhóm ""([^""]*)""$")]
    public async Task HasGroup(string name, string phase, string group) =>
        Assert.Equal(Groups[group], (await SupplementAsync(name, phase)).Group);

    // @BR-f05b-thuc-don-chi-tieu-031
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" của phase ""([^""]*)"" có thời điểm dùng ""([^""]*)""$")]
    public async Task HasTiming(string name, string phase, string timing) =>
        Assert.Equal(timing, (await SupplementAsync(name, phase)).Timing ?? "");

    // @BR-f05b-thuc-don-chi-tieu-032
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" chỉ áp dụng vào ngày tập, không áp dụng ngày nghỉ$")]
    public async Task TrainingDaysOnly(string name) =>
        Assert.Equal("TrainingDays", (await SupplementAsync(name)).Schedule);

    // @BR-f05b-thuc-don-chi-tieu-033
    [Then(@"^thực phẩm bổ sung ""([^""]*)"" áp dụng mỗi ngày, cả ngày tập và ngày nghỉ$")]
    public async Task EveryDay(string name) =>
        Assert.Equal("EveryDay", (await SupplementAsync(name)).Schedule);

    // @BR-f05b-thuc-don-chi-tieu-034
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực phẩm bổ sung nhóm ""([^""]*)"" gồm (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task DraftWithSupplements(string student, string phase, string group, string list)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
        await menus.SaveSupplementsAsync(phase,
            StepText.Quoted(list).Select(name => new SupplementCommand(name, null, Groups[group], null)).ToList());
    }

    // @BR-f05b-thuc-don-chi-tieu-034 — câu trùng nguyên văn step BR-f05b-thuc-don-chi-tieu-005 (Task 1, đổi thứ tự bữa): scope theo tag Rule
    // để Reqnroll chọn binding này trong Rule BR-034 và binding của Task 1 ở nơi khác
    [When(@"^coach lưu phase với ""([^""]*)"" đứng trước ""([^""]*)""$")]
    [Scope(Tag = "BR-f05b-thuc-don-chi-tieu-034")]
    public async Task MoveBefore(string moved, string anchor)
    {
        var list = (await CurrentAsync()).ToList();
        var item = list.Single(s => s.Name == moved);
        list.Remove(item);
        list.Insert(list.FindIndex(s => s.Name == anchor), item);
        await menus.SaveSupplementsAsync(phases.Phase, list);
    }

    // @BR-f05b-thuc-don-chi-tieu-034
    [Then(@"^khi mở lại phase, nhóm ""([^""]*)"" có thứ tự (""[^""]+""(?:, ""[^""]+"")*)$")]
    public async Task GroupOrder(string group, string list) =>
        Assert.Equal(StepText.Quoted(list),
            (await phases.GetAsync(phases.Phase)).Supplements
                .Where(s => s.Group == Groups[group])
                .OrderBy(s => s.Position)
                .Select(s => s.Name));
}
