using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F09 Task 9 — học viên đọc danh sách review và một review tuần (NFR-f09-review-tuan-001: theo token, phase của học viên khác coi như không tồn tại).
/// Task 10 — lưu nháp / nộp / nộp lại qua API học viên (MyReviewApi; basedOn = latestNumber đọc bằng GET ngay trước; "lúc …" tua đồng hồ rồi gọi và
/// để đồng hồ ở thời điểm đó). "Học viên đó" = học viên đăng nhập web học viên (file học viên) hoặc học viên của Background (file coach).
/// </summary>
[Binding]
public sealed class ReviewSubmitSteps(AcceptanceContext ctx, MyReviewApi api, MyPlanApi myPlan, StudentApi students, PhaseApi phases,
    RunningPhaseSetup planSetup)
{
    private const string Q = @"""([^""]*)""";

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private static string? NameOf(string group) => string.IsNullOrWhiteSpace(group) ? null : group.Trim().Trim('"');

    /// <summary>Phase nêu tên, không nêu → phase đang nói tới của scenario (Background: "Phase 2").</summary>
    private Guid PhaseOf(string? name) => phases.IdOf(string.IsNullOrEmpty(name) ? phases.Phase : name);

    private static DateTimeOffset Deadline(string text) =>
        new(DateTime.ParseExact(text, "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), StepText.VietnamOffset);

    private static IEnumerable<int> WeekNumbers(string text) =>
        Regex.Matches(text, @"tuần (\d+)").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));

    private IReadOnlyList<JsonElement> ListWeeks(string? phase = null)
    {
        var rows = api.RequireList().GetProperty("weeks").EnumerateArray().ToList();
        if (phase is null)
            return rows;
        var id = phases.IdOf(phase);
        return rows.Where(w => w.GetProperty("phaseId").GetGuid() == id).ToList();
    }

    private JsonElement ListWeek(int week, string? phase = null) =>
        ListWeeks(phase).First(w => w.GetProperty("week").GetInt32() == week);

    private IReadOnlyList<string> WeekExercises(int week)
    {
        var review = api.RequireReview();
        Assert.Equal(week, review.GetProperty("week").GetInt32());
        return review.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();
    }

    // ---------- Given ----------

    // NFR-f09-review-tuan-001: review của học viên khác dựng qua API học viên (token của học viên đó, basedOn từ GET)
    [Given("^học viên " + Q + " đã nộp review tuần (\\d+) của phase " + Q + " với ghi chú " + Q + "$")]
    public async Task OtherSubmitted(string student, int week, string phase, string note) =>
        Ok(await WriteAsync(Submit, student, phases.IdOf(phase), week, $" với stress 5 và ghi chú \"{note}\""));

    // Task 10: "học viên (đó )?đã (nộp|nộp lại|lưu nháp) review tuần N lúc "dd/MM/yyyy HH:mm"[ đuôi nội dung]" — tua đồng hồ rồi ghi, để đồng hồ ở đó
    [Given("^học viên (?:đó )?đã (nộp|nộp lại|lưu nháp) review tuần (\\d+) lúc " + Q + "(.*)$")]
    public async Task WroteAt(string action, int week, string at, string tail)
    {
        var parts = at.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        await students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute));
        await Wrote(action, week, tail);
    }

    // "học viên (đó )?đã (nộp|nộp lại|lưu nháp) review tuần N[ đuôi nội dung]" (không "lúc"); "… rồi nộp lại với stress M" = nộp rồi nộp lại
    [Given("^học viên (?:đó )?đã (nộp|nộp lại|lưu nháp) review tuần (\\d+)((?! lúc ).*)$")]
    public async Task Wrote(string action, int week, string tail)
    {
        var steps = tail.Split(" rồi nộp lại", StringSplitOptions.None);
        Ok(await WriteAsync(action, That, PhaseOf(null), week, steps[0]));
        foreach (var again in steps.Skip(1))
            Ok(await WriteAsync(Resubmit, That, PhaseOf(null), week, again));
    }

    // ---------- When ----------

    // @BR-f09-review-tuan-024
    [When("^học viên xem danh sách review$")]
    public async Task ViewList() => await api.List();

    // @BR-f09-review-tuan-038 NFR-f09-review-tuan-001: "học viên đó" hoặc học viên nêu tên; phase nêu tên hoặc phase của scenario
    [When("^học viên ((?:\"[^\"]*\" )?)xem review tuần (\\d+) của phase " + Q + "$")]
    public async Task ViewPhaseReview(string who, int week, string phase) => await api.Get(PhaseOf(phase), week, NameOf(who));

    [When("^học viên ((?:\"[^\"]*\" )?)xem review tuần (\\d+)$")]
    public async Task ViewReview(string who, int week) => await api.Get(PhaseOf(null), week, NameOf(who));

    [When("^học viên xem review tuần (\\d+) và danh sách review$")]
    public async Task ViewReviewAndList(int week)
    {
        await api.Get(PhaseOf(null), week);
        await api.List();
    }

    // Mỗi lần gọi API học viên đã đăng nhập lại (MyPlanApi.TokenAsync)
    [When("^học viên đăng nhập lại và xem review tuần (\\d+)$")]
    public async Task ReloginAndView(int week) => await api.Get(PhaseOf(null), week);

    // @BR-f09-review-tuan-004 … @BR-f09-review-tuan-023: "học viên ["X" ](nộp|nộp lại|lưu nháp) review tuần N[ của phase "P"][ đuôi nội dung]"
    [When("^học viên ((?:\"[^\"]*\" )?)(nộp|nộp lại|lưu nháp) review tuần (\\d+)((?: của phase \"[^\"]*\")?)(.*)$")]
    public async Task Write(string who, string action, int week, string phaseGroup, string tail)
    {
        var phase = Regex.Match(phaseGroup, Q) is { Success: true } m ? m.Groups[1].Value : null;
        await WriteAsync(action, NameOf(who) ?? That, PhaseOf(phase), week, tail);
    }

    // NFR-f09-review-tuan-001: token coach gọi API học viên → 403
    [When("^coach nộp review tuần (\\d+) với stress (\\d+) bằng chức năng của học viên$")]
    public Task CoachSubmits(int week, int stress) =>
        ctx.SendJsonAsync(HttpMethod.Post, $"{MyReviewApi.ReviewUrl(PhaseOf(null), week)}/submissions",
            new { basedOn = 0, stress, videos = Array.Empty<object>() }, students.AdminToken);

    // NFR-f09-review-tuan-004 @ADR-f09-review-tuan-005: hai thiết bị cùng nộp bản 1 → một 200, một 409 review.stale
    [When("^học viên " + Q + " cùng lúc nộp review tuần (\\d+) từ điện thoại và máy tính$")]
    public async Task SubmitTwice(string student, int week)
    {
        var statuses = await api.SubmitConcurrently(PhaseOf(null), week, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, student);
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], statuses.OrderBy(s => (int)s));
    }

    // ---------- Then ----------

    // @BR-f09-review-tuan-001 @BR-f09-review-tuan-024
    [Then("^danh sách review của phase " + Q + " chỉ có tuần (\\d+) tới tuần (\\d+)$")]
    public void ListOnlyWeeks(string phase, int from, int to) =>
        Assert.Equal(Enumerable.Range(from, to - from + 1).Reverse(), ListWeeks(phase).Select(w => w.GetProperty("week").GetInt32()));

    // @BR-f09-review-tuan-003 @BR-f09-review-tuan-024: thứ tự mới nhất trước
    [Then("^danh sách review của phase " + Q + " lần lượt là (tuần \\d+(?:(?:, | và )tuần \\d+)*)$")]
    public void ListInOrder(string phase, string weeks) =>
        Assert.Equal(WeekNumbers(weeks), ListWeeks(phase).Select(w => w.GetProperty("week").GetInt32()));

    [Then("^danh sách review không có tuần (\\d+)$")]
    public void ListHasNoWeek(int week) => Assert.DoesNotContain(ListWeeks(), w => w.GetProperty("week").GetInt32() == week);

    // @BR-f09-review-tuan-002 @BR-f09-review-tuan-005
    [Then("^tuần (\\d+) của phase " + Q + " có hạn " + Q + "$")]
    public void PhaseWeekDeadline(int week, string phase, string deadline) =>
        Assert.Equal(Deadline(deadline), ListWeek(week, phase).GetProperty("deadline").GetDateTimeOffset());

    [Then("^tuần (\\d+) có hạn " + Q + "$")]
    public void ListWeekDeadline(int week, string deadline) =>
        Assert.Equal(Deadline(deadline), ListWeek(week).GetProperty("deadline").GetDateTimeOffset());

    // @BR-f09-review-tuan-025
    [Then("^tuần (\\d+) trong danh sách ở trạng thái " + Q + "$")]
    public void ListWeekStatus(int week, string status) =>
        Assert.Equal(ReviewLabels.Status(status), ListWeek(week).GetProperty("status").GetString());

    [Then("^tuần (\\d+) trong danh sách không có nhãn \"Trễ\"$")]
    public void ListWeekNotLate(int week) => Assert.False(ListWeek(week).GetProperty("late").GetBoolean());

    // @BR-f09-review-tuan-005 @BR-f09-review-tuan-006
    [Then("^review tuần (\\d+) có hạn " + Q + "$")]
    public void ReviewDeadline(int week, string deadline)
    {
        var review = api.RequireReview();
        Assert.Equal(week, review.GetProperty("week").GetInt32());
        Assert.Equal(Deadline(deadline), review.GetProperty("deadline").GetDateTimeOffset());
    }

    // @BR-f09-review-tuan-012: bài gắn được video form = bài của tuần
    [Then("^bài gắn được video form của tuần (\\d+) gồm (.+)$")]
    public void VideoExercisesInclude(int week, string names)
    {
        var exercises = WeekExercises(week);
        foreach (var name in StepText.Quoted(names))
            Assert.Contains(name, exercises);
    }

    [Then("^bài gắn được video form của tuần (\\d+) không có " + Q + "$")]
    public void VideoExercisesExclude(int week, string name) => Assert.DoesNotContain(name, WeekExercises(week));

    // @BR-f09-review-tuan-038: tuần chưa nộp — số liệu sống
    [Then("^số liệu tuần (\\d+) có cân nặng trung bình " + Q + @" kg trên (\d+)/(\d+) ngày$")]
    public void WeightAverage(int week, string average, int days, int dayCount)
    {
        var review = api.RequireReview();
        Assert.Equal(week, review.GetProperty("week").GetInt32());
        var weight = review.GetProperty("report").GetProperty("metrics").EnumerateArray().Single(m => m.GetProperty("metric").GetString() == "Weight");
        Assert.Equal(decimal.Parse(average, NumberStyles.Number, Vi), weight.GetProperty("average").GetDecimal());
        Assert.Equal((days, dayCount), (weight.GetProperty("days").GetInt32(), weight.GetProperty("dayCount").GetInt32()));
    }

    // ---------- Then: review sau khi ghi (Task 10) ----------

    // @BR-f09-review-tuan-023: trạng thái review đọc bằng API học viên (không đổi trạng thái)
    [Then("^review tuần (\\d+) ở trạng thái " + Q + "$")]
    public async Task ReviewStatus(int week, string status)
    {
        var (code, body) = await api.Get(PhaseOf(null), week, That);
        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Equal(ReviewLabels.Status(status), body.GetProperty("status").GetString());
    }

    // @BR-f09-review-tuan-008 @BR-f09-review-tuan-009
    [Then("^review tuần (\\d+) (có|không có) nhãn \"Trễ\"$")]
    public async Task ReviewLate(int week, string has)
    {
        var (code, body) = await api.Get(PhaseOf(null), week, That);
        Assert.Equal(HttpStatusCode.OK, code);
        Assert.Equal(has == "có", body.GetProperty("late").GetBoolean());
    }

    // @BR-f09-review-tuan-001 @BR-f09-review-tuan-021
    [Then("^review tuần (\\d+) của phase " + Q + " có (bản \\d+(?: và bản \\d+)*)$")]
    public Task PhaseReviewHas(int week, string phase, string numbers) => HasVersions(phases.IdOf(phase), week, numbers);

    [Then("^review tuần (\\d+) có (bản \\d+(?: và bản \\d+)*)$")]
    public Task ReviewHas(int week, string numbers) => HasVersions(PhaseOf(null), week, numbers);

    // @BR-f09-review-tuan-017 @BR-f09-review-tuan-023: bị từ chối không thêm bản
    [Then("^review tuần (\\d+) chỉ có bản 1$")]
    public async Task OnlyFirst(int week) =>
        Assert.Equal([1], (await RequireReviewAsync(PhaseOf(null), week)).Submissions.Select(x => x.Number).OrderBy(n => n));

    // @BR-f09-review-tuan-010 … @BR-f09-review-tuan-015, @BR-f09-review-tuan-018: nội dung một bản
    [Then("^review tuần (\\d+) bản (\\d+) có (.+)$")]
    public async Task VersionHas(int week, int number, string what)
    {
        var version = (await RequireReviewAsync(PhaseOf(null), week)).Submissions.Single(x => x.Number == number);
        if (Regex.Match(what, @"^stress (\d+)$") is { Success: true } stress)
            Assert.Equal(int.Parse(stress.Groups[1].Value, CultureInfo.InvariantCulture), version.Stress);
        else if (Regex.Match(what, "^ghi chú " + Q + "$") is { Success: true } note)
            Assert.Equal(note.Groups[1].Value, version.Note);
        else if (Regex.Match(what, "^link ảnh bốn góc " + Q + "$") is { Success: true } photo)
            Assert.Equal(photo.Groups[1].Value, version.PhotoUrl);
        else if (Regex.Match(what, @"^link ảnh bốn góc dài (\d+) ký tự$") is { Success: true } length)
            Assert.Equal(int.Parse(length.Groups[1].Value, CultureInfo.InvariantCulture), version.PhotoUrl!.Length);
        else if (what.StartsWith("video form bài ", StringComparison.Ordinal))
            Assert.Equal(StepText.Quoted(what), version.Videos.Select(v => v.ExerciseName));
        else
            throw new InvalidOperationException($"Không hiểu nội dung bản nộp: {what}");
    }

    // @BR-f09-review-tuan-004 @BR-f09-review-tuan-010 @BR-f09-review-tuan-012 @BR-f09-review-tuan-020: bị từ chối không tạo review
    [Then("^tuần (\\d+) chưa có review$")]
    public async Task NoReview(int week) => Assert.Null(await ReviewAsync(StudentIdOf(That), PhaseOf(null), week));

    // NFR-f09-review-tuan-001
    [Then("^học viên " + Q + " chưa có review tuần (\\d+)$")]
    public async Task OtherHasNoReview(string student, int week)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var reviews = await scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().ListByStudentAsync(students.Ids[student]);
        Assert.DoesNotContain(reviews, r => r.WeekNumber == week);
    }

    // @BR-f09-review-tuan-016 @BR-f09-review-tuan-018
    [Then("^tuần (\\d+) không có nháp$")]
    public async Task NoDraft(int week) => Assert.Null(await DraftAsync(week));

    [Then("^tuần (\\d+) có nháp với ghi chú " + Q + "$")]
    public async Task DraftWithNote(int week, string note) => Assert.Equal(note, (await DraftAsync(week))?.Note);

    // @BR-f09-review-tuan-021 NFR-f09-review-tuan-004: tối đa một review mỗi (học viên, phase, tuần)
    [Then("^phase " + Q + " (có đúng một|không có) review tuần (\\d+)$")]
    public async Task PhaseReviewCount(string phase, string count, int week)
    {
        var phaseId = phases.IdOf(phase);
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(count == "có đúng một" ? 1 : 0, await db.WeeklyReviews.CountAsync(r => r.PhaseId == phaseId && r.WeekNumber == week));
    }

    // ---------- Ghi review qua API học viên ----------

    private const string Submit = "nộp";

    private const string Resubmit = "nộp lại";

    private const string SaveDraft = "lưu nháp";

    private const string DefaultPhoto = "https://drive.google.com/drive/folders/1aX";

    private const string DefaultVideo = "https://drive.google.com/file/d/7Qp/view";

    /// <summary>"Học viên đó": học viên đăng nhập web học viên (file học viên) hoặc học viên đang nói tới (Background file coach).</summary>
    private string That => myPlan.HasMe ? myPlan.Me : phases.Student;

    private Guid StudentIdOf(string name) => students.Ids[name];

    private static void Ok((HttpStatusCode Status, JsonElement Body) result) =>
        Assert.True(result.Status == HttpStatusCode.OK, $"{(int)result.Status}: {result.Body}");

    /// <summary>
    /// GET review (basedOn = latestNumber, bài của tuần theo tên, link hiện có cho "cùng các link") rồi lưu nháp / nộp với nội dung theo đuôi câu step:
    /// "với stress N", "không có stress", "chỉ với ghi chú …", "và ghi chú …", "link ảnh bốn góc[ "…"| Google Drive dài N ký tự]",
    /// "video form bài "…"[ là "…"]", "một video form cho mỗi bài …", ", không ghi chú, không link", "với cùng các link". Nộp không nêu stress → stress 4.
    /// </summary>
    private async Task<(HttpStatusCode Status, JsonElement Body)> WriteAsync(string action, string who, Guid phaseId, int week, string tail)
    {
        var (status, current) = await api.Get(phaseId, week, who);
        var found = status == HttpStatusCode.OK;
        // Task 11 — CÓ CHỦ Ý thêm bài vào giáo án: file coach không có bước "buổi … có bài …", phase Background chỉ có "Bench press". Câu nêu
        // "video form bài X" mà X chưa có trong tuần → thêm X vào cuối buổi đầu của phase (RunningPhaseSetup) rồi đọc lại. Hệ quả: bước này KHÔNG dùng
        // được để thử lỗi review.exercise_not_in_week — kịch bản đó phải gửi exerciseId lạ trực tiếp.
        var named = Regex.Matches(tail, "video form bài " + Q).Select(m => m.Groups[1].Value).ToList();
        if (found && named.Any(n => current.GetProperty("exercises").EnumerateArray().All(e => e.GetProperty("name").GetString() != n)))
        {
            foreach (var name in named)
                await planSetup.AddExerciseAsync(null, name);
            (status, current) = await api.Get(phaseId, week, who);
        }
        var exercises = found
            ? current.GetProperty("exercises").EnumerateArray().ToDictionary(e => e.GetProperty("name").GetString()!, e => e.GetProperty("exerciseId").GetGuid())
            : [];
        Guid ExerciseId(string name) => exercises.TryGetValue(name, out var id) ? id : Guid.NewGuid();

        int? stress = Regex.Match(tail, @"^(?: chỉ)? với stress (\d+)") is { Success: true } s ? int.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture)
            : action == SaveDraft || tail.Contains("không có stress", StringComparison.Ordinal) ? null : 4;
        var note = Regex.Match(tail, "ghi chú " + Q) is { Success: true } n ? n.Groups[1].Value : null;
        string? photo = null;
        var videos = new List<object>();
        if (tail.Contains("cùng các link", StringComparison.Ordinal))
        {
            var form = current.GetProperty("form");
            photo = form.GetProperty("photoUrl").GetString();
            videos.AddRange(form.GetProperty("videos").EnumerateArray()
                .Select(v => (object)new { exerciseId = v.GetProperty("exerciseId").GetGuid(), url = v.GetProperty("url").GetString() }));
        }
        if (Regex.Match(tail, "link ảnh bốn góc " + Q) is { Success: true } p)
            photo = p.Groups[1].Value;
        else if (Regex.Match(tail, @"link ảnh bốn góc Google Drive dài (\d+) ký tự") is { Success: true } longLink)
            photo = LongDriveLink(int.Parse(longLink.Groups[1].Value, CultureInfo.InvariantCulture));
        else if (tail.Contains("link ảnh bốn góc", StringComparison.Ordinal))
            photo = DefaultPhoto;
        if (Regex.Match(tail, "một video form cho mỗi bài (.+)$") is { Success: true } each)
            videos.AddRange(StepText.Quoted(each.Groups[1].Value).Select(name => (object)new { exerciseId = ExerciseId(name), url = DefaultVideo }));
        else if (Regex.Match(tail, "video form bài " + Q + "(?: là " + Q + ")?") is { Success: true } video)
            videos.Add(new { exerciseId = ExerciseId(video.Groups[1].Value), url = video.Groups[2].Success ? video.Groups[2].Value : DefaultVideo });

        var basedOn = found ? current.GetProperty("latestNumber").GetInt32() : 0;
        var body = new { basedOn, stress, note, photoUrl = photo, videos };
        return action == SaveDraft ? await api.SaveDraft(phaseId, week, body, who) : await api.Submit(phaseId, week, body, who);
    }

    /// <summary>@BR-f09-review-tuan-013: link Drive hợp lệ đúng <paramref name="length"/> ký tự.</summary>
    private static string LongDriveLink(int length)
    {
        const string prefix = "https://drive.google.com/file/d/";
        return prefix + new string('a', length - prefix.Length);
    }

    private async Task HasVersions(Guid phaseId, int week, string numbers)
    {
        var expected = Regex.Matches(numbers, @"bản (\d+)").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        var review = await RequireReviewAsync(phaseId, week);
        var actual = review.Submissions.Select(x => x.Number).ToList();
        Assert.All(expected, n => Assert.Contains(n, actual));
        Assert.Equal(expected.Max(), review.LatestNumber);
    }

    private async Task<WeeklyReview?> ReviewAsync(Guid studentId, Guid phaseId, int week)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IWeeklyReviewRepository>().GetAsync(studentId, phaseId, week);
    }

    private async Task<WeeklyReview> RequireReviewAsync(Guid phaseId, int week) =>
        await ReviewAsync(StudentIdOf(That), phaseId, week) ?? throw new InvalidOperationException($"Tuần {week} chưa có review.");

    private async Task<ReviewDraft?> DraftAsync(int week)
    {
        var phaseId = PhaseOf(null);
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var drafts = await scope.ServiceProvider.GetRequiredService<IReviewDraftRepository>().ListByStudentAsync(StudentIdOf(That));
        return drafts.SingleOrDefault(d => d.PhaseId == phaseId && d.WeekNumber == week);
    }
}
