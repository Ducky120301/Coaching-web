using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using static Coaching.Api.IntegrationTests.Plans.PhaseMenuRequests;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseMenuApiTests(ApiFactory factory)
{
    // @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-002: thứ tự gửi lên là Position;
    // giờ "HH:mm"; GET đọc lại đúng như vậy
    [Fact]
    public async Task BR005_Meals_are_read_back_in_the_order_sent_with_HH_mm_times()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveMenuOkAsync(admin, phase,
            Meal("Wake Up Meal"), Meal("Bữa sáng", "07:00", "08:00"), Meal("Bữa trưa", "12:00", "12:00"));
        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        foreach (var menu in new[] { saved.Menu, read.Menu })
        {
            Assert.Equal(new[] { "Wake Up Meal", "Bữa sáng", "Bữa trưa" }, menu.Meals.Select(m => m.Name));
            Assert.Equal(new[] { 1, 2, 3 }, menu.Meals.Select(m => m.Position));
            Assert.Equal(new (string?, string?)[] { (null, null), ("07:00", "08:00"), ("12:00", "12:00") },
                menu.Meals.Select(m => (m.StartTime, m.EndTime)));
            Assert.All(menu.Meals, m => Assert.Empty(m.Items));
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-005: đổi chỗ bữa (gửi lại Id) → giữ Id, thứ tự mới
    [Fact]
    public async Task BR005_Reordering_keeps_meal_ids()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa trưa"), Meal("Bữa phụ"));

        var saved = await SaveMenuOkAsync(admin, phase,
            Keep(MealNamed(phase, "Bữa sáng")), Keep(MealNamed(phase, "Bữa phụ")), Keep(MealNamed(phase, "Bữa trưa")));

        Assert.Equal(new[] { "Bữa sáng", "Bữa phụ", "Bữa trưa" }, saved.Menu.Meals.Select(m => m.Name));
        Assert.Equal(phase.Menu.Meals.Select(m => m.Id).Order(), saved.Menu.Meals.Select(m => m.Id).Order());
    }

    // @ADR-f05b-thuc-don-chi-tieu-002 NFR-f05b-thuc-don-chi-tieu-003: meals null / thân F05a không có "meals" → thực đơn giữ nguyên
    [Fact]
    public async Task ADR002_Missing_meals_keeps_the_menu_and_the_F05a_body_still_saves()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa tối"));

        var renamed = await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Name = "PPL + Upper 2" });
        Assert.Equal(new[] { "Bữa sáng", "Bữa tối" }, renamed.Menu.Meals.Select(m => m.Name));

        var f05aBody = await SaveOkAsync(admin, renamed, Session("Push A", 0));
        Assert.Equal(new[] { "Bữa sáng", "Bữa tối" }, f05aBody.Menu.Meals.Select(m => m.Name));
        Assert.Equal("Push A", Assert.Single(f05aBody.Sessions).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-007: thực đơn rỗng và bữa chưa có món đều lưu được ở nháp
    [Fact]
    public async Task BR007_Empty_menu_and_meal_without_items_are_saved()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa tối"));
        Assert.Empty(Assert.Single(phase.Menu.Meals).Items);

        var emptied = await SaveMenuOkAsync(admin, phase);

        Assert.Empty(emptied.Menu.Meals);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [PhaseMeals] WHERE [PhaseId] = {phase.Id}"));
    }

    // NFR-f05b-thuc-don-chi-tieu-003: phase chưa từng có dòng thực đơn (như phase tạo trước F05b) → menu rỗng, totals 0
    [Fact]
    public async Task NFR003_Phase_without_menu_rows_reads_an_empty_menu()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        var read = await PhaseRequests.GetAsync(admin, phase.Id);

        Assert.Empty(read.Menu.Meals);
        Assert.Equal(new MacroDto(0, 0, 0, 0), read.Menu.Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004: mã + câu chữ nguyên văn; thực đơn giữ nguyên
    [Theory]
    [InlineData("   ", null, null, "meal.name_required", "Nhập tên bữa.")]
    [InlineData("101", null, null, "meal.name_too_long", "Tên bữa tối đa 100 ký tự.")]
    [InlineData("Bữa sáng", null, "08:00", "meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu.")]
    [InlineData("Bữa sáng", "08:00", "07:00", "meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc.")]
    public async Task Invalid_meals_are_rejected_with_the_exact_message(string name, string? start, string? end, string code, string title)
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa"));

        var response = await TrySaveMenuAsync(admin, phase,
            Meal("Bữa phụ"), Meal(name == "101" ? new string('a', 101) : name, start, end));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Equal(title, await PhaseRequests.TitleAsync(response));
        Assert.Equal(new[] { "Bữa trưa" }, (await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals.Select(m => m.Name));
    }

    // Thân hỏng: phần tử null trong meals / items, giờ không phải "HH:mm" → 400 phase.menu_invalid (không 500), thực đơn giữ nguyên
    [Fact]
    public async Task Null_entries_and_unparsable_times_are_rejected_with_menu_invalid()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa trưa"));

        foreach (var meals in new object?[][]
                 {
                     [null],
                     [new { name = "Bữa sáng", items = new object?[] { null } }],
                     [Meal("Bữa sáng", "25:00", "26:00")],
                     [Meal("Bữa sáng", "7h", "8h")],
                 })
        {
            var response = await TrySaveMenuAsync(admin, phase, meals);
            await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.menu_invalid");
            Assert.Equal("Thực đơn không hợp lệ. Tải lại phase rồi thử lại.", await PhaseRequests.TitleAsync(response));
        }

        Assert.Equal("Bữa trưa", Assert.Single((await PhaseRequests.GetAsync(admin, phase.Id)).Menu.Meals).Name);
    }

    // @ADR-f05b-thuc-don-chi-tieu-001: bữa là con của phase — xoá phase nháp xoá luôn bữa (cascade)
    [Fact]
    public async Task ADR001_Deleting_a_draft_deletes_its_meals()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await SaveMenuOkAsync(admin, await NewPhaseAsync(admin), Meal("Bữa sáng"), Meal("Bữa tối"));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);

        Assert.Equal(0, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [PhaseMeals] WHERE [PhaseId] = {phase.Id}"));
    }

    // @BR-f05b-thuc-don-chi-tieu-047 (khoá của F05a dùng chung): lưu thực đơn từ bản cũ → 409, thực đơn không đổi
    [Fact]
    public async Task Saving_the_menu_from_a_stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var opened = await NewPhaseAsync(admin);
        await SaveMenuOkAsync(admin, opened, Meal("Bữa sáng"));

        var response = await TrySaveMenuAsync(admin, opened, Meal("Bữa khuya"));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Bữa sáng", Assert.Single((await PhaseRequests.GetAsync(admin, opened.Id)).Menu.Meals).Name);
    }
}
