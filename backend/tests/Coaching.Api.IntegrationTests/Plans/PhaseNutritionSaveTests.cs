using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F05b Task 7: phiên bản cũ, học viên kết thúc/tạm dừng, quyền và body F05a — cho thực đơn, gốc, bổ sung, chỉ tiêu, check-in.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseNutritionSaveTests(ApiFactory factory)
{
    private static readonly TargetsCommand StepsTarget = new(new TargetCommand("Range", 10000, 12000), null, null, null, null);

    private static MealCommand Meal(string name, params Guid[] foods) =>
        new(null, null, name, null, null, foods.Select(f => (MealItemCommand?)new MealItemCommand(null, null, f, 250)).ToList());

    private static SupplementCommand Creatine => new("Creatine", "5g", "PreWorkout", "Sau tập");

    private async Task<(HttpClient Admin, Guid StudentId, PhaseDetailDto Phase, Guid FoodId)> NewPhaseAsync()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        return (admin, student.Id, await PhaseRequests.CreateAsync(admin, student.Id), food.Id);
    }

    /// <summary>Mỗi phần mới của PUT, áp lên lệnh lưu nháp.</summary>
    public static TheoryData<string> Parts => ["meals", "pin", "supplements", "targets", "checkInMetrics"];

    private static SavePhaseCommand With(SavePhaseCommand c, string part, Guid foodId) => part switch
    {
        "meals" => c with { Meals = [Meal("Bữa trưa", foodId)] },
        "pin" => c with { Meals = [Meal("Bữa trưa", foodId)], PinOriginalMenu = true },
        "supplements" => c with { Supplements = [Creatine] },
        "targets" => c with { Targets = StepsTarget },
        "checkInMetrics" => c with { CheckInMetrics = ["Waist"] },
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };

    // @BR-f05b-thuc-don-chi-tieu-047: nơi 1 lưu (version mới), nơi 2 gửi version lúc mở → 409; phase giữ đúng bản của nơi 1
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR047_Change_based_on_a_stale_version_is_rejected(string part)
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var first = await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Goal = "Nơi thứ nhất" });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equivalent(first, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-047: đúng scenario living doc — nơi 1 lưu chỉ tiêu bước, nơi 2 (bản cũ) thêm món → 409; còn chỉ tiêu, không có món
    [Fact]
    public async Task BR047_Steps_target_kept_and_stale_item_not_added()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Targets = StepsTarget });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, PhaseRequests.SaveCommand(opened) with { Meals = [Meal("Bữa sáng", foodId)] });

        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        var now = await PhaseRequests.GetAsync(admin, opened.Id);
        Assert.Equal(new TargetDto("Range", 10000, 12000), now.Targets.Steps);
        Assert.Empty(now.Menu.Meals);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhaseMealItems] WHERE [FoodId] = {foodId}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Đã kết thúc → 409 phase.student_ended cho TỪNG phần mới; phase không đổi
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR048_Ended_student_blocks_each_new_part(string part)
    {
        var (admin, studentId, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Ended");

        var response = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equivalent(opened, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Tạm dừng vẫn soạn được mọi phần mới
    [Theory]
    [MemberData(nameof(Parts))]
    public async Task BR048_Paused_student_can_still_be_planned(string part)
    {
        var (admin, studentId, opened, foodId) = await NewPhaseAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Paused");

        var response = await PhaseRequests.SaveAsync(admin, opened.Id, With(PhaseRequests.SaveCommand(opened), part, foodId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // NFR-f05b-thuc-don-chi-tieu-002: học viên gọi PUT/GET phase → 403; coach khác → 404; phase không đổi
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_read_or_change_nutrition()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);
        var command = PhaseRequests.SaveCommand(opened) with
        {
            Meals = [Meal("Bữa trưa", foodId)], Supplements = [Creatine], Targets = StepsTarget, CheckInMetrics = ["Waist"],
        };

        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseRequests.SaveAsync(studentClient, opened.Id, command)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.PhaseUrl(opened.Id))).StatusCode);
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(otherCoach, opened.Id, command),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.PhaseUrl(opened.Id)),
            HttpStatusCode.NotFound, "phase.not_found");

        Assert.Equivalent(opened, await PhaseRequests.GetAsync(admin, opened.Id), strict: true);
    }

    // NFR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: body F05a (không trường mới) sau khi đã có thực đơn, gốc,
    // bổ sung, chỉ tiêu, check-in → mọi phần mới giữ nguyên, chỉ thông tin F05a đổi
    [Fact]
    public async Task NFR003_F05a_body_keeps_every_new_part()
    {
        var (admin, _, opened, foodId) = await NewPhaseAsync();
        var full = await PhaseRequests.SaveOkAsync(admin, opened, c => c with
        {
            Meals = [Meal("Bữa trưa", foodId)], PinOriginalMenu = true, Supplements = [Creatine], Targets = StepsTarget,
            CheckInMetrics = ["Weight", "Waist"],
        });

        var f05a = await PhaseRequests.SaveOkAsync(admin, full, c => c with { Goal = "Chỉ đổi mục tiêu" });

        Assert.Equal("Chỉ đổi mục tiêu", f05a.Goal);
        Assert.Equivalent(full.Menu, f05a.Menu, strict: true);
        Assert.Equivalent(full.OriginalMenu, f05a.OriginalMenu, strict: true);
        Assert.Equal(full.Supplements, f05a.Supplements);
        Assert.Equal(full.Targets, f05a.Targets);
        Assert.Equal(full.CheckInMetrics, f05a.CheckInMetrics);
        Assert.NotNull(f05a.OriginalMenu);
    }
}
