using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseCloneTests
{
    /// <summary>Thứ Ba 03/11/2026 — ngày bắt đầu của phase nguồn.</summary>
    private static readonly DateOnly SourceStart = new(2026, 11, 3);

    /// <summary>Thứ Ba 08/12/2026 — ngày coach nhập khi nhân bản.</summary>
    private static readonly DateOnly CloneStart = new(2026, 12, 8);

    private static readonly Guid TargetProgram = Guid.NewGuid();
    private static readonly Guid TargetCoach = Guid.NewGuid();
    private static readonly Guid TargetStudent = Guid.NewGuid();

    private static Phase Source(string? goal = "Recomp · giảm mỡ, tăng cơ", string? note = "Nghỉ Thứ 4 và Chủ nhật.") =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", SourceStart, 4, 4, goal, note));

    private static Phase CloneOf(Phase source, DateOnly? start = null) =>
        source.CloneTo(TargetProgram, TargetCoach, TargetStudent, start ?? CloneStart);

    // @ADR-f05c-nhan-ban-phase-001 @BR-f05c-nhan-ban-phase-009: bản nhân bản là phase mới (Id mới), Nháp, thuộc chương trình +
    // học viên đích (tham số), chưa có version
    [Fact]
    public void BR009_Clone_is_a_new_draft_owned_by_the_target()
    {
        var source = Source();

        var clone = CloneOf(source);

        Assert.NotEqual(source.Id, clone.Id);
        Assert.NotEqual(Guid.Empty, clone.Id);
        Assert.Equal((TargetProgram, TargetCoach, TargetStudent), (clone.ProgramId, clone.CoachId, clone.StudentId));
        Assert.Equal(PhaseStatus.Draft, clone.Status);
        Assert.Empty(clone.Version);
    }

    // @BR-f05c-nhan-ban-phase-010 @BR-f05c-nhan-ban-phase-011: ngày bắt đầu là ngày coach nhập, không phải ngày của nguồn;
    // ngày kết thúc tính lại theo số tuần chép từ nguồn
    [Fact]
    public void BR011_Clone_starts_on_the_entered_date_not_the_source_date()
    {
        var clone = CloneOf(Source());

        Assert.Equal(CloneStart, clone.StartDate);
        Assert.Equal(new DateOnly(2027, 1, 4), clone.EndDate);
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public void BR010_Clone_may_start_in_the_past()
    {
        var past = new DateOnly(2026, 10, 31);

        Assert.Equal(past, CloneOf(Source(), past).StartDate);
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → phase.start_required, nguồn không đổi
    [Fact]
    public void BR010_Clone_without_start_date_is_rejected()
    {
        var source = Source();

        var error = Assert.Throws<DomainException>(() => source.CloneTo(TargetProgram, TargetCoach, TargetStudent, null));

        Assert.Equal("phase.start_required", error.Code);
        Assert.Equal("Chọn ngày bắt đầu phase.", error.Message);
        Assert.Equal(SourceStart, source.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: tên, số tuần, số buổi mỗi tuần, mục tiêu, ghi chú lịch tuần bằng nguồn
    [Fact]
    public void BR015_Clone_keeps_name_weeks_sessions_goal_and_schedule_note()
    {
        var clone = CloneOf(Source());

        Assert.Equal(("PPL + Upper", 4, 4), (clone.Name, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
    }

    // @BR-f05c-nhan-ban-phase-015: nguồn không có mục tiêu / ghi chú → bản cũng không có
    [Fact]
    public void BR015_Clone_of_source_without_goal_has_no_goal()
    {
        var clone = CloneOf(Source(goal: null, note: null));

        Assert.Null(clone.Goal);
        Assert.Null(clone.ScheduleNote);
    }

    // @BR-f05c-nhan-ban-phase-008 @ADR-f05c-nhan-ban-phase-001: nhân bản không đổi nguồn (kể cả khi đích là chính chủ nguồn)
    [Fact]
    public void BR008_Cloning_leaves_the_source_unchanged()
    {
        var source = Source();
        var before = (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status);

        var clone = source.CloneTo(source.ProgramId, source.CoachId, source.StudentId, CloneStart);

        Assert.Equal(before, (source.Id, source.ProgramId, source.StudentId, source.Name, source.StartDate, source.Weeks, source.Status));
        Assert.Equal((source.ProgramId, source.StudentId, source.Name), (clone.ProgramId, clone.StudentId, clone.Name));
        Assert.NotEqual(source.Id, clone.Id);
    }

    // @BR-f05c-nhan-ban-phase-007: mỗi lần gọi là một phase mới, hai lần → hai Id khác nhau
    [Fact]
    public void BR007_Each_clone_is_a_separate_phase()
    {
        var source = Source();

        Assert.NotEqual(CloneOf(source).Id, CloneOf(source).Id);
    }

    private static readonly Guid HackSquatId = Guid.NewGuid();
    private static readonly Guid LegCurlId = Guid.NewGuid();

    private static readonly ExerciseSnapshot HackSquat =
        new("Hack Squat", "Đùi trước", "Machine", "https://www.youtube.com/watch?v=hack-squat-cu");

    private static readonly ExerciseSnapshot LegCurl = new("Leg Curl", "Đùi sau", "Machine", null);

    /// <summary>
    /// Nguồn có 4 buổi: Push (thứ Hai), Pull (thứ Ba), Legs (thứ Sáu — Hack Squat, Leg Curl, Hack Squat lần hai), Upper (chưa xếp).
    /// </summary>
    private static Phase SourceWithSessions()
    {
        var source = Source();
        var library = new Dictionary<Guid, ExerciseSnapshot> { [HackSquatId] = HackSquat, [LegCurlId] = LegCurl };
        source.ReplaceSessions(
        [
            new SessionDraft(null, "Push", "PUSH", "Ngực, vai trước", 60, "Khởi động vai", 0, []),
            new SessionDraft(null, "Pull", "PULL", "Lưng xô", 45, null, 1, []),
            new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 75, "Giữ lưng thẳng", 4,
            [
                new SessionExerciseDraft(null, HackSquatId, 3, "6-8", "1-2", null, 150, "Chân hẹp"),
                new SessionExerciseDraft(null, LegCurlId, 3, "10-12", null, null, null, null),
                new SessionExerciseDraft(null, HackSquatId, 2, "12-15", "2-3", null, 90, "Back-off"),
            ]),
            new SessionDraft(null, "Upper", "UPPER", null, null, null, null, []),
        ], id => library.GetValueOrDefault(id), _ => PlanDose.Default);
        return source;
    }

    private static object SessionShape(PhaseSession s) =>
        (s.Position, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday);

    private static object RowShape(SessionExercise e) => (e.Position, e.ExerciseId, e.Snapshot, e.Dose, e.Note);

    /// <summary>Lệnh lưu giữ mọi buổi/dòng (giữ Id, dòng cũ giữ bản chụp), đổi Sets của dòng <paramref name="exercise"/>.</summary>
    private static IReadOnlyList<SessionDraft> KeepWithSets(Phase phase, string exercise, int sets) => phase.Sessions
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups,
            s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId,
                e.Snapshot.Name == exercise ? sets : e.Dose.Sets, e.Dose.Reps, e.Dose.Rir, null, e.Dose.RestSeconds, e.Note)).ToList()))
        .ToList();

    // @BR-f05c-nhan-ban-phase-016 @ADR-f05c-nhan-ban-phase-001: đủ buổi, đúng thứ tự, giữ tên, kiểu, nhóm cơ, thời lượng, ghi chú
    [Fact]
    public void BR016_Clone_has_every_session_in_order_with_its_details()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        Assert.Equal(new[] { "Push", "Pull", "Legs", "Upper" }, clone.Sessions.Select(s => s.Name));
        Assert.Equal(source.Sessions.Select(SessionShape), clone.Sessions.Select(SessionShape));
    }

    // @ADR-f05c-nhan-ban-phase-001: buổi và bài của bản đều có Id mới, không Id nào trùng nguồn
    [Fact]
    public void ADR001_Copied_sessions_and_rows_get_new_ids()
    {
        var source = SourceWithSessions();

        var clone = CloneOf(source);

        var sourceIds = source.Sessions.Select(s => s.Id).Concat(source.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToHashSet();
        var cloneIds = clone.Sessions.Select(s => s.Id).Concat(clone.Sessions.SelectMany(s => s.Exercises).Select(e => e.Id)).ToList();
        Assert.Equal(7, cloneIds.Count);
        Assert.Equal(cloneIds.Count, cloneIds.Distinct().Count());
        Assert.DoesNotContain(cloneIds, sourceIds.Contains);
        Assert.DoesNotContain(Guid.Empty, cloneIds);
    }

    // @BR-f05c-nhan-ban-phase-017: cùng thứ trong lịch tuần mẫu; buổi chưa xếp ngày vẫn chưa xếp
    [Fact]
    public void BR017_Clone_keeps_the_weekly_template()
    {
        var clone = CloneOf(SourceWithSessions());

        Assert.Equal(new int?[] { 0, 1, 4, null }, clone.Sessions.Select(s => s.Weekday));
        Assert.Null(clone.Sessions.Single(s => s.Name == "Upper").Weekday);
    }

    // @BR-f05c-nhan-ban-phase-018: đủ bài theo thứ tự, mỗi bài giữ Sets, Reps, RIR/RPE, nghỉ, ghi chú; bài lặp được chép cả hai
    [Fact]
    public void BR018_Clone_keeps_rows_doses_and_repeated_exercises()
    {
        var source = SourceWithSessions();

        var legs = CloneOf(source).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(source.Sessions.Single(s => s.Name == "Legs").Exercises.Select(RowShape), legs.Exercises.Select(RowShape));
        Assert.Equal(new[] { HackSquatId, LegCurlId, HackSquatId }, legs.Exercises.Select(e => e.ExerciseId));
        Assert.Equal(new PlanDose(3, "6-8", "1-2", 150), legs.Exercises[0].Dose);
        Assert.Equal(("Chân hẹp", new PlanDose(2, "12-15", "2-3", 90), "Back-off"),
            (legs.Exercises[0].Note, legs.Exercises[2].Dose, legs.Exercises[2].Note));
        Assert.All(CloneOf(source).Sessions.Where(s => s.Name != "Legs"), s => Assert.Empty(s.Exercises));
    }

    // @BR-f05c-nhan-ban-phase-019: bản chụp bài (tên, nhóm cơ, dụng cụ, link video) chép nguyên từ nguồn — CloneTo không nhận
    // thư viện nên bài đã sửa/ẩn trong thư viện không ảnh hưởng (OQ-06)
    [Fact]
    public void BR019_Clone_keeps_the_exercise_snapshot_of_the_source()
    {
        var legs = CloneOf(SourceWithSessions()).Sessions.Single(s => s.Name == "Legs");

        Assert.Equal(new[] { HackSquat, LegCurl, HackSquat }, legs.Exercises.Select(e => e.Snapshot));
        Assert.Equal("https://www.youtube.com/watch?v=hack-squat-cu", legs.Exercises[0].Snapshot.VideoUrl);
    }

    // @BR-f05c-nhan-ban-phase-027: sửa bài trong bản A không đổi nguồn và bản B
    [Fact]
    public void BR027_Editing_a_clone_changes_neither_the_source_nor_another_clone()
    {
        var source = SourceWithSessions();
        var cloneA = CloneOf(source);
        var cloneB = CloneOf(source);

        cloneA.ReplaceSessions(KeepWithSets(cloneA, "Hack Squat", 4));

        static int FirstHackSquatSets(Phase p) =>
            p.Sessions.Single(s => s.Name == "Legs").Exercises.First(e => e.Snapshot.Name == "Hack Squat").Dose.Sets;
        Assert.Equal(4, FirstHackSquatSets(cloneA));
        Assert.Equal(3, FirstHackSquatSets(source));
        Assert.Equal(3, FirstHackSquatSets(cloneB));
    }

    // @BR-f05c-nhan-ban-phase-027 @ADR-f05c-nhan-ban-phase-001: bỏ buổi ở nguồn sau khi nhân bản không đổi bản (không dùng chung
    // đối tượng buổi/bài)
    [Fact]
    public void BR027_Editing_the_source_after_cloning_leaves_the_clone_unchanged()
    {
        var source = SourceWithSessions();
        var clone = CloneOf(source);

        source.ReplaceSessions(KeepWithSets(source, "Hack Squat", 5).Where(s => s.Name != "Legs").ToList());

        Assert.DoesNotContain(source.Sessions, s => s.Name == "Legs");
        var legs = clone.Sessions.Single(s => s.Name == "Legs");
        Assert.Equal(3, legs.Exercises.Count);
        Assert.Equal(3, legs.Exercises[0].Dose.Sets);
    }
}
