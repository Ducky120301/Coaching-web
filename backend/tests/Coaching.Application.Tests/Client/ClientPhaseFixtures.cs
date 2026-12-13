using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

/// <summary>Phase học viên dựng qua chính API Domain: nháp (1 buổi Push, thực đơn, thực phẩm bổ sung) → phát hành đúng ngày bắt đầu → Đang chạy.</summary>
internal static class ClientPhaseFixtures
{
    private static readonly Guid BenchId = Guid.NewGuid();

    public static Phase Running(DateOnly start,
        IReadOnlyList<(string Meal, TimeOnly? Time, (FoodSnapshot Food, decimal Quantity)[] Items)> meals,
        IReadOnlyList<SupplementDraft> supplements)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new PhaseInfo("Phase 1", start, 4, 1, null, null));
        phase.ReplaceSessions(
            [new SessionDraft(null, "Push", "PUSH", null, null, null, PhaseSession.WeekdayOf(start),
                [new SessionExerciseDraft(null, BenchId, 3, "8-10", null, null, null, null)])],
            id => id == BenchId ? new ExerciseSnapshot("Bench press", "Ngực", "Barbell", null) : null, _ => PlanDose.Default);
        var foods = new Dictionary<Guid, FoodSnapshot>();
        phase.ReplaceMenu(meals.Select(m => new MealDraft(null, null, m.Meal, m.Time, null, m.Items.Select(i =>
        {
            var foodId = Guid.NewGuid();
            foods[foodId] = i.Food;
            return new MealItemDraft(null, null, foodId, i.Quantity);
        }).ToList())).ToList(), id => foods.GetValueOrDefault(id));
        phase.ReplaceSupplements(supplements);
        phase.Publish(start, programHasRunning: false, startToday: false);
        Assert.Equal(PhaseStatus.Running, phase.Status);
        return phase;
    }

    /// <summary>Phiên bản mới hiệu lực <paramref name="effective"/>, tạo đúng hôm đó (áp dụng ngay).</summary>
    public static void AddVersion(Phase phase, DateOnly effective, Func<PhaseContent, PhaseContent> change) =>
        phase.CreateVersion(change(phase.LatestContent()), effective, "Đổi thực đơn", effective, Guid.NewGuid(),
            new DateTimeOffset(effective.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)));
}
