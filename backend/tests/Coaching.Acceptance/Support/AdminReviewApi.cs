using System.Net;
using System.Text.Json;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F09: coach đọc / xử lý review tuần của học viên bằng token coach (<see cref="StudentApi.AdminToken"/>) qua /api/admin/students/{id}/reviews.
/// Nhớ review đọc / ghi gần nhất (200) và phản hồi của lệnh ghi gần nhất cho bước Then.
/// </summary>
public sealed class AdminReviewApi(AcceptanceContext ctx, StudentApi students)
{
    public static string ListUrl(Guid studentId) => $"/api/admin/students/{studentId}/reviews";

    public static string ReviewUrl(Guid studentId, Guid phaseId, int week) => $"{ListUrl(studentId)}/{phaseId}/{week}";

    /// <summary>Review đọc / ghi gần nhất (200).</summary>
    public JsonElement? LastReview { get; private set; }

    /// <summary>Phản hồi của lần đọc review gần nhất (kể cả 404 review.not_submitted).</summary>
    public (HttpStatusCode Status, JsonElement Body)? LastRead { get; private set; }

    /// <summary>Phản hồi của lệnh ghi (đã xem / dấu link / phản hồi / yêu cầu bổ sung) gần nhất.</summary>
    public (HttpStatusCode Status, JsonElement Body)? LastWrite { get; private set; }

    /// <summary>Bản coach đang xem (bước "coach đang xem bản N review tuần N").</summary>
    public int? ViewingNumber { get; set; }

    public async Task<(HttpStatusCode Status, JsonElement Body)> List(Guid studentId) =>
        await ReadAsync(await ctx.GetAsync(ListUrl(studentId), Token));

    public async Task<(HttpStatusCode Status, JsonElement Body)> Get(Guid studentId, Guid phaseId, int week, int? number = null)
    {
        var url = ReviewUrl(studentId, phaseId, week) + (number is { } n ? $"?number={n}" : string.Empty);
        var result = await ReadAsync(await ctx.GetAsync(url, Token));
        LastRead = result;
        LastReview = result.Status == HttpStatusCode.OK ? result.Body : null;
        return result;
    }

    public Task<(HttpStatusCode Status, JsonElement Body)> Viewed(Guid studentId, Guid phaseId, int week, int number) =>
        WriteAsync(HttpMethod.Post, $"{ReviewUrl(studentId, phaseId, week)}/viewed", new { number });

    public Task<(HttpStatusCode Status, JsonElement Body)> Links(Guid studentId, Guid phaseId, int week, int number, string key, string mark) =>
        WriteAsync(HttpMethod.Put, $"{ReviewUrl(studentId, phaseId, week)}/links", new { number, key, mark });

    /// <summary>Task 12: POST …/response.</summary>
    public Task<(HttpStatusCode Status, JsonElement Body)> Respond(Guid studentId, Guid phaseId, int week, object body) =>
        WriteAsync(HttpMethod.Post, $"{ReviewUrl(studentId, phaseId, week)}/response", body);

    /// <summary>Task 12: POST …/more-info.</summary>
    public Task<(HttpStatusCode Status, JsonElement Body)> MoreInfo(Guid studentId, Guid phaseId, int week, object body) =>
        WriteAsync(HttpMethod.Post, $"{ReviewUrl(studentId, phaseId, week)}/more-info", body);

    /// <summary>Task 13: PUT …/review-deadline — chỉ ghi <see cref="LastWrite"/> (body là hồ sơ học viên, không phải review).</summary>
    public async Task<(HttpStatusCode Status, JsonElement Body)> SetDeadline(Guid studentId, object body)
    {
        var result = await ReadAsync(await ctx.SendJsonAsync(HttpMethod.Put, $"/api/admin/students/{studentId}/review-deadline", body, Token));
        LastWrite = result;
        return result;
    }

    /// <summary>Task 13: DELETE …/review-deadline?version=….</summary>
    public async Task<(HttpStatusCode Status, JsonElement Body)> ClearDeadline(Guid studentId, string version)
    {
        var result = await ReadAsync(await ctx.SendJsonAsync(HttpMethod.Delete,
            $"/api/admin/students/{studentId}/review-deadline?version={Uri.EscapeDataString(version)}", null, Token));
        LastWrite = result;
        return result;
    }

    /// <summary>Review gần nhất — phải đã đọc thành công.</summary>
    public JsonElement RequireReview() => LastReview ?? throw new InvalidOperationException("Scenario chưa đọc được review phía coach.");

    /// <summary>Mã lỗi ("code") của lệnh ghi gần nhất; chưa ghi → lỗi.</summary>
    public (HttpStatusCode Status, string? Code) LastWriteError()
    {
        var (status, body) = LastWrite ?? throw new InvalidOperationException("Scenario chưa gửi lệnh xử lý review của coach.");
        return (status, body.ValueKind == JsonValueKind.Object && body.TryGetProperty("code", out var code) ? code.GetString() : null);
    }

    private string Token => students.AdminToken ?? throw new InvalidOperationException("Coach chưa đăng nhập.");

    private async Task<(HttpStatusCode Status, JsonElement Body)> WriteAsync(HttpMethod method, string url, object body)
    {
        var result = await ReadAsync(await ctx.SendJsonAsync(method, url, body, Token));
        LastWrite = result;
        if (result.Status == HttpStatusCode.OK)
            LastReview = result.Body;
        return result;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text))
            return (response.StatusCode, default);
        using var document = JsonDocument.Parse(text);
        return (response.StatusCode, document.RootElement.Clone());
    }
}
