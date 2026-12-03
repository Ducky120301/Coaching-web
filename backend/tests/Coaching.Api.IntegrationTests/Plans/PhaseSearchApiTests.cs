using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>DB dùng chung trong collection — mọi kiểm tra theo Id tạo trong test, không theo số dòng.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseSearchApiTests(ApiFactory factory)
{
    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: không q = mọi phase của coach, mọi trạng thái phase / coaching
    [Fact]
    public async Task BR001_Without_query_returns_phases_of_every_status_and_student()
    {
        var admin = await factory.AdminClientAsync();
        var active = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var ended = await StudentRequests.CreateAsync(admin, "Đỗ Gia Huy");
        var draft = await PhaseRequests.CreateAsync(admin, active.Id, PhaseRequests.Command("PPL + Upper"));
        var finished = await PhaseRequests.CreateAsync(admin, active.Id,
            PhaseRequests.Command("Cut 8 tuần", new DateOnly(2026, 9, 1)));
        await PhaseRequests.SetStatusAsync(factory, finished.Id, "Ended");
        var ofEnded = await PhaseRequests.CreateAsync(admin, ended.Id, PhaseRequests.Command("Bulk 12 tuần"));
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");

        var found = await PhaseCloneRequests.SearchAsync(admin, null);

        Assert.Contains(found, f => f.PhaseId == draft.Id && f.Status == "Draft" && f.StudentName == "Trần Thu Hà");
        Assert.Contains(found, f => f.PhaseId == finished.Id && f.Status == "Ended");
        Assert.Contains(found, f => f.PhaseId == ofEnded.Id && f.StudentId == ended.Id);
        Assert.Equal(found.OrderByDescending(f => f.StartDate).Select(f => f.StartDate), found.Select(f => f.StartDate));
    }

    // @BR-f05c-nhan-ban-phase-003: tên học viên không dấu; từ khoá không khớp tên phase khác
    [Fact]
    public async Task BR003_Query_without_diacritics_matches_student_name()
    {
        var admin = await factory.AdminClientAsync();
        var token = $"{Guid.NewGuid():N}"[..8];
        var an = await StudentRequests.CreateAsync(admin, $"Nguyễn Văn An {token}");
        var upper = await PhaseRequests.CreateAsync(admin, an.Id, PhaseRequests.Command("PPL + Upper"));
        var cut = await PhaseRequests.CreateAsync(admin, an.Id, PhaseRequests.Command("Cut 6 tuần", new DateOnly(2026, 12, 8)));

        var found = await PhaseCloneRequests.SearchAsync(admin, $"nguyen van an {token}");

        Assert.Equal(new[] { cut.Id, upper.Id }, found.Select(f => f.PhaseId));
        Assert.All(await PhaseCloneRequests.SearchAsync(admin, "nguyen"),
            f => Assert.Contains("nguyen", Coaching.Domain.Students.SearchText.Normalize(f.StudentName + " " + f.PhaseName)));
    }

    // NFR-f05c-nhan-ban-phase-003: phase của coach khác không bao giờ có trong kết quả
    [Fact]
    public async Task NFR003_Phases_of_another_coach_are_never_returned()
    {
        var admin = await factory.AdminClientAsync();
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await StudentRequests.CreateAsync(other, "Trần Thu Hà");
        var token = $"Nhân bản {Guid.NewGuid():N}";
        var theirPhase = await PhaseRequests.CreateAsync(other, theirs.Id, PhaseRequests.Command(token));

        Assert.DoesNotContain(await PhaseCloneRequests.SearchAsync(admin, null), f => f.PhaseId == theirPhase.Id);
        Assert.Empty(await PhaseCloneRequests.SearchAsync(admin, token));
        Assert.Equal(new[] { theirPhase.Id }, (await PhaseCloneRequests.SearchAsync(other, token)).Select(f => f.PhaseId));
    }

    // NFR-f05c-nhan-ban-phase-003: AdminOnly
    [Fact]
    public async Task NFR003_Student_cannot_search_phases()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await student.GetAsync(PhaseCloneRequests.SearchUrl);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // @ADR-f05c-nhan-ban-phase-005: shape JSON phẳng đúng tên trường
    [Fact]
    public async Task ADR005_Json_shape_is_flat()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Lê Minh Khoa");
        var name = $"Shape {Guid.NewGuid():N}";
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command(name));

        var response = await admin.GetAsync($"{PhaseCloneRequests.SearchUrl}?q={Uri.EscapeDataString(name)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var row = Assert.Single(json.RootElement.EnumerateArray());
        Assert.Equal(
            new[] { "endDate", "phaseId", "phaseName", "startDate", "status", "studentId", "studentName", "weeks" },
            row.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal((phase.Id.ToString(), name, "Draft", "2026-11-10", "2026-12-07", 4, "Lê Minh Khoa"),
            (row.GetProperty("phaseId").GetString(), row.GetProperty("phaseName").GetString(),
                row.GetProperty("status").GetString(), row.GetProperty("startDate").GetString(),
                row.GetProperty("endDate").GetString(), row.GetProperty("weeks").GetInt32(),
                row.GetProperty("studentName").GetString()));
    }
}
