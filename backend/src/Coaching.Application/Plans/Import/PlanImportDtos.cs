namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-004 @ADR-f15-import-giao-an-claude-001: quyết định của coach gửi kèm file ở cả xem trước và tạo.
/// <see cref="Phases"/> = chỉ số phase được chọn (null = mọi phase — @BR-f15-import-giao-an-claude-006); <see cref="StartDate"/> null ở xem
/// trước = ngày trong file; ánh xạ tên theo khoá (Id null = bỏ mọi dòng tên đó); xác nhận theo id vấn đề (Value null = để trống).
/// </summary>
public sealed record PlanImportDecisions(
    IReadOnlyList<int>? Phases,
    DateOnly? StartDate,
    IReadOnlyList<PlanImportExerciseChoice>? Exercises,
    IReadOnlyList<PlanImportFoodChoice>? Foods,
    IReadOnlyList<PlanImportConfirmation>? Confirmations)
{
    public static readonly PlanImportDecisions None = new(null, null, null, null, null);
}

public sealed record PlanImportExerciseChoice(string Key, Guid? ExerciseId);

public sealed record PlanImportFoodChoice(string Key, Guid? FoodId);

public sealed record PlanImportConfirmation(string Id, string? Value);

/// <summary>Bản xem trước (tech-design API Contracts). Ngày "yyyy-MM-dd"; phase chưa chọn có StartDate/EndDate null.</summary>
public sealed record PlanImportPreviewDto(
    DateOnly? FileStartDate,
    DateOnly? SuggestedStartDate,
    IReadOnlyList<PlanImportPhaseDto> Phases,
    IReadOnlyList<PlanImportUnmatchedDto> Unmatched,
    IReadOnlyList<PlanImportIssueDto> Issues,
    IReadOnlyList<PlanImportViolationDto> Violations);

public sealed record PlanImportPhaseDto(
    int Index,
    string? Name,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool Selected,
    IReadOnlyList<PlanImportSessionDto> Sessions,
    IReadOnlyList<PlanImportMealDto> Meals,
    IReadOnlyList<PlanImportSupplementDto> Supplements,
    PlanImportTargetsDto Targets);

public sealed record PlanImportSessionDto(string Id, string? Name, int? Weekday, string? Type, string? MuscleGroups,
    IReadOnlyList<PlanImportExerciseDto> Exercises);

/// <summary>Một dòng bài: <see cref="ExerciseId"/> null = tên chưa khớp thư viện.</summary>
public sealed record PlanImportExerciseDto(string Id, string? FileName, string? Equipment, Guid? ExerciseId, string? LibraryName, int? Sets,
    string? Reps, string? Rir, int? RestSeconds, string? Note);

public sealed record PlanImportMealDto(string? Name, string? StartTime, string? EndTime, IReadOnlyList<PlanImportMealItemDto> Items);

/// <summary>Một món: <see cref="Unit"/> = đơn vị thư viện ("Gram"…), <see cref="Quantity"/> null = chưa có lượng hợp lệ.</summary>
public sealed record PlanImportMealItemDto(string Id, string? FileName, string? FileQuantity, Guid? FoodId, string? LibraryName, string? Unit,
    decimal? Quantity);

/// <summary><see cref="Group"/> = "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient" hoặc null (chưa chọn).</summary>
public sealed record PlanImportSupplementDto(string Id, string? Name, string? Dose, string? Group);

/// <summary>Giá trị chỉ tiêu dạng "từ" hoặc "từ-đến"; null = để trống.</summary>
public sealed record PlanImportTargetsDto(string? Steps, string? Water, string? Salt);

/// <summary>Một tên trong file chưa khớp thư viện (gộp theo khoá). Kind "exercise"|"food"; Reason theo <see cref="UnmatchedReasons"/>.</summary>
public sealed record PlanImportUnmatchedDto(string Key, string Kind, string FileName, string? Equipment, string Reason, int Usages);

/// <summary>
/// Một giá trị cần coach xác nhận (@ADR-f15-import-giao-an-claude-004). <see cref="Phase"/> = chỉ số phase; <see cref="Where"/> = "phase ·
/// buổi/bữa · bài/món"; <see cref="Options"/> = các mức cho chọn (null = ô nhập); <see cref="Unit"/> = đơn vị thư viện của lượng.
/// </summary>
public sealed record PlanImportIssueDto(string Id, int Phase, string Where, string Kind, string? FileValue, string? Suggestion,
    IReadOnlyList<string>? Options, string? Unit, bool Confirmed);

/// <summary>@BR-f15-import-giao-an-claude-030: mục thư viện đã chọn / đã khớp nhưng không còn đang hiện. Kind "exercise"|"food".</summary>
public sealed record PlanImportLibraryItemDto(string Kind, string Name);

/// <summary>@BR-f15-import-giao-an-claude-031: một vi phạm ràng buộc nội dung — <see cref="Phase"/> = chỉ số phase trong file (0..n-1).</summary>
public sealed record PlanImportViolationDto(int Phase, string Field, string Code, string Message);

public sealed record PlanImportCreatedDto(IReadOnlyList<Guid> PhaseIds);

/// <summary>Loại vấn đề cần xác nhận (mã gửi web).</summary>
public static class ImportIssueKinds
{
    public const string Sets = "sets";
    public const string Reps = "reps";
    public const string Rir = "rir";
    public const string Rest = "rest";
    public const string Quantity = "quantity";
    public const string Type = "type";
    public const string Target = "target";
    public const string Group = "group";
    public const string Note = "note";
    public const string Time = "time";
}
