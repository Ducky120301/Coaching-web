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

    public async Task<(HttpStatusCode Status, JsonElement Body)> List(string? fullName = null)
    {
        var result = await ReadAsync(await myPlan.GetAsync(ListUrl, fullName));
        LastList = result.Status == HttpStatusCode.OK ? result.Body : null;
        return result;
    }

    public async Task<(HttpStatusCode Status, JsonElement Body)> Get(Guid phaseId, int week, string? fullName = null) =>
        Remember(await ReadAsync(await myPlan.GetAsync(ReviewUrl(phaseId, week), fullName)));

    public async Task<(HttpStatusCode Status, JsonElement Body)> SaveDraft(Guid phaseId, int week, object body, string? fullName = null) =>
        Remember(await ReadAsync(await myPlan.SendAsync(HttpMethod.Put, $"{ReviewUrl(phaseId, week)}/draft", body, fullName)));

    public async Task<(HttpStatusCode Status, JsonElement Body)> Submit(Guid phaseId, int week, object body, string? fullName = null) =>
        Remember(await ReadAsync(await myPlan.SendAsync(HttpMethod.Post, $"{ReviewUrl(phaseId, week)}/submissions", body, fullName)));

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
