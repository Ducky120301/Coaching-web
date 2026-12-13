using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogStartTests
{
    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-007 @ADR-f12-nhat-ky-checkin-001
    [Fact]
    public void BR007_Start_SnapshotsPlannedTargetsOfSession()
    {
        var log = Started();

        Assert.Equal(5, log.Exercises.Count);
        var first = log.ExerciseAt(1);
        Assert.Equal((Incline, "Incline dumbbell press", 3, "8-10", "1-2", 120), (first.ExerciseId, first.ExerciseName, first.PlannedSets,
            first.PlannedReps, first.PlannedRir, first.RestSeconds));
        Assert.Equal("giữ ngực mở, dừng 1 giây ở điểm co", log.ExerciseAt(4).CoachNote);
        Assert.Equal(D(11, 23), log.OriginDate);
        Assert.True(log.HasSnapshot);
    }

    // @BR-f12-nhat-ky-checkin-007: bản chụp độc lập với nội dung đưa vào (phiên bản sau không đổi nhật ký đã có)
    [Fact]
    public void BR007_SnapshotDoesNotFollowLaterContent()
    {
        var live = Push().Exercises.ToList();
        var content = Push() with { Exercises = live };
        var log = Started(content: content);

        live.RemoveAt(3);
        live[0] = live[0] with { Dose = new PlanDose(9, "1-2", "3-4", 15), Note = "đổi sau" };

        Assert.Equal(5, log.Exercises.Count);
        Assert.Contains(log.Exercises, e => e.ExerciseName == "Pec deck");
        var first = log.ExerciseAt(1);
        Assert.Equal((3, "8-10", "1-2", 120), (first.PlannedSets, first.PlannedReps, first.PlannedRir, first.RestSeconds));
    }

    // @BR-f12-nhat-ky-checkin-018
    [Fact]
    public void BR018_FirstSet_LogIsDraft()
    {
        var log = Started();

        log.RecordSet(1, 1, 26m, 10, At(D(11, 23), 9));

        Assert.Equal(SessionLogStatus.Draft, log.Status);
        var set = Assert.Single(log.SetsOf(log.ExerciseAt(1)));
        Assert.Equal((1, 26m, 10), (set.SetNumber, set.Kg, set.Reps));
        Assert.Equal(Incline, set.ExerciseId);
        Assert.Equal(At(D(11, 23), 9), log.UpdatedAt);
    }

    // @BR-f12-nhat-ky-checkin-008
    [Theory]
    [InlineData("26")]
    [InlineData("22.5")]
    [InlineData("0")]
    [InlineData("500")]
    public void BR008_ValidKg_Saved(string kg)
    {
        var log = Started();
        log.RecordSet(1, 1, decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture), 10, At(D(11, 23)));
        Assert.Single(log.Sets);
    }

    // @BR-f12-nhat-ky-checkin-008
    [Theory]
    [InlineData("-5")]
    [InlineData("501")]
    [InlineData("22.555")]
    public void BR008_InvalidKg_Rejected(string kg)
    {
        var log = Started();
        Assert.Equal("set_log.kg_invalid",
            Rejected(() => log.RecordSet(1, 1, decimal.Parse(kg, System.Globalization.CultureInfo.InvariantCulture), 10, At(D(11, 23)))));
        Assert.Empty(log.Sets);
    }

    // @BR-f12-nhat-ky-checkin-009
    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void BR009_InvalidReps_Rejected(int reps)
    {
        var log = Started();
        Assert.Equal("set_log.reps_invalid", Rejected(() => log.RecordSet(1, 1, 26m, reps, At(D(11, 23)))));
    }

    // @BR-f12-nhat-ky-checkin-009
    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void BR009_RepsBoundaries_Saved(int reps)
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, reps, At(D(11, 23)));
        Assert.Equal(reps, Assert.Single(log.Sets).Reps);
    }

    // @BR-f12-nhat-ky-checkin-010
    [Fact]
    public void BR010_NoKg_SavedForBodyweight_NoReps_Rejected()
    {
        var log = Started();
        log.RecordSet(1, 1, null, 15, At(D(11, 23)));
        Assert.Null(Assert.Single(log.Sets).Kg);
        Assert.Equal("set_log.reps_required", Rejected(() => log.RecordSet(1, 2, 26m, null, At(D(11, 23)))));
    }

    // @BR-f12-nhat-ky-checkin-011 (Task 7 kiểm qua API) — cùng khoá set thì sửa tại chỗ, không thêm dòng
    [Fact]
    public void RecordSameSetTwice_UpdatesInPlace()
    {
        var log = Started();
        log.RecordSet(1, 3, 26m, 9, At(D(11, 23)));
        var first = log.Sets.Single();

        log.RecordSet(1, 3, 26m, 8, At(D(11, 23), 9));

        Assert.Same(first, log.Sets.Single());
        Assert.Equal(8, first.Reps);
    }

    // @BR-f12-nhat-ky-checkin-012
    [Fact]
    public void BR012_UpToTenSetsPerExercise_EleventhRejected()
    {
        var log = Started();
        for (var n = 1; n <= SessionLog.MaxSetsPerExercise; n++)
            log.RecordSet(1, n, 20m, 8, At(D(11, 23)));

        Assert.Equal(10, log.SetsOf(log.ExerciseAt(1)).Count);
        Assert.Equal("set_log.too_many", Rejected(() => log.RecordSet(1, 11, 20m, 8, At(D(11, 23)))));
        Assert.Equal(10, log.Sets.Count);
    }

    // @BR-f12-nhat-ky-checkin-013
    [Fact]
    public void BR013_RemoveSet_GoneFromLogAndVolume()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 3, 26m, 8, At(D(11, 23)));

        log.RemoveSet(1, 2, At(D(11, 23), 9));

        Assert.Equal([1, 3], log.SetsOf(log.ExerciseAt(1)).Select(s => s.SetNumber!.Value));
        Assert.Equal(468m, ProgressMath.Volume(log.Sets));
    }

    // @BR-f12-nhat-ky-checkin-014
    [Fact]
    public void BR014_SlotOutsideSnapshot_Rejected()
    {
        var log = Started();
        Assert.Equal("training_log.exercise_not_found", Rejected(() => log.RecordSet(6, 1, 80m, 5, At(D(11, 23)))));
        log.RecordSet(4, 1, 55m, 15, At(D(11, 23)));
        Assert.Equal(PecDeck, Assert.Single(log.Sets).ExerciseId);
    }

    [Fact]
    public void SetPosition_OrdersBySlotThenSetNumber()
    {
        var log = Started();
        log.RecordSet(2, 1, 40m, 12, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 1, 26m, 10, At(D(11, 23)));

        Assert.Equal([(1, 1), (1, 2), (2, 1)], log.Sets.Select(s => ((s.Position - 1) / 10 + 1, s.SetNumber!.Value)));
    }
}
