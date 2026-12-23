using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Import;
using Coaching.Application.Students;
using Coaching.Domain.Students;
using Coaching.TestSupport;

namespace Coaching.Application.Tests.Plans.Import;

public sealed class PreviewPlanImportHandlerTests
{
    private readonly (CurrentCoach Coach, Guid CoachId) _coach = PlanFakes.CurrentCoach();
    private readonly FakeStudentRepository _students = new();
    private readonly ImportTestLibrary _library;

    public PreviewPlanImportHandlerTests() => _library = new ImportTestLibrary(_coach.CoachId);

    private PreviewPlanImportHandler Handler() =>
        new(_coach.Coach, _students, _library.Exercises, _library.Categories, _library.Foods);

    private Student AddStudent(CoachingStatus status)
    {
        var student = PlanFakes.Student(_coach.CoachId);
        if (status != CoachingStatus.Active)
            PlanFakes.WithCoaching(student, status);
        _students.Students.Add(student);
        return student;
    }

    // @BR-f15-import-giao-an-claude-005: học viên đang coaching hoặc tạm dừng của chính coach → xem trước được
    [Theory]
    [InlineData(CoachingStatus.Active)]
    [InlineData(CoachingStatus.Paused)]
    public async Task BR005_Coaching_or_paused_student_gets_a_preview(CoachingStatus status)
    {
        var student = AddStudent(status);
        var html = ClaudePlanHtml.Standard();
        _library.AddAll(html);

        var result = await Handler().HandleAsync(student.Id, html.ToBytes(), null);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(2, result.Value.Phases.Count(p => p.Selected));
        Assert.Equal<DateOnly?>(new DateOnly(2026, 11, 10), result.Value.SuggestedStartDate);
    }

    // @BR-f15-import-giao-an-claude-005
    [Fact]
    public async Task BR005_Ended_student_is_rejected()
    {
        var student = AddStudent(CoachingStatus.Ended);

        var result = await Handler().HandleAsync(student.Id, ClaudePlanHtml.Standard().ToBytes(), null);

        Assert.Equal(PhaseErrors.StudentEnded, result.Error);
    }

    // NFR-f15-import-giao-an-claude-002: học viên của coach khác coi như không tồn tại
    [Fact]
    public async Task Student_of_another_coach_is_not_found()
    {
        var other = PlanFakes.Student(Guid.NewGuid());
        _students.Students.Add(other);

        var result = await Handler().HandleAsync(other.Id, ClaudePlanHtml.Standard().ToBytes(), null);

        Assert.Equal(StudentErrors.NotFound, result.Error);
    }

    // @BR-f15-import-giao-an-claude-001
    [Fact]
    public async Task BR001_File_error_is_returned()
    {
        var student = AddStudent(CoachingStatus.Active);

        var result = await Handler().HandleAsync(student.Id, ImportWorkbook.Standard().ToBytes(), null);

        Assert.Equal(PlanImportErrors.FileInvalid, result.Error);
    }
}
