using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Abstractions;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F09 Task 11 — coach xem review (bản chụp, các bản, gợi ý bổ sung), đánh dấu đã xem (@ADR-f09-review-tuan-006: "mở/xem" = GET rồi POST viewed như
/// màn AD06), đánh dấu link; coach không sửa được số liệu học viên (@BR-f09-review-tuan-054); phân quyền hai phía (NFR-f09-review-tuan-001).
/// Task 12: phản hồi / yêu cầu bổ sung qua API coach (@ADR-f09-review-tuan-013), tiền đề trạng thái review, học viên đọc phản hồi / mục cần bổ sung.
/// Task 13–14 thêm hạn riêng / dashboard vào lớp này. Một số câu do Task 9 sở hữu (plan "Ghép plan") cũng nằm ở lớp này vì cần API coach:
/// tiền đề "review tuần N của học viên đó ở trạng thái …" / "… đã được coach phản hồi với nhận xét tuần …", "học viên thấy nhận xét / cần bổ sung …",
/// "dữ liệu học viên nhận không chứa …", "học viên đó có hạn review riêng …", "coach đặt hạn review riêng … cho học viên đó".
/// </summary>
[Binding]
public sealed class ReviewCoachSteps(AcceptanceContext ctx, AdminReviewApi coach, MyReviewApi mine, MyPlanApi myPlan, MyTrackingApi tracking,
    StudentApi students, PhaseApi phases, DashboardApi dashboard, RunningPhaseSetup planSetup, ProgressApi progress)
{
    private const string Q = @"""([^""]*)""";

    private const string Photo = "photo";

    /// <summary>"Học viên đó": học viên đăng nhập web học viên (file học viên) hoặc học viên của Background (file coach).</summary>
    private string That => myPlan.HasMe ? myPlan.Me : phases.Student;

    private Guid PhaseId => phases.IdOf(phases.Phase);

    private static string Mark(string label) => label switch
    {
        "Mở được" => "Ok",
        "Chưa cấp quyền" => "NoAccess",
        "Chưa kiểm tra" => "Unchecked",
        _ => throw new ArgumentOutOfRangeException(nameof(label), label, "Dấu link không có trong living doc."),
    };

    /// <summary>"22/11" → ngày của năm scenario.</summary>
    private DateOnly DayMonth(string ddMM) => StepText.ParseDate($"{ddMM}/{myPlan.Today.Year}");

    private static void Ok((HttpStatusCode Status, JsonElement Body) result) =>
        Assert.True(result.Status == HttpStatusCode.OK, $"{(int)result.Status}: {result.Body}");

    // ---------- Given / When: coach xem, mở ----------

    // @ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: GET (không đổi trạng thái) rồi POST viewed bản đang xem — chỉ bản mới nhất của review Đã nộp đổi
    [Given("^coach đã mở review tuần (\\d+) của học viên " + Q + "$")]
    public async Task Opened(int week, string student)
    {
        await OpenAsync(students.Ids[student], week, null);
        Ok(coach.LastRead!.Value);
    }

    // "mở" (AD06 mở từ dashboard): sau khi mở, đọc lại việc cần xử lý để bước Then về nhóm "Review chờ xem" thấy trạng thái mới
    [When("^coach (xem|mở) review tuần (\\d+) của học viên " + Q + "$")]
    public async Task Open(string verb, int week, string student)
    {
        await OpenAsync(students.Ids[student], week, null);
        if (verb == "mở")
            await dashboard.ViewAsync();
    }

    [When("^coach (?:xem|mở) bản (\\d+) review tuần (\\d+) của học viên " + Q + "$")]
    public Task OpenVersion(int number, int week, string student) => OpenAsync(students.Ids[student], week, number);

    // @ADR-f09-review-tuan-007: gợi ý của bản mới nhất, tính trên dữ liệu hiện tại
    [When("^coach xem gợi ý bổ sung của review tuần (\\d+)$")]
    public async Task ViewSuggestions(int week) => Ok(await coach.Get(students.Ids[That], PhaseId, week));

    // NFR-f09-review-tuan-004: coach giữ màn của bản N trong khi học viên nộp lại (Task 12 phản hồi dựa trên bản này)
    [Given("^coach đang xem bản (\\d+) review tuần (\\d+)$")]
    public async Task Viewing(int number, int week)
    {
        Ok(await coach.Get(students.Ids[That], PhaseId, week, number));
        coach.ViewingNumber = number;
    }

    private async Task OpenAsync(Guid studentId, int week, int? number)
    {
        var (status, body) = await coach.Get(studentId, PhaseId, week, number);
        if (status == HttpStatusCode.OK)
            Ok(await coach.Viewed(studentId, PhaseId, week, body.GetProperty("number").GetInt32()));
    }

    // ---------- Given / When: đánh dấu link (@BR-f09-review-tuan-052) ----------

    [Given("^coach đã đánh dấu link ảnh bốn góc của review tuần (\\d+) là " + Q + "$")]
    public async Task MarkedPhoto(int week, string label) => Ok(await MarkLatestAsync(week, _ => Photo, label));

    [Given("^coach đã đánh dấu video form bài " + Q + " của review tuần (\\d+) là " + Q + "$")]
    public async Task MarkedVideo(string exercise, int week, string label) => Ok(await MarkLatestAsync(week, r => VideoKey(r, exercise), label));

    [When("^coach đánh dấu video form bài " + Q + " của review tuần (\\d+) là " + Q + "$")]
    public Task MarkVideo(string exercise, int week, string label) => MarkLatestAsync(week, r => VideoKey(r, exercise), label);

    // NFR-f09-review-tuan-004: đánh dấu link của một bản không còn mới nhất → 409
    [When("^coach đánh dấu link ảnh bốn góc của bản (\\d+) review tuần (\\d+) là " + Q + "$")]
    public Task MarkPhotoOf(int number, int week, string label) =>
        coach.Links(students.Ids[That], PhaseId, week, number, Photo, Mark(label));

    private async Task<(HttpStatusCode Status, JsonElement Body)> MarkLatestAsync(int week, Func<JsonElement, string> key, string label)
    {
        var studentId = students.Ids[That];
        var (status, review) = await coach.Get(studentId, PhaseId, week);
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        return await coach.Links(studentId, PhaseId, week, review.GetProperty("latestNumber").GetInt32(), key(review), Mark(label));
    }

    private static string VideoKey(JsonElement review, string exercise) =>
        review.GetProperty("links").EnumerateArray().Single(l => l.GetProperty("label").GetString() == $"Video form: {exercise}").GetProperty("key").GetString()!;

    // ---------- Given: trạng thái tuần trong danh sách học viên (@BR-f09-review-tuan-025) ----------

    [Given("^tuần (\\d+) của học viên đó (chưa có nháp hay bản nộp|chỉ có nháp|đã nộp và coach đã mở review|có review Cần bổ sung và học viên đã lưu nháp)$")]
    public async Task WeekState(int week, string state)
    {
        var who = That;
        var draft = new { stress = 4, videos = Array.Empty<object>() };
        switch (state)
        {
            case "chưa có nháp hay bản nộp":
                return;
            case "chỉ có nháp":
                Ok(await mine.SaveDraft(PhaseId, week, draft, who));
                return;
            case "đã nộp và coach đã mở review":
                Ok(await mine.Submit(PhaseId, week, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, who));
                await OpenAsync(students.Ids[who], week, null);
                Ok(coach.LastWrite!.Value);
                return;
            default:
                Ok(await mine.Submit(PhaseId, week, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, who));
                await RequestMoreInfoAsync(students.Ids[who], week);
                Ok(await mine.SaveDraft(PhaseId, week, draft, who));
                return;
        }
    }

    /// <summary>Tiền đề "Cần bổ sung" dựng qua lệnh API coach yêu cầu bổ sung (Task 12).</summary>
    private async Task RequestMoreInfoAsync(Guid studentId, int week) =>
        Ok(await coach.MoreInfo(studentId, PhaseId, week, new { number = await LatestNumberAsync(studentId, week), items = new[] { MoreInfoItem } }));

    private const string MoreInfoItem = "Cấp quyền xem video form";

    private async Task<int> LatestNumberAsync(Guid studentId, int week)
    {
        var (status, review) = await coach.Get(studentId, PhaseId, week);
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        return review.GetProperty("latestNumber").GetInt32();
    }

    // ---------- Given: trạng thái review (Ghép plan 2) ----------

    // Đã nộp = nộp; Đã xem = nộp + coach mở; Cần bổ sung = nộp + yêu cầu bổ sung "Cấp quyền xem video form"; Đã phản hồi = nộp + phản hồi "Tuần tốt."
    [Given("^review tuần (\\d+) của học viên đó ở trạng thái " + Q + "$")]
    public async Task ReviewInState(int week, string state)
    {
        var who = That;
        var studentId = students.Ids[who];
        Ok(await mine.Submit(PhaseId, week, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, who));
        switch (state)
        {
            case "Đã nộp":
                return;
            case "Đã xem":
                await OpenAsync(studentId, week, null);
                Ok(coach.LastWrite!.Value);
                return;
            case "Cần bổ sung":
                await RequestMoreInfoAsync(studentId, week);
                return;
            case "Đã phản hồi":
                Ok(await RespondAsync(null, week, " với nhận xét tuần \"Tuần tốt.\""));
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, "Trạng thái review không có trong living doc.");
        }
    }

    [Given("^review tuần (\\d+) của học viên đó đã được coach phản hồi với nhận xét tuần " + Q + "$")]
    public async Task RespondedWith(int week, string comment)
    {
        Ok(await mine.Submit(PhaseId, week, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, That));
        Ok(await RespondAsync(null, week, $" với nhận xét tuần \"{comment}\""));
    }

    // ---------- Given / When: phản hồi, yêu cầu bổ sung (@ADR-f09-review-tuan-013) ----------

    // "coach (đã )?phản hồi [bản N ]review tuần N ((chỉ )?với …)" — không trùng "coach (đã )?phản hồi review tuần N (đó )?lúc …" của F08/F10/Task 14
    private const string RespondPattern = "phản hồi ((?:bản \\d+ )?)review tuần (\\d+)((?: chỉ)? với .+)$";

    // @BR-f09-review-tuan-040 … @BR-f09-review-tuan-043 @BR-f09-review-tuan-060: tiền đề — lệnh phải thành công
    [Given("^coach đã " + RespondPattern)]
    public async Task Responded(string version, int week, string tail) => Ok(await RespondAsync(VersionOf(version), week, tail));

    // NFR-f09-review-tuan-004: phản hồi bản cũ → review.stale
    [When("^coach " + RespondPattern)]
    public Task Respond(string version, int week, string tail) => RespondAsync(VersionOf(version), week, tail);

    private const string MoreInfoPattern = "yêu cầu bổ sung review tuần (\\d+) (với .+|mà không có mục nào)$";

    [Given("^coach đã " + MoreInfoPattern)]
    public async Task AskedMoreInfo(int week, string tail) => Ok(await MoreInfoAsync(week, tail));

    // @BR-f09-review-tuan-044 … @BR-f09-review-tuan-047: "với mục "…"", "với N mục", "với một mục dài N ký tự", "mà không có mục nào"
    [When("^coach " + MoreInfoPattern)]
    public Task AskMoreInfo(int week, string tail) => MoreInfoAsync(week, tail);

    private async Task<(HttpStatusCode Status, JsonElement Body)> MoreInfoAsync(int week, string tail)
    {
        string[] items = tail switch
        {
            "mà không có mục nào" => [],
            _ when Regex.Match(tail, "^với mục " + Q + "$") is { Success: true } m => [m.Groups[1].Value],
            _ when Regex.Match(tail, @"^với một mục dài (\d+) ký tự$") is { Success: true } m => [LongText(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))],
            _ when Regex.Match(tail, @"^với (\d+) mục$") is { Success: true } m =>
                Enumerable.Range(1, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Select(i => $"Mục {i}").ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(tail), tail, "Nội dung yêu cầu bổ sung không có trong living doc."),
        };
        var studentId = students.Ids[That];
        return await coach.MoreInfo(studentId, PhaseId, week, new { number = await LatestNumberAsync(studentId, week), items });
    }

    private static int? VersionOf(string group) =>
        Regex.Match(group, @"bản (\d+)") is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    /// <summary>Chuỗi đúng <paramref name="length"/> ký tự, không khoảng trắng đầu/cuối (@BR-f09-review-tuan-041 / @BR-f09-review-tuan-046: lưu nguyên văn).</summary>
    private static string LongText(int length) => string.Concat(Enumerable.Range(0, length).Select(i => "Nhậnxéttuần"[i % 11]));

    /// <summary>
    /// GET review phía coach (bản mới nhất + bài của tuần theo tên) rồi POST …/response. Đuôi câu: "với nhận xét tuần "…"[ và nhận xét bài "…" là "…"]
    /// [ và ghi chú nội bộ "…"]", "chỉ với nhận xét bài "…" là "…"", "với chỉ ghi chú nội bộ "…"", "với không có nhận xét nào",
    /// "với một nhận xét cho mỗi bài "…", "…"", "với nhận xét tuần dài N ký tự". CÓ CHỦ Ý: bài nêu tên chưa có trong tuần → thêm vào buổi đầu của
    /// phase (như ReviewSubmitSteps.WriteAsync — phase Background chỉ có "Bench press"); vì vậy bước này không thử được review.exercise_not_in_week.
    /// </summary>
    /// <summary>Nhận xét tuần của lần phản hồi gần nhất trong kịch bản (đối chứng của NFR-f09-review-tuan-002).</summary>
    private string? _lastWeekComment;

    private async Task<(HttpStatusCode Status, JsonElement Body)> RespondAsync(int? number, int week, string tail)
    {
        var studentId = students.Ids[That];
        var (status, review) = await coach.Get(studentId, PhaseId, week);
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        var comments = Regex.Matches(tail, "nhận xét bài " + Q + " là " + Q).Select(m => (Name: m.Groups[1].Value, Comment: m.Groups[2].Value)).ToList();
        if (Regex.Match(tail, "một nhận xét cho mỗi bài (.+)$") is { Success: true } each)
            comments.AddRange(StepText.Quoted(each.Groups[1].Value).Select(name => (name, $"Nhận xét {name}.")));
        if (comments.Any(c => ExerciseIdOf(review, c.Name) is null))
        {
            foreach (var (name, _) in comments)
                await planSetup.AddExerciseAsync(null, name);
            (status, review) = await coach.Get(studentId, PhaseId, week);
            Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        }
        var weekComment = Regex.Match(tail, "nhận xét tuần " + Q) is { Success: true } w ? w.Groups[1].Value
            : Regex.Match(tail, @"nhận xét tuần dài (\d+) ký tự") is { Success: true } l ? LongText(int.Parse(l.Groups[1].Value, CultureInfo.InvariantCulture))
            : null;
        var internalNote = Regex.Match(tail, "ghi chú nội bộ " + Q) is { Success: true } n ? n.Groups[1].Value : null;
        _lastWeekComment = weekComment;
        var exercises = comments.Select(c => new { exerciseId = ExerciseIdOf(review, c.Name)!.Value, comment = c.Comment }).ToList();
        return await coach.Respond(studentId, PhaseId, week,
            new { number = number ?? review.GetProperty("latestNumber").GetInt32(), weekComment, exercises, internalNote });
    }

    private static Guid? ExerciseIdOf(JsonElement review, string name) =>
        review.GetProperty("exercises").EnumerateArray().Where(e => e.GetProperty("name").GetString() == name)
            .Select(e => (Guid?)e.GetProperty("exerciseId").GetGuid()).FirstOrDefault();

    // ---------- Then: bài nhận xét được, học viên đọc phản hồi / mục cần bổ sung ----------

    // @BR-f09-review-tuan-042: bài nhận xét được = các bài của tuần (review coach vừa đọc)
    [Then("^bài nhận xét được của tuần (\\d+) (có|không có) " + Q + "$")]
    public void CommentableExercises(int week, string has, string name)
    {
        var review = coach.RequireReview();
        Assert.Equal(week, review.GetProperty("week").GetInt32());
        Assert.Equal(has == "có", ExerciseIdOf(review, name) is not null);
    }

    /// <summary>Review tuần <paramref name="week"/> đọc bằng token học viên (học viên nêu tên, không nêu → học viên đó).</summary>
    private async Task<JsonElement> StudentReviewAsync(string who, int week)
    {
        var (status, body) = await mine.Get(PhaseId, week, string.IsNullOrWhiteSpace(who) ? That : who.Trim().Trim('"'));
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {body}");
        return body;
    }

    // @BR-f09-review-tuan-041: nhận xét tuần lưu nguyên văn
    [Then("^học viên " + Q + " thấy nhận xét tuần dài (\\d+) ký tự$")]
    public async Task SeesLongWeekComment(string student, int length)
    {
        var review = await StudentReviewAsync(student, 2);
        Assert.Equal(LongText(length), review.GetProperty("feedback").GetProperty("weekComment").GetString());
    }

    // @BR-f09-review-tuan-060
    [Then("^học viên " + Q + " thấy nhận xét bài " + Q + " và bài " + Q + "$")]
    public async Task SeesExerciseComments(string student, string first, string second)
    {
        var review = await StudentReviewAsync(student, 2);
        var names = review.GetProperty("feedback").GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("name").GetString()).ToList();
        Assert.Equal([first, second], names);
    }

    // @BR-f09-review-tuan-038: nhận xét tuần của review học viên vừa đọc
    [Then("^học viên thấy nhận xét tuần " + Q + "$")]
    public void SeesWeekComment(string comment) =>
        Assert.Equal(comment, mine.RequireReview().GetProperty("feedback").GetProperty("weekComment").GetString());

    // @BR-f09-review-tuan-038 @BR-f09-review-tuan-044
    [Then("^học viên ((?:\"[^\"]*\" )?)thấy review tuần (\\d+) cần bổ sung " + Q + "$")]
    public async Task SeesMoreInfo(string who, int week, string item) =>
        Assert.Contains(item, MoreInfoItems(await StudentReviewAsync(who, week)));

    // @BR-f09-review-tuan-046: mục bổ sung lưu nguyên văn
    [Then("^học viên ((?:\"[^\"]*\" )?)thấy review tuần (\\d+) cần bổ sung mục dài (\\d+) ký tự$")]
    public async Task SeesLongMoreInfo(string who, int week, int length) =>
        Assert.Contains(LongText(length), MoreInfoItems(await StudentReviewAsync(who, week)));

    private static List<string?> MoreInfoItems(JsonElement review) =>
        review.GetProperty("moreInfo").GetProperty("items").EnumerateArray().Select(i => i.GetString()).ToList();

    // NFR-f09-review-tuan-002: body review + danh sách học viên nhận không có ghi chú nội bộ (phản hồi, hồ sơ, phase) hay dấu link
    [Then("^dữ liệu học viên nhận không chứa " + Q + ", " + Q + ", " + Q + " hay dấu " + Q + "$")]
    public void NoInternalData(string first, string second, string third, string mark)
    {
        var strings = new[] { mine.RequireReview(), mine.RequireList() }.SelectMany(b => MyPlanApi.Strings(b.GetRawText())).ToList();
        // đối chứng: học viên đã nhận phản hồi của coach (nhận xét tuần nêu trong kịch bản)
        Assert.Contains(_lastWeekComment ?? throw new InvalidOperationException("Kịch bản chưa có phản hồi của coach."), strings);
        foreach (var hidden in new[] { first, second, third, mark, Mark(mark) })
            Assert.DoesNotContain(hidden, strings);
        foreach (var key in new[] { "internalNote", "mark", "photoMark", "nextPhaseNote", "suggestions" })
            Assert.DoesNotContain(strings, s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }

    // ---------- When: dùng chức năng của phía kia ----------

    // NFR-f09-review-tuan-001: token học viên gọi lệnh phản hồi của coach → 403
    [When("^học viên gửi phản hồi review tuần (\\d+) bằng chức năng của coach$")]
    public async Task StudentResponds(int week)
    {
        var who = That;
        await ctx.SendJsonAsync(HttpMethod.Post, $"{AdminReviewApi.ReviewUrl(students.Ids[who], PhaseId, week)}/response",
            new { number = 1, weekComment = "Tuần tốt." }, await myPlan.TokenAsync(who));
    }

    // @BR-f09-review-tuan-054: coach gọi API ghi set / check-in dành cho học viên → 403 (phía admin không có lệnh sửa số liệu)
    [When("^coach sửa kg set (\\d+) bài " + Q + " (\\d\\d/\\d\\d) của học viên " + Q + "$")]
    public async Task CoachEditsSet(int number, string exercise, string ddMM, string student)
    {
        var date = DayMonth(ddMM);
        _before = await SetKgAsync(date, exercise, number, student);
        var slot = await tracking.SlotOfAsync(date, exercise, student);
        await ctx.SendJsonAsync(HttpMethod.Put, MyTrackingApi.SetUrl(date, slot, number), new { kg = 30m, reps = 9m }, students.AdminToken);
    }

    [When("^coach sửa cân nặng check-in (\\d\\d/\\d\\d) của học viên " + Q + "$")]
    public async Task CoachEditsCheckIn(string ddMM, string student)
    {
        _before = await WeightAsync(DayMonth(ddMM), student); // API check-in theo token — coach không chọn được học viên
        await ctx.SendJsonAsync(HttpMethod.Put, MyTrackingApi.CheckInUrl(DayMonth(ddMM)), new { weightKg = 70m }, students.AdminToken);
    }

    // ---------- Then ----------

    // @BR-f09-review-tuan-016: tuần chỉ có nháp — coach không có review để mở (404 review.not_submitted), danh sách ở Chưa nộp
    [Then("^coach thấy tuần (\\d+) chưa nộp$")]
    public async Task CoachSeesNotSubmitted(int week)
    {
        var (status, body) = coach.LastRead ?? throw new InvalidOperationException("Coach chưa xem review.");
        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Equal("review.not_submitted", body.GetProperty("code").GetString());
        var (listStatus, list) = await coach.List(students.Ids[That]);
        Assert.Equal(HttpStatusCode.OK, listStatus);
        var row = list.EnumerateArray().Single(w => w.GetProperty("phaseId").GetGuid() == PhaseId && w.GetProperty("week").GetInt32() == week);
        Assert.Equal("NotSubmitted", row.GetProperty("status").GetString());
    }

    [Then("^coach không thấy " + Q + "$")]
    public async Task CoachDoesNotSee(string text)
    {
        var (_, body) = coach.LastRead ?? throw new InvalidOperationException("Coach chưa xem review.");
        Assert.DoesNotContain(text, MyPlanApi.Strings(body.GetRawText()));
        var (_, list) = await coach.List(students.Ids[That]);
        Assert.DoesNotContain(text, MyPlanApi.Strings(list.GetRawText()));
    }

    // @BR-f09-review-tuan-021: mỗi bản giữ nội dung và thời điểm nộp
    [Then("^coach thấy bản (\\d+) nộp lúc " + Q + " với stress (\\d+) và ghi chú " + Q + "$")]
    public async Task CoachSeesVersion(int number, string at, int stress, string note)
    {
        var review = coach.RequireReview();
        var studentId = review.GetProperty("student").GetProperty("id").GetGuid();
        var (status, body) = await coach.Get(studentId, review.GetProperty("phaseId").GetGuid(), review.GetProperty("week").GetInt32(), number);
        Assert.Equal(HttpStatusCode.OK, status);
        var parts = at.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        Assert.Equal(StepText.VietnamTime(parts[0], time.Hour, time.Minute), body.GetProperty("submittedAt").GetDateTimeOffset());
        Assert.Equal((number, stress, note), (body.GetProperty("number").GetInt32(), body.GetProperty("stress").GetInt32(), body.GetProperty("note").GetString()));
    }

    // @BR-f09-review-tuan-048 … @BR-f09-review-tuan-051
    private IReadOnlyList<string> Suggestions() =>
        coach.RequireReview().GetProperty("suggestions").EnumerateArray().Select(s => s.GetString()!).ToList();

    [Then("^gợi ý bổ sung có " + Q + "$")]
    public void SuggestionsHave(string item) => Assert.Contains(item, Suggestions());

    [Then("^gợi ý bổ sung không có " + Q + "$")]
    public void SuggestionsLack(string item) => Assert.DoesNotContain(item, Suggestions());

    [Then("^gợi ý bổ sung không có mục check-in nào$")]
    public void NoCheckInSuggestion() => Assert.DoesNotContain(Suggestions(), s => s.StartsWith("Thêm check-in", StringComparison.Ordinal));

    [Then("^gợi ý bổ sung không có mục nào về buổi " + Q + "$")]
    public void NoSessionSuggestion(string session)
    {
        var name = Regex.Escape(session);
        Assert.DoesNotContain(Suggestions(), s => Regex.IsMatch(s, $"^Ghi nhật ký buổi {name} (thứ|Chủ nhật)") || Regex.IsMatch(s, $"^Ghi nốt \\d+ bài {name}$"));
    }

    // @BR-f09-review-tuan-052 @BR-f09-review-tuan-053: dấu link của một bản
    [Then("^link ảnh bốn góc của bản (\\d+) review tuần (\\d+) là " + Q + "$")]
    public async Task PhotoMark(int number, int week, string label) => Assert.Equal(Mark(label), await MarkOfAsync(week, number, Photo, null));

    [Then("^video form bài " + Q + " của bản (\\d+) review tuần (\\d+) là " + Q + "$")]
    public async Task VideoMark(string exercise, int number, int week, string label) =>
        Assert.Equal(Mark(label), await MarkOfAsync(week, number, null, exercise));

    [Then("^video form bài " + Q + " của bản (\\d+) là " + Q + " và của bản (\\d+) là " + Q + "$")]
    public async Task VideoMarks(string exercise, int first, string firstLabel, int second, string secondLabel)
    {
        var week = coach.RequireReview().GetProperty("week").GetInt32();
        Assert.Equal(Mark(firstLabel), await MarkOfAsync(week, first, null, exercise));
        Assert.Equal(Mark(secondLabel), await MarkOfAsync(week, second, null, exercise));
    }

    private async Task<string> MarkOfAsync(int week, int number, string? key, string? exercise)
    {
        var (status, review) = await coach.Get(students.Ids[That], PhaseId, week, number);
        Assert.True(status == HttpStatusCode.OK, $"{(int)status}: {review}");
        var link = review.GetProperty("links").EnumerateArray().Single(l => key is not null
            ? l.GetProperty("key").GetString() == key
            : l.GetProperty("label").GetString() == $"Video form: {exercise}");
        return link.GetProperty("mark").GetString()!;
    }

    /// <summary>Lý do từ chối của lệnh xử lý review gần nhất ↔ HTTP + mã (tech-design §3). Task 12 dùng chung binding này.</summary>
    private static (HttpStatusCode Status, string Code) Reason(string reason) => reason switch
    {
        _ when Regex.IsMatch(reason, @"^bản \d+ không còn là bản mới nhất$") => (HttpStatusCode.Conflict, "review.stale"),
        _ when Regex.IsMatch(reason, @"^review tuần \d+ đã có bản mới$") => (HttpStatusCode.Conflict, "review.stale"),
        _ when Regex.IsMatch(reason, @"^review tuần \d+ đã được phản hồi$") => (HttpStatusCode.Conflict, "review.already_responded"),
        _ when Regex.IsMatch(reason, @"^review tuần \d+ không còn chờ xử lý$") => (HttpStatusCode.Conflict, "review.not_pending"),
        "phản hồi cần ít nhất một nhận xét" => (HttpStatusCode.BadRequest, "review.feedback_empty"),
        "cần ít nhất một mục bổ sung" => (HttpStatusCode.BadRequest, "review.items_empty"),
        "tối đa 10 mục bổ sung" => (HttpStatusCode.BadRequest, "review.items_too_many"),
        "hạn riêng không hợp lệ" => (HttpStatusCode.BadRequest, "review.deadline_invalid"),
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Lý do từ chối không có trong living doc."),
    };

    // ---------- Task 13: hạn review riêng ----------

    // @ADR-f09-review-tuan-010 @BR-f09-review-tuan-055: "N ngày sau, HH:mm" → body PUT; version đọc từ hồ sơ như màn sửa
    private static object DeadlineBody(string text, string version)
    {
        var m = Regex.Match(text, @"^(\d+) ngày sau, (\d\d:\d\d)$");
        if (!m.Success)
            throw new ArgumentException($"Hạn riêng không đúng dạng \"N ngày sau, HH:mm\": {text}", nameof(text));
        return new { offsetDays = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), time = m.Groups[2].Value, version };
    }

    private async Task SetDeadlineAsync(string student, string text)
    {
        var detail = await students.GetAsync(student);
        await coach.SetDeadline(detail.Id, DeadlineBody(text, detail.Version));
    }

    // ---------- Task 14: dashboard (review chờ xem) + hoạt động gần đây ----------

    // @BR-f09-review-tuan-057: hai review cùng số tuần ở hai phase, cùng Đã nộp — dựng qua API học viên
    [Given(@"^học viên đó có review tuần (\d+) của phase " + Q + @" và review tuần (\d+) của phase " + Q + " cùng Đã nộp$")]
    public async Task SubmittedInTwoPhases(int firstWeek, string firstPhase, int secondWeek, string secondPhase)
    {
        Ok(await mine.Submit(phases.IdOf(firstPhase), firstWeek, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, That));
        Ok(await mine.Submit(phases.IdOf(secondPhase), secondWeek, new { basedOn = 0, stress = 4, videos = Array.Empty<object>() }, That));
    }

    // @BR-f09-review-tuan-059: hành động coach lúc nêu — tua đồng hồ (để đồng hồ ở đó) rồi phản hồi "Tuần tốt." / yêu cầu bổ sung "Cấp quyền xem video form"
    [Given(@"^coach đã (phản hồi|yêu cầu bổ sung) review tuần (\d+) lúc " + Q + "$")]
    public async Task CoachActedAt(string action, int week, string at)
    {
        var parts = at.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        await students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute));
        Ok(action == "phản hồi"
            ? await RespondAsync(null, week, " với nhận xét tuần \"Tuần tốt.\"")
            : await MoreInfoAsync(week, "với mục \"Cấp quyền xem video form\""));
    }

    // @BR-f09-review-tuan-057: số review trong việc "Review chờ xem" (tuần cùng số của hai phase không gộp); @BR-f09-review-tuan-058: có review đích
    [Then("^việc của học viên " + Q + @" có (\d+) review chờ xem$")]
    public void PendingReviewCount(string student, int count)
    {
        var task = dashboard.Row(student).Tasks.Single(t => t.Kind == "review");
        Assert.Equal(count, task.Weeks!.Count);
        Assert.NotNull(task.Review);
    }

    // @BR-f09-review-tuan-059
    [Then("^hoạt động gần đây mới nhất là " + Q + "$")]
    public void LatestActivity(string text) => Assert.Equal(text, ProgressText.Activity(progress.LastActivities!.First()));

    [Given("^học viên đó có hạn review riêng " + Q + "$")]
    public async Task ThatHasDeadline(string text)
    {
        await SetDeadlineAsync(That, text);
        Ok(coach.LastWrite!.Value);
    }

    [Given("^học viên " + Q + " có hạn review riêng " + Q + "$")]
    public async Task HasDeadline(string student, string text)
    {
        await SetDeadlineAsync(student, text);
        Ok(coach.LastWrite!.Value);
    }

    [Given("^coach đặt hạn review riêng " + Q + " cho học viên đó$")]
    public async Task GivenSetForThat(string text)
    {
        await SetDeadlineAsync(That, text);
        Ok(coach.LastWrite!.Value);
    }

    [When("^coach đặt hạn review riêng " + Q + " cho học viên " + Q + "$")]
    public Task SetDeadline(string text, string student) => SetDeadlineAsync(student, text);

    [When("^coach bỏ hạn review riêng của học viên " + Q + "$")]
    public async Task ClearDeadline(string student)
    {
        var detail = await students.GetAsync(student);
        await coach.ClearDeadline(detail.Id, detail.Version);
    }

    [Then("^học viên " + Q + " có hạn review riêng " + Q + "$")]
    public async Task DeadlineIs(string student, string text)
    {
        var detail = await students.GetAsync(student);
        Assert.NotNull(detail.ReviewDeadline);
        Assert.Equal($"{detail.ReviewDeadline.OffsetDays} ngày sau, {detail.ReviewDeadline.Time}", text);
    }

    // @BR-f09-review-tuan-056: hạn tuần học viên thấy sau khi coach đổi / bỏ hạn riêng
    [Then("^review tuần (\\d+) của học viên đó có hạn " + Q + "$")]
    public async Task ThatReviewDeadline(int week, string deadline)
    {
        var review = await StudentReviewAsync(string.Empty, week);
        var expected = new DateTimeOffset(DateTime.ParseExact(deadline, "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), StepText.VietnamOffset);
        Assert.Equal(expected, review.GetProperty("deadline").GetDateTimeOffset());
    }

    // NFR-f09-review-tuan-004 …: lệnh của coach bị từ chối đúng mã (F13: "… vì không phải học viên" thuộc StudentProgressSteps — loại ra, tránh Ambiguous)
    [Then("^coach bị từ chối vì (?!không phải học viên$)(.+)$")]
    public void CoachRejected(string reason) => Assert.Equal(Reason(reason), coach.LastWriteError());

    // NFR-f09-review-tuan-001: học viên gọi route admin → 403
    [Then("^học viên bị từ chối$")]
    public void StudentForbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // @BR-f09-review-tuan-054: số liệu đọc lại bằng token học viên không đổi so với trước lệnh của coach
    [Then(@"^kg set (\d+) bài " + Q + @" (\d\d/\d\d) của học viên đó giữ nguyên$")]
    public async Task SetUnchanged(int number, string exercise, string ddMM) =>
        Assert.Equal(Before, await SetKgAsync(DayMonth(ddMM), exercise, number, That));

    [Then(@"^cân nặng check-in (\d\d/\d\d) của học viên đó giữ nguyên$")]
    public async Task CheckInUnchanged(string ddMM) => Assert.Equal(Before, await WeightAsync(DayMonth(ddMM), That));

    /// <summary>Giá trị số liệu đọc ngay trước lệnh sửa của coach.</summary>
    private decimal? _before;

    private decimal Before => _before ?? throw new InvalidOperationException("Scenario chưa có số liệu trước lệnh sửa của coach.");

    private async Task<decimal?> SetKgAsync(DateOnly date, string exercise, int number, string student)
    {
        var response = await tracking.TrySessionLogAsync(date, student);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return tracking.LastLog!.Exercises.Single(e => e.Name == exercise).Sets.Single(s => s.Number == number).Kg;
    }

    private async Task<decimal?> WeightAsync(DateOnly date, string student) => (await tracking.CheckInAsync(date, student)).Values.WeightKg;
}
