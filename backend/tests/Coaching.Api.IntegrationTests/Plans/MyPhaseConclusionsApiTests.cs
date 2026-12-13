using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Coaching.Application.Auth;
using Coaching.Application.Client.Queries;
using Coaching.Domain.Common;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class MyPhaseConclusionsApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/phase-conclusions";

    private async Task<(HttpClient Client, Guid StudentId)> StudentAsync()
    {
        var (email, password) = await factory.CreateStudentAsync();
        Guid studentId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mail = Email.Create(email);
            studentId = await db.Students.Where(s => s.Email == mail).Select(s => s.Id).SingleAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (client, studentId);
    }

    /// <summary>Phase "Phase 2" Đã kết thúc của học viên, kết luận + lý do / mục tiêu phase tiếp theo ghi thẳng DB.</summary>
    private async Task<Guid> EndedWithConclusionAsync(HttpClient admin, Guid studentId)
    {
        var phase = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, "Ended");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [Conclusion] = {"Đạt cân nặng"}, [NextPhaseNote] = {"Chuyển sang Lean bulk"} WHERE [Id] = {phase.Id}");
        return phase.Id;
    }

    // @BR-f10-chuyen-phase-004 @BR-f10-chuyen-phase-005 @ADR-f10-chuyen-phase-007: học viên đọc kết luận phase đã kết thúc của mình; phase chưa kết thúc
    // không có; dữ liệu trả về không có lý do và mục tiêu phase tiếp theo
    [Fact]
    public async Task ADR007_Student_reads_own_conclusions_without_the_coach_note()
    {
        var admin = await factory.AdminClientAsync();
        var (client, studentId) = await StudentAsync();
        await EndedWithConclusionAsync(admin, studentId);
        await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 3", PhaseRequests.Start.AddDays(28)));

        var response = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("nextPhaseNote", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Chuyển sang Lean bulk", json);
        var item = Assert.Single(JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(json, JsonSerializerOptions.Web)!);
        Assert.Equal(("Phase 2", "Đạt cân nặng"), (item.PhaseName, item.Conclusion));
    }

    // @BR-f10-chuyen-phase-004: học viên khác không thấy kết luận của học viên này; admin gọi route học viên → 403
    [Fact]
    public async Task BR004_Other_students_and_admins_cannot_read_them()
    {
        var admin = await factory.AdminClientAsync();
        var (_, ownerId) = await StudentAsync();
        await EndedWithConclusionAsync(admin, ownerId);
        var (other, _) = await StudentAsync();

        var response = await other.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(await response.Content.ReadAsStringAsync(), JsonSerializerOptions.Web)!);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
    }
}
