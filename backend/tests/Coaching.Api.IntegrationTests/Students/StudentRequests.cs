using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Students;

namespace Coaching.Api.IntegrationTests.Students;

internal static class StudentRequests
{
    public const string Url = "/api/admin/students";

    public static string NewEmail() => $"s{Guid.NewGuid():N}@test.local";

    public static async Task<StudentDetailDto> CreateAsync(HttpClient admin, string fullName = "Học viên Test")
    {
        var response = await admin.PostAsJsonAsync(Url, new { fullName, email = NewEmail() });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StudentDetailDto>())!;
    }

    public static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>BUG-10: mã của mọi lỗi trong `errors` (có khi gom nhiều lỗi một lần); không có → chỉ mã chính.</summary>
    public static async Task<IReadOnlyList<string?>> ErrorCodesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        if (!json.RootElement.TryGetProperty("errors", out var errors))
            return [json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null];
        return errors.EnumerateArray().Select(e => e.GetProperty("code").GetString()).ToList();
    }
}
