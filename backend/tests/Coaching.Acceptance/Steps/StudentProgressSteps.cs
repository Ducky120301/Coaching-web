using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F13 Task 6 — trang Tiến độ phía học viên (@api). BR-f13-tien-do-hoc-vien-001…019, NFR-f13-tien-do-hoc-vien-001…003. "Học viên đó" = học viên đăng nhập
/// web học viên ở Background (MyPlanApi.Me). Phase có chỉ số theo dõi dựng bằng MyPlanApi.SeedAsync (DB, không lịch sử); phase không nêu chỉ số dùng
/// binding sẵn có (DashboardSteps / PhaseLifecycleSteps / StudentPlanSteps). Phiên bản tạo bằng Phase.CreateVersion với "hôm nay" = ngày coach tạo
/// (không tua đồng hồ); check-in bằng TrackingSeeder.
/// </summary>
[Binding]
public sealed class StudentProgressSteps(MyPlanApi myPlan, MyProgressApi progress, PhaseApi phases, StudentApi students, TrackingSeeder tracking,
    PlanExerciseApi planExercises, RunningPhaseSetup runningSetup, ProgressApi coachProgress)
{
    private const string Q = @"""([^""]*)""";
    private const string Metrics = "(cân nặng|cân nặng và giấc ngủ|cân nặng, bước và giấc ngủ)";
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private Guid? _lastVersion;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text.Trim(), NumberStyles.Number, Vi);

    private static CheckInMetric Tracked(string text) => text switch
    {
        "cân nặng" => CheckInMetric.Weight,
        "cân nặng và giấc ngủ" => CheckInMetric.Weight | CheckInMetric.Sleep,
        _ => CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Sleep,
    };

    private static TrackedMetric MetricOf(string text) => text switch
    {
        "cân nặng" => TrackedMetric.Weight,
        "bước" => TrackedMetric.Steps,
        "giấc ngủ" => TrackedMetric.Sleep,
        _ => throw new ArgumentOutOfRangeException(nameof(text), text, null),
    };

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private static CheckInValues ValueOf(TrackedMetric metric, decimal value) => metric switch
    {
        TrackedMetric.Weight => Weight(value),
        TrackedMetric.Steps => new CheckInValues(null, (int)value, null, null, null, null),
        _ => new CheckInValues(null, null, value, null, null, null),
    };

    private void AssertHidden(string text) =>
        Assert.DoesNotContain(MyPlanApi.Strings(progress.LastJson), s => s.Contains(text, StringComparison.OrdinalIgnoreCase));

    private Guid MeId => students.Ids[myPlan.Me];

    private MyProgressPhaseDto PhaseNamed(string name) => progress.Last.Phases.Single(p => p.Name == name);

    private static string Dm(DateOnly d) => d.ToString("dd/MM", CultureInfo.InvariantCulture);

    /// <summary>Nhãn phase như UI (tech-design §3 UI) — so với câu của feature.</summary>
    private static string Label(MyProgressPhaseDto p) => p.Stage switch
    {
        "Ended" => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đã kết thúc",
        "Running" when p.OverdueDays is { } d => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đang chạy, quá hạn {d} ngày",
        "Running" => $"{Dm(p.Start)}–{Dm(p.End!.Value)}|Đang chạy, tuần {p.Week}/{p.Weeks}",
        "Paused" => $"Tạm dừng từ {Dm(p.PausedSince!.Value)}",
        _ => p.WaitsForNumber is { } n ? $"Phase {p.Number}, khi phase {n} kết thúc" : $"Phase {p.Number}, từ {Dm(p.Start)}",
    };

    private static string Week(MyTrendWeekDto w) => $"P{w.PhaseNumber} T{w.Week}";

    private static string Show(TrackedMetric metric, decimal? value) => value is not { } v ? "–"
        : metric == TrackedMetric.Steps ? v.ToString("#,0", Vi) : v.ToString("#,0.0", Vi);

    /// <summary>Đổi số set của bài <paramref name="exercise"/> từ <paramref name="from"/> lên <paramref name="to"/>; bài chưa có trong nội dung → thêm vào buổi đầu.</summary>
    private static PhaseContent SetSets(PhaseContent c, string exercise, Guid exerciseId, int from, int to)
    {
        if (c.Sessions.Any(s => s.Exercises.Any(e => e.Snapshot.Name == exercise)))
            return c with
            {
                Sessions = c.Sessions.Select(s => s with
                {
                    Exercises = s.Exercises.Select(e =>
                    {
                        if (e.Snapshot.Name != exercise)
                            return e;
                        Assert.Equal(from, e.Dose.Sets);
                        return e with { Dose = e.Dose with { Sets = to } };
                    }).ToList(),
                }).ToList(),
            };
        var first = c.Sessions[0];
        var row = new SessionExerciseContent(Guid.CreateVersion7(), exerciseId, new ExerciseSnapshot(exercise, "Ngực", "Machine", null),
            PlanDose.Default with { Sets = to }, null);
        return c with { Sessions = c.Sessions.Select(s => s.Id != first.Id ? s : s with { Exercises = [.. s.Exercises, row] }).ToList() };
    }

    // ---------- Given ----------

    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, theo dõi " + Metrics + "$")]
    public Task RunningTracking(string phase, string start, int weeks, string metrics) =>
        SeedTrackingAsync(phase, Date(start), weeks, metrics, PhaseStatus.Running, null);

    [Given("^học viên đó có phase " + Q + " bắt đầu " + Q + @", (\d+) tuần, theo dõi " + Metrics + ", đã kết thúc ngày " + Q + "$")]
    public Task EndedTracking(string phase, string start, int weeks, string metrics, string endedOn) =>
        SeedTrackingAsync(phase, Date(start), weeks, metrics, PhaseStatus.Ended, Date(endedOn));

    private async Task SeedTrackingAsync(string phase, DateOnly start, int weeks, string metrics, PhaseStatus status, DateOnly? endedOn)
    {
        var id = await myPlan.SeedAsync(myPlan.Me, phase, start, weeks, PhaseLifecycleApi.FullSessions, status, endedOn: endedOn);
        await myPlan.SetCheckInMetricsAsync(id, Tracked(metrics));
    }

    // NFR-f13-tien-do-hoc-vien-002: mục tiêu phase tiếp theo là thông tin nội bộ
    [Given("^học viên đó có phase " + Q + @" đang chạy từ " + Q + @", (\d+) tuần, mục tiêu phase tiếp theo " + Q + "$")]
    public async Task RunningWithNextNote(string phase, string start, int weeks, string note)
    {
        var id = await myPlan.SeedAsync(myPlan.Me, phase, Date(start), weeks, PhaseLifecycleApi.FullSessions, PhaseStatus.Running);
        await myPlan.SetNextPhaseNoteAsync(id, note);
    }

    // BR-f13-tien-do-hoc-vien-009: học viên của Background đã đăng nhập, chưa dựng phase nào
    [Given("^học viên đó chưa có phase nào$")]
    public Task NoPhase() => Task.CompletedTask;

    [Given("^học viên đã check-in cân nặng ngày " + Q + @" là ([\d.,]+) kg$")]
    public Task CheckedInWeight(string date, string kg) =>
        tracking.CheckInAsync(MeId, Date(date), Weight(Number(kg)));

    [Given("^học viên đã check-in cân nặng ở tuần 2 của phase " + Q + ":$")]
    public async Task CheckedInWeights(string phase, DataTable table)
    {
        Assert.False(string.IsNullOrWhiteSpace(phase));
        foreach (var row in table.Rows)
            await tracking.CheckInAsync(MeId, Date(row["ngay"]), Weight(Number(row["can_nang"])));
    }

    [Given("^học viên đã check-in (cân nặng|bước|giấc ngủ) ngày " + Q + @" là ([\d.,]+)$")]
    public Task CheckedInMetric(string metric, string date, string value) =>
        tracking.CheckInAsync(MeId, Date(date), ValueOf(MetricOf(metric), Number(value)));

    /// <summary>Tuần 2 của phase bắt đầu 10/11/2026 = 17/11…; mỗi giá trị một ngày liên tiếp.</summary>
    [Given("^học viên đã check-in (cân nặng|bước|giấc ngủ) ở tuần 2 lần lượt là (.+)$")]
    public async Task CheckedInWeekTwo(string metric, string values)
    {
        var day = new DateOnly(2026, 11, 17);
        foreach (var value in values.Split(';'))
        {
            await tracking.CheckInAsync(MeId, day, ValueOf(MetricOf(metric), Number(value)));
            day = day.AddDays(1);
        }
    }

    /// <summary>
    /// Phiên bản tạo ngày <c>createdOn</c> (Phase.CreateVersion với "hôm nay" = ngày đó, không tua đồng hồ). Phase chưa có phiên bản mà chưa có bài nêu
    /// trong câu → thêm bài (đúng số set "từ") vào buổi đầu bằng RunningPhaseSetup trước, để Bản 1 có bài và tóm tắt là "bài: a → b set".
    /// </summary>
    [Given("^coach đã tạo phiên bản giáo án của phase " + Q + " ngày " + Q + " hiệu lực từ " + Q + ", đổi " + Q + @" từ (\d+) lên (\d+) set$")]
    public Task CreatedVersion(string phase, string createdOn, string effective, string exercise, int from, int to) =>
        CreatedVersionWithReason(phase, createdOn, effective, exercise, from, to, "Kịch bản F13");

    [Given("^coach đã tạo phiên bản giáo án của phase " + Q + " ngày " + Q + " hiệu lực từ " + Q + ", đổi " + Q + @" từ (\d+) lên (\d+) set, lý do " + Q + "$")]
    public async Task CreatedVersionWithReason(string phase, string createdOn, string effective, string exercise, int from, int to, string reason)
    {
        var phaseId = phases.IdOf(phase);
        var exerciseId = await planExercises.EnsureExerciseAsync(exercise);
        if (!await myPlan.HasVersionsAsync(phaseId))
        {
            phases.CurrentPhase = phase;
            await runningSetup.EditSessionsAsync(d =>
            {
                var sessions = PhaseSessionApi.Ordered(d);
                var first = sessions[0].Name;
                var has = sessions.Any(s => s.Exercises.Any(e => e.ExerciseId == exerciseId));
                return Task.FromResult(PlanExerciseApi.Drafts(d, s => has || s.Name != first
                    ? PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep)
                    : PlanExerciseApi.Ordered(s).Select(PlanExerciseApi.Keep).Append(PlanExerciseApi.NewRow(exerciseId, sets: from))));
            });
        }
        _lastVersion = await myPlan.CreateVersionAsync(phaseId, Date(effective), c => SetSets(c, exercise, exerciseId, from, to),
            reason, Date(createdOn));
        phases.CurrentPhase = phase;
    }

    [Given("^coach đã tạo phiên bản giáo án của phase " + Q + " ngày " + Q + " hiệu lực từ " + Q + ", chỉ chốt lại thực đơn gốc$")]
    public async Task CreatedOriginalMenuVersion(string phase, string createdOn, string effective)
    {
        _lastVersion = await myPlan.PinOriginalMenuVersionAsync(phases.IdOf(phase), Date(effective), Date(createdOn));
        phases.CurrentPhase = phase;
    }

    [Given("^coach đã huỷ phiên bản đó$")]
    public Task CancelledThatVersion() => myPlan.CancelVersionAsync(phases.IdOf(phases.Phase), _lastVersion!.Value);

    // NFR-f13-tien-do-hoc-vien-002: cùng helper với "học viên đó có ghi chú hồ sơ nội bộ …" (StudentPlanSteps)
    [Given("^hồ sơ học viên đó có ghi chú nội bộ " + Q + "$")]
    public Task InternalNote(string note) => students.UpdateNoteOkAsync(myPlan.Me, note);

    // ---------- When ----------

    [When("^học viên xem trang tiến độ$")]
    public Task View() => progress.ViewAsync();

    [When("^coach gọi chức năng tiến độ của học viên$")]
    public Task CoachCalls() => progress.ViewAsCoachAsync();

    // ---------- Then ----------

    [Then("^học viên thấy " + Q + "$")]
    public void SeesProgramLine(string text) =>
        Assert.Equal(text, $"Chương trình bắt đầu {progress.Last.ProgramStart!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.");

    [Then("^chương trình của học viên chưa có ngày bắt đầu$")]
    public void NoProgramStart() => Assert.Null(progress.Last.ProgramStart);

    [Then("^danh sách phase của học viên lần lượt là (.+)$")]
    public void PhasesAre(string names) =>
        Assert.Equal(StepText.Quoted(names), progress.Last.Phases.Select(p => p.Name));

    [Then("^danh sách phase của học viên chỉ có " + Q + "$")]
    public void OnlyPhase(string name) => Assert.Equal([name], progress.Last.Phases.Select(p => p.Name));

    [Then("^danh sách phase của học viên trống và học viên thấy " + Q + "$")]
    public void EmptyPhases(string _) => Assert.Empty(progress.Last.Phases);

    [Then("^dữ liệu tiến độ không chứa (.+)$")]
    public void JsonHasNo(string list)
    {
        foreach (var secret in StepText.Quoted(list))
            AssertHidden(secret);
        if (list.EndsWith("hay tên coach", StringComparison.Ordinal))
            AssertHidden(AcceptanceContext.AdminName);
    }

    [Then("^phase " + Q + " là " + Q + "$")]
    public void PhaseNumber(string name, string label) => Assert.Equal(label, $"Phase {PhaseNamed(name).Number}");

    [Then("^phase " + Q + " được nêu là " + Q + ", " + Q + "$")]
    public void PhaseRangeAndStatus(string name, string range, string status) => Assert.Equal($"{range}|{status}", Label(PhaseNamed(name)));

    [Then("^phase " + Q + " được nêu là " + Q + "$")]
    public void PhaseLabel(string name, string label) => Assert.Equal(label, Label(PhaseNamed(name)));

    [Then("^biểu đồ trung bình theo tuần lần lượt có (.+)$")]
    public void ChartWeeks(string labels) => Assert.Equal(StepText.Quoted(labels), progress.Last.Trend.Weeks.Select(Week));

    [Then("^cân nặng tuần " + Q + @" trên biểu đồ là ([\d,]+)$")]
    public void WeightOf(string week, string kg) =>
        Assert.Equal(Number(kg), progress.Last.Trend.Weeks.Single(w => Week(w) == week).Weight);

    [Then("^tuần cuối của biểu đồ là " + Q + @" với cân nặng ([\d,]+)$")]
    public void LastWeek(string week, string kg)
    {
        var last = progress.Last.Trend.Weeks[^1];
        Assert.Equal((week, (decimal?)Number(kg)), (Week(last), last.Weight));
    }

    [Then("^biểu đồ giấc ngủ có tuần (.+) không có giá trị$")]
    public void SleepEmpty(string labels)
    {
        foreach (var label in StepText.Quoted(labels))
            Assert.Null(progress.Last.Trend.Weeks.Single(w => Week(w) == label).Sleep);
    }

    [Then("^biểu đồ cân nặng có tuần " + Q + " không có giá trị và tuần " + Q + " là " + Q + "$")]
    public void WeightEmptyAndValue(string empty, string valued, string kg)
    {
        Assert.Null(progress.Last.Trend.Weeks.Single(w => Week(w) == empty).Weight);
        Assert.Equal(kg, Show(TrackedMetric.Weight, progress.Last.Trend.Weeks.Single(w => Week(w) == valued).Weight));
    }

    [Then(@"^tuần (\d+) của phase " + Q + " trên biểu đồ là " + Q + "$")]
    public void WeekLabel(int week, string phase, string label) =>
        Assert.Contains(progress.Last.Trend.Weeks, w => w.PhaseNumber == PhaseNamed(phase).Number && w.Week == week && Week(w) == label);

    [Then("^nhận xét biểu đồ (cân nặng|bước|giấc ngủ) là " + Q + "$")]
    public void Remark(string metric, string text)
    {
        var r = progress.Last.Trend.Remarks;
        Assert.Equal(text, MetricOf(metric) switch { TrackedMetric.Weight => r.Weight, TrackedMetric.Steps => r.Steps, _ => r.Sleep });
    }

    [Then("^biểu đồ cân nặng không có nhận xét$")]
    public void NoWeightRemark() => Assert.Null(progress.Last.Trend.Remarks.Weight);

    [Then("^(cân nặng|bước|giấc ngủ) tuần " + Q + " trên biểu đồ là " + Q + "$")]
    public void ShownValue(string metric, string week, string shown)
    {
        var m = MetricOf(metric);
        var w = progress.Last.Trend.Weeks.Single(x => Week(x) == week);
        Assert.Equal(shown, Show(m, m switch { TrackedMetric.Weight => w.Weight, TrackedMetric.Steps => w.Steps, _ => w.Sleep }));
    }

    [Then("^thay đổi giáo án có mốc " + Q + " với " + Q + "$")]
    public void MilestoneWith(string date, string line) =>
        Assert.Contains(progress.Last.Milestones, m => $"Hiệu lực từ {Dm(m.EffectiveDate)}" == date && m.Lines.Contains(line));

    [Then("^thay đổi giáo án chỉ có mốc phát hành phase " + Q + "$")]
    public void OnlyPublished(string phase) =>
        Assert.Equal([$"Phát hành phase {PhaseNamed(phase).Number}: {phase}."], progress.Last.Milestones.SelectMany(m => m.Lines));

    [Then("^các mốc thay đổi giáo án lần lượt hiệu lực từ (.+)$")]
    public void MilestoneOrder(string dates) =>
        Assert.Equal(StepText.Quoted(dates), progress.Last.Milestones.Select(m => Dm(m.EffectiveDate)));

    [Then("^mốc phát hành không nêu ngày coach phát hành$")]
    public void PublishedHasNoDate() => Assert.All(progress.Last.Milestones.Where(m => m.Kind == "Published"), m => Assert.Null(m.CreatedOn));

    [Then("^mốc " + Q + " nêu " + Q + " và " + Q + "$")]
    public void MilestoneLines(string date, string line, string edited)
    {
        var m = progress.Last.Milestones.Single(x => $"Hiệu lực từ {Dm(x.EffectiveDate)}" == date);
        Assert.Equal((true, edited), (m.Lines.Contains(line), $"Coach sửa {Dm(m.CreatedOn!.Value)}."));
    }

    [Then("^học viên không thấy lý do " + Q + ", tên coach hay số phiên bản$")]
    public void NoReason(string reason)
    {
        AssertHidden(reason);
        AssertHidden(AcceptanceContext.AdminName);
        Assert.DoesNotContain(MyPlanApi.Strings(progress.LastJson), s => s.Contains("version", StringComparison.OrdinalIgnoreCase) || s.StartsWith("Bản ", StringComparison.Ordinal));
    }

    [Then("^coach bị từ chối vì không phải học viên$")]
    public void CoachForbidden() => Assert.Equal(HttpStatusCode.Forbidden, progress.LastStatus);

    // NFR-f13-tien-do-hoc-vien-003: cùng tuần, cùng chỉ số — so với tab tiến độ phía coach (F08, GET /api/admin/students/{id}/phases/{phaseId}/progress)
    [Then("^cân nặng tuần " + Q + @" trên biểu đồ là ([\d,]+), bằng trung bình cân nặng tuần (\d+) coach thấy ở tab tiến độ của phase " + Q + "$")]
    public async Task MatchesCoach(string week, string kg, int coachWeek, string phase)
    {
        var mine = progress.Last.Trend.Weeks.Single(w => Week(w) == week).Weight;
        await coachProgress.ViewAsync(phase, myPlan.Me);
        var coach = coachProgress.Week(coachWeek).Metrics.Single(m => m.Code == "weight").Average;
        Assert.Equal((Number(kg), Number(kg)), (mine!.Value, Math.Round(coach!.Value, 1, MidpointRounding.AwayFromZero)));
    }
}
