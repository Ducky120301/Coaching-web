using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Import;

/// <summary>
/// @ADR-f15-import-giao-an-claude-007 @BR-f15-import-giao-an-claude-031: kiểm gom (không dừng ở lỗi đầu) ràng buộc nội dung phase trước khi
/// ghi — tên phase ≤ 100, tuần 1–52, buổi/tuần 1–7, mục tiêu ≤ 200, ghi chú lịch ≤ 2000, tên buổi ≤ 100, nhóm cơ ≤ 200, ghi chú bài ≤ 500,
/// tên/liều bổ sung ≤ 100, tên bữa ≤ 100, giờ bữa không ngược, mỗi thứ ≤ 1 buổi — dùng chính hằng số của domain. Domain vẫn là lưới an toàn (DomainException → 400).
/// </summary>
public static class ImportPhaseChecks
{
    public static IReadOnlyList<PlanImportViolationDto> Check(int phase, SavePhaseCommand command, IReadOnlyList<string?> scheduleDays,
        IReadOnlyDictionary<string, string?> sessionNames)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(scheduleDays);
        ArgumentNullException.ThrowIfNull(sessionNames);

        var found = new List<PlanImportViolationDto>();
        void Add(string field, string code, string message) => found.Add(new PlanImportViolationDto(phase, field, code, message));

        // @BR-f05a-phase-buoi-tap-003
        var name = command.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            Add("name", "phase.name_required", "Nhập tên phase.");
        else if (name.Length > Phase.NameMaxLength)
            Add("name", "phase.name_too_long", $"Tên phase tối đa {Phase.NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-005
        if (command.Weeks is not { } weeks || weeks is < Phase.MinWeeks or > Phase.MaxWeeks)
            Add("weeks", "phase.weeks_out_of_range", $"Số tuần phải từ {Phase.MinWeeks} đến {Phase.MaxWeeks}.");

        // @BR-f05a-phase-buoi-tap-012
        if (command.SessionsPerWeek is not { } perWeek || perWeek is < Phase.MinSessions or > Phase.MaxSessions)
            Add("sessionsPerWeek", "phase.sessions_per_week_out_of_range",
                $"Số buổi mỗi tuần phải từ {Phase.MinSessions} đến {Phase.MaxSessions}.");

        // @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011
        if (TooLong(command.Goal, Phase.GoalMaxLength))
            Add("goal", "phase.goal_too_long", $"Mục tiêu phase tối đa {Phase.GoalMaxLength} ký tự.");
        if (TooLong(command.ScheduleNote, Phase.NoteMaxLength))
            Add("scheduleNote", "phase.note_too_long", $"Ghi chú lịch tuần tối đa {Phase.NoteMaxLength} ký tự.");

        var sessions = command.Sessions ?? [];
        for (var i = 0; i < sessions.Count; i++)
        {
            var session = sessions[i];
            // @BR-f05a-phase-buoi-tap-017
            var sessionName = session.Name?.Trim();
            if (string.IsNullOrEmpty(sessionName))
                Add($"sessions[{i}].name", "session.name_required", "Nhập tên buổi.");
            else if (sessionName.Length > PhaseSession.NameMaxLength)
                Add($"sessions[{i}].name", "session.name_too_long", $"Tên buổi tối đa {PhaseSession.NameMaxLength} ký tự.");
            if (TooLong(session.MuscleGroups, PhaseSession.MuscleGroupsMaxLength))
                Add($"sessions[{i}].muscleGroups", "session.muscle_groups_too_long",
                    $"Nhóm cơ chính tối đa {PhaseSession.MuscleGroupsMaxLength} ký tự.");
            for (var j = 0; j < session.Exercises.Count; j++)
            {
                if (TooLong(session.Exercises[j].Note, SessionExercise.NoteMaxLength))
                    Add($"sessions[{i}].exercises[{j}].note", "plan.note_too_long",
                        $"Ghi chú của bài tối đa {SessionExercise.NoteMaxLength} ký tự.");
            }
        }

        // @BR-f05a-phase-buoi-tap-014: mỗi thứ ≤ 1 buổi
        if (sessions.Where(s => s.Weekday is not null).GroupBy(s => s.Weekday).Any(g => g.Count() > 1))
            Add("sessions.weekday", "session.weekday_taken", "Mỗi thứ chỉ có một buổi.");

        // @BR-f05a-phase-buoi-tap-015: buổi chỉ có một thứ — lịch tuần của file xếp cùng buổi vào hai thứ là vi phạm
        foreach (var key in scheduleDays.OfType<string>().Where(k => k.Length > 0).GroupBy(k => k, StringComparer.Ordinal)
                     .Where(g => g.Count() > 1).Select(g => g.Key))
        {
            var label = sessionNames.TryGetValue(key, out var sessionLabel) && sessionLabel is not null ? sessionLabel : key;
            Add("schedule", "session.weekday_duplicate", $"Buổi \"{label}\" được xếp vào nhiều thứ; mỗi buổi chỉ xếp vào một thứ.");
        }

        var supplements = command.Supplements ?? [];
        for (var k = 0; k < supplements.Count; k++)
        {
            if (supplements[k] is not { } supplement)
                continue;
            // @BR-f05b-thuc-don-chi-tieu-028
            var supplementName = supplement.Name?.Trim();
            if (string.IsNullOrEmpty(supplementName))
                Add($"supplements[{k}].name", "supplement.name_required", "Nhập tên thực phẩm bổ sung.");
            else if (supplementName.Length > PhaseSupplement.NameMaxLength)
                Add($"supplements[{k}].name", "supplement.name_too_long",
                    $"Tên thực phẩm bổ sung tối đa {PhaseSupplement.NameMaxLength} ký tự.");
            // @BR-f05b-thuc-don-chi-tieu-029
            if (TooLong(supplement.Dose, PhaseSupplement.DoseMaxLength))
                Add($"supplements[{k}].dose", "supplement.dose_too_long", $"Liều dùng tối đa {PhaseSupplement.DoseMaxLength} ký tự.");
        }

        // @BR-f15-import-giao-an-claude-031 @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004: tên bữa
        // bắt buộc, ≤ Meal.NameMaxLength; có giờ kết thúc thì phải có giờ bắt đầu; bắt đầu không sau kết thúc
        var meals = command.Meals ?? [];
        for (var m = 0; m < meals.Count; m++)
        {
            if (meals[m] is not { } meal)
                continue;
            var mealName = meal.Name?.Trim();
            if (string.IsNullOrEmpty(mealName))
                Add($"meals[{m}].name", "meal.name_required", "Nhập tên bữa ăn.");
            else if (mealName.Length > Meal.NameMaxLength)
                Add($"meals[{m}].name", "meal.name_too_long", $"Tên bữa tối đa {Meal.NameMaxLength} ký tự.");
            if (string.IsNullOrWhiteSpace(meal.StartTime) && !string.IsNullOrWhiteSpace(meal.EndTime))
                Add($"meals[{m}].startTime", "meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu.");
            else if (ImportSuggestions.TryClock(meal.StartTime, out var from) && ImportSuggestions.TryClock(meal.EndTime, out var to) && from > to)
                Add($"meals[{m}].startTime", "meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc.");
        }

        return found;
    }

    private static bool TooLong(string? text, int maxLength) => !string.IsNullOrWhiteSpace(text) && text.Trim().Length > maxLength;
}
