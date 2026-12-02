using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Gọi API phase bằng phiên coach; nhớ Id phase theo tên, "học viên đó" / "phase đó" của scenario. Đọc KHÔNG ghi đè
/// ctx.LastResponse.
/// </summary>
public sealed class PhaseApi(AcceptanceContext ctx, StudentApi students)
{
    public const string Url = "/api/admin/phases";

    public static readonly DateOnly DefaultStart = new(2026, 11, 16);

    public Dictionary<string, Guid> Ids { get; } = new();

    public string? CurrentStudent { get; set; }

    public string? CurrentPhase { get; set; }

    public string Student => CurrentStudent ?? throw new InvalidOperationException("Scenario chưa nói tới học viên nào.");

    public string Phase => CurrentPhase ?? throw new InvalidOperationException("Scenario chưa nói tới phase nào.");

    public Guid IdOf(string name) =>
        Ids.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"Scenario chưa tạo phase \"{name}\".");

    public static CreatePhaseCommand Command(string? name) => new(name, DefaultStart, 4, 4, null, null);

    public async Task<HttpResponseMessage> TryCreateAsync(string studentName, CreatePhaseCommand command)
    {
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{students.Ids[studentName]}/phases",
            command, students.AdminToken);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
            Ids[created.Name] = created.Id;
        }
        if (!string.IsNullOrWhiteSpace(command.Name))
            CurrentPhase = command.Name.Trim();
        return response;
    }

    public async Task<PhaseDetailDto> CreateOkAsync(string studentName, CreatePhaseCommand command)
    {
        CurrentStudent = studentName;
        var response = await TryCreateAsync(studentName, command);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await GetAsync(command.Name!.Trim());
    }

    public async Task<PhaseDetailDto> GetAsync(string phaseName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Url}/{IdOf(phaseName)}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<IReadOnlyList<PhaseListItemDto>> ListAsync(string studentName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/admin/students/{students.Ids[studentName]}/phases");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PhaseListItemDto>>())!;
    }

    /// <summary>@BR-f05a-phase-buoi-tap-001: (số chương trình của học viên, số chương trình khác nhau mà các phase trỏ tới).</summary>
    public async Task<(int Programs, int ProgramsOfPhases)> ProgramCountsAsync(string studentName)
    {
        var studentId = students.Ids[studentName];
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var programs = await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}").SingleAsync();
        var ofPhases = await db.Database
            .SqlQuery<int>($"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}")
            .SingleAsync();
        return (programs, ofPhases);
    }

    public Task AssertErrorAsync(HttpStatusCode status, string code) => students.AssertErrorAsync(status, code);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
