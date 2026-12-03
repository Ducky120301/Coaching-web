using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Nhân bản phase qua POST /api/admin/students/{studentId}/phases/clone (F05c).</summary>
internal static class PhaseCloneRequests
{
    /// <summary>Thứ Ba 08/12/2026.</summary>
    public static readonly DateOnly CloneStart = new(2026, 12, 8);

    public static string CloneUrl(Guid studentId) => $"/api/admin/students/{studentId}/phases/clone";

    public const string SearchUrl = "/api/admin/phases";

    // @ADR-f05c-nhan-ban-phase-004
    public static async Task<List<PhaseSearchItemDto>> SearchAsync(HttpClient client, string? q) =>
        (await client.GetFromJsonAsync<List<PhaseSearchItemDto>>(
            q is null ? SearchUrl : $"{SearchUrl}?q={Uri.EscapeDataString(q)}"))!;

    public static Task<HttpResponseMessage> CloneAsync(HttpClient client, Guid studentId, Guid? sourcePhaseId, DateOnly? startDate) =>
        client.PostAsJsonAsync(CloneUrl(studentId), new ClonePhaseCommand(sourcePhaseId, startDate));

    public static async Task<PhaseDetailDto> CloneOkAsync(HttpClient client, Guid studentId, Guid sourcePhaseId, DateOnly startDate)
    {
        var response = await CloneAsync(client, studentId, sourcePhaseId, startDate);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }
}
