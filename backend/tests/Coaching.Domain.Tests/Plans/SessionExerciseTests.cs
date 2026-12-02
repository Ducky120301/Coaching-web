using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class SessionExerciseTests
{
    private static readonly Guid HackSquat = Guid.NewGuid();
    private static readonly Guid LegPress = Guid.NewGuid();
    private static readonly Guid HiddenExercise = Guid.NewGuid();

    private static readonly ExerciseSnapshot HackSquatShot =
        new("Hack Squat", "Đùi trước", "Machine", "https://www.youtube.com/watch?v=hack1");

    private static readonly ExerciseSnapshot LegPressShot = new("Leg Press", "Đùi trước", "Machine", null);

    private static readonly PlanDose HackSquatDefault = new(4, "6-8", "2", 150);

    // Thư viện giả: bài ẩn/không có/của coach khác → không có bản chụp
    private static ExerciseSnapshot? Library(Guid id) =>
        id == HackSquat ? HackSquatShot : id == LegPress ? LegPressShot : null;

    private static PlanDose LibraryDose(Guid id) => id == HackSquat ? HackSquatDefault : PlanDose.Default;

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static SessionExerciseDraft Row(Guid exerciseId, Guid? id = null, int? sets = null, string? reps = null,
        string? rir = null, int? rest = null, string? note = null) => new(id, exerciseId, sets, reps, rir, null, rest, note);

    private static SessionDraft Legs(Guid? id, params SessionExerciseDraft[] rows) =>
        new(id, "Legs", null, null, null, null, null, rows);

    private static PhaseSession LegsOf(Phase phase) => Assert.Single(phase.Sessions);

    private static List<SessionExercise> RowsOf(Phase phase) => LegsOf(phase).Exercises.OrderBy(e => e.Position).ToList();

    private static void Save(Phase phase, params SessionDraft[] sessions) => phase.ReplaceSessions(sessions, Library, LibraryDose);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-020: dòng mới phải là bài đang không ẩn của coach; từ chối thì phase không đổi
    [Fact]
    public void BR020_New_row_needs_a_visible_library_exercise()
    {
        var phase = NewPhase();

        Assert.Equal("plan.exercise_unavailable", ErrorOf(() => Save(phase, Legs(null, Row(HiddenExercise)))));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-032 @ADR-f05a-phase-buoi-tap-005: dòng mới chụp bản từ thư viện
    [Fact]
    public void BR032_New_row_takes_a_snapshot_of_the_library_exercise()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat)));

        var row = Assert.Single(RowsOf(phase));
        Assert.Equal(HackSquat, row.ExerciseId);
        Assert.Equal(HackSquatShot, row.Snapshot);
        Assert.NotEqual(Guid.Empty, row.Id);
    }

    // @BR-f05a-phase-buoi-tap-034: không gửi liều → liều mặc định của bài; gửi một phần → phần còn lại từ liều mặc định
    [Fact]
    public void BR034_New_row_without_dose_gets_the_library_default_value_by_value()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat), Row(HackSquat, sets: 3), Row(LegPress)));

        var rows = RowsOf(phase);
        Assert.Equal(HackSquatDefault, rows[0].Dose);
        Assert.Equal(HackSquatDefault with { Sets = 3 }, rows[1].Dose);
        Assert.Equal(PlanDose.Default, rows[2].Dose);
    }

    // @BR-f05a-phase-buoi-tap-021: cùng bài hai lần, mỗi lần liều và ghi chú riêng
    [Fact]
    public void BR021_Same_exercise_appears_twice_with_its_own_dose_and_note()
    {
        var phase = NewPhase();

        Save(phase, Legs(null, Row(HackSquat, sets: 3, reps: "6–8"), Row(HackSquat, sets: 2, reps: "10–12", note: "Back-off")));

        var rows = RowsOf(phase);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(HackSquat, r.ExerciseId));
        Assert.Equal((3, "6-8"), (rows[0].Dose.Sets, rows[0].Dose.Reps));
        Assert.Null(rows[0].Note);
        Assert.Equal((2, "10-12"), (rows[1].Dose.Sets, rows[1].Dose.Reps));
        Assert.Equal("Back-off", rows[1].Note);
        Assert.NotEqual(rows[0].Id, rows[1].Id);
    }

    // @BR-f05a-phase-buoi-tap-022: thứ tự theo danh sách gửi lên; lưu lại theo thứ tự mới giữ Id dòng
    [Fact]
    public void BR022_Rows_keep_the_order_sent_and_can_be_reordered()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat), Row(LegPress), Row(HackSquat, sets: 2)));
        var first = RowsOf(phase);
        var ids = first.Select(r => r.Id).ToArray();
        Assert.Equal(new[] { 1, 2, 3 }, first.Select(r => r.Position));

        Save(phase, Legs(LegsOf(phase).Id, Row(HackSquat, ids[2], sets: 2), Row(HackSquat, ids[0]), Row(LegPress, ids[1])));

        var reordered = RowsOf(phase);
        Assert.Equal(new[] { ids[2], ids[0], ids[1] }, reordered.Select(r => r.Id));
        Assert.Equal(new[] { 1, 2, 3 }, reordered.Select(r => r.Position));
    }

    // @BR-f05a-phase-buoi-tap-032: dòng cũ giữ bản chụp kể cả khi thư viện nay không trả bài (đã ẩn)
    [Fact]
    public void BR032_Existing_row_keeps_its_snapshot_even_if_the_library_hid_the_exercise()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat)));
        var row = Assert.Single(RowsOf(phase));

        phase.ReplaceSessions([Legs(LegsOf(phase).Id, Row(HackSquat, row.Id, sets: 5))], _ => null, _ => PlanDose.Default);

        var kept = Assert.Single(RowsOf(phase));
        Assert.Same(row, kept);
        Assert.Equal(HackSquatShot, kept.Snapshot);
        Assert.Equal(5, kept.Dose.Sets);
    }

    // @BR-f05a-phase-buoi-tap-034: liều mặc định chỉ cho dòng mới — dòng cũ không gửi liều thì giữ liều đang có
    [Fact]
    public void BR034_Existing_row_without_dose_keeps_its_current_dose()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat, sets: 5, reps: "12–15", rir: "0", rest: 45)));
        var row = Assert.Single(RowsOf(phase));

        Save(phase, Legs(LegsOf(phase).Id, Row(HackSquat, row.Id)));

        Assert.Equal(new PlanDose(5, "12-15", "0", 45), Assert.Single(RowsOf(phase)).Dose);
    }

    // @BR-f05a-phase-buoi-tap-028: không bắt buộc, bỏ khoảng trắng đầu/cuối, tối đa 500 ký tự
    [Fact]
    public void BR028_Note_is_optional_trimmed_and_up_to_500_characters()
    {
        var phase = NewPhase();
        var longest = new string('x', 500);

        Save(phase, Legs(null, Row(HackSquat, note: "  Ghế dốc lên 30°  "), Row(HackSquat, note: "   "), Row(HackSquat, note: longest)));

        Assert.Equal(new[] { "Ghế dốc lên 30°", null, longest }, RowsOf(phase).Select(r => r.Note));
    }

    // @BR-f05a-phase-buoi-tap-028: 501 ký tự → không lưu
    [Fact]
    public void BR028_Note_longer_than_500_characters_is_rejected()
    {
        var phase = NewPhase();

        Assert.Equal("plan.note_too_long", ErrorOf(() => Save(phase, Legs(null, Row(HackSquat, note: new string('x', 501))))));
    }

    // @ADR-f05a-phase-buoi-tap-005: Id dòng không thuộc buổi đó, hoặc đổi sang bài khác → dòng mới, chụp bản từ thư viện
    [Fact]
    public void ADR005_Row_id_not_in_the_session_or_with_another_exercise_is_a_new_row()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat)));
        var row = Assert.Single(RowsOf(phase));
        var stranger = Guid.NewGuid();

        Save(phase, Legs(LegsOf(phase).Id, Row(LegPress, row.Id), Row(HackSquat, stranger)));

        var rows = RowsOf(phase);
        Assert.Equal(new[] { LegPress, HackSquat }, rows.Select(r => r.ExerciseId));
        Assert.DoesNotContain(rows, r => r.Id == row.Id || r.Id == stranger);
        Assert.Equal(LegPressShot, rows[0].Snapshot);
    }

    // @BR-f05a-phase-buoi-tap-023: một dòng sai → cả lần lưu bị từ chối, dòng cũ giữ nguyên
    [Fact]
    public void BR023_Invalid_row_rejects_the_whole_save_and_changes_nothing()
    {
        var phase = NewPhase();
        Save(phase, Legs(null, Row(HackSquat, sets: 3)));
        var row = Assert.Single(RowsOf(phase));
        var legsId = LegsOf(phase).Id;

        Assert.Equal("plan.sets_invalid",
            ErrorOf(() => Save(phase, Legs(legsId, Row(HackSquat, row.Id, sets: 4), Row(LegPress, sets: 7)))));

        Assert.Equal(3, Assert.Single(RowsOf(phase)).Dose.Sets);
    }
}
