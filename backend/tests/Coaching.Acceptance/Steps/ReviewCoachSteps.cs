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
/// Task 12–14 thêm phản hồi / yêu cầu bổ sung / hạn riêng / dashboard vào lớp này.
/// </summary>
[Binding]
public sealed class ReviewCoachSteps(AcceptanceContext ctx, AdminReviewApi coach, MyReviewApi mine, MyPlanApi myPlan, MyTrackingApi tracking,
    StudentApi students, PhaseApi phases, DashboardApi dashboard)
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

    /// <summary>Tiền đề "Cần bổ sung" dựng qua method nghiệp vụ WeeklyReview.RequestMoreInfo (lệnh API yêu cầu bổ sung thuộc Task 12).</summary>
    private async Task RequestMoreInfoAsync(Guid studentId, int week)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachUserId = await (from s in db.Students join c in db.Coaches on s.CoachId equals c.Id where s.Id == studentId select c.UserId).SingleAsync();
        var review = await sp.GetRequiredService<IWeeklyReviewRepository>().GetForUpdateAsync(studentId, PhaseId, week)
            ?? throw new InvalidOperationException($"Tuần {week} chưa có review.");
        review.RequestMoreInfo(review.LatestNumber, ["Cấp quyền xem video form"], coachUserId, sp.GetRequiredService<IClock>().UtcNow);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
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
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Lý do từ chối không có trong living doc."),
    };

    // NFR-f09-review-tuan-004 …: lệnh của coach bị từ chối đúng mã
    [Then("^coach bị từ chối vì (.+)$")]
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
