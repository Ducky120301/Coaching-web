namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-001: bản chụp trọn nội dung phase của một phiên bản — mọi thứ coach soạn, trừ ngày bắt đầu và số tuần
/// (@BR-f06b-phien-ban-giao-an-003). Thứ tự danh sách = Position 1..n. Id dòng con giữ lại để editor sửa bản chờ mà dòng cũ vẫn giữ bản chụp thư
/// viện; so "y hệt" (<see cref="SameAs"/>) bỏ qua Id. Bất biến (record) — phiên bản cũ không bao giờ bị đổi (@BR-f06b-phien-ban-giao-an-018).
/// </summary>
public sealed record PhaseContent(
    string Name,
    string? Goal,
    string? ScheduleNote,
    int SessionsPerWeek,
    IReadOnlyList<SessionContent> Sessions,
    IReadOnlyList<MealContent> Meals,
    IReadOnlyList<OriginalMealContent> OriginalMeals,
    IReadOnlyList<SupplementContent> Supplements,
    ActivityTargets Targets,
    CheckInMetric CheckInMetrics)
{
    // @ADR-f06b-phien-ban-giao-an-001: bản chụp cũ thiếu trường (cấu trúc phase thêm trường về sau) → danh sách rỗng / chưa đặt chỉ tiêu
    public IReadOnlyList<SessionContent> Sessions { get; init; } = Sessions ?? [];

    public IReadOnlyList<MealContent> Meals { get; init; } = Meals ?? [];

    public IReadOnlyList<OriginalMealContent> OriginalMeals { get; init; } = OriginalMeals ?? [];

    public IReadOnlyList<SupplementContent> Supplements { get; init; } = Supplements ?? [];

    public ActivityTargets Targets { get; init; } = Targets ?? ActivityTargets.Empty;

    /// <summary>@ADR-f11-hom-nay-lich-dinh-duong-001: buổi xếp vào thứ <paramref name="weekday"/> (0 = Thứ Hai … 6 = Chủ nhật) của lịch tuần mẫu; null = ngày nghỉ.</summary>
    public SessionContent? SessionAt(int weekday) => Sessions.FirstOrDefault(s => s.Weekday == weekday);

    /// <summary>@BR-f06b-phien-ban-giao-an-026 @ADR-f06b-phien-ban-giao-an-006: cùng nội dung (bỏ qua Id; lineage so theo vị trí trong bản gốc).</summary>
    public bool SameAs(PhaseContent other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Canonical().SequenceEqual(other.Canonical());
    }

    private IEnumerable<object?> Canonical()
    {
        yield return Name;
        yield return Goal;
        yield return ScheduleNote;
        yield return SessionsPerWeek;
        yield return Sessions.Count;
        foreach (var s in Sessions)
        {
            yield return s.Name;
            yield return s.Type;
            yield return s.MuscleGroups;
            yield return s.DurationMinutes;
            yield return s.Note;
            yield return s.Weekday;
            yield return s.Exercises.Count;
            foreach (var e in s.Exercises)
            {
                yield return e.ExerciseId;
                yield return e.Snapshot;
                yield return e.Dose;
                yield return e.Note;
            }
        }

        var originalMeals = IndexOf(OriginalMeals.Select(m => m.Id));
        var originalItems = IndexOf(OriginalMeals.SelectMany(m => m.Items).Select(i => i.Id));
        yield return OriginalMeals.Count;
        foreach (var m in OriginalMeals)
        {
            yield return m.Name;
            yield return m.StartTime;
            yield return m.EndTime;
            yield return m.Items.Count;
            foreach (var i in m.Items)
            {
                yield return i.FoodId;
                yield return i.Snapshot;
                yield return i.Quantity;
            }
        }

        yield return Meals.Count;
        foreach (var m in Meals)
        {
            yield return m.Name;
            yield return m.StartTime;
            yield return m.EndTime;
            yield return Position(m.OriginalMealId, originalMeals);
            yield return m.Items.Count;
            foreach (var i in m.Items)
            {
                yield return i.FoodId;
                yield return i.Snapshot;
                yield return i.Quantity;
                yield return Position(i.OriginalItemId, originalItems);
            }
        }

        yield return Supplements.Count;
        foreach (var s in Supplements)
            yield return s;
        yield return Targets;
        yield return CheckInMetrics;
    }

    private static Dictionary<Guid, int> IndexOf(IEnumerable<Guid> ids)
    {
        var index = new Dictionary<Guid, int>();
        foreach (var id in ids)
            index.TryAdd(id, index.Count);
        return index;
    }

    private static int Position(Guid? id, IReadOnlyDictionary<Guid, int> index) =>
        id is { } key && index.TryGetValue(key, out var position) ? position : -1;
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: buổi trong bản chụp (Weekday 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp).</summary>
public sealed record SessionContent(
    Guid Id,
    string Name,
    SessionType? Type,
    string? MuscleGroups,
    int? DurationMinutes,
    string? Note,
    int? Weekday,
    IReadOnlyList<SessionExerciseContent> Exercises)
{
    public IReadOnlyList<SessionExerciseContent> Exercises { get; init; } = Exercises ?? [];
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: dòng bài — bản chụp thư viện + liều lúc soạn phiên bản.</summary>
public sealed record SessionExerciseContent(Guid Id, Guid ExerciseId, ExerciseSnapshot Snapshot, PlanDose Dose, string? Note);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa — <see cref="OriginalMealId"/> trỏ bữa gốc trong cùng bản chụp.</summary>
public sealed record MealContent(
    Guid Id,
    string Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    Guid? OriginalMealId,
    IReadOnlyList<MealItemContent> Items)
{
    public IReadOnlyList<MealItemContent> Items { get; init; } = Items ?? [];
}

/// <summary>@ADR-f06b-phien-ban-giao-an-001: món — bản chụp thực phẩm + lượng theo đơn vị của bản chụp.</summary>
public sealed record MealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity, Guid? OriginalItemId);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa của thực đơn gốc đã chốt.</summary>
public sealed record OriginalMealContent(
    Guid Id,
    string Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    IReadOnlyList<OriginalMealItemContent> Items)
{
    public IReadOnlyList<OriginalMealItemContent> Items { get; init; } = Items ?? [];
}

public sealed record OriginalMealItemContent(Guid Id, Guid FoodId, FoodSnapshot Snapshot, decimal Quantity);

/// <summary>@ADR-f06b-phien-ban-giao-an-001: thực phẩm bổ sung (không Id — thay trọn mỗi lần lưu).</summary>
public sealed record SupplementContent(string Name, string? Dose, SupplementGroup Group, string? Timing);
