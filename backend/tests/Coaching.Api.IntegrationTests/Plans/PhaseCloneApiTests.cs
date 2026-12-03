using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseCloneApiTests(ApiFactory factory)
{
    private static readonly DateOnly Start = PhaseCloneRequests.CloneStart;

    /// <summary>Học viên nguồn + phase nháp "PPL + Upper" (03/11/2026, 4 tuần, 4 buổi, có mục tiêu + ghi chú).</summary>
    private static async Task<PhaseDetailDto> SourceAsync(HttpClient admin)
    {
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        return await PhaseRequests.CreateAsync(admin, owner.Id,
            new CreatePhaseCommand("PPL + Upper", new DateOnly(2026, 11, 3), 4, 4, "Recomp · giảm mỡ, tăng cơ",
                "Nghỉ Thứ 4 và Chủ nhật."));
    }

    private Task<int> PhasesOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}");

    private Task<int> ProgramsOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}");

    // @ADR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-011
    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: (schema sẵn có đủ chỗ cho bản nhân bản) 201 + Location, body là phase Nháp mới của học viên đích, ngày coach nhập, thông tin như nguồn
    [Fact]
    public async Task ADR003_Clone_creates_a_draft_for_the_target_student()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var clone = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(PhaseRequests.PhaseUrl(clone.Id), response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.NotEqual(source.Id, clone.Id);
        Assert.Equal((target.Id, "PPL + Upper", "Draft"), (clone.StudentId, clone.Name, clone.Status));
        Assert.Equal((Start, new DateOnly(2027, 1, 4), 4, 4), (clone.StartDate, clone.EndDate, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
        Assert.NotEmpty(clone.Version);
        Assert.Equivalent(clone, await PhaseRequests.GetAsync(admin, clone.Id), strict: true);
        Assert.Equivalent(source, await PhaseRequests.GetAsync(admin, source.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-009 @ADR-f05c-nhan-ban-phase-003: học viên đích chưa có chương trình → tạo ngầm đúng 1 chương trình
    [Fact]
    public async Task BR009_Target_without_program_gets_one_program_with_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        var only = Assert.Single(await PhaseRequests.ListAsync(admin, target.Id));
        Assert.Equal(("PPL + Upper", "Draft"), (only.Name, only.Status));
    }

    // @BR-f05c-nhan-ban-phase-007: học viên đích đã có chương trình → dùng lại chương trình đó, thêm đúng 1 phase; nguồn vẫn chỉ
    // có phase của mình
    [Fact]
    public async Task BR007_Clone_adds_exactly_one_phase_to_the_existing_program()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Phase sẵn có"));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(2, await PhasesOfAsync(target.Id));
        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {target.Id}"));
        Assert.Equal(1, await PhasesOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-014: đích = chủ nguồn → hai phase cùng tên, nguồn còn nguyên
    [Fact]
    public async Task BR008_Clone_for_the_source_owner_gives_two_phases_with_the_same_name()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, source.StudentId, source.Id, new DateOnly(2027, 1, 5));

        var list = await PhaseRequests.ListAsync(admin, source.StudentId);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("PPL + Upper", "Draft"), (p.Name, p.Status)));
        Assert.Contains(list, p => p.Id == source.Id && p.StartDate == new DateOnly(2026, 11, 3));
        Assert.Contains(list, p => p.Id == clone.Id && p.StartDate == new DateOnly(2027, 1, 5));
        Assert.Equal(1, await ProgramsOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-009: nguồn ở trạng thái khác Nháp (Đã kết thúc — đặt thẳng trong DB) → bản vẫn là Nháp
    [Fact]
    public async Task BR009_Clone_of_an_ended_phase_is_a_draft()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        await PhaseRequests.SetStatusAsync(factory, source.Id, "Ended");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal("Draft", clone.Status);
        Assert.Equal("Ended", (await PhaseRequests.GetAsync(admin, source.Id)).Status);
    }

    // @ADR-f05c-nhan-ban-phase-003: thiếu nguồn hoặc Id nguồn lạ → 404 phase.not_found, không tạo gì
    [Fact]
    public async Task ADR003_Missing_or_unknown_source_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, null, Start),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, Guid.NewGuid(), Start),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-005: học viên đích không tồn tại → 404 student.not_found
    [Fact]
    public async Task BR005_Unknown_target_student_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, Guid.NewGuid(), source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
    }

    // @BR-f05c-nhan-ban-phase-005 NFR-f05c-nhan-ban-phase-003: học viên đích của coach khác → như không tồn tại, không tạo phase
    [Fact]
    public async Task BR005_Target_student_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreign = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, foreign.Id, source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
        Assert.Equal(0, await PhasesOfAsync(foreign.Id));
        Assert.Equal(0, await ProgramsOfAsync(foreign.Id));
    }

    // NFR-f05c-nhan-ban-phase-003: AdminOnly — học viên gọi POST clone → 403, không tạo phase
    [Fact]
    public async Task NFR003_Student_cannot_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await PhaseCloneRequests.CloneAsync(student, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đã kết thúc coaching → 409 phase.student_ended, không có phase/chương trình mới
    [Fact]
    public async Task BR006_Target_who_ended_coaching_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Đỗ Gia Huy");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Ended");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Học viên đã kết thúc coaching.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đang tạm dừng → nhân bản được
    [Fact]
    public async Task BR006_Paused_target_gets_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Lê Minh Khoa");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Paused");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal((target.Id, "Draft"), (clone.StudentId, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → 400 phase.start_required, không có phase/chương trình mới (lỗi Domain
    // ném trước Add/SaveChanges — ADR-f05c-nhan-ban-phase-003)
    [Fact]
    public async Task BR010_Clone_without_start_date_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, null);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.start_required");
        Assert.Equal("Chọn ngày bắt đầu phase.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public async Task BR010_Clone_may_start_in_the_past()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, new DateOnly(2025, 1, 6));

        Assert.Equal(new DateOnly(2025, 1, 6), clone.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-012: khoảng ngày bản (ngày mới + số tuần nguồn) chồng phase Đã lên lịch / Đang chạy của đích →
    // 409 phase.overlaps đúng câu chữ, không có phase mới; bắt đầu sau ngày kết thúc phase đó thì được
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    public async Task BR012_Clone_overlapping_a_published_phase_is_rejected(string status)
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var published = await PhaseRequests.CreateAsync(admin, target.Id,
            PhaseRequests.Command("Phase đã lên lịch", new DateOnly(2026, 11, 10)));   // 10/11–07/12
        await PhaseRequests.SetStatusAsync(factory, published.Id, status);

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, new DateOnly(2026, 12, 5));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal("Trùng ngày với phase Phase đã lên lịch (10/11–07/12).", await PhaseRequests.TitleAsync(response));
        Assert.Equal(1, await PhasesOfAsync(target.Id));

        var after = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);   // 08/12 > 07/12
        Assert.Equal(Start, after.StartDate);
        Assert.Equal(2, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-013: chồng phase Nháp của đích thì được
    [Fact]
    public async Task BR013_Clone_may_overlap_a_draft_of_the_target()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Thử Full body", Start));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var list = await PhaseRequests.ListAsync(admin, target.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("Draft", Start), (p.Status, p.StartDate)));
    }
}
