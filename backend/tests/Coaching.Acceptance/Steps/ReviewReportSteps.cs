using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F09 Task 11 — dựng số liệu tuần của "học viên đó" (nhật ký, check-in qua API học viên F12; ngày sau hôm nay: tua đồng hồ tới ngày đó rồi tua về) và
/// đọc số liệu bản chụp coach thấy (@BR-f09-review-tuan-028 … @BR-f09-review-tuan-037, NFR-f09-review-tuan-003).
/// </summary>
[Binding]
public sealed class ReviewReportSteps(AcceptanceContext ctx, AdminReviewApi coach, MyReviewApi mine, MyPlanApi myPlan, MyTrackingApi tracking,
    StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle, RunningPhaseSetup planSetup)
{
    private const string Q = @"""([^""]*)""";

    private const string Weekday = "(?:thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    private static readonly NumberFormatInfo Vi = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NegativeSign = "-" };

    private static readonly IReadOnlyDictionary<string, (string Metric, string Key)> Metrics = new Dictionary<string, (string, string)>
    {
        ["cân nặng"] = ("Weight", "weightKg"),
        ["bước"] = ("Steps", "steps"),
        ["giấc ngủ"] = ("Sleep", "sleepHours"),
        ["tuân thủ tập"] = ("TrainingAdherence", "trainingAdherence"),
        ["tuân thủ ăn"] = ("DietAdherence", "dietAdherence"),
    };

    /// <summary>"Học viên đó": học viên đăng nhập web học viên (file học viên) hoặc học viên của Background (file coach).</summary>
    private string That => myPlan.HasMe ? myPlan.Me : phases.Student;

    private Guid PhaseId => phases.IdOf(phases.Phase);

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, Vi);

    private static string Text(decimal value, string format = "#,0.#") => value.ToString(format, Vi);

    /// <summary>"−0,3" / "+0,3" (dấu trừ U+2212 như living doc).</summary>
    private static string Signed(decimal value) => (value < 0 ? "−" : "+") + Text(Math.Abs(value));

    private static async Task OkAsync(HttpResponseMessage response) =>
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    // ---------- Dựng nhật ký ----------

    // @BR-f09-review-tuan-028
    [Given("^học viên đó đã hoàn thành các buổi (.+) của tuần (\\d+)$")]
    public async Task CompletedSessions(string names, int week)
    {
        foreach (var name in StepText.Quoted(names))
            await CompleteAsync(await SessionDateAsync(name, week), 1);
    }

    // @BR-f09-review-tuan-050: buổi Hoàn thành còn bài chưa có set không được gợi ý ghi nốt
    [Given("^học viên đó đã hoàn thành buổi " + Q + " ngày " + Q + @" với (\d+) trong (\d+) bài$")]
    public async Task CompletedWithSome(string session, string date, int logged, int total)
    {
        await planSetup.FillSessionAsync(session, total);
        await CompleteAsync(await DateOfAsync(session, date), logged);
    }

    [Given("^nhật ký buổi " + Q + " ngày " + Q + " đang lưu dở$")]
    public async Task Draft(string session, string date) => await OkAsync(await tracking.SetStatusAsync(await DateOfAsync(session, date), "Draft", That));

    [Given("^học viên đó đã bỏ buổi " + Q + " ngày " + Q + "$")]
    public async Task Skipped(string session, string date) => await OkAsync(await tracking.SetStatusAsync(await DateOfAsync(session, date), "Skipped", That));

    // @BR-f09-review-tuan-036 @BR-f09-review-tuan-050: nhật ký Lưu dở có set cho k bài đầu của buổi n bài
    [Given("^học viên đó đã ghi set cho (\\d+) trong (\\d+) bài của buổi " + Q + " ngày " + Q + "$")]
    public async Task SavedSome(int logged, int total, string session, string date)
    {
        await planSetup.FillSessionAsync(session, total);
        await SaveFirstExercisesAsync(await DateOfAsync(session, date), logged);
    }

    // @BR-f09-review-tuan-030 @BR-f09-review-tuan-037: bài chưa có trong buổi của ngày đó được thêm vào buổi trước khi ghi
    [Given("^học viên đó đã ghi bài " + Q + " ngày " + Q + " là (.+)$")]
    public async Task SavedExercise(string exercise, string date, string sets)
    {
        var day = Date(date);
        await planSetup.AddExerciseAsync(await SessionOnAsync(day), exercise);
        var number = 0;
        foreach (var (kg, reps) in ParseSets(sets))
            await tracking.SaveSetOkAsync(day, exercise, ++number, kg, reps, That);
    }

    // NFR-f09-review-tuan-003: dữ liệu gốc đổi sau khi nộp
    [Given("^học viên đó xoá các set bài " + Q + " ngày " + Q + "$")]
    public async Task DeletedSets(string exercise, string date)
    {
        var day = Date(date);
        var log = await LogAsync(day);
        foreach (var set in log.Exercises.Single(e => e.Name == exercise).Sets.OrderByDescending(s => s.Number))
            await OkAsync(await tracking.DeleteSetAsync(day, exercise, set.Number, That));
        Assert.Empty((await LogAsync(day)).Exercises.Single(e => e.Name == exercise).Sets);
    }

    // @BR-f09-review-tuan-033: volume tuần = một set kg × 10 reps ở buổi đầu đã qua của mỗi tuần
    [Given("^học viên đó có volume bài " + Q + @" tuần (\d+) là " + Q + @" kg và tuần (\d+) là " + Q + " kg$")]
    public async Task Volumes(string exercise, int firstWeek, string firstVolume, int secondWeek, string secondVolume)
    {
        foreach (var (week, volume) in new[] { (firstWeek, firstVolume), (secondWeek, secondVolume) })
        {
            var (day, session) = await FirstSessionAsync(week);
            await planSetup.AddExerciseAsync(session, exercise);
            await tracking.SaveSetOkAsync(day, exercise, 1, Number(volume) / 10m, 10m, That);
        }
    }

    // ---------- Dựng check-in ----------

    // @BR-f09-review-tuan-029: giá trị theo thứ tự ngày của tuần, "chưa nhập" = bỏ ngày đó
    [Given("^học viên đó có check-in tuần (\\d+) với bước " + Q + "$")]
    public async Task StepsOfWeek(int week, string values)
    {
        var days = await WeekDaysAsync(week);
        var items = values.Split(", ");
        Assert.Equal(days.Count, items.Length);
        for (var i = 0; i < days.Count; i++)
        {
            if (items[i] != "chưa nhập")
                await CheckInAsync(days[i], new Dictionary<string, object?> { ["steps"] = Number(items[i]) });
        }
    }

    // @BR-f09-review-tuan-029: n ngày đầu của tuần cùng giá trị (tuân thủ là số nguyên → tổng làm tròn của x × n rải đều, trung bình làm tròn 1 số lẻ = x)
    [Given("^học viên đó có (cân nặng|giấc ngủ|tuân thủ tập|tuân thủ ăn) trung bình " + Q + @" trên (\d+) ngày của tuần (\d+)$")]
    public async Task MetricAverage(string metric, string average, int count, int week)
    {
        var days = (await WeekDaysAsync(week)).Take(count).ToList();
        Assert.Equal(count, days.Count);
        var key = Metrics[metric].Key;
        var value = Number(average);
        var whole = key.EndsWith("Adherence", StringComparison.Ordinal);
        var total = (int)Math.Round(value * count, MidpointRounding.AwayFromZero);
        for (var i = 0; i < count; i++)
        {
            object v = whole ? total / count + (i < total % count ? 1 : 0) : value;
            await CheckInAsync(days[i], new Dictionary<string, object?> { [key] = v });
        }
    }

    [Given("^học viên đó có check-in mọi ngày tuần (\\d+) nhưng không nhập giấc ngủ$")]
    public async Task AllButSleep(int week)
    {
        foreach (var day in await WeekDaysAsync(week))
            await CheckInAsync(day, new Dictionary<string, object?> { ["weightKg"] = 72m, ["steps"] = 10000 });
    }

    // @BR-f09-review-tuan-048
    [Given("^học viên đó có check-in mọi ngày tuần (\\d+) trừ " + Weekday + " " + Q + "$")]
    public async Task AllBut(int week, string except)
    {
        foreach (var day in (await WeekDaysAsync(week)).Where(d => d != Date(except)))
            await CheckInAsync(day, new Dictionary<string, object?> { ["weightKg"] = 72m });
    }

    // @BR-f09-review-tuan-032
    [Given("^học viên đó có check-in cân nặng từ " + Q + " tới " + Q + "$")]
    public async Task WeightRange(string from, string to)
    {
        for (var day = Date(from); day <= Date(to); day = day.AddDays(1))
            await CheckInAsync(day, new Dictionary<string, object?> { ["weightKg"] = 72m });
    }

    // @BR-f09-review-tuan-033 @BR-f09-review-tuan-035: mọi ngày của tuần cùng cân nặng
    [Given("^học viên đó có cân nặng trung bình tuần (\\d+) là " + Q + " kg$")]
    public Task WeekWeight(int week, string kg) => WeekWeightAsync(week, kg);

    [Given("^học viên đó có cân nặng trung bình tuần (\\d+) là " + Q + " kg và tuần (\\d+) là " + Q + " kg$")]
    public async Task WeekWeights(int firstWeek, string firstKg, int secondWeek, string secondKg)
    {
        await WeekWeightAsync(firstWeek, firstKg);
        await WeekWeightAsync(secondWeek, secondKg);
    }

    [Given("^học viên đó sửa mọi check-in tuần (\\d+) thành cân nặng " + Q + " kg$")]
    public Task EditWeek(int week, string kg) => WeekWeightAsync(week, kg);

    [Given("^học viên đó đã check-in ngày " + Q + " với (.+)$")]
    public Task CheckedIn(string date, string values) => CheckInAsync(Date(date), ParseValues(values));

    [Given("^học viên đó sửa check-in ngày " + Q + " thành cân nặng " + Q + " kg$")]
    public Task EditedCheckIn(string date, string kg) => CheckInAsync(Date(date), new Dictionary<string, object?> { ["weightKg"] = Number(kg) });

    // ---------- Dựng giáo án ----------

    // @BR-f09-review-tuan-031: nội dung phase (chưa có phiên bản) hiệu lực mọi ngày của phase, gồm ngày nêu
    [Given("^phiên bản giáo án hiệu lực ngày " + Q + " đặt chỉ tiêu bước " + Q + "$")]
    public Task StepsTarget(string date, string range) => TargetsAsync(date, range, null);

    [Given("^phiên bản giáo án hiệu lực ngày " + Q + " đặt chỉ tiêu bước " + Q + " và chỉ tiêu cân nặng " + Q + "$")]
    public Task StepsAndWeightTarget(string date, string range, string weight) => TargetsAsync(date, range, weight);

    private async Task TargetsAsync(string date, string range, string? weight)
    {
        Assert.True(Date(date) <= myPlan.Today, "Nội dung phase hiệu lực từ ngày bắt đầu tới hôm nay.");
        var (from, to) = Range(range);
        await planSetup.SetTargetsAsync(t => new TargetsCommand(new TargetCommand("Range", from, to), t?.Sleep, t?.Water, t?.Salt, weight ?? t?.Weight));
    }

    // @BR-f09-review-tuan-035: phiên bản mới (hiệu lực hôm nay) sau khi nộp
    [Given("^coach đã phát hành phiên bản mới hiệu lực từ " + Q + " đặt chỉ tiêu bước " + Q + "$")]
    public Task NewVersion(string date, string range)
    {
        var (from, to) = Range(range);
        return myPlan.CreateVersionAsync(PhaseId, Date(date),
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, from, to) } }, "Đổi chỉ tiêu bước");
    }

    // @BR-f09-review-tuan-048
    [Given("^phase " + Q + " không theo dõi chỉ số check-in hằng ngày nào$")]
    public Task NoDailyMetrics(string phase) => planSetup.WeeklyMetricsOnlyAsync(phases.IdOf(phase));

    // @BR-f09-review-tuan-033: phase trước của học viên đó (4 tuần, kết thúc ngày nêu) — phase đang nói tới vẫn là phase của Background
    [Given("^học viên đó có phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public async Task PreviousPhase(string phase, string endedOn)
    {
        var current = phases.CurrentPhase;
        await lifecycle.SeedEndedAsync(That, phase, Date(endedOn));
        phases.CurrentPhase = current;
    }

    // ---------- Then: số liệu bản chụp coach thấy ----------

    private JsonElement Review(int week)
    {
        var review = coach.RequireReview();
        Assert.Equal(week, review.GetProperty("week").GetInt32());
        return review;
    }

    private JsonElement Report(int week) => Review(week).GetProperty("report");

    private JsonElement Metric(int week, string metric) =>
        Report(week).GetProperty("metrics").EnumerateArray().Single(m => m.GetProperty("metric").GetString() == Metrics[metric].Metric);

    private static decimal? Dec(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetDecimal();

    // @BR-f09-review-tuan-028
    [Then("^số liệu tuần (\\d+) có buổi tập " + Q + " kèm " + Q + "$")]
    public void Sessions(int week, string count, string gaps)
    {
        var sessions = Report(week).GetProperty("sessions");
        Assert.Equal(count, $"{sessions.GetProperty("completed").GetInt32()}/{sessions.GetProperty("planned").GetInt32()}");
        var actual = sessions.GetProperty("notCompleted").EnumerateArray().Select(g => $"{g.GetProperty("name").GetString()} " + g.GetProperty("status").GetString() switch
        {
            "Draft" => "lưu dở",
            "Skipped" => "bỏ buổi",
            "NotLogged" => "chưa ghi",
            var other => other,
        });
        Assert.Equal(gaps, string.Join(", ", actual));
    }

    // @BR-f09-review-tuan-029
    [Then("^số liệu tuần (\\d+) có bước trung bình " + Q + @" trên (\d+)/(\d+) ngày$")]
    public void StepsAverage(int week, string average, int days, int dayCount)
    {
        var m = Metric(week, "bước");
        Assert.Equal((average, days, dayCount), (Text(Dec(m, "average")!.Value, "#,0"), m.GetProperty("days").GetInt32(), m.GetProperty("dayCount").GetInt32()));
    }

    [Then("^số liệu tuần (\\d+) có (cân nặng|giấc ngủ|tuân thủ tập|tuân thủ ăn) " + Q + "$")]
    public void MetricText(int week, string metric, string expected)
    {
        var m = Metric(week, metric);
        var unit = metric switch { "cân nặng" => " kg", "giấc ngủ" => " giờ", _ => "/10" };
        Assert.Equal(expected, $"{Text(Dec(m, "average")!.Value)}{unit}, {m.GetProperty("days").GetInt32()}/{m.GetProperty("dayCount").GetInt32()} ngày");
    }

    // @BR-f09-review-tuan-032
    [Then("^số liệu tuần (\\d+) có cân nặng trung bình trên (\\d+)/(\\d+) ngày$")]
    public void WeightDays(int week, int days, int dayCount)
    {
        var m = Metric(week, "cân nặng");
        Assert.NotNull(Dec(m, "average"));
        Assert.Equal((days, dayCount), (m.GetProperty("days").GetInt32(), m.GetProperty("dayCount").GetInt32()));
    }

    [Then("^số liệu tuần (\\d+) không có trung bình giấc ngủ, (\\d+)/(\\d+) ngày$")]
    public void NoSleepAverage(int week, int days, int dayCount)
    {
        var m = Metric(week, "giấc ngủ");
        Assert.Null(Dec(m, "average"));
        Assert.Equal((days, dayCount), (m.GetProperty("days").GetInt32(), m.GetProperty("dayCount").GetInt32()));
    }

    private JsonElement ExerciseRow(int week, string exercise) =>
        Report(week).GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("name").GetString() == exercise);

    // @BR-f09-review-tuan-030
    [Then("^volume tuần (\\d+) của bài " + Q + " là " + Q + " kg$")]
    public void Volume(int week, string exercise, string volume) =>
        Assert.Equal(volume, Text(Dec(ExerciseRow(week, exercise), "volume")!.Value, "#,0.##"));

    // @BR-f09-review-tuan-031 @BR-f09-review-tuan-035
    [Then("^chỉ tiêu tuần (\\d+) có bước " + Q + "$")]
    public void StepsTargetIs(int week, string range)
    {
        var m = Metric(week, "bước");
        Assert.Equal(range, $"{Text(Dec(m, "targetFrom")!.Value, "#,0")}–{Text(Dec(m, "targetTo")!.Value, "#,0")}");
    }

    [Then("^chỉ tiêu tuần (\\d+) có bước " + Q + " và cân nặng " + Q + "$")]
    public void StepsAndWeightTargetIs(int week, string range, string weight)
    {
        StepsTargetIs(week, range);
        Assert.Equal(weight, Metric(week, "cân nặng").GetProperty("targetText").GetString());
    }

    // @BR-f09-review-tuan-033
    [Then("^review tuần (\\d+) có cân nặng " + Q + " kg so với tuần (\\d+) " + Q + " kg, thay đổi " + Q + " kg$")]
    public void WeightCompared(int week, string current, int previousWeek, string previous, string change)
    {
        Assert.Equal(week - 1, previousWeek);
        var m = Metric(week, "cân nặng");
        Assert.Equal((current, previous, change), (Text(Dec(m, "average")!.Value), Text(Dec(m, "previous")!.Value), Signed(Dec(m, "change")!.Value)));
    }

    [Then("^review tuần (\\d+) có volume bài " + Q + " " + Q + " kg, thay đổi " + Q + "$")]
    public void VolumeCompared(int week, string exercise, string volumes, string change)
    {
        var row = ExerciseRow(week, exercise);
        Assert.Equal(volumes, $"{Text(Dec(row, "previousVolume")!.Value, "#,0.##")} → {Text(Dec(row, "volume")!.Value, "#,0.##")}");
        Assert.Equal(change, Signed(Dec(row, "changePercent")!.Value) + "%");
    }

    [Then("^review tuần (\\d+) không có phần so sánh$")]
    public void NoComparison(int week)
    {
        var report = Report(week);
        Assert.False(report.GetProperty("hasPrevious").GetBoolean());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("previousStress").ValueKind);
        Assert.All(report.GetProperty("metrics").EnumerateArray(), m => Assert.Null(Dec(m, "previous")));
    }

    // @BR-f09-review-tuan-034
    [Then("^review tuần (\\d+) có stress " + Q + " so với tuần (\\d+) " + Q + "$")]
    public void StressCompared(int week, string stress, int previousWeek, string previous)
    {
        Assert.Equal(week - 1, previousWeek);
        var report = Report(week);
        Assert.Equal((stress, previous), ($"{report.GetProperty("stress").GetInt32()}/10", $"{report.GetProperty("previousStress").GetInt32()}/10"));
    }

    [Then("^review tuần (\\d+) có stress " + Q + " và không có stress tuần (\\d+)$")]
    public void StressAlone(int week, string stress, int previousWeek)
    {
        Assert.Equal(week - 1, previousWeek);
        var report = Report(week);
        Assert.Equal(stress, $"{report.GetProperty("stress").GetInt32()}/10");
        Assert.Equal(JsonValueKind.Null, report.GetProperty("previousStress").ValueKind);
    }

    // @BR-f09-review-tuan-035
    [Then("^review tuần (\\d+) so với tuần (\\d+) có cân nặng tuần (\\d+) " + Q + " kg$")]
    public void PreviousWeight(int week, int previousWeek, int again, string kg)
    {
        Assert.Equal((week - 1, week - 1), (previousWeek, again));
        Assert.Equal(kg, Text(Dec(Metric(week, "cân nặng"), "previous")!.Value));
    }

    [Then("^ngày " + Q + " có cân nặng " + Q + " kg trong bản (\\d+) và " + Q + " kg trong bản (\\d+)$")]
    public async Task DayWeightByVersion(string date, string firstKg, int first, string secondKg, int second)
    {
        Assert.Equal(firstKg, await DayWeightAsync(date, first));
        Assert.Equal(secondKg, await DayWeightAsync(date, second));
    }

    private async Task<string> DayWeightAsync(string date, int number)
    {
        var review = coach.RequireReview();
        var (status, body) = await coach.Get(review.GetProperty("student").GetProperty("id").GetGuid(), review.GetProperty("phaseId").GetGuid(),
            review.GetProperty("week").GetInt32(), number);
        Assert.Equal(HttpStatusCode.OK, status);
        return Text(Dec(Day(body, date), "weightKg")!.Value);
    }

    private static JsonElement Day(JsonElement review, string date) =>
        review.GetProperty("report").GetProperty("days").EnumerateArray().Single(d => DateOnly.Parse(d.GetProperty("date").GetString()!, CultureInfo.InvariantCulture) == Date(date));

    // @BR-f09-review-tuan-036
    [Then("^ngày " + Q + " có buổi " + Q + ", cân nặng " + Q + " kg, bước " + Q + "$")]
    public void DayFull(string date, string session, string kg, string steps)
    {
        var day = Day(coach.RequireReview(), date);
        Assert.Equal(session, SessionText(day));
        Assert.Equal((kg, steps), (Text(Dec(day, "weightKg")!.Value), Text(Dec(day, "steps")!.Value, "#,0")));
    }

    [Then("^ngày " + Q + " có buổi " + Q + ", bước và giấc ngủ chưa nhập$")]
    public void DayWithoutStepsAndSleep(string date, string session)
    {
        var day = Day(coach.RequireReview(), date);
        Assert.Equal(session, SessionText(day));
        Assert.Equal((null, null), (Dec(day, "steps"), Dec(day, "sleepHours")));
    }

    /// <summary>"Push 2, 3/5 bài" · "Nghỉ" (ngày không có buổi).</summary>
    private static string SessionText(JsonElement day)
    {
        var session = day.GetProperty("session");
        if (session.ValueKind == JsonValueKind.Null)
            return "Nghỉ";
        var name = session.GetProperty("name").GetString();
        return session.GetProperty("logged").ValueKind == JsonValueKind.Null
            ? name!
            : $"{name}, {session.GetProperty("logged").GetInt32()}/{session.GetProperty("total").GetInt32()} bài";
    }

    // @BR-f09-review-tuan-037: tuần của review = "sets", tuần trước = "previousSets"
    [Then("^bài " + Q + " có tuần (\\d+) " + Q + " và tuần (\\d+) " + Q + "$")]
    public void ExerciseSets(string exercise, int firstWeek, string first, int secondWeek, string second)
    {
        var week = coach.RequireReview().GetProperty("week").GetInt32();
        var row = ExerciseRow(week, exercise);
        Assert.Equal(first, SetsText(SetsOf(row, week, firstWeek)));
        Assert.Equal(second, SetsText(SetsOf(row, week, secondWeek)));
    }

    [Then("^bài " + Q + " có tuần (\\d+) trống và không có thay đổi volume$")]
    public void ExerciseEmptyWeek(string exercise, int emptyWeek)
    {
        var week = coach.RequireReview().GetProperty("week").GetInt32();
        var row = ExerciseRow(week, exercise);
        Assert.Equal(string.Empty, SetsText(SetsOf(row, week, emptyWeek)));
        Assert.Null(Dec(row, "changePercent"));
    }

    // NFR-f09-review-tuan-003
    [Then("^bài " + Q + " có tuần (\\d+) " + Q + " và volume " + Q + " kg$")]
    public void ExerciseSetsAndVolume(string exercise, int setsWeek, string sets, string volume)
    {
        var week = coach.RequireReview().GetProperty("week").GetInt32();
        Assert.Equal(week, setsWeek);
        var row = ExerciseRow(week, exercise);
        Assert.Equal(sets, SetsText(SetsOf(row, week, setsWeek)));
        Assert.Equal(volume, Text(Dec(row, "volume")!.Value, "#,0.##"));
    }

    private static JsonElement SetsOf(JsonElement row, int reviewWeek, int week) =>
        week == reviewWeek ? row.GetProperty("sets") : week == reviewWeek - 1 ? row.GetProperty("previousSets")
            : throw new ArgumentOutOfRangeException(nameof(week), week, "Bản chụp chỉ có tuần của review và tuần trước.");

    /// <summary>"26 kg × 9, 8, 8" (cùng kg) · "24 kg × 10, 25 kg × 8" · "" (không có set).</summary>
    private static string SetsText(JsonElement sets)
    {
        if (sets.ValueKind == JsonValueKind.Null)
            return string.Empty;
        var list = sets.EnumerateArray().Select(s => (Kg: Dec(s, "kg"), Reps: s.GetProperty("reps").GetInt32())).ToList();
        if (list.Count == 0)
            return string.Empty;
        return list.Select(s => s.Kg).Distinct().Count() == 1
            ? $"{Text(list[0].Kg!.Value, "0.##")} kg × {string.Join(", ", list.Select(s => s.Reps))}"
            : string.Join(", ", list.Select(s => $"{Text(s.Kg!.Value, "0.##")} kg × {s.Reps}"));
    }

    // ---------- Hỗ trợ ----------

    /// <summary>"26 kg × 9, 26 kg × 8" → (kg, reps) theo thứ tự set.</summary>
    private static IReadOnlyList<(decimal Kg, decimal Reps)> ParseSets(string text) =>
        text.Split(", ").Select(item => Regex.Match(item, @"^(\S+) kg × (\d+)$") is { Success: true } m
            ? (Number(m.Groups[1].Value), Number(m.Groups[2].Value))
            : throw new FormatException($"Set không đúng mẫu \"kg × reps\": {item}")).ToList();

    /// <summary>"cân nặng "72,4" kg" · "cân nặng "72,2" kg và bước "10.900"".</summary>
    private static Dictionary<string, object?> ParseValues(string text)
    {
        var body = new Dictionary<string, object?>();
        foreach (var part in text.Split(" và "))
        {
            var m = Regex.Match(part, "^(cân nặng|bước|giấc ngủ) " + Q + "(?: kg| giờ)?$");
            Assert.True(m.Success, $"Không hiểu chỉ số check-in: {part}");
            body[Metrics[m.Groups[1].Value].Key] = Number(m.Groups[2].Value);
        }
        return body;
    }

    private static (decimal From, decimal To) Range(string text) =>
        text.Split('–') is [var from, var to] ? (Number(from), Number(to)) : throw new FormatException($"Khoảng không đúng mẫu \"a–b\": {text}");

    private async Task WeekWeightAsync(int week, string kg)
    {
        foreach (var day in await WeekDaysAsync(week))
            await CheckInAsync(day, new Dictionary<string, object?> { ["weightKg"] = Number(kg) });
    }

    /// <summary>Các ngày của tuần review (đã tính ngày tạm dừng — đọc bằng API học viên).</summary>
    private async Task<IReadOnlyList<DateOnly>> WeekDaysAsync(int week)
    {
        var (status, review) = await mine.Get(PhaseId, week, That);
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        var from = DateOnly.Parse(review.GetProperty("from").GetString()!, CultureInfo.InvariantCulture);
        var to = DateOnly.Parse(review.GetProperty("to").GetString()!, CultureInfo.InvariantCulture);
        return Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
    }

    /// <summary>Check-in qua API học viên; ngày sau hôm nay → tua đồng hồ tới sáng ngày đó rồi tua về (API không nhận ngày tương lai).</summary>
    private async Task CheckInAsync(DateOnly day, Dictionary<string, object?> body)
    {
        if (day <= myPlan.Today)
        {
            await tracking.SaveCheckInOkAsync(day, body, That);
            return;
        }
        var held = ctx.Clock.GetUtcNow();
        await students.MoveClockToAsync(new DateTimeOffset(day.ToDateTime(new TimeOnly(6, 0)), StepText.VietnamOffset));
        await tracking.SaveCheckInOkAsync(day, body, That);
        await students.MoveClockToAsync(held);
    }

    private async Task<Coaching.Application.Client.MySessionLogDto> LogAsync(DateOnly day)
    {
        await OkAsync(await tracking.TrySessionLogAsync(day, That));
        return tracking.LastLog!;
    }

    private async Task<string> SessionOnAsync(DateOnly day) => (await LogAsync(day)).SessionName;

    private async Task<DateOnly> DateOfAsync(string session, string date)
    {
        var day = Date(date);
        Assert.Equal(session, await SessionOnAsync(day));
        return day;
    }

    /// <summary>Ngày của buổi <paramref name="session"/> trong tuần <paramref name="week"/> theo lịch học viên (đã tính buổi dời).</summary>
    private async Task<DateOnly> SessionDateAsync(string session, int week)
    {
        await OkAsync(await myPlan.TryWeekAsync(PhaseId, week, That));
        return myPlan.LastWeek!.Days.SelectMany(d => d.Sessions).Single(s => s.Name == session).Date;
    }

    private async Task<(DateOnly Day, string Session)> FirstSessionAsync(int week)
    {
        await OkAsync(await myPlan.TryWeekAsync(PhaseId, week, That));
        var first = myPlan.LastWeek!.Days.SelectMany(d => d.Sessions).Where(s => s.Date <= myPlan.Today).OrderBy(s => s.Date).First();
        return (first.Date, first.Name);
    }

    /// <summary>Một set 20 kg × 10 cho <paramref name="count"/> bài đầu của buổi trong ngày.</summary>
    private async Task SaveFirstExercisesAsync(DateOnly day, int count)
    {
        var log = await LogAsync(day);
        Assert.True(log.Exercises.Count >= count, $"Buổi {log.SessionName} chỉ có {log.Exercises.Count} bài.");
        foreach (var exercise in log.Exercises.Take(count))
            await tracking.SaveSetOkAsync(day, exercise.Name, 1, 20m, 10m, That);
    }

    private async Task CompleteAsync(DateOnly day, int exercises)
    {
        await SaveFirstExercisesAsync(day, exercises);
        await OkAsync(await tracking.SetStatusAsync(day, "Completed", That));
    }
}
