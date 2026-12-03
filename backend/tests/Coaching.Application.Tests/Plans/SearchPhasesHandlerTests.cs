using Coaching.Application.Coaches;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Queries;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Tests.Plans;

public sealed class SearchPhasesHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Coach Me = Coach.Create(UserId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
    private static readonly DateOnly Start = new(2026, 11, 2);

    private readonly FakePhaseRepository _phases = new();
    private readonly FakeStudentRepository _students = new();

    private SearchPhasesHandler Handler(Guid? userId = null) =>
        new(new CurrentCoach(new FakeCoachRepository(Me), new FakeCurrentUser(userId ?? UserId)), _phases, _students);

    private Guid NewStudent(string fullName, string email = "hv@test.local", CoachingStatus status = CoachingStatus.Active)
    {
        var id = Guid.CreateVersion7();
        _students.Summaries.Add(new StudentSummary(id, fullName, email, status, AccountStatus.Activated,
            new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)));
        return id;
    }

    private Phase NewPhase(Guid studentId, string name, DateOnly? start = null, Guid? coachId = null,
        PhaseStatus status = PhaseStatus.Draft)
    {
        var phase = Phase.CreateDraft(Guid.CreateVersion7(), coachId ?? Me.Id, studentId,
            new PhaseInfo(name, start ?? Start, 4, 4, null, null));
        if (status != PhaseStatus.Draft) // F05 chưa có phát hành/kết thúc (F06) — đặt thẳng để kiểm "mọi trạng thái phase"
            typeof(Phase).GetProperty(nameof(Phase.Status))!.SetValue(phase, status);
        _phases.Add(phase);
        return phase;
    }

    private async Task<IReadOnlyList<PhaseSearchItemDto>> SearchAsync(string? q)
    {
        var result = await Handler().HandleAsync(q);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    // @BR-f05c-nhan-ban-phase-003: một phần tên phase, không phân biệt hoa thường
    [Fact]
    public async Task BR003_Matches_part_of_phase_name_ignoring_case()
    {
        var ha = NewStudent("Trần Thu Hà");
        var upper = NewPhase(ha, "PPL + Upper");
        NewPhase(ha, "Cut 6 tuần");

        var found = await SearchAsync("upper");

        Assert.Equal(new[] { upper.Id }, found.Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-003: tên học viên không cần gõ dấu
    [Fact]
    public async Task BR003_Matches_student_name_without_diacritics()
    {
        var an = NewStudent("Nguyễn Văn An");
        var first = NewPhase(an, "PPL + Upper");
        var second = NewPhase(an, "Cut 6 tuần", Start.AddDays(28));
        NewPhase(NewStudent("Trần Thu Hà"), "Bulk 12 tuần");

        var found = await SearchAsync("nguyen");

        Assert.Equal(new[] { second.Id, first.Id }, found.Select(f => f.PhaseId));
        Assert.All(found, f => Assert.Equal("Nguyễn Văn An", f.StudentName));
    }

    // @BR-f05c-nhan-ban-phase-003: "đ" khớp "d" (SearchText.Normalize)
    [Fact]
    public async Task BR003_D_with_stroke_matches_plain_d()
    {
        var huy = NewPhase(NewStudent("Đỗ Gia Huy"), "Bulk 12 tuần");

        Assert.Equal(new[] { huy.Id }, (await SearchAsync("do gia")).Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-003: chỉ tên phase và tên học viên — email không được dùng
    [Fact]
    public async Task BR003_Email_is_not_searched()
    {
        NewPhase(NewStudent("Trần Thu Hà", email: "legs.lover@test.local"), "PPL + Upper");

        Assert.Empty(await SearchAsync("legs"));
    }

    // @BR-f05c-nhan-ban-phase-003: tên buổi không được dùng (handler chỉ đọc dòng Phases)
    [Fact]
    public async Task BR003_Session_name_is_not_searched()
    {
        var phase = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        phase.ReplaceSessions([new SessionDraft(null, "Legs", null, null, null, null, null, [])]);

        Assert.Empty(await SearchAsync("Legs"));
    }

    // @BR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-002: từ khoá trống = mọi phase của coach (OQ-03), mọi trạng thái
    // phase và mọi trạng thái coaching
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BR001_Blank_query_returns_every_phase_of_every_status(string? q)
    {
        var draft = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        var ended = NewPhase(NewStudent("Lê Minh Khoa"), "Cut 8 tuần", status: PhaseStatus.Ended);
        var running = NewPhase(NewStudent("Phạm Hoàng Quân"), "Recomp", status: PhaseStatus.Running);
        var scheduled = NewPhase(NewStudent("Đỗ Gia Huy", status: CoachingStatus.Ended), "Bulk 12 tuần",
            status: PhaseStatus.Scheduled);
        var paused = NewPhase(NewStudent("Vũ Thảo Phương", status: CoachingStatus.Paused), "Full body 3 buổi");

        var found = await SearchAsync(q);

        Assert.Equal(
            new[] { draft.Id, ended.Id, running.Id, scheduled.Id, paused.Id }.Order(),
            found.Select(f => f.PhaseId).Order());
        Assert.Equal("Ended", found.Single(f => f.PhaseId == ended.Id).Status);
        Assert.Equal("Scheduled", found.Single(f => f.PhaseId == scheduled.Id).Status);
    }

    // @BR-f05c-nhan-ban-phase-001: phase đã kết thúc khớp từ khoá (scenario @manual của living doc phủ ở đây)
    [Fact]
    public async Task BR001_Ended_phase_is_found_by_keyword()
    {
        var cut = NewPhase(NewStudent("Lê Minh Khoa"), "Cut 8 tuần", status: PhaseStatus.Ended);

        Assert.Equal(new[] { cut.Id }, (await SearchAsync("Cut")).Select(f => f.PhaseId));
    }

    // @BR-f05c-nhan-ban-phase-002: học viên đã kết thúc / tạm dừng coaching vẫn tìm được theo từ khoá
    [Fact]
    public async Task BR002_Students_not_coaching_are_searchable()
    {
        var huy = NewPhase(NewStudent("Đỗ Gia Huy", status: CoachingStatus.Ended), "Bulk 12 tuần");
        var phuong = NewPhase(NewStudent("Vũ Thảo Phương", status: CoachingStatus.Paused), "Full body 3 buổi");

        Assert.Equal(new[] { huy.Id }, (await SearchAsync("Bulk")).Select(f => f.PhaseId));
        Assert.Equal(new[] { phuong.Id }, (await SearchAsync("Phương")).Select(f => f.PhaseId));
    }

    // @ADR-f05c-nhan-ban-phase-005: StartDate giảm dần → tên học viên → tên phase → PhaseId; DTO phẳng đủ trường
    [Fact]
    public async Task ADR005_Results_are_sorted_and_flat()
    {
        var an = NewStudent("An");
        var binh = NewStudent("Bình");
        var late = NewPhase(binh, "Z phase", Start.AddDays(14));
        var anB = NewPhase(an, "B phase");
        var anA = NewPhase(an, "A phase");
        var binhA = NewPhase(binh, "A phase");
        var binhA2 = NewPhase(binh, "A phase");

        var found = await SearchAsync(null);

        Assert.Equal(
            new[] { late.Id, anA.Id, anB.Id }.Concat(new[] { binhA.Id, binhA2.Id }.Order()),
            found.Select(f => f.PhaseId));
        Assert.Equal(
            new PhaseSearchItemDto(late.Id, "Z phase", "Draft", Start.AddDays(14), late.EndDate, 4, binh, "Bình"),
            found[0]);
    }

    // NFR-f05c-nhan-ban-phase-003: không bao giờ trả phase của coach khác
    [Fact]
    public async Task NFR003_Phases_of_another_coach_are_never_returned()
    {
        var mine = NewPhase(NewStudent("Trần Thu Hà"), "PPL + Upper");
        NewPhase(Guid.CreateVersion7(), "PPL + Upper", coachId: Guid.CreateVersion7());

        Assert.Equal(new[] { mine.Id }, (await SearchAsync("PPL")).Select(f => f.PhaseId));
    }

    [Fact]
    public async Task Account_without_coach_profile_is_rejected()
    {
        var result = await Handler(Guid.NewGuid()).HandleAsync("PPL");

        Assert.Equal(StudentErrors.CoachNotFound, result.Error);
    }
}
