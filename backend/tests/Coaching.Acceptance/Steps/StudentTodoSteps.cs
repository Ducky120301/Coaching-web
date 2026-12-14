using System.Globalization;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F12 Task 10 — việc còn thiếu hôm nay, bước chân hôm nay (GET /api/client/me/today) và trạng thái tập của từng ngày trong lịch tuần
/// (@BR-f12-nhat-ky-checkin-040 @BR-f12-nhat-ky-checkin-041 @BR-f12-nhat-ky-checkin-042 @BR-f12-nhat-ky-checkin-043).
/// </summary>
[Binding]
public sealed class StudentTodoSteps(MyPlanApi myPlan, PhaseApi phases)
{
    private const string Q = @"""([^""]*)""";

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private MyTodayDto LastToday => myPlan.LastToday ?? throw new InvalidOperationException("Scenario chưa xem việc còn thiếu / bước chân hôm nay.");

    // ---------- Given ----------

    // @BR-f12-nhat-ky-checkin-042: phase đang chạy đặt chỉ tiêu bước từ hôm nay (Bản 2 hiệu lực hôm nay — dùng lại helper F11)
    [Given("^phase " + Q + " có chỉ tiêu bước " + Q + " đến " + Q + "$")]
    public Task StepsTarget(string phase, string from, string to) =>
        myPlan.CreateVersionAsync(phases.IdOf(phase), myPlan.Today,
            c => c with { Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, Number(from), Number(to)) } });

    // @BR-f12-nhat-ky-checkin-042: phase dựng sẵn không có chỉ tiêu bước — kiểm lại thay vì giả định
    [Given("^phase " + Q + " không có chỉ tiêu bước$")]
    public async Task NoStepsTarget(string phase)
    {
        Assert.NotEqual(Guid.Empty, phases.IdOf(phase));
        Assert.Null((await myPlan.TodayAsync()).Targets?.Steps);
    }

    // @BR-f12-nhat-ky-checkin-041: học viên chưa có check-in nào — kiểm bằng API ngày hôm nay
    [Given("^học viên chưa check-in hôm nay$")]
    public async Task NoCheckInToday()
    {
        var today = await myPlan.TodayAsync();
        Assert.True(today.Todos.CheckIn);
    }

    // ---------- When ----------

    [When("^học viên xem việc còn thiếu hôm nay$")]
    public Task ViewTodos() => myPlan.TodayAsync();

    [When("^học viên xem bước chân hôm nay$")]
    public Task ViewSteps() => myPlan.TodayAsync();

    // ---------- Then ----------

    // @BR-f12-nhat-ky-checkin-040
    [Then("^việc còn thiếu có nhật ký buổi " + Q + " với tiến độ " + Q + "$")]
    public void HasLogTodo(string session, string progress)
    {
        var log = Assert.IsType<MyLogTodoDto>(LastToday.Todos.Log);
        Assert.Equal((session, progress), (log.SessionName, $"{log.Logged}/{log.Total} bài"));
    }

    [Then("^việc còn thiếu không có nhật ký buổi$")]
    public void NoLogTodo() => Assert.Null(LastToday.Todos.Log);

    // @BR-f12-nhat-ky-checkin-041
    [Then("^việc còn thiếu có check-in hôm nay$")]
    public void HasCheckInTodo() => Assert.True(LastToday.Todos.CheckIn);

    [Then("^việc còn thiếu không có check-in hôm nay$")]
    public void NoCheckInTodo() => Assert.False(LastToday.Todos.CheckIn);

    // @BR-f12-nhat-ky-checkin-042
    [Then("^bước chân hôm nay là " + Q + ", còn " + Q + ", đạt " + Q + "$")]
    public void StepsProgress(string steps, string remaining, string percent)
    {
        var dto = LastToday.Steps;
        Assert.Equal(
            (steps, remaining, percent),
            (dto.Today.ToString("#,0", Vi), dto.Remaining?.ToString("#,0.##", Vi), dto.Percent is { } p ? $"{p}%" : null));
    }

    [Then("^bước chân hôm nay là " + Q + " và không có số bước còn lại$")]
    public void StepsWithoutTarget(string steps)
    {
        var dto = LastToday.Steps;
        Assert.Equal(steps, dto.Today.ToString("#,0", Vi));
        Assert.Equal((null, null, null), (dto.Min, dto.Remaining, dto.Percent));
    }

    // @BR-f12-nhat-ky-checkin-043: Đã tập = Completed, Lưu dở = Draft, Bỏ buổi = Skipped, Chưa tập = chưa có nhật ký (null)
    [Then("^trạng thái tập của các ngày là:$")]
    public void DayStatuses(Table table)
    {
        var week = myPlan.LastWeek ?? throw new InvalidOperationException("Scenario chưa xem lịch tuần.");
        var sessions = week.Days.SelectMany(d => d.Sessions).ToDictionary(s => s.Date);
        foreach (var row in table.Rows)
        {
            var date = StepText.ParseDate(row["ngay"]);
            Assert.True(sessions.TryGetValue(date, out var session), $"Ngày {row["ngay"]} không có buổi trong lịch tuần.");
            Assert.Equal(row["trang_thai"], session!.LogStatus switch
            {
                "Completed" => "Đã tập",
                "Draft" => "Lưu dở",
                "Skipped" => "Bỏ buổi",
                null => "Chưa tập",
                var other => other,
            });
        }
    }

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, Vi);
}
