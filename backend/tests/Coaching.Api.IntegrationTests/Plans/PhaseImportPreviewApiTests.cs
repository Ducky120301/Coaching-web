using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans.Import;
using Coaching.TestSupport;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseImportPreviewApiTests(ApiFactory factory)
{
    // @ADR-f15-import-giao-an-claude-001: file sạch → 200, mọi phase chọn sẵn, ngày gợi ý = ngày trong file, không còn mục mở
    [Fact]
    public async Task ADR001_Preview_of_a_clean_file_returns_every_phase_selected_and_nothing_open()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<PlanImportPreviewDto>())!;
        Assert.Equal(new[] { true, true }, preview.Phases.Select(p => p.Selected));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 11, 10), preview.SuggestedStartDate);
        Assert.Empty(preview.Unmatched);
        Assert.Empty(preview.Issues);
        Assert.Empty(preview.Violations);
    }

    // NFR-f15-import-giao-an-claude-002: học viên của coach khác → 404
    [Fact]
    public async Task Student_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin, "Học viên của coach khác");
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);

        var response = await PhaseImportRequests.PreviewAsync(other, student.Id, ClaudePlanHtml.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "student.not_found");
    }

    // NFR-f15-import-giao-an-claude-002: chỉ coach (AdminOnly)
    [Fact]
    public async Task Student_account_cannot_import()
    {
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await PhaseImportRequests.PreviewAsync(student, Guid.NewGuid(), ClaudePlanHtml.Standard().ToBytes());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // @BR-f15-import-giao-an-claude-002
    [Fact]
    public async Task BR002_File_over_5_MB_is_rejected()
    {
        var html = ClaudePlanHtml.Standard();
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes(6 * 1024 * 1024));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.file_too_large");
    }

    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public async Task BR001_Excel_file_is_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, ImportWorkbook.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.file_invalid");
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_is_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());
        await PhaseRequests.ChangeCoachingStatusAsync(coach.Client, coach.StudentId, "Ended");

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, ClaudePlanHtml.Standard().ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
    }

    // @ADR-f15-import-giao-an-claude-004
    [Fact]
    public async Task ADR004_Unreadable_decisions_are_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PostRawAsync(coach.Client, PhaseImportRequests.PreviewUrl(coach.StudentId),
            ClaudePlanHtml.Standard().ToBytes(), "{");

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.decisions_invalid");
    }
    // @BR-f15-import-giao-an-claude-031: 1.000.000 tuần → 200 kèm vi phạm số tuần, không lỗi 500
    [Fact]
    public async Task BR031_Phase_with_a_million_weeks_previews_with_a_violation()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["weeks"] = 1_000_000;
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, html);

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<PlanImportPreviewDto>())!;
        Assert.Contains(preview.Violations, v => v is { Phase: 0, Code: "phase.weeks_out_of_range" });
        Assert.Null(preview.Phases[0].EndDate);
    }

    // @BR-f15-import-giao-an-claude-003: phần tử null trong danh sách bài → 400 phase_incomplete, không lỗi 500
    [Fact]
    public async Task BR003_Null_exercise_in_the_file_is_rejected_as_phase_incomplete()
    {
        var html = ClaudePlanHtml.Standard();
        html.Phases[0]["sessions"]![0]!["exercises"]!.AsArray().Add(null);
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PreviewAsync(coach.Client, coach.StudentId, html.ToBytes());

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.phase_incomplete");
    }

    // @ADR-f15-import-giao-an-claude-004: decisions {"phases":[null]} → 400 decisions_invalid, không lỗi 500
    [Fact]
    public async Task ADR004_Null_phase_index_in_decisions_is_rejected()
    {
        var coach = await PhaseImportRequests.CoachWithLibraryAsync(factory, ClaudePlanHtml.Standard());

        var response = await PhaseImportRequests.PostRawAsync(coach.Client, PhaseImportRequests.PreviewUrl(coach.StudentId),
            ClaudePlanHtml.Standard().ToBytes(), "{\"phases\":[null]}");

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "planimport.decisions_invalid");
    }
}
