using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Reviews;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F09 Task 9 — học viên đọc danh sách review và một review tuần (NFR-f09-review-tuan-001: theo token, phase của học viên khác coi như không tồn tại).
/// Task 10 thêm các bước nộp / nộp lại / lưu nháp vào lớp này.
/// </summary>
[Binding]
public sealed class ReviewSubmitSteps(AcceptanceContext ctx, MyReviewApi api, MyPlanApi myPlan, StudentApi students, PhaseApi phases)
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

    // Dựng review đã nộp của học viên khác bằng Domain (Task 10 có API nộp — đổi sang MyReviewApi.Submit khi đó)
    [Given("^học viên " + Q + " đã nộp review tuần (\\d+) của phase " + Q + " với ghi chú " + Q + "$")]
    public async Task OtherSubmitted(string student, int week, string phase, string note)
    {
        var studentId = students.Ids[student];
        var phaseId = phases.IdOf(phase);
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var owner = await db.Students.SingleAsync(s => s.Id == studentId);
        var loaded = (await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, owner.CoachId))!;
        var today = myPlan.Today;
        var data = (await sp.GetRequiredService<ReviewWeekLoader>().LoadAsync(studentId, loaded, week, today))!;
        var content = ReviewContent.Create(5, note, null, [], data.Exercises);
        var snapshot = sp.GetRequiredService<IReviewSnapshotSerializer>().Serialize(sp.GetRequiredService<ReviewWeekLoader>().Report(data, 5));
        db.WeeklyReviews.Add(WeeklyReview.Submit(studentId, phaseId, week, owner.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay), content, snapshot,
            ctx.Clock.GetUtcNow()));
        await db.SaveChangesAsync();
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
}
