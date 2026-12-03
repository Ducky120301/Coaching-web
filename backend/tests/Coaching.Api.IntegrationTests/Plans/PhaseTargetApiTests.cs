using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseTargetApiTests(ApiFactory factory)
{
    private static readonly TargetsCommand Full = new(
        new TargetCommand("Range", 10000, 12000), new TargetCommand("AtLeast", 7.5m, null), new TargetCommand("Exact", 3, null),
        new TargetCommand("Exact", 0, null), "Giảm 0,2–0,3 kg/tuần");

    private async Task<(HttpClient Admin, PhaseDetailDto Phase)> NewPhaseAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        return (admin, await PhaseRequests.CreateAsync(admin, student.Id));
    }

    private static async Task<string?> FieldAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("field", out var field) ? field.GetString() : null;
    }

    // @BR-f05b-thuc-don-chi-tieu-035 @BR-f05b-thuc-don-chi-tieu-036 @BR-f05b-thuc-don-chi-tieu-042 @ADR-f05b-thuc-don-chi-tieu-009:
    // PUT targets → GET trả đúng dạng cấu trúc; cột trên Phases (StepsFrom int, Sleep decimal(9,1)); gửi targets rỗng → xoá hết
    [Fact]
    public async Task BR036_Targets_round_trip_as_structured_values()
    {
        var (admin, created) = await NewPhaseAsync();

        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with { Targets = Full });

        Assert.Equal(new TargetsDto(new TargetDto("Range", 10000, 12000), new TargetDto("AtLeast", 7.5m, null),
            new TargetDto("Exact", 3, null), new TargetDto("Exact", 0, null), "Giảm 0,2–0,3 kg/tuần"), saved.Targets);
        Assert.Equivalent(saved, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"""
            SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [Id] = {created.Id}
              AND [StepsKind] = 'Range' AND [StepsFrom] = 10000 AND [StepsTo] = 12000
              AND [SleepKind] = 'AtLeast' AND [SleepFrom] = 7.5 AND [SleepTo] IS NULL
              AND [WaterKind] = 'Exact' AND [WaterFrom] = 3 AND [SaltFrom] = 0 AND [WeightTarget] = N'Giảm 0,2–0,3 kg/tuần'
            """));

        var cleared = await PhaseRequests.SaveOkAsync(admin, saved, c => c with
        {
            Targets = new TargetsCommand(null, null, null, null, "  "),
        });
        Assert.Equal(new TargetsDto(null, null, null, null, null), cleared.Targets);
    }

    // @ADR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-035: targets/checkInMetrics null = giữ nguyên (body F05a vẫn hợp lệ)
    [Fact]
    public async Task ADR002_Null_targets_and_metrics_keep_what_is_saved()
    {
        var (admin, created) = await NewPhaseAsync();
        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with { Targets = Full, CheckInMetrics = ["Waist"] });

        var again = await PhaseRequests.SaveOkAsync(admin, saved, c => c with { Goal = "Giảm mỡ" });

        Assert.Equal(saved.Targets, again.Targets);
        Assert.Equal(new[] { new CheckInMetricDto("Waist", "Weekly") }, again.CheckInMetrics);
        Assert.Equal("Giảm mỡ", again.Goal);
    }

    // @BR-f05b-thuc-don-chi-tieu-036 … @BR-f05b-thuc-don-chi-tieu-042: 400 đúng mã, câu chữ, extensions.field; phase giữ nguyên
    [Fact]
    public async Task BR036_BR042_Invalid_targets_are_rejected_with_the_field()
    {
        var (admin, created) = await NewPhaseAsync();
        var none = new TargetsCommand(null, null, null, null, null);
        var cases = new (TargetsCommand Targets, string Code, string Field, string Title)[]
        {
            (none with { Steps = new TargetCommand(null, null, 12000) }, "target.value_required", "steps", "Chỉ tiêu bước: nhập giá trị \"từ\"."),
            (none with { Sleep = new TargetCommand("Between", 7, 8) }, "target.kind_invalid", "sleep", "Chỉ tiêu ngủ không hợp lệ."),
            (none with { Water = new TargetCommand("Exact", -1, null) }, "target.negative", "water", "Chỉ tiêu nước không được âm."),
            (none with { Steps = new TargetCommand("Range", 12000, 10000) }, "target.range_reversed", "steps", "Chỉ tiêu bước: \"từ\" đang lớn hơn \"đến\"."),
            (none with { Steps = new TargetCommand("Exact", 8000.5m, null) }, "target.not_integer", "steps", "Chỉ tiêu bước là số nguyên."),
            (none with { Salt = new TargetCommand("Exact", 2.25m, null) }, "target.precision", "salt", "Chỉ tiêu muối tối đa 1 chữ số thập phân."),
            (none with { Water = new TargetCommand("Exact", 100_000_000m, null) }, "target.kind_invalid", "water", "Chỉ tiêu nước không hợp lệ."),
            (none with { Weight = new string('k', 201) }, "target.weight_too_long", "weight", "Chỉ tiêu cân nặng tối đa 200 ký tự."),
        };

        foreach (var (targets, code, field, title) in cases)
        {
            var response = await PhaseRequests.SaveAsync(admin, created.Id, PhaseRequests.SaveCommand(created) with { Targets = targets });
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
            Assert.Equal(title, await PhaseRequests.TitleAsync(response));
            Assert.Equal(field, await FieldAsync(response));
        }

        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-043 @BR-f05b-thuc-don-chi-tieu-044 @BR-f05b-thuc-don-chi-tieu-045 @BR-f05b-thuc-don-chi-tieu-046
    // @ADR-f05b-thuc-don-chi-tieu-010: phase mới có 4 mặc định; tập con trả theo thứ tự cố định kèm tần suất; [] = không chỉ số nào
    [Fact]
    public async Task BR043_Check_in_metrics_are_a_subset_with_frequencies()
    {
        var (admin, created) = await NewPhaseAsync();
        Assert.Equal(new[] { new CheckInMetricDto("Weight", "Daily"), new CheckInMetricDto("Steps", "Daily"),
            new CheckInMetricDto("Sleep", "Daily"), new CheckInMetricDto("Adherence", "Daily") }, created.CheckInMetrics);

        var chosen = await PhaseRequests.SaveOkAsync(admin, created, c => c with { CheckInMetrics = ["Waist", "Weight"] });
        Assert.Equal(new[] { new CheckInMetricDto("Weight", "Daily"), new CheckInMetricDto("Waist", "Weekly") }, chosen.CheckInMetrics);

        var none = await PhaseRequests.SaveOkAsync(admin, chosen, c => c with { CheckInMetrics = [] });
        Assert.Empty(none.CheckInMetrics);
        Assert.Empty((await PhaseRequests.GetAsync(admin, created.Id)).CheckInMetrics);
    }

    // @BR-f05b-thuc-don-chi-tieu-043: mã ngoài 5 mã hoặc phần tử null → 400 checkin.metric_invalid, phase giữ nguyên
    [Fact]
    public async Task BR043_Unknown_metric_is_rejected()
    {
        var (admin, created) = await NewPhaseAsync();

        foreach (var codes in new List<string?>[] { ["Weight", "Water"], ["Weight", null] })
        {
            var response = await PhaseRequests.SaveAsync(admin, created.Id,
                PhaseRequests.SaveCommand(created) with { CheckInMetrics = codes });
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "checkin.metric_invalid");
            Assert.Equal("Chỉ số check-in không hợp lệ.", await PhaseRequests.TitleAsync(response));
        }

        Assert.Equal(4, (await PhaseRequests.GetAsync(admin, created.Id)).CheckInMetrics.Count);
    }

    // NFR-f05b-thuc-don-chi-tieu-003 (OQ-20): dòng Phases có trước F05b nhận DEFAULT 15 của cột → 4 chỉ số mặc định, chỉ tiêu trống
    [Fact]
    public async Task NFR003_Phase_created_before_F05b_gets_the_default_metrics()
    {
        var (admin, created) = await NewPhaseAsync();
        await PhaseRequests.SaveOkAsync(admin, created, c => c with { CheckInMetrics = [] });

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [CheckInMetrics] = DEFAULT, [StepsKind] = NULL, [StepsFrom] = NULL, [StepsTo] = NULL WHERE [Id] = {created.Id}");
        }

        var old = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, old.CheckInMetrics.Select(m => m.Code));
        Assert.Equal(new TargetsDto(null, null, null, null, null), old.Targets);
    }
}
