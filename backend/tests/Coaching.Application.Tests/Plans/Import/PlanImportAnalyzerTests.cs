using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PlanImportAnalyzerTests
{
    private static readonly DateOnly Nov10 = new(2026, 11, 10);

    private readonly ImportTestLibrary _library = new(Guid.NewGuid());

    private async Task<PlanImportAnalysis> AnalyzeAsync(ClaudePlanHtml html, PlanImportDecisions? decisions = null) =>
        PlanImportAnalyzer.Analyze(ClaudePlanReader.Read(html.ToBytes()).Value, decisions ?? PlanImportDecisions.None, await _library.IndexAsync());

    // @BR-f15-import-giao-an-claude-006: mặc định mọi phase của file đều được chọn
    [Fact]
    public async Task BR006_Every_phase_is_selected_by_default()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html);

        Assert.Equal(new[] { true, true }, analysis.Phases.Select(p => p.View.Selected));
        Assert.Equal(2, analysis.Selected.Count);
        Assert.Empty(analysis.Unmatched);
        Assert.Empty(analysis.Issues);
        Assert.Empty(analysis.Violations);
    }

    // @BR-f15-import-giao-an-claude-006: chỉ phase được chọn được dựng; chọn rỗng = không phase nào
    [Fact]
    public async Task BR006_Only_chosen_phases_are_selected_and_an_empty_choice_selects_none()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var only = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [1] });
        var none = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [] });

        Assert.Equal(new[] { false, true }, only.Phases.Select(p => p.View.Selected));
        Assert.Equal("Phase 3: Intensification 1", Assert.Single(only.Selected).Command.Name);
        Assert.Empty(none.Selected);
    }

    // @BR-f15-import-giao-an-claude-008: phase đầu bắt đầu ngày coach chọn; gợi ý = ngày trong file
    [Fact]
    public async Task BR008_First_phase_starts_on_the_file_date_unless_the_coach_picks_one()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var fromFile = await AnalyzeAsync(html);
        var chosen = await AnalyzeAsync(html, PlanImportDecisions.None with { StartDate = new DateOnly(2027, 1, 4) });

        Assert.Equal<DateOnly?>(Nov10, fromFile.FileStartDate);
        Assert.Equal<DateOnly?>(Nov10, fromFile.Selected[0].Command.StartDate);
        Assert.Equal<DateOnly?>(new DateOnly(2027, 1, 4), chosen.Selected[0].Command.StartDate);
        Assert.Equal<DateOnly?>(Nov10, chosen.FileStartDate);
    }

    // @BR-f15-import-giao-an-claude-009: phase được chọn kế tiếp bắt đầu ngay sau ngày kết thúc của phase được chọn liền trước
    [Fact]
    public async Task BR009_Next_selected_phase_starts_the_day_after_the_previous_one_ends()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var both = await AnalyzeAsync(html);
        var onlySecond = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [1] });

        Assert.Equal<(DateOnly?, DateOnly?)>((Nov10, new DateOnly(2026, 12, 7)), (both.Phases[0].View.StartDate, both.Phases[0].View.EndDate));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 12, 8), both.Phases[1].Command.StartDate);
        Assert.Null(onlySecond.Phases[0].View.StartDate);
        Assert.Equal<DateOnly?>(Nov10, onlySecond.Phases[1].Command.StartDate);
    }

    // @BR-f15-import-giao-an-claude-010
    [Fact]
    public async Task BR010_Phase_info_comes_from_the_file()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var command = (await AnalyzeAsync(html)).Selected[0].Command;

        Assert.Equal<(string?, int?, int?, string?, string?)>(("Phase 2: Accumulation 2", 4, 5, "Recomposition", "Tập 5 buổi/tuần, nghỉ 2 ngày."),
            (command.Name, command.Weeks, command.SessionsPerWeek, command.Goal, command.ScheduleNote));
    }

    // @BR-f15-import-giao-an-claude-011: thứ theo lịch tuần; buổi không có trong lịch vẫn nhập, chưa xếp thứ
    [Fact]
    public async Task BR011_Sessions_take_their_weekday_from_the_schedule_and_unscheduled_sessions_have_none()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].AddSession(ClaudePlan.Session("p1_s9", "ARMS", "Arms").AddExercise(ClaudePlan.Exercise("A. Cable Curl", "Cable")));
        _library.AddAll(html);

        var sessions = (await AnalyzeAsync(html)).Selected[0].Command.Sessions!;

        Assert.Equal(new (string?, int?)[] { ("Pull", 0), ("Push", 1), ("Posterior", 2), ("Pull 2", 4), ("Push 2", 5), ("Arms", null) },
            sessions.Select(s => (s.Name, s.Weekday)));
    }

    // @BR-f15-import-giao-an-claude-011 @BR-f15-import-giao-an-claude-031: cùng một buổi ở 2 thứ → không lặng lẽ bỏ thứ sau
    [Fact]
    public async Task BR011_A_session_scheduled_on_two_weekdays_is_a_blocking_violation()
    {
        var html = ClaudePlanHtml.Standard();
        var days = html.Phases[0]["schedule"]!["days"]!.AsArray();
        days[3] = days[0]!.GetValue<string>();
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html);

        var violation = Assert.Single(analysis.Violations);
        Assert.Equal((0, "schedule", "session.weekday_duplicate"), (violation.Phase, violation.Field, violation.Code));
        Assert.Equal<int?>(0, analysis.Selected[0].Command.Sessions!.Single(s => s.Name == "Pull").Weekday);
    }

    // @BR-f15-import-giao-an-claude-012 @BR-f15-import-giao-an-claude-014: mục coach chọn áp cho mọi chỗ dùng tên đó; tên bị bỏ → bỏ mọi dòng
    [Fact]
    public async Task BR014_Chosen_library_item_applies_to_every_use_and_a_dropped_name_removes_its_rows()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("B. Nordic Curl", "Bodyweight"));
        html.Phases[0].SessionNamed("Push").AddExercise(ClaudePlan.Exercise("B. Pull Up", "Bodyweight"));
        html.Phases[1].SessionNamed("Upper 1").AddExercise(ClaudePlan.Exercise("C. Pull Up", "Bodyweight"));
        _library.AddAll(html, "Nordic Curl", "Pull Up");
        var chinUp = _library.AddExercise("Chin Up", "Bodyweight");

        var open = await AnalyzeAsync(html);
        var pullUp = open.Unmatched.Single(u => u.FileName == "B. Pull Up");
        var nordic = open.Unmatched.Single(u => u.FileName == "B. Nordic Curl");
        var decided = await AnalyzeAsync(html, PlanImportDecisions.None with
        {
            Exercises = [new PlanImportExerciseChoice(pullUp.Key, chinUp.Id), new PlanImportExerciseChoice(nordic.Key, null)],
        });

        Assert.Equal((2, UnmatchedReasons.Missing, "exercise"), (pullUp.Usages, pullUp.Reason, pullUp.Kind));
        Assert.Empty(decided.Unmatched);
        var rows = decided.Selected.SelectMany(p => p.Command.Sessions!).SelectMany(s => s.Exercises).ToList();
        Assert.Equal(2, rows.Count(r => r.ExerciseId == chinUp.Id));
        Assert.Single(decided.Selected[0].Command.Sessions!.Single(s => s.Name == "Pull").Exercises);
        Assert.DoesNotContain(decided.Selected[0].View.Sessions.Single(s => s.Name == "Pull").Exercises, e => e.FileName == "B. Nordic Curl");
    }

    // @ADR-f15-import-giao-an-claude-004: vấn đề có id theo đường dẫn; xác nhận hợp lệ thì dùng, không hợp lệ thì vẫn chờ
    [Fact]
    public async Task ADR004_Issues_have_stable_path_ids_and_a_valid_confirmation_resolves_them()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].ExerciseNamed("Incline Chest Press")["reps"] = "4–6";
        html.Phases[1].SessionNamed("Upper 1")["code"] = "UPPER 1";
        _library.AddAll(html);

        var open = await AnalyzeAsync(html);
        var invalid = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p0.s1.e0.reps", "4-6")] });
        var done = await AnalyzeAsync(html, PlanImportDecisions.None with
        {
            Confirmations = [new PlanImportConfirmation("p0.s1.e0.reps", "6-8"), new PlanImportConfirmation("p1.s0.type", "UPPER")],
        });

        Assert.Equal(new[] { "p0.s1.e0.reps", "p1.s0.type" }, open.Pending);
        var reps = open.Issues.Single(i => i.Id == "p0.s1.e0.reps");
        Assert.Equal<(string, string?, string?, bool, int)>(("reps", "4–6", "5-6", false, 0), (reps.Kind, reps.FileValue, reps.Suggestion, reps.Confirmed, reps.Phase));
        Assert.Contains("p0.s1.e0.reps", invalid.Pending);
        Assert.Empty(done.Pending);
        Assert.Equal("6-8", done.Selected[0].Command.Sessions![1].Exercises[0].Reps);
        Assert.Equal("UPPER", done.Selected[1].Command.Sessions![0].Type);
    }

    // @BR-f15-import-giao-an-claude-031 (Task 5): vi phạm chỉ tính cho phase được chọn
    [Fact]
    public async Task BR031_Violations_are_reported_for_selected_phases_only()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1]["weeks"] = 60;
        _library.AddAll(html);

        var both = await AnalyzeAsync(html);
        var firstOnly = await AnalyzeAsync(html, PlanImportDecisions.None with { Phases = [0] });

        Assert.Equal((1, "phase.weeks_out_of_range"), (Assert.Single(both.Violations).Phase, both.Violations[0].Code));
        Assert.Empty(firstOnly.Violations);
    }

    // @ADR-f15-import-giao-an-claude-004 (Task 7 fix): mã buổi coach gõ chữ thường → trả mã chuẩn của hệ thống
    [Fact]
    public async Task ADR004_Confirmed_session_type_is_returned_as_the_canonical_code()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[1].SessionNamed("Upper 1")["code"] = "UPPER 1";
        _library.AddAll(html);

        var done = await AnalyzeAsync(html, PlanImportDecisions.None with { Confirmations = [new PlanImportConfirmation("p1.s0.type", "upper")] });

        Assert.Equal("UPPER", done.Selected[1].Command.Sessions![0].Type);
    }

    // @BR-f15-import-giao-an-claude-014 (Task 7 fix): tên chưa khớp liệt kê theo thứ tự xuất hiện trong file
    [Fact]
    public async Task BR014_Unmatched_names_are_listed_in_file_order()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("B. Zeta Curl", "Bodyweight"));
        html.Phases[0].SessionNamed("Pull").AddExercise(ClaudePlan.Exercise("C. Alpha Curl", "Bodyweight"));
        _library.AddAll(html, "Zeta Curl", "Alpha Curl");

        var open = await AnalyzeAsync(html);

        Assert.Equal(new[] { "B. Zeta Curl", "C. Alpha Curl" }, open.Unmatched.Select(u => u.FileName));
    }
    // @BR-f15-import-giao-an-claude-031 @BR-f15-import-giao-an-claude-009: số tuần ngoài 1–52 → không tính ngày (không lỗi 500), vẫn báo vi phạm
    [Fact]
    public async Task BR031_Phase_with_a_million_weeks_has_no_dates_and_reports_the_weeks_violation()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["weeks"] = 1_000_000;
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html, PlanImportDecisions.None with { StartDate = new DateOnly(2027, 1, 4) });

        Assert.Equal<DateOnly?>(new DateOnly(2027, 1, 4), analysis.Phases[0].View.StartDate);
        Assert.Null(analysis.Phases[0].View.EndDate);
        Assert.Null(analysis.Phases[1].View.StartDate);
        Assert.Contains(analysis.Violations, v => v is { Phase: 0, Code: "phase.weeks_out_of_range" });
    }

    // @BR-f15-import-giao-an-claude-031 @BR-f15-import-giao-an-claude-009: ngày vượt lịch (năm 9999) → vi phạm, không lỗi 500
    [Fact]
    public async Task BR031_Start_date_near_the_end_of_the_calendar_reports_a_date_violation()
    {
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var analysis = await AnalyzeAsync(html, PlanImportDecisions.None with { StartDate = new DateOnly(9999, 12, 20) });

        Assert.Null(analysis.Phases[0].View.EndDate);
        Assert.Null(analysis.Phases[1].View.StartDate);
        Assert.Contains(analysis.Violations, v => v is { Phase: 0, Code: "phase.dates_out_of_range" });
    }
}
