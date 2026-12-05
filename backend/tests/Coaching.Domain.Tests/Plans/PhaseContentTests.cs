using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseContentTests
{
    private static readonly DateOnly Start = new(2026, 11, 10);
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly FoodSnapshot UcGaSnapshot = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120, 0, 2.6m, 23));

    /// <summary>Phase Nháp có mọi loại nội dung: 5 buổi (PhaseFixtures), 1 bữa đã chốt gốc, 1 thực phẩm bổ sung, chỉ tiêu bước + cân nặng, check-in thêm vòng eo.</summary>
    private static Phase Full()
    {
        var phase = PhaseFixtures.Publishable(Start);
        phase.ReplaceMenu(
            [new MealDraft(null, null, "Bữa trưa", new TimeOnly(12, 0), new TimeOnly(13, 0), [new MealItemDraft(null, null, UcGa, 150m)])],
            id => id == UcGa ? UcGaSnapshot : null);
        phase.PinOriginalMenu();
        phase.ReplaceSupplements([new SupplementDraft("Whey", "1 scoop", "PostWorkout", null)]);
        phase.SetTargets(ActivityTargets.Create(new ActivityTarget(TargetKind.Exact, 10000m, null), null, null, null, "Giữ 70 kg"));
        phase.SetCheckInMetrics(CheckInMetrics.Default | CheckInMetric.Waist);
        return phase;
    }

    // @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-003: bản chụp có mọi nội dung coach soạn, không có ngày bắt đầu / số tuần
    [Fact]
    public void ADR001_Capture_holds_all_content_but_start_and_weeks()
    {
        var phase = Full();

        var content = phase.CaptureContent();

        Assert.Equal((phase.Name, phase.Goal, phase.ScheduleNote, phase.SessionsPerWeek),
            (content.Name, content.Goal, content.ScheduleNote, content.SessionsPerWeek));
        Assert.Equal(phase.Sessions.Select(s => (s.Id, s.Name, s.Weekday)), content.Sessions.Select(s => (s.Id, s.Name, s.Weekday)));
        Assert.Equal(phase.Sessions.SelectMany(s => s.Exercises).Select(e => (e.Id, e.Snapshot, e.Dose)),
            content.Sessions.SelectMany(s => s.Exercises).Select(e => (e.Id, e.Snapshot, e.Dose)));
        var item = Assert.Single(Assert.Single(content.Meals).Items);
        Assert.Equal((UcGaSnapshot, 150m), (item.Snapshot, item.Quantity));
        Assert.Equal(Assert.Single(content.OriginalMeals).Id, Assert.Single(content.Meals).OriginalMealId);
        Assert.Equal(new SupplementContent("Whey", "1 scoop", SupplementGroup.PostWorkout, null), Assert.Single(content.Supplements));
        Assert.Equal(phase.Targets, content.Targets);
        Assert.Equal(CheckInMetrics.Default | CheckInMetric.Waist, content.CheckInMetrics);
        Assert.DoesNotContain(typeof(PhaseContent).GetProperties(), p => p.Name is "StartDate" or "Weeks");
    }

    // @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-005: bản làm việc = phase Nháp tạm cùng Id / ngày / số tuần, cùng nội dung và Id dòng,
    // không mang phiên bản; chụp lại ra bản chụp y hệt
    [Fact]
    public void ADR001_Working_copy_round_trips_the_capture_with_the_same_row_ids()
    {
        var phase = Full();
        phase.Publish(Start, programHasRunning: false, startToday: false);

        var copy = phase.CreateWorkingCopy();

        Assert.Equal((phase.Id, phase.StartDate, phase.Weeks, PhaseStatus.Draft), (copy.Id, copy.StartDate, copy.Weeks, copy.Status));
        Assert.Empty(copy.Versions);
        Assert.True(copy.CaptureContent().SameAs(phase.CaptureContent()));
        Assert.Equal(phase.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id), copy.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id));
        Assert.Equal(phase.Meals.SelectMany(m => m.Items).Select(i => i.Id), copy.Meals.SelectMany(m => m.Items).Select(i => i.Id));
        Assert.Equal(phase.OriginalMeals.Single().Id, copy.Meals.Single().OriginalMealId);
    }

    // @BR-f06b-phien-ban-giao-an-018: sửa bản làm việc không đổi phase gốc lẫn bản chụp đã lấy trước đó
    [Fact]
    public void BR018_Editing_a_working_copy_never_changes_the_source_or_an_earlier_capture()
    {
        var phase = Full();
        var before = phase.CaptureContent();
        var copy = phase.CreateWorkingCopy();

        copy.UpdateInfo(new PhaseInfo("Phase 2 — giảm tải", copy.StartDate, copy.Weeks, copy.SessionsPerWeek, copy.Goal, copy.ScheduleNote));
        copy.ReplaceSessions(copy.Sessions.Select(s => new SessionDraft(s.Id, s.Name, null, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, 5, null, null, null, null, null)).ToList())).ToList());

        Assert.True(phase.CaptureContent().SameAs(before));
        Assert.Equal("Phase 3", before.Name);
        Assert.All(before.Sessions.SelectMany(s => s.Exercises), e => Assert.Equal(3, e.Dose.Sets));
        Assert.False(copy.CaptureContent().SameAs(before));
    }

    // @ADR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-026: "y hệt" so nội dung, không so Id (bổ sung / bản gốc nhận Id mới mỗi lần lưu)
    [Fact]
    public void ADR001_SameAs_ignores_ids_but_not_content()
    {
        var content = Full().CaptureContent();
        var reIded = content with
        {
            Sessions = content.Sessions
                .Select(s => s with { Id = Guid.NewGuid(), Exercises = s.Exercises.Select(e => e with { Id = Guid.NewGuid() }).ToList() })
                .ToList(),
        };
        var moved = content with { Sessions = [content.Sessions[0] with { Weekday = 6 }, .. content.Sessions.Skip(1)] };

        Assert.True(reIded.SameAs(content));
        Assert.False(moved.SameAs(content));
        Assert.False((content with { Goal = "Khác" }).SameAs(content));
    }

    private static string Serialized(PhaseContent content) => System.Text.Json.JsonSerializer.Serialize(content);

    // @ADR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-002: vòng chụp → áp → chụp giữ NGUYÊN mọi loại nội dung (kể cả Id dòng): tên / mục tiêu /
    // ghi chú lịch, buổi + bài + liều + ghi chú, bữa + món + thực đơn gốc (lineage), bổ sung, chỉ tiêu, check-in
    [Fact]
    public void ADR001_Capture_apply_capture_round_trip_holds_every_content_kind()
    {
        var phase = PhaseFixtures.Draft(Start, 4, 5, "Phase 3");
        phase.UpdateInfo(new PhaseInfo("Phase 3", Start, 4, 5, "Recomp", "Tuần 3 nghỉ vai"));
        phase.ReplaceSessions(
            [
                new SessionDraft(null, "Push", "PUSH", "Ngực, vai", 60, "Khởi động kỹ", 0,
                    [new SessionExerciseDraft(null, Guid.NewGuid(), 4, "10-12", "2", null, 90, "Chậm pha hạ"), new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, null)]),
                new SessionDraft(null, "Pull", null, null, null, null, 2, [new SessionExerciseDraft(null, Guid.NewGuid(), null, null, null, null, null, "Kéo sát")]),
            ],
            _ => PhaseFixtures.Snapshot, _ => PlanDose.Default);
        phase.ReplaceMenu(
            [
                new MealDraft(null, null, "Bữa trưa", new TimeOnly(12, 0), new TimeOnly(13, 0), [new MealItemDraft(null, null, UcGa, 150m)]),
                new MealDraft(null, null, "Bữa phụ", null, null, []),
            ],
            id => id == UcGa ? UcGaSnapshot : null);
        phase.PinOriginalMenu();
        phase.ReplaceSupplements([new SupplementDraft("Whey", "1 scoop", "PostWorkout", "Sau tập"), new SupplementDraft("Vitamin D", null, "Vitamin", null)]);
        phase.SetTargets(ActivityTargets.Create(new ActivityTarget(TargetKind.Exact, 10000m, null), null, null, null, "Giữ 70 kg"));
        phase.SetCheckInMetrics(CheckInMetrics.Default | CheckInMetric.Waist);
        var captured = phase.CaptureContent();

        var restored = phase.CreateWorkingCopy(captured).CaptureContent();
        var roundTrip = phase.CreateWorkingCopy(restored).CaptureContent();

        Assert.Equal(Serialized(captured), Serialized(restored));
        Assert.Equal(Serialized(captured), Serialized(roundTrip));
        Assert.True(restored.SameAs(captured));
        Assert.Equal(("Recomp", "Tuần 3 nghỉ vai", 2), (restored.Goal, restored.ScheduleNote, restored.Sessions.Count));
        Assert.Equal(2, restored.Sessions[0].Exercises.Count);
    }
}
