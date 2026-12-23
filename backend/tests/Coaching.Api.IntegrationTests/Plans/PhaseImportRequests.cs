using System.Net.Http.Headers;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Coach mới (thư viện riêng) + học viên đang coaching + thư viện có mọi bài / thực phẩm của file, Id theo tên.</summary>
internal sealed record ImportCoach(HttpClient Client, Guid StudentId, IReadOnlyDictionary<string, Guid> Exercises,
    IReadOnlyDictionary<string, Guid> Foods);

/// <summary>F15: POST multipart /api/admin/students/{studentId}/phase-imports[/preview] (file + decisions).</summary>
internal static class PhaseImportRequests
{
    public static string PreviewUrl(Guid studentId) => $"/api/admin/students/{studentId}/phase-imports/preview";

    public static string CreateUrl(Guid studentId) => $"/api/admin/students/{studentId}/phase-imports";

    public static Task<HttpResponseMessage> PreviewAsync(HttpClient client, Guid studentId, byte[] file, PlanImportDecisions? decisions = null) =>
        PostRawAsync(client, PreviewUrl(studentId), file, decisions is null ? null : JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web));

    public static Task<HttpResponseMessage> CreateAsync(HttpClient client, Guid studentId, byte[] file, PlanImportDecisions decisions) =>
        PostRawAsync(client, CreateUrl(studentId), file, JsonSerializer.Serialize(decisions, JsonSerializerOptions.Web));

    public static async Task<HttpResponseMessage> PostRawAsync(HttpClient client, string url, byte[] file, string? decisionsJson)
    {
        using var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        content.Add(part, "file", "giao-an-claude.html");
        if (decisionsJson is not null)
            content.Add(new StringContent(decisionsJson), "decisions");
        return await client.PostAsync(url, content);
    }

    public static async Task<ImportCoach> CoachWithLibraryAsync(ApiFactory factory, ClaudePlanHtml file)
    {
        var (_, coach) = await ExerciseRequests.NewCoachAsync(factory);
        var student = await StudentRequests.CreateAsync(coach, "Phạm Hoàng Quân");
        var exercises = new Dictionary<string, Guid>();
        foreach (var (name, equipment) in file.Exercises())
            exercises[name] = (await ExerciseRequests.CreateAsync(coach, name, "Ngực", equipment)).Id;
        var foods = new Dictionary<string, Guid>();
        foreach (var (name, unit) in file.FoodsWithUnits())
            foods[name] = (await FoodRequests.CreateAsync(coach, name, "Carb", unit)).Id;
        return new ImportCoach(coach, student.Id, exercises, foods);
    }
}
