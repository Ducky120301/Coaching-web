using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSupplementApiTests(ApiFactory factory)
{
    private static object Supplement(string? name, string? group, string? dose = null, string? timing = null) =>
        new { name, dose, group, timing };

    private static Task<HttpResponseMessage> PutAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object?>? supplements) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name, startDate = phase.StartDate, weeks = phase.Weeks, sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal, scheduleNote = phase.ScheduleNote, version = phase.Version, supplements,
        });

    private static async Task<PhaseDetailDto> PutOkAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object?>? supplements)
    {
        var response = await PutAsync(admin, phase, supplements);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    // @BR-f05b-thuc-don-chi-tieu-028 … @BR-f05b-thuc-don-chi-tieu-034: lưu rồi mở lại đúng thứ tự, chữ đã trim, nhóm + ngày áp dụng
    [Fact]
    public async Task BR028_BR034_Supplements_round_trip_in_order()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await PutOkAsync(admin, phase, [
            Supplement("Creatine", "PreWorkout", "5 gram", "Trước buổi tập"),
            Supplement("  Vitamin D3 & K2 ", "Vitamin", "", "Bữa sáng 07:00–08:00"),
            Supplement("Glutamine", "PostWorkout"),
            Supplement("Zinc", "Micronutrient", "1 viên", "  "),
        ]);

        var reopened = await PhaseRequests.GetAsync(admin, phase.Id);
        Assert.Equal(new[]
        {
            new SupplementDto(1, "Creatine", "5 gram", "PreWorkout", "Trước buổi tập", "TrainingDays"),
            new SupplementDto(2, "Vitamin D3 & K2", null, "Vitamin", "Bữa sáng 07:00–08:00", "EveryDay"),
            new SupplementDto(3, "Glutamine", null, "PostWorkout", null, "TrainingDays"),
            new SupplementDto(4, "Zinc", "1 viên", "Micronutrient", null, "EveryDay"),
        }, reopened.Supplements);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: supplements null = giữ nguyên; [] = xoá hết. NFR-f05b-thuc-don-chi-tieu-003: phase mới → []
    [Fact]
    public async Task ADR002_Null_keeps_and_empty_clears()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);
        Assert.Empty(phase.Supplements);
        var saved = await PutOkAsync(admin, phase, [Supplement("Omega 3", "Micronutrient")]);

        var kept = await PutOkAsync(admin, saved, null);
        Assert.Equal("Omega 3", Assert.Single(kept.Supplements).Name);

        var cleared = await PutOkAsync(admin, kept, []);
        Assert.Empty(cleared.Supplements);
    }

    // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-031:
    // 400 đúng mã + câu chữ nguyên văn tech-design, phase không đổi
    [Theory]
    [InlineData("", "Vitamin", null, null, "supplement.name_required", "Nhập tên thực phẩm bổ sung.")]
    [InlineData("101", "Vitamin", null, null, "supplement.name_too_long", "Tên thực phẩm bổ sung tối đa 100 ký tự.")]
    [InlineData("Creatine", "PreWorkout", "101", null, "supplement.dose_too_long", "Liều dùng tối đa 100 ký tự.")]
    [InlineData("Creatine", null, null, null, "supplement.group_required", "Chọn nhóm thực phẩm bổ sung.")]
    [InlineData("Creatine", "Protein", null, null, "supplement.group_invalid", "Nhóm thực phẩm bổ sung không hợp lệ.")]
    [InlineData("Creatine", "PreWorkout", null, "101", "supplement.timing_too_long", "Thời điểm dùng tối đa 100 ký tự.")]
    public async Task BR028_BR031_Invalid_supplement_is_rejected(string name, string? group, string? dose, string? timing,
        string code, string title)
    {
        static string? Expand(string? text) => text == "101" ? new string('x', 101) : text;
        var admin = await factory.AdminClientAsync();
        var phase = await PutOkAsync(admin, await NewPhaseAsync(admin), [Supplement("Omega 3", "Micronutrient")]);

        var response = await PutAsync(admin, phase, [Supplement(Expand(name), group, Expand(dose), Expand(timing))]);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal("Omega 3", Assert.Single((await PhaseRequests.GetAsync(admin, phase.Id)).Supplements).Name);
    }

    // Thân lưu có phần tử null trong supplements → 400 phase.menu_invalid (như meals/items)
    [Fact]
    public async Task Null_supplement_element_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await PhaseRequests.AssertProblemAsync(await PutAsync(admin, phase, [Supplement("Creatine", "PreWorkout"), null]),
            HttpStatusCode.BadRequest, "phase.menu_invalid");
    }
}
