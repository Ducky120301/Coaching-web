using System.Net;
using System.Text.Json;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F09: học viên đọc / ghi review tuần bằng token của "học viên đó" (hoặc học viên nêu tên) qua <see cref="MyPlanApi"/> — mọi GET được nhớ body
/// (NFR-f09-review-tuan-002). Nhớ danh sách / review đọc gần nhất cho bước Then.
/// </summary>
public sealed class MyReviewApi(MyPlanApi myPlan)
{
    public const string ListUrl = "/api/client/me/reviews";

    public static string ReviewUrl(Guid phaseId, int week) => $"{ListUrl}/{phaseId}/{week}";

    /// <summary>Danh sách review đọc gần nhất (200).</summary>
    public JsonElement? LastList { get; private set; }

    /// <summary>Review đọc / ghi gần nhất (200).</summary>
    public JsonElement? LastReview { get; private set; }

    /// <summary>Phản hồi của lệnh ghi (lưu nháp / nộp) gần nhất — bước "học viên bị từ chối vì …" của F09 kiểm phản hồi này.</summary>
    public (HttpStatusCode Status, JsonElement Body)? LastWrite { get; private set; }

    public async Task<(HttpStatusCode Status, JsonElement Body)> List(string? fullName = null)
    {
        var result = await ReadAsync(await myPlan.GetAsync(ListUrl, fullName));
        LastList = result.Status == HttpStatusCode.OK ? result.Body : null;
        return result;
    }

    public async Task<(HttpStatusCode Status, JsonElement Body)> Get(Guid phaseId, int week, string? fullName = null) =>
        Remember(await ReadAsync(await myPlan.GetAsync(ReviewUrl(phaseId, week), fullName)));

    public async Task<(HttpStatusCode Status, JsonElement Body)> SaveDraft(Guid phaseId, int week, object body, string? fullName = null) =>
        await WriteAsync(await myPlan.SendAsync(HttpMethod.Put, $"{ReviewUrl(phaseId, week)}/draft", body, fullName));

    public async Task<(HttpStatusCode Status, JsonElement Body)> Submit(Guid phaseId, int week, object body, string? fullName = null) =>
        await WriteAsync(await myPlan.SendAsync(HttpMethod.Post, $"{ReviewUrl(phaseId, week)}/submissions", body, fullName));

    /// <summary>NFR-f09-review-tuan-004: hai lần nộp gửi song song bằng cùng một token (hai thiết bị) — không nhớ phản hồi.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> SubmitConcurrently(Guid phaseId, int week, object body, string fullName)
    {
        var token = await myPlan.TokenAsync(fullName);
        var url = $"{ReviewUrl(phaseId, week)}/submissions";
        var responses = await Task.WhenAll(
            myPlan.SendWithTokenAsync(HttpMethod.Post, url, body, token),
            myPlan.SendWithTokenAsync(HttpMethod.Post, url, body, token));
        return responses.Select(r => r.StatusCode).ToList();
    }

    /// <summary>Mã lỗi ("code") của lệnh ghi gần nhất; chưa ghi → lỗi.</summary>
    public string? LastWriteCode()
    {
        var (_, body) = LastWrite ?? throw new InvalidOperationException("Scenario chưa gửi lệnh lưu nháp / nộp review.");
        return body.ValueKind == JsonValueKind.Object && body.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>
    /// Lệnh ghi review gần nhất có phải là phản hồi cuối cùng của scenario (<paramref name="lastResponse"/> = AcceptanceContext.LastResponse) không —
    /// lệnh nhật ký / check-in gửi sau đó thì bước "bị từ chối vì …" kiểm phản hồi của lệnh đó.
    /// </summary>
    public bool IsLastResponse(HttpResponseMessage? lastResponse) => _lastWriteResponse is not null && ReferenceEquals(_lastWriteResponse, lastResponse);

    private HttpResponseMessage? _lastWriteResponse;

    private async Task<(HttpStatusCode Status, JsonElement Body)> WriteAsync(HttpResponseMessage response)
    {
        _lastWriteResponse = response;
        var result = Remember(await ReadAsync(response));
        LastWrite = result;
        return result;
    }

    /// <summary>Danh sách gần nhất — phải đã đọc thành công.</summary>
    public JsonElement RequireList() => LastList ?? throw new InvalidOperationException("Scenario chưa đọc được danh sách review.");

    /// <summary>Review gần nhất — phải đã đọc thành công.</summary>
    public JsonElement RequireReview() => LastReview ?? throw new InvalidOperationException("Scenario chưa đọc được review.");

    private (HttpStatusCode Status, JsonElement Body) Remember((HttpStatusCode Status, JsonElement Body) result)
    {
        LastReview = result.Status == HttpStatusCode.OK ? result.Body : null;
        return result;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var body = string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
        return (response.StatusCode, body);
    }
}
