using System.Globalization;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>Kết quả phân tích một file + quyết định với thư viện hiện tại của coach.</summary>
public sealed record PlanImportAnalysis(
    DateOnly? FileStartDate,
    DateOnly? StartDate,
    IReadOnlyList<AnalyzedPhase> Phases,
    IReadOnlyList<PlanImportUnmatchedDto> Unmatched,
    IReadOnlyList<PlanImportIssueDto> Issues,
    IReadOnlyList<PlanImportViolationDto> Violations,
    IReadOnlyList<PlanImportLibraryItemDto> LibraryChanged)
{
    public IReadOnlyList<AnalyzedPhase> Selected => Phases.Where(p => p.View.Selected).ToList();

    /// <summary>@BR-f15-import-giao-an-claude-029: id vấn đề chưa xác nhận ở phase được chọn.</summary>
    public IReadOnlyList<string> Pending => Issues.Where(i => !i.Confirmed).Select(i => i.Id).ToList();

    public PlanImportPreviewDto ToPreview() =>
        new(FileStartDate, StartDate, Phases.Select(p => p.View).ToList(), Unmatched, Issues, Violations);
}

/// <summary>Một phase của file: <see cref="View"/> cho màn xem trước, <see cref="Command"/> = thân "Lưu phase" dựng từ file + quyết định.</summary>
public sealed record AnalyzedPhase(PlanImportPhaseDto View, SavePhaseCommand Command);

/// <summary>Kết quả tra một tên: <see cref="Item"/> = mục thư viện dùng; <see cref="IsDropped"/> = coach bỏ mọi dòng tên đó; cả hai trống = chưa khớp.</summary>
internal sealed record Resolution<T>(T? Item, bool IsDropped) where T : class
{
    public static readonly Resolution<T> Dropped = new(null, true);
    public static readonly Resolution<T> Open = new(null, false);
}

/// <summary>
/// @ADR-f15-import-giao-an-claude-004 @ADR-f15-import-giao-an-claude-001: lõi dùng chung cho xem trước và tạo — file + quyết định + thư viện → mỗi phase một
/// <see cref="SavePhaseCommand"/> (ánh xạ tên, giá trị đã xác nhận hoặc gợi ý), tên chưa khớp, vấn đề cần xác nhận, vi phạm. Hàm thuần.
/// </summary>
public static class PlanImportAnalyzer
{
    private static readonly IReadOnlyList<string> SetsOptions = PlanDose.SetsAllowed.Select(s => s.ToString(CultureInfo.InvariantCulture)).ToList();
    private static readonly IReadOnlyList<string> RestOptions = PlanDose.RestAllowed.Select(s => s.ToString(CultureInfo.InvariantCulture)).ToList();
    // @BR-f15-import-giao-an-claude-024: Cân nặng, Bước, Ngủ, Tuân thủ (CheckInMetrics.Default theo thứ tự hiển thị)
    private static readonly IReadOnlyList<string?> DefaultCheckIn =
        CheckInMetrics.Order.Where(m => CheckInMetrics.Default.HasFlag(m)).Select(m => (string?)m.ToString()).ToList();
    private static readonly IReadOnlyList<string> GroupOptions = Enum.GetNames<SupplementGroup>();

    public static PlanImportAnalysis Analyze(ClaudePlanFile file, PlanImportDecisions decisions, ImportLibraryIndex library)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(decisions);
        ArgumentNullException.ThrowIfNull(library);

        var phases = file.Phases ?? [];
        // @BR-f15-import-giao-an-claude-006: vắng = mọi phase; [] = chưa chọn phase nào
        var selected = decisions.Phases is null
            ? Enumerable.Range(0, phases.Count).ToHashSet()
            : decisions.Phases.Where(i => i >= 0 && i < phases.Count).ToHashSet();
        // @BR-f15-import-giao-an-claude-008: phase đầu bắt đầu ngày coach chọn; gợi ý = ngày bắt đầu ghi trong file
        DateOnly? fileStart = DateOnly.TryParseExact(file.Client?.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
            out var parsed) ? parsed : null;
        var start = decisions.StartDate ?? fileStart;

        var context = new Context(decisions, library);
        var analyzed = new List<AnalyzedPhase>(phases.Count);
        var next = start;
        var overflowed = false;
        for (var i = 0; i < phases.Count; i++)
        {
            var isSelected = selected.Contains(i);
            var phaseStart = isSelected ? next : null;
            var end = EndOf(phaseStart, phases[i].Weeks);
            analyzed.Add(AnalyzePhase(i, phases[i], isSelected, phaseStart, end, context));
            if (!isSelected)
                continue;

            // @BR-f15-import-giao-an-claude-031: có ngày bắt đầu (coach / file) mà không tính được ngày của phase vì vượt lịch → vi phạm, không lỗi 500.
            // Số tuần ngoài 1–52 đã được ImportPhaseChecks báo (phase.weeks_out_of_range).
            var beyondCalendar = phaseStart is null ? overflowed : WeeksInRange(phases[i].Weeks) && end is null;
            if (beyondCalendar)
                context.Violations.Add(new PlanImportViolationDto(i, "startDate", "phase.dates_out_of_range",
                    "Ngày bắt đầu hoặc kết thúc của phase vượt quá giới hạn lịch."));

            // @BR-f15-import-giao-an-claude-009: phase được chọn kế tiếp bắt đầu ngay sau ngày kết thúc của phase được chọn liền trước; không
            // tính được ngày kết thúc (số tuần ngoài 1–52, vượt lịch) → phase sau không có ngày
            next = end is { } last && last < DateOnly.MaxValue ? last.AddDays(1) : null;
            overflowed = beyondCalendar || end == DateOnly.MaxValue;
        }

        return new PlanImportAnalysis(fileStart, start, analyzed, context.Unmatched, context.Issues, context.Violations, context.LibraryChanged);
    }

    private static AnalyzedPhase AnalyzePhase(int index, ClaudePhase phase, bool selected, DateOnly? start, DateOnly? end, Context context)
    {
        var days = phase.Schedule?.Days ?? [];
        var fileSessions = phase.Sessions ?? [];
        var sessions = new List<SessionDraft>(fileSessions.Count);
        var sessionViews = new List<PlanImportSessionDto>(fileSessions.Count);
        for (var j = 0; j < fileSessions.Count; j++)
        {
            var (draft, sessionView) = AnalyzeSession(index, j, phase.Name, fileSessions[j], days, selected, context);
            sessions.Add(draft);
            sessionViews.Add(sessionView);
        }

        var nutrition = AnalyzeNutrition(index, phase, selected, context);

        // @BR-f15-import-giao-an-claude-010 @ADR-f15-import-giao-an-claude-006 @BR-f15-import-giao-an-claude-024: thông tin theo file; thực
        // đơn của file chốt làm thực đơn gốc; chỉ số check-in là bộ mặc định
        var command = new SavePhaseCommand(phase.Name?.Trim(), start, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, sessions, null,
            Meals: nutrition.Meals, PinOriginalMenu: true, Supplements: nutrition.Supplements, Targets: nutrition.Targets,
            CheckInMetrics: DefaultCheckIn);
        var view = new PlanImportPhaseDto(index, phase.Name, phase.Weeks, phase.N, phase.Target, phase.Schedule?.Note, start,
            end, selected, sessionViews, nutrition.MealViews, nutrition.SupplementViews, nutrition.TargetViews);

        // @BR-f15-import-giao-an-claude-031 @ADR-f15-import-giao-an-claude-007: chỉ phase được chọn
        if (selected)
        {
            var names = fileSessions.Where(s => !string.IsNullOrEmpty(s.Key)).GroupBy(s => s.Key!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.Ordinal);
            context.Violations.AddRange(ImportPhaseChecks.Check(index, command, days, names));
        }

        return new AnalyzedPhase(view, command);
    }

    private static (SessionDraft Draft, PlanImportSessionDto View) AnalyzeSession(int phaseIndex, int index, string? phaseName,
        ClaudeSession session, IReadOnlyList<string?> days, bool selected, Context context)
    {
        var id = $"p{phaseIndex}.s{index}";
        var where = $"{phaseName} · {session.Name}";

        // @BR-f15-import-giao-an-claude-011: thứ đầu tiên của lịch tuần trỏ tới buổi; không có → chưa xếp thứ.
        // Buổi bị xếp vào 2 thứ trở lên không bị bỏ lặng lẽ: ImportPhaseChecks báo session.weekday_duplicate (chặn tạo).
        int? weekday = null;
        for (var d = 0; d < days.Count && weekday is null; d++)
        {
            if (!string.IsNullOrEmpty(session.Key) && string.Equals(days[d], session.Key, StringComparison.Ordinal))
                weekday = d;
        }

        // @BR-f15-import-giao-an-claude-020 @BR-f15-import-giao-an-claude-021: tên buổi giữ theo file
        var type = context.Resolve($"{id}.type", phaseIndex, where, ImportIssueKinds.Type, session.Code, ImportSuggestions.SessionType(session.Code),
            v => v is null || SessionTypes.AllCodes.Contains(v, StringComparer.OrdinalIgnoreCase), SessionTypes.AllCodes, null, selected);
        // Task 7 fix: mã coach xác nhận (có thể gõ chữ thường) → mã chuẩn của hệ thống
        type = SessionTypes.AllCodes.FirstOrDefault(c => string.Equals(c, type, StringComparison.OrdinalIgnoreCase)) ?? type;

        var rows = new List<SessionExerciseDraft>();
        var rowViews = new List<PlanImportExerciseDto>();
        var exercises = session.Exercises ?? [];
        for (var k = 0; k < exercises.Count; k++)
        {
            var exercise = exercises[k];
            var rowId = $"{id}.e{k}";
            var rowWhere = $"{where} · {exercise.Name}";

            // @BR-f15-import-giao-an-claude-012 @BR-f15-import-giao-an-claude-014: thứ tự bài theo file; tên bị bỏ → bỏ dòng
            var resolved = context.Exercise(exercise.Name, exercise.Option, selected);
            if (resolved.IsDropped)
                continue;

            // @BR-f15-import-giao-an-claude-016 @BR-f15-import-giao-an-claude-017: gợi ý theo liều mặc định của bài thư viện
            var fallback = resolved.Item?.DefaultDose ?? PlanDose.Default;
            var sets = context.Resolve($"{rowId}.sets", phaseIndex, rowWhere, ImportIssueKinds.Sets, exercise.Sets,
                ImportSuggestions.Sets(exercise.Sets, fallback.Sets), v => ToInt(v) is { } n && PlanDose.SetsAllowed.Contains(n),
                SetsOptions, null, selected);
            var reps = context.Resolve($"{rowId}.reps", phaseIndex, rowWhere, ImportIssueKinds.Reps, exercise.Reps,
                ImportSuggestions.Reps(exercise.Reps, fallback.Reps), v => ImportSuggestions.DoseCode(v) is { } c && PlanDose.RepsAllowed.Contains(c),
                PlanDose.RepsAllowed, null, selected);
            var rir = context.Resolve($"{rowId}.rir", phaseIndex, rowWhere, ImportIssueKinds.Rir, exercise.Rir,
                ImportSuggestions.Rir(exercise.Rir, fallback.Rir), v => ImportSuggestions.DoseCode(v) is { } c && PlanDose.RirAllowed.Contains(c),
                PlanDose.RirAllowed, null, selected);
            var rest = context.Resolve($"{rowId}.rest", phaseIndex, rowWhere, ImportIssueKinds.Rest, exercise.Rest,
                ImportSuggestions.Rest(exercise.Rest, fallback.RestSeconds), v => ToInt(v) is { } n && PlanDose.RestAllowed.Contains(n),
                RestOptions, null, selected);

            // @BR-f15-import-giao-an-claude-027
            var combined = ImportSuggestions.CombinedNote(exercise.Bench, exercise.Grip, exercise.Note);
            var note = context.Resolve($"{rowId}.note", phaseIndex, rowWhere, ImportIssueKinds.Note, combined, ImportSuggestions.ExerciseNote(combined),
                v => v is null || v.Trim().Length <= SessionExercise.NoteMaxLength, null, null, selected);

            var repsCode = ImportSuggestions.DoseCode(reps);
            var rirCode = ImportSuggestions.DoseCode(rir);
            if (resolved.Item is { } item)
                rows.Add(new SessionExerciseDraft(null, item.Id, ToInt(sets), repsCode, rirCode, null, ToInt(rest), note));
            rowViews.Add(new PlanImportExerciseDto(rowId, exercise.Name, exercise.Option, resolved.Item?.Id, resolved.Item?.Name, ToInt(sets),
                repsCode, rirCode, ToInt(rest), note));
        }

        return (new SessionDraft(null, session.Name, type, session.Muscles, null, null, weekday, rows),
            new PlanImportSessionDto(id, session.Name, weekday, type, session.Muscles, rowViews));
    }

    private static int? ToInt(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Ngày kết thúc; chỉ tính khi số tuần trong 1–52 và không vượt <see cref="DateOnly.MaxValue"/> (không thì null — không ném lỗi).</summary>
    private static DateOnly? EndOf(DateOnly? start, int? weeks) =>
        start is { } from && WeeksInRange(weeks) && from.DayNumber + 7L * weeks!.Value - 1 <= DateOnly.MaxValue.DayNumber
            ? PhaseTimeline.Of(from, weeks.Value).EndDate
            : null;

    private static bool WeeksInRange(int? weeks) => weeks is >= Phase.MinWeeks and <= Phase.MaxWeeks;

    private sealed record Nutrition(
        IReadOnlyList<MealCommand?> Meals,
        IReadOnlyList<SupplementCommand?> Supplements,
        TargetsCommand Targets,
        IReadOnlyList<PlanImportMealDto> MealViews,
        IReadOnlyList<PlanImportSupplementDto> SupplementViews,
        PlanImportTargetsDto TargetViews);

    private static Nutrition AnalyzeNutrition(int phaseIndex, ClaudePhase phase, bool selected, Context context)
    {
        var meals = new List<MealCommand?>();
        var mealViews = new List<PlanImportMealDto>();
        var fileMeals = phase.Nutrition?.Meals ?? [];
        for (var m = 0; m < fileMeals.Count; m++)
        {
            var meal = fileMeals[m];
            var items = new List<MealItemCommand?>();
            var itemViews = new List<PlanImportMealItemDto>();
            var fileItems = meal.Items ?? [];
            for (var n = 0; n < fileItems.Count; n++)
            {
                var item = fileItems[n];
                var itemId = $"p{phaseIndex}.m{m}.i{n}";
                // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014
                var resolved = context.Food(item.Name, selected);
                if (resolved.IsDropped)
                    continue;

                decimal? amount = null;
                if (resolved.Item is { } food)
                {
                    // @BR-f15-import-giao-an-claude-018 @BR-f15-import-giao-an-claude-019: lượng theo đơn vị của thực phẩm thư viện
                    var quantity = context.Resolve($"{itemId}.qty", phaseIndex, $"{phase.Name} · {meal.Name} · {item.Name}",
                        ImportIssueKinds.Quantity, item.Quantity, ImportSuggestions.Quantity(item.Quantity, food.Unit),
                        v => ImportSuggestions.TryQuantity(v, food.Unit) is not null, null, food.Unit.ToString(), selected);
                    amount = ImportSuggestions.TryQuantity(quantity, food.Unit);
                    items.Add(new MealItemCommand(null, null, food.Id, amount));
                }
                itemViews.Add(new PlanImportMealItemDto(itemId, item.Name, item.Quantity, resolved.Item?.Id, resolved.Item?.Name,
                    resolved.Item?.Unit.ToString(), amount));
            }

            // @BR-f15-import-giao-an-claude-028: giờ trống → bữa không có giờ; giờ không đọc được → vấn đề "time" chờ coach
            var startTime = MealTime(phaseIndex, m, "start", phase.Name, meal, meal.Time is { Count: > 0 } startTimes ? startTimes[0] : null,
                selected, context);
            var endTime = MealTime(phaseIndex, m, "end", phase.Name, meal, meal.Time is { Count: > 1 } endTimes ? endTimes[1] : null,
                selected, context);
            meals.Add(new MealCommand(null, null, meal.Name, startTime, endTime, items));
            mealViews.Add(new PlanImportMealDto(meal.Name, startTime, endTime, itemViews));
        }

        var supplements = new List<SupplementCommand?>();
        var supplementViews = new List<PlanImportSupplementDto>();
        var position = 0;
        foreach (var group in phase.Nutrition?.SuppGroups ?? [])
        {
            var known = ImportSuggestions.SupplementGroupOf(group.Title)?.ToString();
            foreach (var supplement in group.Items ?? [])
            {
                var supplementId = $"p{phaseIndex}.sup.{position++}";
                // @BR-f15-import-giao-an-claude-025 @BR-f15-import-giao-an-claude-026: tên, liều theo file; nhóm theo tiêu đề, lạ → coach chọn
                var code = context.Resolve($"{supplementId}.group", phaseIndex, $"{phase.Name} · {supplement.Name} ({group.Title})",
                    ImportIssueKinds.Group, group.Title, known is null ? ImportReading.Suggest(null) : ImportReading.Ok(known),
                    v => v is not null && GroupOptions.Contains(v), GroupOptions, null, selected);
                supplements.Add(new SupplementCommand(supplement.Name, supplement.Dose, code, null));
                supplementViews.Add(new PlanImportSupplementDto(supplementId, supplement.Name, supplement.Dose, code));
            }
        }

        // @BR-f15-import-giao-an-claude-022 @BR-f15-import-giao-an-claude-023: ngủ và cân nặng không có trong file → để trống
        var steps = Target(phaseIndex, phase.Name, "steps", "bước chân", phase.Targets?.Steps, TargetType.Steps, selected, context);
        var water = Target(phaseIndex, phase.Name, "water", "nước", phase.Targets?.Water, TargetType.Water, selected, context);
        var salt = Target(phaseIndex, phase.Name, "salt", "muối", phase.Targets?.Salt, TargetType.Salt, selected, context);
        var targets = new TargetsCommand(ImportSuggestions.ToTargetCommand(steps), null, ImportSuggestions.ToTargetCommand(water),
            ImportSuggestions.ToTargetCommand(salt), null);

        return new Nutrition(meals, supplements, targets, mealViews, supplementViews, new PlanImportTargetsDto(steps, water, salt));
    }

    // @BR-f15-import-giao-an-claude-028: giờ coach xác nhận ("7:15") chuẩn hoá về "HH:mm"
    private static string? MealTime(int phaseIndex, int mealIndex, string field, string? phaseName, ClaudeMeal meal, string? text, bool selected,
        Context context) =>
        ImportSuggestions.MealTime(context.Resolve($"p{phaseIndex}.m{mealIndex}.{field}", phaseIndex, $"{phaseName} · {meal.Name}",
            ImportIssueKinds.Time, text, ImportSuggestions.MealTime(text), ImportSuggestions.IsValidMealTime, null, null, selected)).Value;

    private static string? Target(int phaseIndex, string? phaseName, string field, string label, string? text, TargetType type, bool selected,
        Context context) =>
        context.Resolve($"p{phaseIndex}.target.{field}", phaseIndex, $"{phaseName} · Chỉ tiêu {label}", ImportIssueKinds.Target, text,
            ImportSuggestions.Target(text, type), v => ImportSuggestions.IsValidTarget(type, v), null, null, selected);

    /// <summary>Trạng thái một lần phân tích: quyết định đã gửi, tên chưa khớp (gộp theo khoá), vấn đề, vi phạm, mục thư viện đổi.</summary>
    private sealed class Context
    {
        private readonly ImportLibraryIndex _library;
        private readonly Dictionary<string, Guid?> _exerciseChoices;
        private readonly Dictionary<string, Guid?> _foodChoices;
        private readonly Dictionary<string, string?> _confirmations;
        // Task 7 fix: thứ tự xuất hiện cố định (danh sách + chỉ mục), không dựa vào thứ tự Dictionary.Values
        private readonly List<PlanImportUnmatchedDto> _unmatched = [];
        private readonly Dictionary<string, int> _unmatchedAt = new(StringComparer.Ordinal);
        private readonly List<PlanImportLibraryItemDto> _changed = [];
        private readonly HashSet<string> _changedSeen = new(StringComparer.Ordinal);

        public Context(PlanImportDecisions decisions, ImportLibraryIndex library)
        {
            _library = library;
            _exerciseChoices = Last(decisions.Exercises, c => c.Key, c => c.ExerciseId);
            _foodChoices = Last(decisions.Foods, c => c.Key, c => c.FoodId);
            _confirmations = Last(decisions.Confirmations, c => c.Id, c => c.Value);
        }

        public List<PlanImportIssueDto> Issues { get; } = [];

        public List<PlanImportViolationDto> Violations { get; } = [];

        public IReadOnlyList<PlanImportUnmatchedDto> Unmatched => _unmatched.ToList();

        public IReadOnlyList<PlanImportLibraryItemDto> LibraryChanged => _changed.ToList();

        // @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-030: mục coach chọn phải còn đang hiện; bài khớp lúc xem trước rồi
        // bị ẩn → "không còn trong thư viện"
        public Resolution<LibraryExercise> Exercise(string? fileName, string? equipment, bool counted)
        {
            var key = ImportLibraryIndex.ExerciseKey(fileName, equipment);
            if (_exerciseChoices.TryGetValue(key, out var chosen))
            {
                if (chosen is not { } id)
                    return Resolution<LibraryExercise>.Dropped;
                if (_library.VisibleExercise(id) is { } picked)
                    return new Resolution<LibraryExercise>(picked, false);
                if (counted)
                    AddChanged($"exercise|{id}", new PlanImportLibraryItemDto("exercise",
                        _library.ExerciseName(id) ?? ImportLibraryIndex.StripOrder(fileName)));
                return Resolution<LibraryExercise>.Open;
            }

            var match = _library.MatchExercise(fileName, equipment);
            if (match.Item is { } found)
                return new Resolution<LibraryExercise>(found, false);
            if (counted)
            {
                Count(key, "exercise", fileName, equipment, match.Reason ?? UnmatchedReasons.Missing);
                if (match.HiddenItem is { } hidden)
                    AddChanged($"exercise|{hidden.Id}", new PlanImportLibraryItemDto("exercise", hidden.Name));
            }
            return Resolution<LibraryExercise>.Open;
        }

        // @BR-f15-import-giao-an-claude-013 @BR-f15-import-giao-an-claude-014 @BR-f15-import-giao-an-claude-030
        public Resolution<LibraryFood> Food(string? fileName, bool counted)
        {
            var key = ImportLibraryIndex.FoodKey(fileName);
            if (_foodChoices.TryGetValue(key, out var chosen))
            {
                if (chosen is not { } id)
                    return Resolution<LibraryFood>.Dropped;
                if (_library.VisibleFood(id) is { } picked)
                    return new Resolution<LibraryFood>(picked, false);
                if (counted)
                    AddChanged($"food|{id}", new PlanImportLibraryItemDto("food", _library.FoodName(id) ?? fileName?.Trim() ?? ""));
                return Resolution<LibraryFood>.Open;
            }

            var match = _library.MatchFood(fileName);
            if (match.Item is { } found)
                return new Resolution<LibraryFood>(found, false);
            if (counted)
            {
                Count(key, "food", fileName, null, match.Reason ?? UnmatchedReasons.Missing);
                if (match.HiddenItem is { } hidden)
                    AddChanged($"food|{hidden.Id}", new PlanImportLibraryItemDto("food", hidden.Name));
            }
            return Resolution<LibraryFood>.Open;
        }

        /// <summary>
        /// @ADR-f15-import-giao-an-claude-004: giá trị hệ thống nhận nguyên → dùng; không → ghi vấn đề (id theo đường dẫn) và dùng giá trị coach
        /// đã xác nhận nếu hợp lệ (<paramref name="accepts"/>), không thì gợi ý (vẫn chờ xác nhận).
        /// </summary>
        public string? Resolve(string id, int phase, string where, string kind, string? fileValue, ImportReading reading,
            Func<string?, bool> accepts, IReadOnlyList<string>? options, string? unit, bool counted)
        {
            if (reading.IsValid)
                return reading.Value;
            var confirmed = _confirmations.TryGetValue(id, out var value) && accepts(value);
            if (counted)
                Issues.Add(new PlanImportIssueDto(id, phase, where, kind, fileValue, reading.Value, options, unit, confirmed));
            return confirmed ? value : reading.Value;
        }

        private void AddChanged(string key, PlanImportLibraryItemDto item)
        {
            if (_changedSeen.Add(key))
                _changed.Add(item);
        }

        private void Count(string key, string kind, string? fileName, string? equipment, string reason)
        {
            if (_unmatchedAt.TryGetValue(key, out var at))
                _unmatched[at] = _unmatched[at] with { Usages = _unmatched[at].Usages + 1 };
            else
            {
                _unmatchedAt[key] = _unmatched.Count;
                _unmatched.Add(new PlanImportUnmatchedDto(key, kind, fileName?.Trim() ?? "", equipment, reason, 1));
            }
        }

        private static Dictionary<string, TValue> Last<T, TValue>(IReadOnlyList<T?>? items, Func<T, string?> key, Func<T, TValue> value)
            where T : class
        {
            var result = new Dictionary<string, TValue>(StringComparer.Ordinal);
            foreach (var item in items ?? [])
            {
                if (item is not null && key(item) is { } k)
                    result[k] = value(item);
            }
            return result;
        }
    }
}
