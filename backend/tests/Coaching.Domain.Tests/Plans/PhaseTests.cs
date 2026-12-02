using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseTests
{
    private static readonly Guid CoachId = Guid.NewGuid();
    private static readonly Guid StudentId = Guid.NewGuid();
    internal static readonly DateOnly Start = new(2026, 11, 10);

    internal static PhaseInfo Info(string? name = "PPL + Upper") => new(name, Start, 4, 4, null, null);

    internal static Phase Draft(PhaseInfo? info = null)
    {
        var program = Program.Create(CoachId, StudentId);
        return Phase.CreateDraft(program.Id, CoachId, StudentId, info ?? Info());
    }

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: một chương trình cho một học viên; mọi phase trỏ về chương trình đó
    [Fact]
    public void BR001_Phases_of_a_student_belong_to_the_students_program()
    {
        var program = Program.Create(CoachId, StudentId);

        var first = Phase.CreateDraft(program.Id, CoachId, StudentId, Info("PPL + Upper"));
        var second = Phase.CreateDraft(program.Id, CoachId, StudentId, Info("Thử Full body"));

        Assert.NotEqual(Guid.Empty, program.Id);
        Assert.Equal((CoachId, StudentId), (program.CoachId, program.StudentId));
        Assert.Equal(program.Id, first.ProgramId);
        Assert.Equal(program.Id, second.ProgramId);
        Assert.NotEqual(first.Id, second.Id);
    }

    // @ADR-f05a-phase-buoi-tap-001: chương trình và phase luôn có chủ (coach + học viên)
    [Fact]
    public void ADR001_Program_and_phase_need_their_owners()
    {
        Assert.Equal("program.owner_required", ErrorOf(() => Program.Create(Guid.Empty, StudentId)));
        Assert.Equal("program.owner_required", ErrorOf(() => Program.Create(CoachId, Guid.Empty)));
        Assert.Equal("phase.owner_required", ErrorOf(() => Phase.CreateDraft(Guid.Empty, CoachId, StudentId, Info())));
    }

    // @BR-f05a-phase-buoi-tap-002: phase mới luôn là Nháp, chưa có buổi
    [Fact]
    public void BR002_New_phase_is_a_draft_without_sessions()
    {
        var phase = Draft();

        Assert.Equal(PhaseStatus.Draft, phase.Status);
        Assert.Equal((CoachId, StudentId), (phase.CoachId, phase.StudentId));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-003: tên trống / chỉ khoảng trắng → thiếu tên
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR003_Name_is_required(string? name) => Assert.Equal("phase.name_required", ErrorOf(() => Draft(Info(name))));

    // @BR-f05a-phase-buoi-tap-003: bỏ khoảng trắng đầu/cuối; 100 ký tự lưu được, 101 thì không
    [Fact]
    public void BR003_Name_is_trimmed_and_at_most_100_characters()
    {
        Assert.Equal("PPL + Upper", Draft(Info("  PPL + Upper ")).Name);
        Assert.Equal(100, Draft(Info($"  {new string('a', 100)}  ")).Name.Length);
        Assert.Equal("phase.name_too_long", ErrorOf(() => Draft(Info(new string('a', 101)))));
    }

    // @BR-f05a-phase-buoi-tap-004: bắt buộc, quá khứ vẫn được
    [Fact]
    public void BR004_Start_date_is_required_and_may_be_in_the_past()
    {
        Assert.Equal(new DateOnly(2020, 1, 6), Draft(Info() with { StartDate = new DateOnly(2020, 1, 6) }).StartDate);
        Assert.Equal("phase.start_required", ErrorOf(() => Draft(Info() with { StartDate = null })));
    }

    // @BR-f05a-phase-buoi-tap-005
    [Theory]
    [InlineData(1)]
    [InlineData(52)]
    public void BR005_Weeks_from_1_to_52_are_kept(int weeks) =>
        Assert.Equal(weeks, Draft(Info() with { Weeks = weeks }).Weeks);

    // @BR-f05a-phase-buoi-tap-005
    [Theory]
    [InlineData(0)]
    [InlineData(53)]
    [InlineData(-1)]
    [InlineData(null)]
    public void BR005_Weeks_outside_1_to_52_are_rejected(int? weeks) =>
        Assert.Equal("phase.weeks_out_of_range", ErrorOf(() => Draft(Info() with { Weeks = weeks })));

    // @BR-f05a-phase-buoi-tap-007: ngày kết thúc = bắt đầu + 7×số tuần − 1 (10/11, 4 tuần → 07/12, không phải 08/12)
    [Fact]
    public void BR007_End_date_follows_start_and_weeks() =>
        Assert.Equal(new DateOnly(2026, 12, 7), Draft().EndDate);

    // @BR-f05a-phase-buoi-tap-010: không bắt buộc, bỏ khoảng trắng đầu/cuối, ≤ 200 ký tự
    [Fact]
    public void BR010_Goal_is_optional_trimmed_and_at_most_200_characters()
    {
        Assert.Null(Draft().Goal);
        Assert.Null(Draft(Info() with { Goal = "   " }).Goal);
        Assert.Equal("Recomp · giảm mỡ, tăng cơ", Draft(Info() with { Goal = " Recomp · giảm mỡ, tăng cơ " }).Goal);
        Assert.Equal(200, Draft(Info() with { Goal = new string('g', 200) }).Goal!.Length);
        Assert.Equal("phase.goal_too_long", ErrorOf(() => Draft(Info() with { Goal = new string('g', 201) })));
    }

    // @BR-f05a-phase-buoi-tap-011: không bắt buộc, ≤ 2000 ký tự
    [Fact]
    public void BR011_Schedule_note_is_optional_and_at_most_2000_characters()
    {
        Assert.Null(Draft().ScheduleNote);
        const string note = "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper.";
        Assert.Equal(note, Draft(Info() with { ScheduleNote = note }).ScheduleNote);
        Assert.Equal(2000, Draft(Info() with { ScheduleNote = new string('n', 2000) }).ScheduleNote!.Length);
        Assert.Equal("phase.note_too_long", ErrorOf(() => Draft(Info() with { ScheduleNote = new string('n', 2001) })));
    }

    // @ADR-f05a-phase-buoi-tap-001: UpdateInfo kiểm hết rồi mới ghi — lỗi thì phase giữ nguyên
    [Fact]
    public void ADR001_Update_info_is_all_or_nothing()
    {
        var phase = Draft(Info() with { Goal = "Giảm mỡ" });

        Assert.Equal("phase.note_too_long", ErrorOf(() =>
            phase.UpdateInfo(new PhaseInfo("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", new string('n', 2001)))));
        Assert.Equal(("PPL + Upper", Start, 4, 4, "Giảm mỡ"),
            (phase.Name, phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal));

        phase.UpdateInfo(new PhaseInfo("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", "Nghỉ CN"));

        Assert.Equal(("PPL", new DateOnly(2026, 12, 1), 8, 5, "Tăng cơ", "Nghỉ CN"),
            (phase.Name, phase.StartDate, phase.Weeks, phase.SessionsPerWeek, phase.Goal, phase.ScheduleNote));
        Assert.Equal(new DateOnly(2027, 1, 25), phase.EndDate); // 01/12 + 7×8 − 1
    }
}
