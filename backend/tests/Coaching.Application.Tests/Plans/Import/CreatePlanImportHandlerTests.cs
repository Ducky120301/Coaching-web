using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class CreatePlanImportHandlerTests
{
    private static readonly DateOnly Nov10 = new(2026, 11, 10);

    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakeStudentRepository _students = new();
    private readonly FakeProgramRepository _programs = new();
    private readonly FakePhaseRepository _phases = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly ImportTestLibrary _library;
    private readonly Student _student;

    public CreatePlanImportHandlerTests()
    {
        _library = new ImportTestLibrary(_coach.CoachId);
        _student = PlanFakes.Student(_coach.CoachId);
        _students.Students.Add(_student);
    }

    private CreatePlanImportHandler Handler() => new(_coach.Coach, _students, _programs, _phases, _library.Exercises, _library.Categories,
        _library.Foods, new PhaseContentWriter(_library.Exercises, _library.Categories, _library.Foods), _unitOfWork);

    private static PlanImportDecisions From(DateOnly start) => PlanImportDecisions.None with { StartDate = start };

    // @ADR-f15-import-giao-an-claude-002 @BR-f15-import-giao-an-claude-007: mỗi phase được chọn → một phase Nháp; một transaction, một SaveChanges
    [Fact]
    public async Task ADR002_Every_selected_phase_becomes_a_draft_in_one_transaction()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(_phases.Added.Select(p => p.Id), result.Value.PhaseIds);
        Assert.Equal(new[] { ("Phase 2: Accumulation 2", PhaseStatus.Draft, Nov10), ("Phase 3: Intensification 1", PhaseStatus.Draft, new DateOnly(2026, 12, 8)) },
            _phases.Added.Select(p => (p.Name, p.Status, p.StartDate)));
        Assert.Equal((1, 1, 1), (_unitOfWork.Transactions, _unitOfWork.SaveCount, _programs.Programs.Count));
        Assert.All(_phases.Added, p => Assert.Equal((_programs.Programs[0].Id, _student.Id), (p.ProgramId, p.StudentId)));
    }

    // @BR-f15-import-giao-an-claude-007: import lại cùng file → thêm phase Nháp mới, dùng lại chương trình
    [Fact]
    public async Task BR007_Importing_the_same_file_again_adds_new_drafts()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));
        var again = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(again.IsSuccess, again.Error?.Code);
        Assert.Equal(4, _phases.Added.Select(p => p.Id).Distinct().Count());
        Assert.Single(_programs.Programs);
    }

    // @BR-f15-import-giao-an-claude-015: video, nhóm cơ, dụng cụ, macro lấy theo thư viện lúc tạo, không theo file
    [Fact]
    public async Task BR015_Exercise_and_food_snapshots_come_from_the_library()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases.RemoveAt(1);
        var rack = _library.AddExercise("Rack Pull", "Barbell", video: "https://www.youtube.com/watch?v=thuVien0001");
        var rice = _library.AddFood("Cơm trắng", nutrition: FoodNutrition.Create(130m, 28.2m, 0.3m, 2.7m));
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var phase = Assert.Single(_phases.Added);
        var row = phase.Sessions.Single(s => s.Name == "Pull").Exercises[0];
        Assert.Equal(new ExerciseSnapshot("Rack Pull", "Ngực", "Barbell", rack.VideoUrl), row.Snapshot);
        Assert.NotEqual(ClaudePlan.FileVideo, row.Snapshot.VideoUrl);
        var item = phase.Meals.Single(m => m.Name == "Meal 1").Items[0];
        Assert.Equal(new FoodSnapshot("Cơm trắng", rice.Group, FoodUnit.Gram, rice.Nutrition), item.Snapshot);
    }

    // @BR-f15-import-giao-an-claude-029: còn mục chưa xử lý ở một phase → không phase nào được tạo
    [Fact]
    public async Task BR029_An_open_item_in_any_selected_phase_creates_nothing()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        html.Phases[1].AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", "Thực phẩm lạ")));
        _library.AddAll(html, "Thực phẩm lạ");

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.unresolved", result.Error!.Code);
        Assert.Equal(new[] { "p1.s1.e0.reps" }, (IEnumerable<string>)result.Error.Extensions!["pending"]!);
        Assert.Equal(new[] { "thuc pham la" }, (IEnumerable<string>)result.Error.Extensions["unmatched"]!);
        Assert.Empty(_phases.Added);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    // @BR-f15-import-giao-an-claude-029: mọi mục đã xử lý / xác nhận → tạo đủ trong một lần
    [Fact]
    public async Task BR029_Resolved_items_let_every_phase_be_created()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].ExerciseNamed("Leg Press")["reps"] = "4–6";
        html.Phases[1].AddMeal(ClaudePlan.Meal("Meal 2", "", "", ("100 gram", "Thực phẩm lạ")));
        _library.AddAll(html, "Thực phẩm lạ");

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with
        {
            Confirmations = [new PlanImportConfirmation("p1.s1.e0.reps", "6-8")],
            Foods = [new PlanImportFoodChoice("thuc pham la", null)],
        });

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("6-8", _phases.Added[1].Sessions.Single(s => s.Name == "Lower").Exercises[0].Dose.Reps);
        Assert.Empty(_phases.Added[1].Meals.Single(m => m.Name == "Meal 2").Items);
    }

    // @BR-f15-import-giao-an-claude-030: lúc tạo kiểm lại thư viện — mục bị ẩn sau xem trước → không tạo gì, báo đủ mọi mục
    [Fact]
    public async Task BR030_Items_hidden_after_preview_create_nothing_and_are_all_reported()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);
        _library.Exercises.Exercises.Single(e => e.Name == "Rack Pull").Hide();
        _library.Foods.Foods.Single(f => f.Name == "Cơm trắng").Hide();

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.library_changed", result.Error!.Code);
        var items = (IEnumerable<PlanImportLibraryItemDto>)result.Error.Extensions!["items"]!;
        Assert.Equal(new[] { ("exercise", "Rack Pull"), ("food", "Cơm trắng") }, items.Select(i => (i.Kind, i.Name)));
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-030: mục coach đã chọn tay nhưng bị ẩn trước lúc tạo
    [Fact]
    public async Task BR030_Library_item_chosen_by_the_coach_that_is_now_hidden_is_reported()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases.RemoveAt(1);
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("B. Nordic Curl", "Bodyweight"));
        _library.AddAll(html, "Nordic Curl");
        var hamstring = _library.AddExercise("Lying Leg Curl", "Machine", hidden: true);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with
        {
            Exercises = [new PlanImportExerciseChoice("nordic curl|bodyweight", hamstring.Id)],
        });

        Assert.Equal("planimport.library_changed", result.Error!.Code);
        Assert.Equal("Lying Leg Curl", Assert.Single((IEnumerable<PlanImportLibraryItemDto>)result.Error.Extensions!["items"]!).Name);
    }

    // @BR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-008: chưa chọn phase / chưa có ngày bắt đầu → không tạo
    [Fact]
    public async Task No_phase_or_no_start_date_creates_nothing()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var noPhase = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10) with { Phases = [] });
        var noStart = await Handler().HandleAsync(_student.Id, html.ToBytes(), PlanImportDecisions.None);

        Assert.Equal(PlanImportErrors.NoPhaseSelected, noPhase.Error);
        Assert.Equal(PlanImportErrors.StartRequired, noStart.Error);
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-031: vi phạm → không tạo, báo đủ mọi vi phạm
    [Fact]
    public async Task BR031_Violations_create_nothing_and_are_all_listed()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["name"] = new string('P', 120);
        html.Phases[0]["weeks"] = 60;
        _library.AddAll(html);

        var result = await Handler().HandleAsync(_student.Id, html.ToBytes(), From(Nov10));

        Assert.Equal("planimport.invalid_content", result.Error!.Code);
        var codes = ((IEnumerable<PlanImportViolationDto>)result.Error.Extensions!["violations"]!).Select(v => v.Code).ToList();
        Assert.Contains("phase.name_too_long", codes);
        Assert.Contains("phase.weeks_out_of_range", codes);
        Assert.Empty(_phases.Added);
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_gets_nothing()
    {
        PlanFakes.WithCoaching(_student, CoachingStatus.Ended);

        var result = await Handler().HandleAsync(_student.Id, ClaudePlanHtml.Standard().ToBytes(), From(Nov10));

        Assert.Equal(PhaseErrors.StudentEnded, result.Error);
    }
}
