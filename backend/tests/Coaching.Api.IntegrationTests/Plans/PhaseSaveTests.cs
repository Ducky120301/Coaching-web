using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSaveTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011: PUT gửi trọn thông tin + version
    // → 200, thay hết thông tin, version mới; GET trả đúng bản vừa lưu
    [Fact]
    public async Task ADR003_Save_replaces_the_phase_info_and_returns_a_new_version()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);

        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Name = " PPL ",
            StartDate = new DateOnly(2026, 12, 1),
            Weeks = 8,
            SessionsPerWeek = 5,
            Goal = "Recomp · giảm mỡ, tăng cơ",
            ScheduleNote = "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper.",
        });

        Assert.Equal(("PPL", new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 25), 8, 5),
            (saved.Name, saved.StartDate, saved.EndDate, saved.Weeks, saved.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper."),
            (saved.Goal, saved.ScheduleNote));
        Assert.Equal(8, saved.WeekRanges.Count);
        Assert.Equal("Draft", saved.Status);
        Assert.Empty(saved.Sessions);
        Assert.NotEqual(created.Version, saved.Version);
        Assert.Equivalent(saved, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-029: lưu dựa trên version cũ → 409, bản đã lưu giữ nguyên — kể cả khi bản cũ gửi đúng dữ liệu
    // đang có (dòng Phases luôn được ghi); lưu lại với version mới nhất thì được và version lại đổi
    [Fact]
    public async Task BR029_Save_based_on_a_stale_version_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var opened = await PhaseRequests.CreateAsync(admin, student.Id);
        var first = await PhaseRequests.SaveOkAsync(admin, opened, c => c with { Goal = "Giảm mỡ" });

        var stale = await PhaseRequests.SaveAsync(admin, opened.Id, PhaseRequests.SaveCommand(opened) with { Goal = "Tăng cơ" });
        await PhaseRequests.AssertProblemAsync(stale, HttpStatusCode.Conflict, "phase.version_conflict");
        Assert.Equal("Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.", await PhaseRequests.TitleAsync(stale));

        var sameDataStaleVersion = await PhaseRequests.SaveAsync(admin, opened.Id,
            PhaseRequests.SaveCommand(first) with { Version = opened.Version });
        await PhaseRequests.AssertProblemAsync(sameDataStaleVersion, HttpStatusCode.Conflict, "phase.version_conflict");

        var current = await PhaseRequests.GetAsync(admin, opened.Id);
        Assert.Equal(("Giảm mỡ", first.Version), (current.Goal, current.Version));

        var again = await PhaseRequests.SaveOkAsync(admin, current, c => c);
        Assert.NotEqual(first.Version, again.Version);
    }

    // @BR-f05a-phase-buoi-tap-029: thiếu / hỏng version → 400 phase.version_required
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("khong-phai-base64!")]
    public async Task BR029_Save_requires_the_version(string? version)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);

        var response = await PhaseRequests.SaveAsync(admin, created.Id,
            PhaseRequests.SaveCommand(created) with { Goal = "Tăng cơ", Version = version });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.version_required");
        Assert.Null((await PhaseRequests.GetAsync(admin, created.Id)).Goal);
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-010
    // @BR-f05a-phase-buoi-tap-011: thông tin sai khi lưu nháp → 400 đúng mã, phase giữ nguyên
    [Fact]
    public async Task BR010_BR011_Invalid_info_on_save_is_rejected_and_nothing_changes()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);
        var cases = new (Func<SavePhaseCommand, SavePhaseCommand> Change, string Code)[]
        {
            (c => c with { Name = "  " }, "phase.name_required"),
            (c => c with { Name = new string('a', 101) }, "phase.name_too_long"),
            (c => c with { StartDate = null }, "phase.start_required"),
            (c => c with { Weeks = 53 }, "phase.weeks_out_of_range"),
            (c => c with { SessionsPerWeek = 8 }, "phase.sessions_per_week_out_of_range"),
            (c => c with { Goal = new string('g', 201) }, "phase.goal_too_long"),
            (c => c with { ScheduleNote = new string('n', 2001) }, "phase.note_too_long"),
        };

        foreach (var (change, code) in cases)
            await PhaseRequests.AssertProblemAsync(
                await PhaseRequests.SaveAsync(admin, created.Id, change(PhaseRequests.SaveCommand(created))),
                HttpStatusCode.BadRequest, code);

        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: phase của học viên đã kết thúc coaching không sửa được;
    // học viên đang tạm dừng thì sửa được
    [Fact]
    public async Task BR031_Phase_of_an_ended_student_cannot_be_saved()
    {
        var admin = await factory.AdminClientAsync();
        var ended = await StudentRequests.CreateAsync(admin);
        var paused = await StudentRequests.CreateAsync(admin);
        var endedPhase = await PhaseRequests.CreateAsync(admin, ended.Id);
        var pausedPhase = await PhaseRequests.CreateAsync(admin, paused.Id);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, paused.Id, "Paused");

        var rejected = await PhaseRequests.SaveAsync(admin, endedPhase.Id,
            PhaseRequests.SaveCommand(endedPhase) with { Name = "PPL" });

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Học viên đã kết thúc coaching.", await PhaseRequests.TitleAsync(rejected));
        Assert.Equal("PPL + Upper", (await PhaseRequests.GetAsync(admin, endedPhase.Id)).Name);
        Assert.Equal("PPL", (await PhaseRequests.SaveOkAsync(admin, pausedPhase, c => c with { Name = "PPL" })).Name);
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404 như không tồn tại; học viên → 403; phase không đổi
    [Fact]
    public async Task NFR002_Only_the_owning_coach_can_save()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var created = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);
        var command = PhaseRequests.SaveCommand(created) with { Name = "Của người khác" };

        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(otherCoach, created.Id, command),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await PhaseRequests.SaveAsync(studentClient, created.Id, command)).StatusCode);
        await PhaseRequests.AssertProblemAsync(await PhaseRequests.SaveAsync(admin, Guid.NewGuid(), command),
            HttpStatusCode.NotFound, "phase.not_found");

        Assert.Equal("PPL + Upper", (await PhaseRequests.GetAsync(admin, created.Id)).Name);
    }
}
