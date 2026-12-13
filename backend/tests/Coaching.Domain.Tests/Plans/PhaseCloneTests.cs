using System.Reflection;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCloneTests
{
    /// <summary>Thứ Ba 03/11/2026 — ngày bắt đầu của phase nguồn.</summary>
    private static readonly DateOnly SourceStart = new(2026, 11, 3);

    /// <summary>Thứ Ba 08/12/2026 — ngày coach nhập khi nhân bản.</summary>
    private static readonly DateOnly CloneStart = new(2026, 12, 8);

    private static readonly Guid TargetProgram = Guid.NewGuid();
    private static readonly Guid TargetCoach = Guid.NewGuid();
    private static readonly Guid TargetStudent = Guid.NewGuid();

    private static Phase Source(string? goal = "Recomp · giảm mỡ, tăng cơ", string? note = "Nghỉ Thứ 4 và Chủ nhật.") =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", SourceStart, 4, 4, goal, note));

    private static Phase CloneOf(Phase source, DateOnly? start = null) =>
        source.CloneTo(TargetProgram, TargetCoach, TargetStudent, start ?? CloneStart);

    // @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-009: bản nhân bản là phase mới (Id mới), Nháp, thuộc chương trình +
    // học viên đích (tham số), chưa có version
    [Fact]
    public void BR009_Clone_is_a_new_draft_owned_by_the_target()
    {
        var source = Source();

        var clone = CloneOf(source);

        Assert.NotEqual(source.Id, clone.Id);
        Assert.NotEqual(Guid.Empty, clone.Id);
        Assert.Equal((TargetProgram, TargetCoach, TargetStudent), (clone.ProgramId, clone.CoachId, clone.StudentId));
        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Empty(clone.Version);
    }

    // @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-011: ngày bắt đầu là ngày coach nhập, không phải ngày của nguồn;
    // ngày kết thúc tính lại theo số tuần chép từ nguồn
    [Fact]
    public void BR011_Clone_starts_on_the_entered_date_not_the_source_date()
    {
        var clone = CloneOf(Source());

        Assert.Equal(CloneStart, clone.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 4), clone.EndDate);
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public void BR010_Clone_may_start_in_the_past()
    {
        var past = new DateOnly(2026, 10, 31);

        Assert.Equal(past, CloneOf(Source(), past).StartDate);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → phase.start_required, nguồn không đổi
    [Fact]
    public void BR010_Clone_without_start_date_is_rejected()
    {
        var source = Source();

        var error = Assert.Throws<DomainException>(() => source.CloneTo(TargetProgram, TargetCoach, TargetStudent, null));

        Assert.Equal("phase.start_required", error.Code);
        Assert.Equal("Chọn ngày bắt đầu phase.", error.Message);
        Assert.Equal(SourceStart, source.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: tên, số tuần, số buổi mỗi tuần, mục tiêu, ghi chú lịch tuần bằng nguồn
    [Fact]
    public void BR015_Clone_keeps_name_weeks_sessions_goal_and_schedule_note()
    {
        var clone = CloneOf(Source());

        Assert.Equal(("PPL + Upper", 4, 4), (clone.Name, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015: nguồn không có mục tiêu / ghi chú → bản cũng không có
    [Fact]
    public void BR015_Clone_of_source_without_goal_has_no_goal()
    {
        var clone = CloneOf(Source(goal: null, note: null));

        Assert.Null(clone.Goal);
        Assert.Null(clone.ScheduleNote);
    }

    // @BR-f05c-nhan-ban-phase-008 @ADR-f05c-nhan-ban-phase-001: nhân bản không đổi nguồn (kể cả khi đích là chính chủ nguồn)
    [Fact]
    public void BR008_Cloning_leaves_the_source_unchanged()
    {
        var source = Source();
        var before = (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status);

        var clone = source.CloneTo(source.ProgramId, source.CoachId, source.StudentId, CloneStart);

        Assert.Equal(before, (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status));
        Assert.Equal((source.ProgramId, source.StudentId, source.Name), (clone.ProgramId, clone.StudentId, clone.Name));
        Assert.NotEqual(source.Id, clone.Id);
    }

    // @BR-f05c-nhan-ban-phase-007: mỗi lần gọi là một phase mới, hai lần → hai Id khác nhau
    [Fact]
    public void BR007_Each_clone_is_a_separate_phase()
    {
        var source = Source();

        Assert.NotEqual(CloneOf(source).Id, CloneOf(source).Id);
    }

    private static readonly Guid HackSquatId = Guid.NewGuid();
    private static readonly Guid LegCurlId = Guid.NewGuid();

    private static readonly ExerciseSnapshot HackSquat =
        new("Hack Squat", "Đùi trước", "Machine", "https://www.youtube.com/watch?v=hack-squat-cu");

    private static readonly ExerciseSnapshot LegCurl = new("Leg Curl", "Đùi sau", "Machine", null);

    /// <summary>
    /// Nguồn có 4 buổi: Push (thứ Hai), Pull (thứ Ba), Legs (thứ Sáu — Hack Squat, Leg Curl, Hack Squat lần hai), Upper (chưa xếp).
    /// </summary>
    private static Phase SourceWithSessions()
    {
        var source = Source();
        var library = new Dictionary<Guid, ExerciseSnapshot> { [HackSquatId] = HackSquat, [LegCurlId] = LegCurl };
        source.ReplaceSessions(
        [
            new SessionDraft(null, "Push", "PUSH", "Ngực, vai trước", 60, "Khởi động vai", 0, []),
            new SessionDraft(null, "Pull", "PULL", "Lưng xô", 45, null, 1, []),
            new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 75, "Giữ lưng thẳng", 4,
            [
                new SessionExerciseDraft(null, HackSquatId, 3, "6-8", "1-2", null, 150, "Chân hẹp"),
                new SessionExerciseDraft(null, LegCurlId, 3, "10-12", null, null, null, null),
                new SessionExerciseDraft(null, HackSquatId, 2, "12-15", "2-3", null, 90, "Back-off"),
            ]),
            new SessionDraft(null, "Upper", "UPPER", null, null, null, null, []),
        ], id => library.GetValueOrDefault(id), _ => PlanDose.Default);
        return source;
    }

    private static object SessionShape(PhaseSession s) =>
        (s.Position, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday);

    private static object RowShape(SessionExercise e) => (e.Position, e.ExerciseId, e.Snapshot, e.Dose, e.Note);

    /// <summary>Lệnh lưu giữ mọi buổi/dòng (giữ Id, dòng cũ giữ bản chụp), đổi Sets của dòng <paramref name="exercise"/>.</summary>
    private static IReadOnlyList<SessionDraft> KeepWithSets(Phase phase, string exercise, int sets) => phase.Sessions
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups,
            s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId,
                e.Snapshot.Name == exercise ? sets : e.Dose.Sets, e.Dose.Reps, e.Dose.Rir, null, e.Dose.RestSeconds, e.Note)).ToList()))
        .ToList();

    // @BR-f05c-nhan-ban-phase-016 @ADR-f05c-nhan-ban-phase-001: đủ buổi, đúng thứ tự, giữ tên, kiểu, nhóm cơ, thời lượng, ghi chú
    [Fact]
    public void BR016_Clone_has_every_session_in_order_with_its_details()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        Assert.Equal(new[] { "Push", "Pull", "Legs", "Upper" }, clone.Sessions.Select(s => s.Name));
        Assert.Equal(source.Sessions.Select(SessionShape), clone.Sessions.Select(SessionShape));
    }

    // @ADR-f05c-nhan-ban-phase-001: buổi và bài của bản đều có Id mới, không Id nào trùng nguồn
    [Fact]
    public void ADR001_Copied_sessions_and_rows_get_new_ids()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        var sourceIds = source.Sessions.Select(s => s.Id).Concat(source.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToHashSet();
        var cloneIds = clone.Sessions.Select(s => s.Id).Concat(clone.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToList();
        Assert.Equal(7, cloneIds.Count);
        Assert.Equal(cloneIds.Count, cloneIds.Distinct().Count());
        Assert.DoesNotContain(cloneIds, sourceIds.Contains);
        Assert.DoesNotContain(Guid.Empty, cloneIds);
    }

    // @BR-f05c-nhan-ban-phase-017: cùng thứ trong lịch tuần mẫu; buổi chưa xếp ngày vẫn chưa xếp
    [Fact]
    public void BR017_Clone_keeps_the_weekly_template()
    {
        var clone = CloneOf(SourceWithSessions());

        Assert.Equal(new int?[] { 0, 1, 4, null }, clone.Sessions.Select(s => s.Weekday));
        Assert.Null(clone.Sessions.Single(s => s.Name == "Upper").Weekday);
    }

    // @BR-f05c-nhan-ban-phase-018: đủ bài theo thứ tự, mỗi bài giữ Sets, Reps, RIR/RPE, nghỉ, ghi chú; bài lặp được chép cả hai
    [Fact]
    public void BR018_Clone_keeps_rows_doses_and_repeated_exercises()
    {
        var source = SourceWithSessions();

        var legs = CloneOf(source).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(source.Sessions.Single(s => s.Name == "Legs").Exercises.Select(RowShape), legs.Exercises.Select(RowShape));
        Assert.Equal(new[] { HackSquatId, LegCurlId, HackSquatId }, legs.Exercises.Select(e => e.ExerciseId));
        Assert.Equal(new PlanDose(3, "6-8", "1-2", 150), legs.Exercises[0].Dose);
        Assert.Equal(("Chân hẹp", new PlanDose(2, "12-15", "2-3", 90), "Back-off"),
            (legs.Exercises[0].Note, legs.Exercises[2].Dose, legs.Exercises[2].Note));
        Assert.All(CloneOf(source).Sessions.Where(s => s.Name != "Legs"), s => Assert.Empty(s.Exercises));
    }

    // @BR-f05c-nhan-ban-phase-019: bản chụp bài (tên, nhóm cơ, dụng cụ, link video) chép nguyên từ nguồn — CloneTo không nhận
    // thư viện nên bài đã sửa/ẩn trong thư viện không ảnh hưởng (OQ-06)
    [Fact]
    public void BR019_Clone_keeps_the_exercise_snapshot_of_the_source()
    {
        var legs = CloneOf(SourceWithSessions()).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(new[] { HackSquat, LegCurl, HackSquat }, legs.Exercises.Select(e => e.Snapshot));
        Assert.Equal("https://www.youtube.com/watch?v=hack-squat-cu", legs.Exercises[0].Snapshot.VideoUrl);
    }

    // @BR-f05c-nhan-ban-phase-027: sửa bài trong bản A không đổi nguồn và bản B
    [Fact]
    public void BR027_Editing_a_clone_changes_neither_the_source_nor_another_clone()
    {
        var source = SourceWithSessions();
        var cloneA = CloneOf(source);
        var cloneB = CloneOf(source);

        cloneA.ReplaceSessions(KeepWithSets(cloneA, "Hack Squat", 4));

        static int FirstHackSquatSets(Phase p) =>
            p.Sessions.Single(s => s.Name == "Legs").Exercises.First(e => e.Snapshot.Name == "Hack Squat").Dose.Sets;
        Assert.Equal(4, FirstHackSquatSets(cloneA));
        Assert.Equal(3, FirstHackSquatSets(source));
        Assert.Equal(3, FirstHackSquatSets(cloneB));
    }

    // @BR-f05c-nhan-ban-phase-028 @ADR-f05c-nhan-ban-phase-001: bỏ buổi ở nguồn sau khi nhân bản không đổi bản (không dùng chung
    // đối tượng buổi/bài)
    [Fact]
    public void BR028_Editing_the_source_after_cloning_leaves_the_clone_unchanged()
    {
        var source = SourceWithSessions();
        var clone = CloneOf(source);

        source.ReplaceSessions(KeepWithSets(source, "Hack Squat", 5).Where(s => s.Name != "Legs").ToList());

        Assert.DoesNotContain(source.Sessions, s => s.Name == "Legs");
        var legs = clone.Sessions.Single(s => s.Name == "Legs");
        Assert.Equal(3, legs.Exercises.Count);
        Assert.Equal(3, legs.Exercises[0].Dose.Sets);
    }

    // ===== Task 3: thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, check-in =====

    private static readonly Guid MenuUcGa = Guid.NewGuid();
    private static readonly Guid MenuCaTrang = Guid.NewGuid();
    private static readonly Guid MenuComTrang = Guid.NewGuid();
    private static readonly Guid MenuHanhNhan = Guid.NewGuid();
    private static readonly Guid MenuTrungGa = Guid.NewGuid();
    private static readonly Guid MenuMuoi = Guid.NewGuid();
    private static readonly Guid MenuHackSquat = Guid.NewGuid();
    private static readonly DateOnly MenuCloneStart = new(2026, 12, 8);

    // Thư viện giả của từng test (xUnit tạo instance mới mỗi test): sửa/ẩn thực phẩm = đổi/xoá khỏi từ điển
    private readonly Dictionary<Guid, FoodSnapshot> _menuLibrary = new()
    {
        [MenuUcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [MenuCaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [MenuComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [MenuHanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
        [MenuTrungGa] = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m)),
        [MenuMuoi] = new("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null), // không tính macro
    };

    private static Phase MenuSource() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, "Giảm mỡ", "Nghỉ thứ Tư"));

    private static Phase MenuCloneOf(Phase source) =>
        source.CloneTo(Guid.NewGuid(), source.CoachId, Guid.NewGuid(), MenuCloneStart);

    private static MealItemDraft MenuItem(Guid food, decimal quantity) => new(null, null, food, quantity);

    private void MenuSave(Phase phase, params MealDraft[] meals) => phase.ReplaceMenu(meals, _menuLibrary.GetValueOrDefault);

    /// <summary>Thực đơn hiện tại thành bản nháp giữ Id + lineage (như web gửi lại khi "Lưu nháp").</summary>
    private static List<MealDraft> MenuCurrent(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>"Về thực đơn gốc" như web: chép bản gốc, bỏ Id hiện tại, mang lineage của bản gốc.</summary>
    private static List<MealDraft> MenuRestore(Phase phase) => phase.OriginalMeals
        .Select(m => new MealDraft(null, m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(null, i.Id, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>Nguồn chuẩn: 2 bữa (bữa sáng có giờ), chốt gốc, rồi đổi Ức gà → Cá trắng (giữ Id + lineage) và bỏ Hạnh nhân khỏi Bữa sáng.</summary>
    private Phase MenuPinnedAndEdited()
    {
        var source = MenuSource();
        MenuSave(source,
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0),
                [MenuItem(MenuTrungGa, 2m), MenuItem(MenuHanhNhan, 20m)]),
            new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m), MenuItem(MenuComTrang, 250m)]));
        source.PinOriginalMenu();
        var edited = MenuCurrent(source);
        edited[0] = edited[0] with { Items = [edited[0].Items[0]] };
        edited[1] = edited[1] with { Items = [edited[1].Items[0] with { FoodId = MenuCaTrang }, edited[1].Items[1]] };
        source.ReplaceMenu(edited, _menuLibrary.GetValueOrDefault);
        return source;
    }

    private static string MenuShape(Meal m) =>
        $"{m.Position}|{m.Name}|{m.Time}|" + string.Join(";", m.Items.Select(i => $"{i.Position}:{i.FoodId}:{i.Snapshot}:{i.Quantity.Value}"));

    private static string MenuShape(OriginalMeal m) =>
        $"{m.Position}|{m.Name}|{m.Time}|" + string.Join(";", m.Items.Select(i => $"{i.Position}:{i.FoodId}:{i.Snapshot}:{i.Quantity.Value}"));

    // @BR-f05c-nhan-ban-phase-020: đủ bữa, đúng thứ tự, tên, giờ ăn, món theo thứ tự với lượng; Id mới ở mọi dòng
    [Fact]
    public void BR020_Clone_copies_meals_in_order_with_time_items_and_quantities()
    {
        var source = MenuSource();
        MenuSave(source,
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0),
                [MenuItem(MenuTrungGa, 2m), MenuItem(MenuComTrang, 50m)]),
            new MealDraft(null, null, "Bữa trưa", new TimeOnly(12, 0), null, [MenuItem(MenuUcGa, 200m)]),
            new MealDraft(null, null, "Bữa phụ", null, null, []));

        var clone = MenuCloneOf(source);

        Assert.Equal(source.Meals.Select(MenuShape), clone.Meals.Select(MenuShape));
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa", "Bữa phụ" }, clone.Meals.Select(m => m.Name));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), clone.Meals[0].Time);
        Assert.Equal(new MealTime(new TimeOnly(12, 0), null), clone.Meals[1].Time);
        Assert.Null(clone.Meals[2].Time);
        Assert.Empty(clone.Meals[2].Items);
        Assert.Empty(clone.Meals.Select(m => m.Id).Intersect(source.Meals.Select(m => m.Id)));
        Assert.Empty(clone.Meals.SelectMany(m => m.Items).Select(i => i.Id)
            .Intersect(source.Meals.SelectMany(m => m.Items).Select(i => i.Id)));
    }

    // @BR-f05c-nhan-ban-phase-020: nguồn chưa có thực đơn → bản chưa có bữa nào
    [Fact]
    public void BR020_Clone_of_phase_without_menu_has_no_meals()
    {
        var clone = MenuCloneOf(MenuSource());

        Assert.Empty(clone.Meals);
        Assert.Equal(MacroAmounts.Zero, clone.MenuTotals);
    }

    // @BR-f05c-nhan-ban-phase-021 @ADR-f05c-nhan-ban-phase-001: bản chụp chép từ nguồn — thư viện đã sửa Protein và đã ẩn thực phẩm
    // không ảnh hưởng (CloneTo không nhận thư viện nên không thể đọc lại)
    [Fact]
    public void BR021_Clone_keeps_food_snapshots_even_after_library_changed_or_hidden()
    {
        var source = MenuSource();
        MenuSave(source, new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m), MenuItem(MenuMuoi, 2m)]));
        _menuLibrary[MenuUcGa] = _menuLibrary[MenuUcGa] with { Nutrition = new FoodNutrition(120m, 0m, 2.6m, 23m) };
        _menuLibrary.Remove(MenuMuoi);

        var clone = MenuCloneOf(source);

        var items = clone.Meals[0].Items;
        Assert.Equal(22.5m, items[0].Snapshot.Nutrition!.Protein);
        Assert.Equal(source.Meals[0].Items[0].Snapshot, items[0].Snapshot);
        Assert.Equal(new FoodSnapshot("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null), items[1].Snapshot);
        Assert.Equal(source.MenuTotals, clone.MenuTotals);
        Assert.Equal(45m, clone.MenuTotals.Protein); // 22,5 × 200 / 100; muối không tính macro
    }

    // @BR-f05c-nhan-ban-phase-022: thực đơn gốc y hệt (bữa, giờ ăn, món, lượng, thứ tự, bản chụp), Id mới
    [Fact]
    public void BR022_Clone_copies_original_menu_identically()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        Assert.True(clone.HasOriginalMenu);
        Assert.Equal(source.OriginalMeals.Select(MenuShape), clone.OriginalMeals.Select(MenuShape));
        Assert.Equal(source.OriginalMeals.Select(m => m.Totals), clone.OriginalMeals.Select(m => m.Totals));
        Assert.Empty(clone.OriginalMeals.Select(m => m.Id).Intersect(source.OriginalMeals.Select(m => m.Id)));
        Assert.Empty(clone.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id)
            .Intersect(source.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id)));
    }

    // @BR-f05c-nhan-ban-phase-022: nguồn chưa chốt → bản chưa có thực đơn gốc, không lineage
    [Fact]
    public void BR022_Clone_of_unpinned_phase_has_no_original_menu()
    {
        var source = MenuSource();
        MenuSave(source, new MealDraft(null, null, "Bữa trưa", null, null, [MenuItem(MenuUcGa, 200m)]));

        var clone = MenuCloneOf(source);

        Assert.False(clone.HasOriginalMenu);
        Assert.All(clone.Meals, m => Assert.Null(m.OriginalMealId));
        Assert.All(clone.Meals.SelectMany(m => m.Items), i => Assert.Null(i.OriginalItemId));
    }

    // @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: lineage của bản trỏ vào thực đơn gốc CỦA BẢN (remap), không trỏ về nguồn
    [Fact]
    public void BR023_Clone_lineage_points_to_the_clone_original_menu()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        var originalMealIds = clone.OriginalMeals.Select(m => m.Id).ToHashSet();
        var originalItemIds = clone.OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id).ToHashSet();
        Assert.All(clone.Meals, m => Assert.Contains(m.OriginalMealId!.Value, originalMealIds));
        Assert.All(clone.Meals.SelectMany(m => m.Items), i => Assert.Contains(i.OriginalItemId!.Value, originalItemIds));
        // cùng vị trí: bữa/món của bản trỏ bữa/món gốc ở cùng vị trí như nguồn
        Assert.Equal(
            source.Meals.Select(m => source.OriginalMeals.Single(o => o.Id == m.OriginalMealId).Position),
            clone.Meals.Select(m => clone.OriginalMeals.Single(o => o.Id == m.OriginalMealId).Position));
        Assert.Equal(
            source.Meals.SelectMany(m => m.Items).Select(i => source.OriginalMeals.SelectMany(o => o.Items).Single(o => o.Id == i.OriginalItemId).FoodId),
            clone.Meals.SelectMany(m => m.Items).Select(i => clone.OriginalMeals.SelectMany(o => o.Items).Single(o => o.Id == i.OriginalItemId).FoodId));
    }

    // @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: MenuComparison trên bản cho đúng các cờ khác gốc như nguồn —
    // chỉ món "Cá trắng" (đổi từ Ức gà) và bữa "Bữa sáng" (bỏ Hạnh nhân)
    [Fact]
    public void BR023_Clone_marks_the_same_items_and_meals_as_differing_from_original()
    {
        var source = MenuPinnedAndEdited();

        var clone = MenuCloneOf(source);

        var sourceDiff = MenuComparison.Compare(source.Meals, source.OriginalMeals);
        var cloneDiff = MenuComparison.Compare(clone.Meals, clone.OriginalMeals);
        Assert.Equal(new[] { "Bữa sáng" }, clone.Meals.Where(m => cloneDiff.DifferentMealIds.Contains(m.Id)).Select(m => m.Name));
        Assert.Equal(new[] { "Cá trắng" },
            clone.Meals.SelectMany(m => m.Items).Where(i => cloneDiff.DifferentItemIds.Contains(i.Id)).Select(i => i.Snapshot.Name));
        Assert.Equal(
            source.Meals.Select(m => sourceDiff.DifferentMealIds.Contains(m.Id)),
            clone.Meals.Select(m => cloneDiff.DifferentMealIds.Contains(m.Id)));
        Assert.Equal(
            source.Meals.SelectMany(m => m.Items).Select(i => sourceDiff.DifferentItemIds.Contains(i.Id)),
            clone.Meals.SelectMany(m => m.Items).Select(i => cloneDiff.DifferentItemIds.Contains(i.Id)));
        Assert.Equal(sourceDiff.Identical, cloneDiff.Identical);
    }

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023: "về thực đơn gốc" trên bản cho ra đúng thực đơn gốc của nguồn — kể cả
    // khi thư viện trống (bản chụp lấy từ thực đơn gốc của BẢN qua lineage đã remap)
    [Fact]
    public void BR023_Restoring_the_clone_gives_the_source_original_menu()
    {
        var source = MenuPinnedAndEdited();
        var clone = MenuCloneOf(source);

        clone.ReplaceMenu(MenuRestore(clone), _ => null);

        Assert.Equal(source.OriginalMeals.Select(MenuShape), clone.Meals.Select(m => MenuShape(m)));
        Assert.True(MenuComparison.Compare(clone.Meals, clone.OriginalMeals).Identical);
    }

    // @BR-f05c-nhan-ban-phase-024: thực phẩm bổ sung theo thứ tự, đủ tên, liều, nhóm, thời điểm
    [Fact]
    public void BR024_Clone_copies_supplements_in_order()
    {
        var source = MenuSource();
        source.ReplaceSupplements([
            new SupplementDraft("Creatine", "5 gram", "PreWorkout", "Trước buổi tập"),
            new SupplementDraft("Omega 3", null, "Micronutrient", null),
        ]);

        var clone = MenuCloneOf(source);

        Assert.Equal(
            new (int, string, string?, SupplementGroup, string?)[]
            {
                (1, "Creatine", "5 gram", SupplementGroup.PreWorkout, "Trước buổi tập"),
                (2, "Omega 3", null, SupplementGroup.Micronutrient, null),
            },
            clone.Supplements.Select(s => (s.Position, s.Name, s.Dose, s.Group, s.Timing)));
        Assert.Empty(clone.Supplements.Select(s => s.Id).Intersect(source.Supplements.Select(s => s.Id)));
    }

    // @BR-f05c-nhan-ban-phase-025: cùng chỉ tiêu hoạt động và cùng tập chỉ số check-in
    [Fact]
    public void BR025_Clone_copies_targets_and_check_in_metrics()
    {
        var source = MenuSource();
        source.SetTargets(ActivityTargets.Create(
            ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000),
            ActivityTarget.Create(TargetType.Sleep, "AtLeast", 7, null),
            null, null, "Giảm 0,2–0,3 kg/tuần"));
        source.SetCheckInMetrics(CheckInMetric.Weight | CheckInMetric.Waist);

        var clone = MenuCloneOf(source);

        Assert.Equal(source.Targets, clone.Targets);
        Assert.Equal(new ActivityTarget(TargetKind.Range, 10000, 12000), clone.Targets.Steps);
        Assert.Equal("Giảm 0,2–0,3 kg/tuần", clone.Targets.Weight);
        Assert.Equal(CheckInMetric.Weight | CheckInMetric.Waist, clone.CheckInMetrics);
    }

    // @BR-f05c-nhan-ban-phase-025: nguồn không chọn chỉ số check-in nào → bản cũng không, KHÔNG nhận mặc định của CreateDraft
    [Fact]
    public void BR025_Clone_keeps_empty_check_in_metrics_instead_of_the_default()
    {
        var source = MenuSource();
        source.SetCheckInMetrics(CheckInMetric.None);

        var clone = MenuCloneOf(source);

        Assert.Equal(CheckInMetric.None, clone.CheckInMetrics);
        Assert.Equal(ActivityTargets.Empty, clone.Targets);
    }

    // @BR-f05c-nhan-ban-phase-028: sửa thực đơn / thực phẩm bổ sung của nguồn sau khi nhân bản không đổi bản, và ngược lại
    [Fact]
    public void BR028_Editing_source_menu_does_not_change_the_clone_and_vice_versa()
    {
        var source = MenuPinnedAndEdited();
        source.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", null)]);
        var clone = MenuCloneOf(source);
        var cloneBefore = clone.Meals.Select(MenuShape).ToList();
        var sourceBefore = source.Meals.Select(MenuShape).ToList();

        var swapped = MenuCurrent(source);
        swapped[1] = swapped[1] with { Items = [swapped[1].Items[0] with { FoodId = MenuUcGa }] };
        source.ReplaceMenu(swapped, _menuLibrary.GetValueOrDefault);
        source.ReplaceSupplements([]);

        Assert.Equal(cloneBefore, clone.Meals.Select(MenuShape));
        Assert.Equal("Creatine", Assert.Single(clone.Supplements).Name);

        clone.ReplaceMenu([new MealDraft(null, null, "Bữa mới", null, null, [MenuItem(MenuComTrang, 100m)])], _menuLibrary.GetValueOrDefault);
        clone.PinOriginalMenu();

        Assert.NotEqual(sourceBefore, source.Meals.Select(MenuShape)); // nguồn đã đổi ở bước trên…
        Assert.Equal(2, source.Meals.Count);                            // …nhưng không nhận thay đổi của bản
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, source.OriginalMeals.Select(m => m.Name));
    }

    private static readonly HashSet<string> MenuCloneIdentity =
    [
        "Id", "ProgramId", "CoachId", "StudentId", "StartDate", "EndDate", "Timeline", "Status", "Version", "DomainEvents",
        "OriginalMealId", "OriginalItemId",
    ];

    /// <summary>So mọi thuộc tính public (đệ quy vào dòng con) trừ định danh / ngày / trạng thái / lineage; dòng con phải có Id mới.</summary>
    private static void MenuAssertSameContent(object source, object copy, string path)
    {
        Assert.Equal(source.GetType(), copy.GetType());
        foreach (var property in source.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (MenuCloneIdentity.Contains(property.Name) || property.GetIndexParameters().Length > 0)
                continue;
            var (a, b) = (property.GetValue(source), property.GetValue(copy));
            var where = $"{path}.{property.Name}";
            if (a is System.Collections.IEnumerable listA and not string && b is System.Collections.IEnumerable listB)
            {
                var (rowsA, rowsB) = (listA.Cast<object>().ToList(), listB.Cast<object>().ToList());
                Assert.True(rowsA.Count == rowsB.Count, $"{where}: {rowsA.Count} ≠ {rowsB.Count} dòng");
                for (var i = 0; i < rowsA.Count; i++)
                {
                    if (rowsA[i] is Coaching.Domain.Common.Entity<Guid> rowA && rowsB[i] is Coaching.Domain.Common.Entity<Guid> rowB)
                    {
                        Assert.True(rowA.Id != rowB.Id, $"{where}[{i}]: bản nhân bản dùng lại Id của nguồn");
                        MenuAssertSameContent(rowA, rowB, $"{where}[{i}]");
                    }
                    else
                    {
                        Assert.True(Equals(rowsA[i], rowsB[i]), $"{where}[{i}]: {rowsA[i]} ≠ {rowsB[i]}");
                    }
                }
            }
            else
            {
                Assert.True(Equals(a, b), $"{where}: {a} ≠ {b}");
            }
        }
    }

    // @BR-f05c-nhan-ban-phase-020 … @BR-f05c-nhan-ban-phase-025 @ADR-f05c-nhan-ban-phase-001: chốt chống quên trường (Risk §7) —
    // mọi thuộc tính public của Phase và mọi dòng con (buổi, bài, bữa, món, bữa/món gốc, thực phẩm bổ sung) bằng nguồn
    [Fact]
    public void BR020_BR025_Clone_copies_every_public_content_property()
    {
        var source = MenuPinnedAndEdited();
        source.ReplaceSessions(
            [
                new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 60, "Khởi động 10 phút", 0,
                    [new SessionExerciseDraft(null, MenuHackSquat, 4, "6-8", "1-2", null, 150, "Xuống chậm 3 giây")]),
                new SessionDraft(null, "Cardio", null, null, null, null, null, []),
            ],
            id => id == MenuHackSquat ? new ExerciseSnapshot("Hack Squat", "Đùi trước", "Máy", "https://youtu.be/hack") : null,
            _ => PlanDose.Default);
        source.ReplaceSupplements([new SupplementDraft("Creatine", "5 gram", "PreWorkout", "Trước buổi tập")]);
        source.SetTargets(ActivityTargets.Create(ActivityTarget.Create(TargetType.Steps, "Range", 10000, 12000), null, null, null, "Giữ cân"));
        source.SetCheckInMetrics(CheckInMetric.Waist);

        var clone = MenuCloneOf(source);

        MenuAssertSameContent(source, clone, nameof(Phase));
        Assert.Equal(MenuCloneStart, clone.StartDate);
        Assert.Equal(PhaseStatus.Draft, clone.Status);
    }
}
