using System.Net;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseDeleteTests(ApiFactory factory)
{
    // @BR-f05a-phase-buoi-tap-030: xoá phase Nháp → 204; không còn trong chương trình; GET/xoá lại → 404; chương trình vẫn còn
    [Fact]
    public async Task BR030_Draft_phase_can_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var kept = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper"));
        var deleted = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử PPL"));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(deleted.Id))).StatusCode);

        Assert.Equal(new[] { kept.Id }, (await PhaseRequests.ListAsync(admin, student.Id)).Select(p => p.Id));
        await PhaseRequests.AssertProblemAsync(await admin.GetAsync(PhaseRequests.PhaseUrl(deleted.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(deleted.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {student.Id}"));
    }

    // @BR-f05a-phase-buoi-tap-030: chỉ phase Nháp xoá được → 409 phase.not_draft, phase còn nguyên
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    [InlineData("Ended")]
    public async Task BR030_Only_draft_phases_can_be_deleted(string status)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        // @ADR-f06a-phat-hanh-vong-doi-005: ngày bắt đầu ở tương lai xa — GET chi tiết không tự chuyển phase Đã lên lịch (F06a)
        var phase = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command(start: new DateOnly(2030, 1, 7)));
        await PhaseRequests.SetStatusAsync(factory, phase.Id, status);

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.not_draft");
        Assert.Equal(status, (await PhaseRequests.GetAsync(admin, phase.Id)).Status);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc coaching → không xoá được phase
    [Fact]
    public async Task BR031_Phase_of_an_ended_student_cannot_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, student.Id, "Ended");

        await PhaseRequests.AssertProblemAsync(await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404; học viên → 403; phase vẫn còn
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_delete()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await otherCoach.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);

        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }
}
