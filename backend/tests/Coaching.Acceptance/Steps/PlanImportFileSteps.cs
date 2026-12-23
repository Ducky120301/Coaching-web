using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.TestSupport;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F15 — nhận file, học viên, chọn phase, ngày, thông tin phase, lịch tuần (Rule BR-f15-import-giao-an-claude-001…011).</summary>
[Binding]
public sealed class PlanImportFileSteps(PlanImportApi import, PhaseApi phases, StudentApi students, PhaseStateSeeder seeder)
{
    private const string Date = @"(\d\d/\d\d/\d{4})";

    private JsonObject OnePhase()
    {
        import.File = ClaudePlanHtml.Standard();
        return import.FirstPhaseOnly();
    }

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở BR-006, 007)
    [Given(@"^coach có file giáo án Claude với hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public void TwoPhases(string first, string second)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(new[] { first, second }, import.File.PhaseNames());
    }

    // @BR-f15-import-giao-an-claude-006
    [Given(@"^coach có file giáo án Claude với hai phase$")]
    public void TwoPhasesUnnamed() => import.File = ClaudePlanHtml.Standard();

    // @BR-f15-import-giao-an-claude-001
    [Given(@"^coach có (một file bảng tính Excel|một trang HTML không có dữ liệu giáo án|một trang giáo án Claude có dữ liệu giáo án bị hỏng|một trang giáo án Claude không có phase nào)$")]
    public void OtherFile(string kind)
    {
        switch (kind)
        {
            case "một file bảng tính Excel":
                import.RawFile = ImportWorkbook.Standard().ToBytes();
                break;
            case "một trang HTML không có dữ liệu giáo án":
                import.RawFile = ClaudePlanHtml.WithoutPlanBlock();
                break;
            case "một trang giáo án Claude có dữ liệu giáo án bị hỏng":
                import.RawFile = ClaudePlanHtml.BrokenPlanBlock();
                break;
            default:
                import.File = ClaudePlanHtml.Standard();
                import.File.Phases.Clear();
                break;
        }
    }

    // @BR-f15-import-giao-an-claude-002
    [Given(@"^coach có file giáo án Claude dung lượng (\d+) MB$")]
    public void LargeFile(int megabytes) => import.RawFile = ClaudePlanHtml.Standard().ToBytes(megabytes * 1024 * 1024 + 1);

    // @BR-f15-import-giao-an-claude-003
    [Given(@"^coach có file giáo án Claude với hai phase, phase thứ hai không có lịch tuần$")]
    public void SecondPhaseWithoutSchedule()
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.Phases[1].Remove("schedule");
    }

    // @BR-f15-import-giao-an-claude-003
    [Given(@"^coach có file giáo án Claude có phase ""([^""]*)"" với lịch thứ Năm trỏ tới một buổi không có trong phase$")]
    public void ScheduleToMissingSession(string phaseName)
    {
        import.File = ClaudePlanHtml.Standard();
        var phase = import.File.Phases.Single(p => p["name"]!.GetValue<string>() == phaseName);
        phase["schedule"]!["days"]![PlanText.Weekday("thứ Năm")] = "buoi_khong_co";
    }

    // @BR-f15-import-giao-an-claude-004
    [Given(@"^coach có file giáo án Claude hợp lệ một phase kèm danh sách thuật ngữ và gói tập$")]
    public void OnePhaseWithExtras()
    {
        OnePhase();
        Assert.True(import.File.WithExtras);
    }

    // @BR-f15-import-giao-an-claude-004
    [Given(@"^coach có file giáo án Claude hợp lệ ghi tên học viên ""([^""]*)""$")]
    public void FileNamedFor(string clientName)
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.ClientName = clientName;
    }

    // @BR-f15-import-giao-an-claude-005 (dùng lại ở BR-024)
    [Given(@"^coach có file giáo án Claude hợp lệ một phase$")]
    public void ValidOnePhase() => OnePhase();

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^coach có file giáo án Claude hợp lệ một phase (\d+) tuần$")]
    public void ValidOnePhaseWeeks(int weeks) => Assert.Equal(weeks, OnePhase()["weeks"]!.GetValue<int>());

    // @BR-f15-import-giao-an-claude-008
    [Given(@"^coach có file giáo án Claude hợp lệ$")]
    public void ValidFile() => import.File = ClaudePlanHtml.Standard();

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^học viên ""([^""]*)"" đã có hai phase nháp import từ một file giáo án Claude$")]
    public async Task AlreadyImported(string student)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(HttpStatusCode.Created, (await import.ImportAsync(student)).StatusCode);
        foreach (var id in import.Created)
            import.Earlier[id] = JsonSerializer.Serialize(await import.GetPhaseAsync(id));
    }

    // @BR-f15-import-giao-an-claude-007
    [Given(@"^học viên ""([^""]*)"" có phase đang chạy từ " + Date + " đến " + Date + "$")]
    public async Task RunningPhase(string student, string from, string to)
    {
        var start = StepText.ParseDate(from);
        var weeks = (StepText.ParseDate(to).DayNumber - start.DayNumber + 1) / 7;
        await students.EnsureAsync(student);
        var phase = await phases.CreateOkAsync(student, PhaseApi.Command("Phase đang chạy") with { StartDate = start, Weeks = weeks });
        await seeder.RunningAsync(phase.Id, start);
    }

    // @BR-f15-import-giao-an-claude-008
    [Given(@"^coach có file giáo án Claude ghi ngày bắt đầu " + Date + "$")]
    public void FileStart(string date)
    {
        import.File = ClaudePlanHtml.Standard();
        import.File.StartDate = StepText.ParseDate(date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // @BR-f15-import-giao-an-claude-009
    [Given(@"^coach có file giáo án Claude với ""([^""]*)"" (\d+) tuần và ""([^""]*)"" (\d+) tuần$")]
    public void TwoPhasesWithWeeks(string first, int firstWeeks, string second, int secondWeeks)
    {
        import.File = ClaudePlanHtml.Standard();
        Assert.Equal(new[] { first, second }, import.File.PhaseNames());
        import.File.Phases[0]["weeks"] = firstWeeks;
        import.File.Phases[1]["weeks"] = secondWeeks;
    }

    // @BR-f15-import-giao-an-claude-010
    [Given(@"^coach có file giáo án Claude có phase ""([^""]*)"" (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu ""([^""]*)"" và ghi chú lịch ""([^""]*)""$")]
    public void FilePhaseInfo(string name, int weeks, int perWeek, string goal, string note)
    {
        var phase = OnePhase();
        phase["name"] = name;
        phase["weeks"] = weeks;
        phase["n"] = perWeek;
        phase["target"] = goal;
        phase["schedule"]!["note"] = note;
    }

    // @BR-f15-import-giao-an-claude-011
    [Given(@"^coach có file giáo án Claude có phase với lịch (.+), thứ Năm và Chủ nhật nghỉ$")]
    public void Schedule(string days)
    {
        var phase = OnePhase();
        var schedule = phase["schedule"]!["days"]!.AsArray();
        for (var d = 0; d < 7; d++)
            schedule[d] = null;
        foreach (Match m in Regex.Matches(days, "(" + PlanText.WeekdayPattern + @") ""([^""]+)"""))
            schedule[PlanText.Weekday(m.Groups[1].Value)] = phase.SessionNamed(m.Groups[2].Value)["key"]!.GetValue<string>();
    }

    // @BR-f15-import-giao-an-claude-011
    [Given(@"^coach có file giáo án Claude có phase với buổi ""([^""]*)"" không xuất hiện trong lịch tuần$")]
    public void UnscheduledSession(string name) =>
        OnePhase().AddSession(ClaudePlan.Session("p1_s9", "ARMS", name, "Tay trước + Tay sau")
            .AddExercise(ClaudePlan.Exercise("A. Cable Curl", "Cable", 3, "10–12", "1", "90s")));

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở mọi Rule có bước xem trước)
    [When(@"^coach nạp file đó cho học viên ""([^""]*)""$")]
    public Task Load(string student) => import.PreviewAsync(student);

    // @BR-f15-import-giao-an-claude-004 @BR-f15-import-giao-an-claude-005 @BR-f15-import-giao-an-claude-007 (dùng lại ở nhiều Rule)
    [When(@"^coach import (?:phase đó|file đó|cả hai phase|lại file đó) cho học viên ""([^""]*)""$")]
    public Task Import(string student) => import.ImportAsync(student);

    // @BR-f15-import-giao-an-claude-006
    [When(@"^coach import file đó cho học viên ""([^""]*)"" chỉ với phase ""([^""]*)""$")]
    public Task ImportOnly(string student, string phaseName)
    {
        var index = import.File.PhaseNames().ToList().IndexOf(phaseName);
        Assert.True(index >= 0, $"File không có phase \"{phaseName}\".");
        import.Phases = [index];
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-006
    [When(@"^coach import file đó cho học viên ""([^""]*)"" mà không chọn phase nào$")]
    public Task ImportNone(string student)
    {
        import.Phases = [];
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-007 @BR-f15-import-giao-an-claude-008 @BR-f15-import-giao-an-claude-009
    [When(@"^coach import (?:phase đó|file đó|cả hai phase) cho học viên ""([^""]*)"" (?:bắt đầu|với ngày bắt đầu) " + Date + "$")]
    public Task ImportFrom(string student, string date)
    {
        import.StartDate = StepText.ParseDate(date);
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-008
    [When(@"^coach import file đó cho học viên ""([^""]*)"" mà không có ngày bắt đầu$")]
    public Task ImportWithoutStart(string student)
    {
        import.WithoutStartDate = true;
        return import.ImportAsync(student);
    }

    // @BR-f15-import-giao-an-claude-001
    [Then(@"^bản xem trước có hai phase ""([^""]*)"" và ""([^""]*)""$")]
    public void PreviewHasPhases(string first, string second) =>
        Assert.Equal(new string?[] { first, second }, import.OkPreview().Phases.Select(p => p.Name));

    // @BR-f15-import-giao-an-claude-001
    [Then(@"^file bị từ chối với lý do ""([^""]*)""$")]
    public void RejectedWithReason(string reason) =>
        Assert.Contains(reason, import.Problem(HttpStatusCode.BadRequest, "planimport.file_invalid").GetProperty("title").GetString(),
            StringComparison.Ordinal);

    // @BR-f15-import-giao-an-claude-001 (dùng lại ở BR-006, 029, 030, 031)
    [Then(@"^học viên không có thêm phase nào$")]
    public async Task NoNewPhase() => Assert.Equal(import.PhasesBefore, await import.PhaseCountAsync(import.Student));

    // BR-005 "học viên \"X\" không có thêm phase nào" dùng chung với PhaseCloneSteps.NoNewPhase (nhánh import).

    // @BR-f15-import-giao-an-claude-002
    [Then(@"^file bị từ chối vì vượt 5 MB$")]
    public void TooLarge() => import.Problem(HttpStatusCode.BadRequest, "planimport.file_too_large");

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^file bị từ chối toàn bộ$")]
    public void RejectedWhole() => import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^lý do nêu phase thứ hai thiếu lịch tuần$")]
    public void MissingScheduleReason()
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");
        Assert.Equal(2, problem.GetProperty("phase").GetInt32());
        Assert.Equal("thiếu lịch tuần", problem.GetProperty("reason").GetString());
    }

    // @BR-f15-import-giao-an-claude-003
    [Then(@"^lý do nêu lịch tuần của ""([^""]*)"" trỏ tới buổi không tồn tại$")]
    public void MissingSessionReason(string phaseName)
    {
        var problem = import.Problem(HttpStatusCode.BadRequest, "planimport.phase_incomplete");
        Assert.Equal(phaseName, problem.GetProperty("phaseName").GetString());
        Assert.Equal("có lịch tuần trỏ tới buổi không tồn tại", problem.GetProperty("reason").GetString());
    }

    // @BR-f15-import-giao-an-claude-004 (dùng lại ở BR-024)
    [Then(@"^học viên có thêm một phase nháp$")]
    public async Task OneMoreDraft()
    {
        Assert.Equal("Draft", (await import.OnlyCreatedAsync()).Status);
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(import.Student));
    }

    // @BR-f15-import-giao-an-claude-005
    [Then(@"^học viên ""([^""]*)"" có thêm một phase nháp$")]
    public async Task OneMoreDraftFor(string student)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal((students.Ids[student], "Draft"), (phase.StudentId, phase.Status));
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(student));
    }

    // @BR-f15-import-giao-an-claude-004
    [Then(@"^các phase mới thuộc học viên ""([^""]*)""$")]
    public async Task BelongTo(string student)
    {
        var created = await import.CreatedPhasesAsync();
        Assert.NotEmpty(created);
        Assert.All(created, p => Assert.Equal(students.Ids[student], p.StudentId));
    }

    // @BR-f15-import-giao-an-claude-005
    [Then(@"^import bị từ chối vì học viên đã kết thúc coaching$")]
    public void StudentEnded() => import.Problem(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f15-import-giao-an-claude-006
    [Then(@"^học viên có thêm đúng một phase nháp ""([^""]*)""$")]
    public async Task ExactlyOneDraft(string name)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal((name, "Draft"), (phase.Name, phase.Status));
        Assert.Equal(import.PhasesBefore + 1, await import.PhaseCountAsync(import.Student));
    }

    // @BR-f15-import-giao-an-claude-006
    [Then(@"^import bị từ chối vì chưa chọn phase nào$")]
    public void NoPhaseSelected() => import.Problem(HttpStatusCode.BadRequest, "planimport.no_phase_selected");

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có thêm hai phase ở trạng thái Nháp ""([^""]*)"" và ""([^""]*)""$")]
    public async Task TwoDrafts(string first, string second) =>
        Assert.Equal(new[] { (first, "Draft"), (second, "Draft") }, (await import.CreatedPhasesAsync()).Select(p => (p.Name, p.Status)));

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^không phase nào của học viên được phát hành$")]
    public async Task NonePublished() => Assert.All(await phases.ListAsync(import.Student), p => Assert.Equal("Draft", p.Status));

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có bốn phase nháp$")]
    public async Task FourDrafts()
    {
        var list = await phases.ListAsync(import.Student);
        Assert.Equal(4, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^hai phase nháp cũ không đổi$")]
    public async Task OldDraftsUnchanged()
    {
        Assert.Equal(2, import.Earlier.Count);
        foreach (var (id, json) in import.Earlier)
            Assert.Equal(json, JsonSerializer.Serialize(await import.GetPhaseAsync(id)));
    }

    // @BR-f15-import-giao-an-claude-007
    [Then(@"^học viên có thêm một phase nháp bắt đầu " + Date + "$")]
    public async Task OneDraftStarting(string date)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal(("Draft", StepText.ParseDate(date)), (phase.Status, phase.StartDate));
    }

    // @BR-f15-import-giao-an-claude-008
    [Then(@"^phase đầu tiên bắt đầu " + Date + "$")]
    public async Task FirstStarts(string date) => Assert.Equal(StepText.ParseDate(date), (await import.CreatedPhasesAsync())[0].StartDate);

    // @BR-f15-import-giao-an-claude-008
    [Then(@"^import bị từ chối vì thiếu ngày bắt đầu$")]
    public void StartRequired() => import.Problem(HttpStatusCode.BadRequest, "planimport.start_required");

    // @BR-f15-import-giao-an-claude-009
    [Then(@"^""([^""]*)"" chạy từ " + Date + " đến " + Date + "$")]
    public async Task Runs(string name, string from, string to)
    {
        var phase = (await import.CreatedPhasesAsync()).Single(p => p.Name == name);
        Assert.Equal((StepText.ParseDate(from), StepText.ParseDate(to)), (phase.StartDate, phase.EndDate));
    }

    // @BR-f15-import-giao-an-claude-009
    [Then(@"^""([^""]*)"" bắt đầu " + Date + "$")]
    public async Task Starts(string name, string date) =>
        Assert.Equal(StepText.ParseDate(date), (await import.CreatedPhasesAsync()).Single(p => p.Name == name).StartDate);

    // @BR-f15-import-giao-an-claude-010
    [Then(@"^phase nháp ""([^""]*)"" có (\d+) tuần, (\d+) buổi mỗi tuần, mục tiêu ""([^""]*)"" và ghi chú lịch ""([^""]*)""$")]
    public async Task Info(string name, int weeks, int perWeek, string goal, string note)
    {
        var phase = await import.OnlyCreatedAsync();
        Assert.Equal<(string, int, int, string?, string?)>((name, weeks, perWeek, goal, note),
            (phase.Name, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));
    }

    // @BR-f15-import-giao-an-claude-011
    [Then(@"^phase nháp có buổi ((?:""[^""]+"" (?:" + PlanText.WeekdayPattern + @")(?:, )?)+)$")]
    public async Task SessionsOnDays(string list)
    {
        var sessions = (await import.OnlyCreatedAsync()).Sessions;
        foreach (Match m in Regex.Matches(list, @"""([^""]+)"" (" + PlanText.WeekdayPattern + ")"))
            Assert.Equal(PlanText.Weekday(m.Groups[2].Value), sessions.Single(s => s.Name == m.Groups[1].Value).Weekday);
    }

    // @BR-f15-import-giao-an-claude-011
    [Then(@"^phase nháp có buổi ""([^""]*)"" chưa xếp thứ$")]
    public async Task Unscheduled(string name) => Assert.Null((await import.OnlyCreatedAsync()).Sessions.Single(s => s.Name == name).Weekday);
}
