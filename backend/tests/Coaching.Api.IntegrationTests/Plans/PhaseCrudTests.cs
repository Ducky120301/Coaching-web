using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseCrudTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-006 @BR-f05a-phase-buoi-tap-007:
    // tạo → 201 + Location, Nháp, ngày kết thúc + các tuần, chưa có buổi, có version; GET trả đúng bản đó
    [Fact]
    public async Task ADR001_Created_phase_round_trips_as_a_draft_with_dates()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);

        var response = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id),
            new CreatePhaseCommand("  PPL + Upper ", new DateOnly(2026, 11, 10), 4, 4, "Recomp · giảm mỡ, tăng cơ",
                "Nghỉ Thứ 4 và Chủ nhật."));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(PhaseRequests.PhaseUrl(created.Id), response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.Equal(student.Id, created.StudentId);
        Assert.Equal(("PPL + Upper", "Draft"), (created.Name, created.Status));
        Assert.Equal((new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 7), 4, 4),
            (created.StartDate, created.EndDate, created.Weeks, created.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (created.Goal, created.ScheduleNote));
        Assert.Equal(
            new[]
            {
                new WeekRangeDto(1, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 16)),
                new WeekRangeDto(2, new DateOnly(2026, 11, 17), new DateOnly(2026, 11, 23)),
                new WeekRangeDto(3, new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 30)),
                new WeekRangeDto(4, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7)),
            },
            created.WeekRanges);
        Assert.Empty(created.Sessions);
        Assert.NotEmpty(created.Version);
        Assert.Equivalent(created, await PhaseRequests.GetAsync(admin, created.Id), strict: true);
    }

    // @BR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-002: một chương trình mỗi học viên; nhiều nháp cùng chương trình
    [Fact]
    public async Task BR001_Phases_of_one_student_share_one_program()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var other = await StudentRequests.CreateAsync(admin);

        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper"));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử Full body"));
        await PhaseRequests.CreateAsync(admin, other.Id);

        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {student.Id}"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {student.Id}"));
        Assert.Equal(2, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] IN ({student.Id}, {other.Id})"));
        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }

    // @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005 @BR-f05a-phase-buoi-tap-010
    // @BR-f05a-phase-buoi-tap-011: thông tin sai → 400 đúng mã, không tạo phase
    [Fact]
    public async Task BR003_BR004_BR005_BR010_BR011_Invalid_phase_info_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var cases = new (CreatePhaseCommand Command, string Code)[]
        {
            (PhaseRequests.Command(null), "phase.name_required"),
            (PhaseRequests.Command("   "), "phase.name_required"),
            (PhaseRequests.Command(new string('a', 101)), "phase.name_too_long"),
            (PhaseRequests.Command() with { StartDate = null }, "phase.start_required"),
            (PhaseRequests.Command(weeks: 0), "phase.weeks_out_of_range"),
            (PhaseRequests.Command(weeks: 53), "phase.weeks_out_of_range"),
            (PhaseRequests.Command(weeks: null), "phase.weeks_out_of_range"),
            (PhaseRequests.Command() with { Goal = new string('g', 201) }, "phase.goal_too_long"),
            (PhaseRequests.Command() with { ScheduleNote = new string('n', 2001) }, "phase.note_too_long"),
        };

        foreach (var (command, code) in cases)
            await PhaseRequests.AssertProblemAsync(
                await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), command), HttpStatusCode.BadRequest, code);

        Assert.Empty(await PhaseRequests.ListAsync(admin, student.Id));
    }

    // @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005: ngày quá khứ, 1 và 52 tuần lưu được
    [Fact]
    public async Task BR004_BR005_Past_start_and_week_bounds_are_accepted()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);

        var past = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase cũ", new DateOnly(2020, 1, 6), weeks: 1));
        var longest = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Dài nhất", weeks: 52));

        Assert.Equal((new DateOnly(2020, 1, 6), new DateOnly(2020, 1, 12)), (past.StartDate, past.EndDate));
        Assert.Equal(52, longest.WeekRanges.Count);
    }

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc → 409; đang tạm dừng vẫn tạo được
    [Fact]
    public async Task BR031_Ended_student_gets_no_new_phase_paused_student_does()
    {
        var admin = await factory.AdminClientAsync();
        var ended = await StudentRequests.CreateAsync(admin);
        var paused = await StudentRequests.CreateAsync(admin);
        await PhaseRequests.ChangeCoachingStatusAsync(admin, ended.Id, "Ended");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, paused.Id, "Paused");

        var rejected = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(ended.Id), PhaseRequests.Command());

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Empty(await PhaseRequests.ListAsync(admin, ended.Id));
        Assert.Equal("Draft", (await PhaseRequests.CreateAsync(admin, paused.Id)).Status);
    }

    // @ADR-f05a-phase-buoi-tap-001: danh sách theo ngày bắt đầu, cùng ngày thì theo tên
    [Fact]
    public async Task ADR001_Phases_are_listed_by_start_date_then_name()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("B tuần sau", new DateOnly(2026, 11, 20)));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("A tuần sau", new DateOnly(2026, 11, 20)));
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("C đầu tiên", new DateOnly(2026, 11, 10)));

        var list = await PhaseRequests.ListAsync(admin, student.Id);

        Assert.Equal(new[] { "C đầu tiên", "A tuần sau", "B tuần sau" }, list.Select(p => p.Name));
        Assert.Equal(new PhaseListItemDto(first.Id, "C đầu tiên", new DateOnly(2026, 11, 10), new DateOnly(2026, 12, 7), 4, "Draft"),
            list[0]);
    }

    // NFR-f05a-phase-buoi-tap-002: coach khác → 404 như không tồn tại; học viên → 403; học viên không có → 404
    [Fact]
    public async Task NFR002_Phases_are_hidden_from_other_coaches_and_students()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory);
        var studentClient = await ExerciseRequests.StudentClientAsync(factory);

        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.PhaseUrl(phase.Id)),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await otherCoach.GetAsync(PhaseRequests.StudentPhasesUrl(student.Id)),
            HttpStatusCode.NotFound, "student.not_found");
        await PhaseRequests.AssertProblemAsync(
            await otherCoach.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), PhaseRequests.Command()),
            HttpStatusCode.NotFound, "student.not_found");
        await PhaseRequests.AssertProblemAsync(
            await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(Guid.NewGuid()), PhaseRequests.Command()),
            HttpStatusCode.NotFound, "student.not_found");

        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await studentClient.GetAsync(PhaseRequests.StudentPhasesUrl(student.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await studentClient.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id), PhaseRequests.Command())).StatusCode);
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));
    }
}
