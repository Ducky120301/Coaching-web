using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06a: lời gọi vòng đời phase (Task 1: publish, publish-check, history; Task 4 thêm end; Task 5 thêm unschedule).</summary>
internal static class PhaseLifecycleRequests
{
    public static string PublishUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/publish";

    public static string PublishCheckUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/publish-check";

    public static string HistoryUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/history";

    /// <summary>NFR-f06a-phat-hanh-vong-doi-004: "hôm nay" theo giờ VN của host test (đồng hồ thật).</summary>
    public static DateOnly Today(ApiFactory factory) => factory.Services.GetRequiredService<IClock>().Today;

    /// <summary>Phase nháp đủ điều kiện phát hành: 1 buổi/tuần "Full body" xếp đúng thứ của ngày bắt đầu, 1 bài mới trong thư viện.</summary>
    public static async Task<PhaseDetailDto> PublishableDraftAsync(HttpClient admin, Guid studentId, DateOnly start, int weeks = 1,
        string name = "Phase 3")
    {
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command(name, start, weeks, 1));
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Goblet squat"));
        return await SessionExerciseRequests.SaveOkAsync(admin, draft,
        [
            new SessionDraft(null, "Full body", null, null, null, null, PhaseSession.WeekdayOf(start),
                [SessionExerciseRequests.Row(exercise.Id)]),
        ]);
    }

    public static Task<HttpResponseMessage> PublishAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null) =>
        client.PostAsJsonAsync(PublishUrl(phase.Id), new { version = phase.Version, startToday });

    public static async Task<PhaseDetailDto> PublishOkAsync(HttpClient client, PhaseDetailDto phase, bool? startToday = null)
    {
        var response = await PublishAsync(client, phase, startToday);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PublishCheckDto> CheckAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PublishCheckDto>(PublishCheckUrl(id)))!;

    public static async Task<List<PhaseHistoryItemDto>> HistoryAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<PhaseHistoryItemDto>>(HistoryUrl(id)))!;

    /// <summary>Số dòng AuditLogs của phase (BR-f06a-phat-hanh-vong-doi-034: lệnh bị từ chối không có dòng nào).</summary>
    public static Task<int> AuditRowsAsync(ApiFactory factory, Guid phaseId) =>
        PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [AuditLogs] WHERE [EntityType] = 'Phase' AND [EntityId] = {phaseId.ToString()}");

    /// <summary>Extension "issues" của ProblemDetails phase.not_publishable.</summary>
    public static async Task<List<PublishIssueDto>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("issues", out var issues)
            ? issues.Deserialize<List<PublishIssueDto>>(JsonSerializerOptions.Web)!
            : [];
    }
}
