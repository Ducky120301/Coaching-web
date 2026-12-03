using Coaching.Acceptance.Support;
using Coaching.Domain.Students;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Tìm phase nguồn để nhân bản. DB acceptance dùng chung cả lần chạy: Then so theo Id phase / học viên của scenario, không theo
/// số dòng.
/// </summary>
[Binding]
public sealed class PhaseSearchSteps(StudentApi students, PhaseApi phases, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";

    private string? _keyword;

    // @BR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-004
    [When("^coach tìm phase để nhân bản với từ khoá " + Q + "$")]
    public async Task Search(string keyword)
    {
        _keyword = keyword;
        await clones.SearchAsync(keyword);
    }

    // @BR-f05c-nhan-ban-phase-003: tiền đề — chỉ kiểm dữ liệu của scenario (không xoá dữ liệu chung của lần chạy)
    [Given("^không phase nào và không học viên nào có " + Q + " trong tên$")]
    public void NoNameContains(string keyword)
    {
        var key = SearchText.Normalize(keyword);
        Assert.All(phases.Ids.Keys, name => Assert.DoesNotContain(key, SearchText.Normalize(name)));
        Assert.All(students.Ids.Keys, name => Assert.DoesNotContain(key, SearchText.Normalize(name)));
    }

    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002 @BR-f05c-nhan-ban-phase-003
    [Then("^kết quả tìm có phase " + Q + " của học viên " + Q + "$")]
    public void HasResult(string phase, string student) => AssertFound(phase, student);

    // @BR-f05c-nhan-ban-phase-001
    [Then("^kết quả tìm có phase " + Q + " của học viên " + Q + " và phase " + Q + " của học viên " + Q + "$")]
    public void HasTwoResults(string firstPhase, string firstStudent, string secondPhase, string secondStudent)
    {
        AssertFound(firstPhase, firstStudent);
        AssertFound(secondPhase, secondStudent);
    }

    // @BR-f05c-nhan-ban-phase-003: không phase nào của scenario, và mọi dòng (dữ liệu của scenario khác) đều thật sự khớp từ khoá
    // ở tên phase hoặc tên học viên — tức tên buổi / email không làm phát sinh kết quả
    [Then("^kết quả tìm không có phase nào$")]
    public void NoResult()
    {
        var key = SearchText.Normalize(_keyword ?? throw new InvalidOperationException("Scenario chưa tìm phase."));
        Assert.DoesNotContain(clones.LastSearch, r => phases.Ids.ContainsValue(r.PhaseId));
        Assert.All(clones.LastSearch, r => Assert.True(
            SearchText.Normalize(r.PhaseName).Contains(key) || SearchText.Normalize(r.StudentName).Contains(key),
            $"Phase \"{r.PhaseName}\" của \"{r.StudentName}\" không chứa \"{_keyword}\" trong tên."));
    }

    private void AssertFound(string phase, string student)
    {
        var phaseId = phases.IdOf(phase);
        var studentId = students.Ids[student];
        var row = Assert.Single(clones.LastSearch, r => r.PhaseId == phaseId);
        Assert.Equal((phase, studentId, student), (row.PhaseName, row.StudentId, row.StudentName));
    }
}
