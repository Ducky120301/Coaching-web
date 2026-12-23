using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseImportCreateApiTests(ApiFactory factory)
{
    private static readonly PlanImportDecisions FromNov10 = PlanImportDecisions.None with { StartDate = new DateOnly(2026, 11, 10) };

    // @ADR-f15-import-giao-an-claude-001 @ADR-f15-import-giao-an-claude-002: xem trước rồi tạo → 201 + Id các phase Nháp
    [Fact]
    public async Task ADR001_Create_after_preview_returns_201_with_the_new_draft_ids()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);
        Assert.Equal(HttpStatusCode.OK, (await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes())).StatusCode);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PlanImportCreatedDto>())!;
        var list = await PhaseRequests.ListAsync(coach.Client, coach.StudentId);
        Assert.Equal(created.PhaseIds.Order(), list.Select(p => p.Id).Order());
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
        var first = await PhaseRequests.GetAsync(coach.Client, created.PhaseIds[0]);
        Assert.Equal(new[] { "Weight", "Steps", "Sleep", "Adherence" }, first.CheckInMetrics.Select(m => m.Code));
        Assert.NotNull(first.OriginalMenu);
    }

    // @ADR-f15-import-giao-an-claude-002: lỗi khi ghi phase thứ hai (giờ bữa ngược — Domain chặn) → transaction huỷ, không phase nào được tạo
    [Fact]
    public async Task ADR002_Failure_while_writing_the_second_phase_creates_no_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ClearMeals().AddMeal(ClaudePlan.Meal("Meal 1", "09:00", "08:00", ("150 gram", "Cơm trắng")));
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "meal.time_reversed");
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }

    // @BR-f15-import-giao-an-claude-030: bài + thực phẩm bị ẩn giữa xem trước và tạo → 400 kèm đủ hai mục, không tạo gì
    [Fact]
    public async Task BR030_Items_hidden_between_preview_and_create_block_every_phase()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);
        Assert.Equal(HttpStatusCode.OK, (await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes())).StatusCode);
        await ExerciseRequests.HideInDatabaseAsync(factory, coach.Exercises["Rack Pull"]);
        await FoodRequests.HideInDatabaseAsync(factory, coach.Foods["Cơm trắng"]);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.library_changed");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var names = problem.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ToList();
        Assert.Equal(new[] { "Rack Pull", "Cơm trắng" }, names);
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }

    // @BR-f15-import-giao-an-claude-029: 400 unresolved liệt kê id vấn đề chưa xác nhận
    [Fact]
    public async Task BR029_Unconfirmed_value_blocks_every_phase()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), FromNov10);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.unresolved");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("p1.s1.e0.reps", Assert.Single(problem.RootElement.GetProperty("pending").EnumerateArray()).GetString());
        Assert.Empty(await PhaseRequests.ListAsync(coach.Client, coach.StudentId));
    }

    // @BR-f15-import-giao-an-claude-030 (bổ sung sau plan review): server không lưu trạng thái xem trước nên tên chỉ trùng bản ẩn mà chưa có
    // quyết định cũng được báo trong library_changed — tạo bị chặn trong cả hai trường hợp; coach bỏ chúng (quyết định null) thì tạo tiếp được
    [Fact]
    public async Task BR030_Hidden_name_the_coach_dropped_is_not_reported_as_library_changed()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);
        await ExerciseRequests.HideInDatabaseAsync(factory, coach.Exercises["Rack Pull"]);
        await FoodRequests.HideInDatabaseAsync(factory, coach.Foods["Cơm trắng"]);
        var rackEquipment = html.Exercises().Single(e => e.Name == "Rack Pull").Equipment;
        var decisions = FromNov10 with
        {
            Exercises = [new PlanImportExerciseChoice(ImportLibraryIndex.ExerciseKey("Rack Pull", rackEquipment), null)],
            Foods = [new PlanImportFoodChoice(ImportLibraryIndex.FoodKey("Cơm trắng"), null)],
        };

        var response = await PhaseImportRequests.CreateAsync(coach.Client, coach.StudentId, html.ToBytes(), decisions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PlanImportCreatedDto>())!;
        foreach (var id in created.PhaseIds)
        {
            var content = JsonSerializer.Serialize(await PhaseRequests.GetAsync(coach.Client, id),
                new JsonSerializerOptions(JsonSerializerOptions.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            Assert.DoesNotContain("Rack Pull", content);
            Assert.DoesNotContain("Cơm trắng", content);
        }
    }
}
