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

    /// <summary>
    /// @BR-f05a-phase-buoi-tap-029 @BR-f05b-thuc-don-chi-tieu-047: bản phase lúc "coach mở phase … ở hai nơi" — [0] nơi thứ nhất,
    /// [1] nơi thứ hai. Ở support (DI theo scenario) để mọi lớp step dùng chung.
    /// </summary>
    public PhaseDetailDto?[] Opened { get; } = new PhaseDetailDto?[2];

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

    /// <summary>Lệnh lưu nháp từ bản đã mở: giữ nguyên mọi thứ (buổi null = giữ nguyên), version của bản đó.</summary>
    public static SavePhaseCommand ToCommand(PhaseDetailDto opened) =>
        new(opened.Name, opened.StartDate, opened.Weeks, opened.SessionsPerWeek, opened.Goal, opened.ScheduleNote, null,
            opened.Version);

    /// <summary>
    /// PUT phase <paramref name="phaseName"/> dựa trên bản <paramref name="opened"/> (mặc định: bản mới nhất), áp
    /// <paramref name="change"/>. Ghi ctx.LastResponse; đổi tên thành công thì nhớ Id theo tên mới.
    /// </summary>
    public async Task<HttpResponseMessage> TrySaveAsync(string phaseName, Func<SavePhaseCommand, SavePhaseCommand> change,
        PhaseDetailDto? opened = null)
    {
        var id = IdOf(phaseName);
        var command = change(ToCommand(opened ?? await GetAsync(phaseName)));
        var response = await ctx.SendJsonAsync(HttpMethod.Put, $"{Url}/{id}", command, students.AdminToken);
        if (response.StatusCode == HttpStatusCode.OK && command.Name?.Trim() is { Length: > 0 } name)
        {
            Ids[name] = id;
            CurrentPhase = name;
        }
        return response;
    }

    /// <summary>DELETE phase. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryDeleteAsync(string phaseName) =>
        ctx.SendJsonAsync(HttpMethod.Delete, $"{Url}/{IdOf(phaseName)}", null, students.AdminToken);

    /// <summary>Mã HTTP khi GET phase (không ghi ctx.LastResponse).</summary>
    public async Task<HttpStatusCode> GetStatusAsync(string phaseName)
    {
        using var response = await SendAsync(HttpMethod.Get, $"{Url}/{IdOf(phaseName)}");
        return response.StatusCode;
    }

    public Task AssertErrorAsync(HttpStatusCode status, string code) => students.AssertErrorAsync(status, code);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
