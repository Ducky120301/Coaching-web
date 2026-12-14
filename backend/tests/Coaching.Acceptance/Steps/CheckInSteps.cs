using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F12 Task 9 — check-in ngày của học viên qua API học viên (@ADR-f12-nhat-ky-checkin-006): ghi / thay toàn bộ, kiểm giá trị từng chỉ số, buổi thực tế,
/// lý do từ chối. Số theo định dạng Việt Nam ("4.210", "72,2"). @BR-f12-nhat-ky-checkin-028 … 039, 044, NFR-f12-nhat-ky-checkin-001.
/// </summary>
[Binding]
public sealed class CheckInSteps(AcceptanceContext ctx, MyPlanApi myPlan, MyTrackingApi tracking, StudentApi students, PhaseApi phases, TrackingSeeder trackingSeeder)
{
    private const string Q = @"""([^""]*)""";

    private static readonly NumberFormatInfo Vi = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NegativeSign = "-" };

    // "72,2 kg" · "4.210 bước" · "7 giờ" · "78,5 cm" · "tuân thủ tập 8": một chỉ số của câu mô tả → (khoá JSON, giá trị)
    private static readonly Regex Part = new(
        @"^(?:(cân nặng|ngủ|vòng eo|tuân thủ tập|tuân thủ ăn) ""([^""]*)""(?: kg| giờ| cm)?|""([^""]*)"" bước)$", RegexOptions.CultureInvariant);

    private static readonly IReadOnlyDictionary<string, string> Keys = new Dictionary<string, string>
    {
        ["cân nặng"] = "weightKg",
        ["bước"] = "steps",
        ["ngủ"] = "sleepHours",
        ["tuân thủ tập"] = "trainingAdherence",
        ["tuân thủ ăn"] = "dietAdherence",
        ["vòng eo"] = "waistCm",
    };

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static decimal Number(string text) => decimal.Parse(text, NumberStyles.Number, Vi);

    private Guid MeId => students.Ids[myPlan.Me];

    /// <summary>Tên học viên từ nhóm <c>((?:"…" )?)</c> (luôn khớp, có thể rỗng) — rỗng = học viên đang đăng nhập.</summary>
    private static string? NameOf(string group) => string.IsNullOrWhiteSpace(group) ? null : group.Trim().Trim('"');

    /// <summary>Câu mô tả chỉ số ("cân nặng "72,2" kg và "4.210" bước") → khoá JSON → giá trị.</summary>
    private static Dictionary<string, decimal> ParseValues(string text)
    {
        var values = new Dictionary<string, decimal>();
        foreach (var part in text.Split(" và "))
        {
            var m = Part.Match(part.Trim());
            Assert.True(m.Success, $"Không hiểu chỉ số check-in: {part}");
            if (m.Groups[1].Success)
                values[Keys[m.Groups[1].Value]] = Number(m.Groups[2].Value);
            else
                values["steps"] = Number(m.Groups[3].Value);
        }
        return values;
    }

    private static Dictionary<string, object?> Body(Dictionary<string, decimal> values, string? note = null)
    {
        var body = new Dictionary<string, object?>();
        foreach (var (key, value) in values)
            body[key] = value;
        if (note is not null)
            body["note"] = note;
        return body;
    }

    private static decimal? ValueOf(MyCheckInValuesDto v, string key) => key switch
    {
        "weightKg" => v.WeightKg,
        "steps" => v.Steps,
        "sleepHours" => v.SleepHours,
        "trainingAdherence" => v.TrainingAdherence,
        "dietAdherence" => v.DietAdherence,
        "waistCm" => v.WaistCm,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };

    private static void AssertValues(MyCheckInValuesDto actual, Dictionary<string, decimal> expected)
    {
        foreach (var (key, value) in expected)
            Assert.Equal(value, ValueOf(actual, key));
    }

    // ---------- Given ----------

    // @BR-f12-nhat-ky-checkin-029 @BR-f12-nhat-ky-checkin-039: tiền đề "đã check-in" — đi đúng đường API như học viên (có thể nêu tên học viên khác)
    [Given("^học viên ((?:\"[^\"]*\" )?)đã check-in ngày " + Q + " với (.+)$")]
    public async Task AlreadyCheckedIn(string who, string date, string values)
    {
        var name = NameOf(who);
        if (name is not null && !students.Ids.ContainsKey(name))
            await myPlan.SignUpAsync(name); // học viên khác chưa có tài khoản đăng nhập web học viên
        await tracking.SaveCheckInOkAsync(Date(date), Body(ParseValues(values)), name);
    }

    // @BR-f12-nhat-ky-checkin-039: hai ngày đã qua có cân nặng (cho trung bình tuần coach thấy)
    [Given("^học viên đã check-in cân nặng " + Q + " kg ngày " + Q + " và " + Q + " kg ngày " + Q + "$")]
    public async Task AlreadyCheckedInTwoDays(string firstKg, string firstDate, string secondKg, string secondDate)
    {
        await tracking.SaveCheckInOkAsync(Date(firstDate), new Dictionary<string, object?> { ["weightKg"] = Number(firstKg) });
        await tracking.SaveCheckInOkAsync(Date(secondDate), new Dictionary<string, object?> { ["weightKg"] = Number(secondKg) });
    }

    // @BR-f12-nhat-ky-checkin-037: học viên mới, chưa có phase nào được phát hành (tài khoản đã kích hoạt, đăng nhập được)
    [Given("^học viên " + Q + " chưa có phase nào được phát hành$")]
    public async Task NoPhase(string student) => await myPlan.SignUpAsync(student);

    // ---------- When ----------

    // @BR-f12-nhat-ky-checkin-029 @BR-f12-nhat-ky-checkin-035: PUT check-in; "chỉ với ghi chú" / "không có chỉ số và không có ghi chú" thử check-in rỗng
    [When("^học viên ((?:\"[^\"]*\" )?)check-in ngày " + Q + " (với .+|chỉ với ghi chú \"[^\"]*\"|không có chỉ số và không có ghi chú)$")]
    public async Task CheckIn(string who, string date, string what)
    {
        var note = Regex.Match(what, "^chỉ với ghi chú \"([^\"]*)\"$");
        var body = what.StartsWith("không có chỉ số", StringComparison.Ordinal) ? Body([])
            : note.Success ? Body([], note.Groups[1].Value)
            : Body(ParseValues(what["với ".Length..]));
        await tracking.SaveCheckInAsync(Date(date), body, NameOf(who));
    }

    // NFR-f12-nhat-ky-checkin-001: tài khoản coach gọi API check-in dành cho học viên → 403
    [When("^coach check-in ngày " + Q + " với cân nặng " + Q + " kg bằng chức năng của học viên$")]
    public async Task CoachCheckIn(string date, string kg) =>
        await ctx.SendJsonAsync(HttpMethod.Put, MyTrackingApi.CheckInUrl(Date(date)), new { weightKg = Number(kg) }, students.AdminToken);

    // @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044
    [When("^học viên ((?:\"[^\"]*\" )?)xem check-in ngày " + Q + "$")]
    public async Task ViewCheckIn(string who, string date) => await tracking.TryCheckInAsync(Date(date), NameOf(who));

    // ---------- Then ----------

    // @ADR-f12-nhat-ky-checkin-006: lý do từ chối ↔ HTTP + mã (tech-design §3). Lý do của nhật ký (ngày chưa tới, đã kết thúc coaching) ở SessionLogSteps.
    [Then("^học viên bị từ chối vì (cân nặng không hợp lệ|giờ ngủ không hợp lệ|số bước không hợp lệ|vòng eo không hợp lệ|check-in chưa có chỉ số nào)$")]
    public async Task Rejected(string reason)
    {
        var (code, metric) = reason switch
        {
            "cân nặng không hợp lệ" => ("checkin.value_invalid", "Cân nặng"),
            "giờ ngủ không hợp lệ" => ("checkin.value_invalid", "Ngủ"),
            "số bước không hợp lệ" => ("checkin.value_invalid", "Bước"),
            "vòng eo không hợp lệ" => ("checkin.value_invalid", "Vòng eo"),
            _ => ("checkin.empty", (string?)null),
        };
        var response = tracking.LastResponse ?? throw new InvalidOperationException("Scenario chưa gửi lệnh check-in.");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode}: {body}");
        Assert.Equal(code, await tracking.LastErrorAsync());
        if (metric is not null)
            Assert.Contains(metric, body); // lỗi nêu đúng chỉ số sai — không phải lỗi khác cùng mã
    }

    // @BR-f12-nhat-ky-checkin-028 @BR-f12-nhat-ky-checkin-035: bị từ chối thì không lưu gì
    [Then("^ngày " + Q + " không có check-in$")]
    public async Task NoCheckIn(string date) => Assert.Equal(0, await trackingSeeder.CheckInCountAsync(MeId, Date(date)));

    // @BR-f12-nhat-ky-checkin-029: đúng một check-in của ngày (tối đa một mỗi ngày) và giá trị là của lần lưu sau
    [Then("^học viên có đúng một check-in ngày " + Q + " với (.+)$")]
    public async Task ExactlyOne(string date, string values)
    {
        Assert.Equal(1, await trackingSeeder.CheckInCountAsync(MeId, Date(date)));
        AssertValues((await tracking.CheckInAsync(Date(date))).Values, ParseValues(values));
    }

    // @BR-f12-nhat-ky-checkin-029 @BR-f12-nhat-ky-checkin-030 … 035: giá trị đã lưu đọc lại bằng GET; "chưa nhập" = null
    [Then("^check-in ngày " + Q + " có (.+)$")]
    public async Task HasValues(string date, string text)
    {
        var rest = Regex.Match(text, "^(.+?) và (chưa nhập giờ ngủ|các chỉ số khác chưa nhập)$");
        var expected = ParseValues(rest.Success ? rest.Groups[1].Value : text);
        var values = (await tracking.CheckInAsync(Date(date))).Values;
        AssertValues(values, expected);
        if (rest.Success && rest.Groups[2].Value == "chưa nhập giờ ngủ")
            Assert.Null(values.SleepHours);
        else if (rest.Success)
            foreach (var key in Keys.Values.Where(k => !expected.ContainsKey(k)))
                Assert.Null(ValueOf(values, key));
    }

    // @BR-f12-nhat-ky-checkin-037: học viên khác (chưa có phase) check-in được
    [Then("^học viên " + Q + " có check-in ngày " + Q + " với (.+)$")]
    public async Task OtherHasCheckIn(string student, string date, string values)
    {
        Assert.Equal(1, await trackingSeeder.CheckInCountAsync(students.Ids[student], Date(date)));
        AssertValues((await tracking.CheckInAsync(Date(date), student)).Values, ParseValues(values));
    }

    // NFR-f12-nhat-ky-checkin-001: check-in của học viên khác coi như chưa có — giá trị trống và không lộ trong nội dung nhận
    [Then("^học viên " + Q + " không thấy cân nặng " + Q + " kg$")]
    public async Task DoesNotSeeWeight(string student, string kg)
    {
        Assert.Equal(HttpStatusCode.OK, tracking.LastResponse!.StatusCode);
        var dto = tracking.LastCheckIn!;
        Assert.Null(dto.Values.WeightKg);
        var json = await tracking.LastResponse.Content.ReadAsStringAsync();
        _ = student; // phản hồi đã đọc bằng token của học viên đó ở bước When
        Assert.DoesNotContain(Number(kg).ToString(CultureInfo.InvariantCulture), json);
    }

    // @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044: "Push, hoàn thành" ↔ ("Push", "Completed") …; "ngày nghỉ" ↔ không có buổi
    [Then("^buổi tập thực tế của ngày " + Q + " là " + Q + "$")]
    public void ActualSession(string date, string expected)
    {
        var dto = tracking.LastCheckIn ?? throw new InvalidOperationException("Scenario chưa xem check-in.");
        Assert.Equal(Date(date), dto.Date);
        if (expected == "ngày nghỉ")
        {
            Assert.Null(dto.ActualSession);
            return;
        }
        var (name, status) = expected.Split(", ") is [var n, var s] ? (n, s) : throw new FormatException($"Buổi thực tế không đúng dạng \"tên, trạng thái\": {expected}");
        var code = status switch
        {
            "hoàn thành" => "Completed",
            "lưu dở" => "Draft",
            "bỏ buổi" => "Skipped",
            "chưa ghi nhật ký" => "NotLogged",
            _ => throw new ArgumentOutOfRangeException(nameof(expected), expected, "Trạng thái buổi thực tế không có trong living doc."),
        };
        Assert.Equal(new MyActualSessionDto(name, code), dto.ActualSession);
    }

    // @BR-f12-nhat-ky-checkin-039: coach thấy trung bình tuần tính lại theo check-in đã sửa (tiến độ phase F08)
    [Then("^cân nặng trung bình tuần (\\d+) trong tiến độ phase của coach là " + Q + "$")]
    public async Task CoachSeesAverage(int week, string text)
    {
        var response = await ctx.GetAsync($"/api/admin/students/{MeId}/phases/{phases.IdOf(phases.Phase)}/progress", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var progress = (await response.Content.ReadFromJsonAsync<PhaseProgressDto>())!;
        var weight = progress.Weeks.Single(w => w.Number == week).Metrics.Single(m => m.Code == "weight");
        Assert.Equal(text, ProgressText.Value("weight", weight.Average));
    }
}
