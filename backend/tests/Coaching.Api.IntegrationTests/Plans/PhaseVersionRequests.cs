using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06b: lời gọi phiên bản (đọc, tạo, sửa, huỷ).</summary>
internal static class PhaseVersionRequests
{
    public static string VersionsUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/versions";

    public static string VersionUrl(Guid id, Guid versionId) => $"{VersionsUrl(id)}/{versionId}";

    public static string ContentUrl(Guid id, DateOnly date) =>
        $"{PhaseRequests.PhaseUrl(id)}/content?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    /// <summary>Học viên mới + phase Đang chạy từ <paramref name="start"/> (phát hành thật → Bản 1): 1 buổi/tuần "Full body", 1 bài 3 set.</summary>
    public static async Task<PhaseDetailDto> RunningAsync(HttpClient admin, DateOnly start, int weeks = 2)
    {
        var student = await StudentRequests.CreateAsync(admin, "Học viên Phiên bản");
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, weeks);
        var running = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
        Assert.Equal("Running", running.Status);
        return running;
    }

    public static async Task<List<PhaseVersionDto>> ListAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<PhaseVersionDto>>(VersionsUrl(id)))!;

    public static async Task<PhaseVersionDetailDto> DetailAsync(HttpClient client, Guid id, Guid versionId) =>
        (await client.GetFromJsonAsync<PhaseVersionDetailDto>(VersionUrl(id, versionId)))!;

    public static async Task<PhaseContentOnDto> ContentOnAsync(HttpClient client, Guid id, DateOnly date) =>
        (await client.GetFromJsonAsync<PhaseContentOnDto>(ContentUrl(id, date)))!;

    /// <summary>POST …/versions với version của <paramref name="current"/>.</summary>
    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, PhaseDetailDto current, DateOnly effectiveDate, string? reason,
        SavePhaseCommand content) =>
        client.PostAsJsonAsync(VersionsUrl(current.Id), new PhaseVersionCommand(current.Version, effectiveDate, reason, content));

    /// <summary>Thân lưu từ <paramref name="d"/> với dòng bài đầu tiên của buổi đầu đổi thành <paramref name="sets"/> set (giữ Id dòng).</summary>
    public static SavePhaseCommand WithSets(PhaseDetailDto d, int sets)
    {
        var drafts = SessionExerciseRequests.Drafts(d);
        drafts[0] = drafts[0] with { Exercises = [drafts[0].Exercises[0] with { Sets = sets }, .. drafts[0].Exercises.Skip(1)] };
        return PhaseRequests.SaveCommand(d) with { Sessions = drafts };
    }

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, PhaseDetailDto current, Guid versionId, DateOnly effectiveDate,
        string? reason, SavePhaseCommand content) =>
        client.PutAsJsonAsync(VersionUrl(current.Id, versionId), new PhaseVersionCommand(current.Version, effectiveDate, reason, content));

    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, PhaseDetailDto current, Guid versionId) =>
        client.PostAsJsonAsync($"{VersionUrl(current.Id, versionId)}/cancel", new CancelPhaseVersionCommand(current.Version));

    /// <summary>Phase Đang chạy (start = hôm nay − 3, 2 tuần) + Bản 2 chờ hiệu lực <paramref name="effectiveDate"/> (4 set). Trả phase mới nhất + Id Bản 2.</summary>
    public static async Task<(PhaseDetailDto Phase, Guid V2)> RunningWithPendingAsync(HttpClient admin, DateOnly today, DateOnly effectiveDate)
    {
        var phase = await RunningAsync(admin, today.AddDays(-3));
        var response = await CreateAsync(admin, phase, effectiveDate, "vai trái mỏi", WithSets(phase, 4));
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var current = await PhaseRequests.GetAsync(admin, phase.Id);
        return (current, (await ListAsync(admin, phase.Id))[0].Id);
    }
}
