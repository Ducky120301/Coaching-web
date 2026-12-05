using System.Globalization;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06b: lời gọi phiên bản (Task 2: đọc; Task 3 thêm tạo; Task 4 thêm sửa, huỷ).</summary>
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
}
