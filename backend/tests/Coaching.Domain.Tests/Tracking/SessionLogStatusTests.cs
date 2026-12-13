using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogStatusTests
{
    private static readonly DateTimeOffset T = At(D(11, 23), 9);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f12-nhat-ky-checkin-015
    [Theory]
    [InlineData("0", ActualRir.Zero)]
    [InlineData("1", ActualRir.One)]
    [InlineData("3", ActualRir.Three)]
    [InlineData("4+", ActualRir.FourPlus)]
    public void BR015_ActualRirPerExercise(string text, ActualRir expected)
    {
        var log = Started();
        log.SetActualRir(1, ActualRirText.Parse(text), T);
        Assert.Equal(expected, log.ExerciseAt(1).ActualRir);
        Assert.Null(log.ExerciseAt(2).ActualRir);
        Assert.Equal(text, ActualRirText.Format(log.ExerciseAt(1).ActualRir));
    }

    // @BR-f12-nhat-ky-checkin-015: giá trị ngoài 0/1/2/3/4+ (chỉ gửi được bằng request tự soạn — contract test của Domain)
    [Theory]
    [InlineData("5")]
    [InlineData("-1")]
    [InlineData("4")]
    public void BR015_InvalidRir_Rejected(string text) =>
        Assert.Equal("exercise_log.rir_invalid", Rejected(() => ActualRirText.Parse(text)));

    // @BR-f12-nhat-ky-checkin-015
    [Fact]
    public void BR015_EmptyRir_Allowed()
    {
        var log = Started();
        log.SetActualRir(1, ActualRirText.Parse(null), T);
        log.SetActualRir(1, ActualRirText.Parse(" "), T);
        Assert.Null(log.ExerciseAt(1).ActualRir);
    }

    // @BR-f12-nhat-ky-checkin-016
    [Fact]
    public void BR016_NotePerExercise_OptionalAndCapped()
    {
        var log = Started();
        log.SetNote(1, "  vai hơi đau ", T);
        Assert.Equal("vai hơi đau", log.ExerciseAt(1).Note);
        Assert.All(log.Exercises.Where(e => e.Slot != 1), e => Assert.Null(e.Note));
        log.SetNote(1, "", T);
        Assert.Null(log.ExerciseAt(1).Note);
        Assert.Equal("exercise_log.note_too_long", Rejected(() => log.SetNote(1, new string('a', 501), T)));
    }

    // @BR-f12-nhat-ky-checkin-017
    [Fact]
    public void BR017_LogHasExactlyOneStatus()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        Assert.Equal(SessionLogStatus.Completed, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-019
    [Fact]
    public void BR019_CompleteNeedsAtLeastOneSet_PartialAllowed()
    {
        var empty = Started();
        Assert.Equal("session_log.no_sets", Rejected(() => empty.Complete(T)));
        Assert.Equal(SessionLogStatus.Draft, empty.Status);

        var partial = Started();
        partial.RecordSet(1, 1, 26m, 10, T);
        partial.RecordSet(2, 1, 40m, 12, T);
        partial.RecordSet(3, 1, 7.5m, 15, T);
        partial.Complete(T);
        Assert.Equal(SessionLogStatus.Completed, partial.Status);
    }

    // @BR-f12-nhat-ky-checkin-020
    [Fact]
    public void BR020_Skip_ClearsSetsAndRir_KeepsNotes()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.RecordSet(1, 2, 26m, 9, T);
        log.SetActualRir(1, ActualRir.One, T);
        log.SetNote(1, "đau gối", T);

        log.Skip(T);

        Assert.Equal(SessionLogStatus.Skipped, log.Status);
        Assert.Empty(log.Sets);
        Assert.Null(log.ExerciseAt(1).ActualRir);
        Assert.Equal("đau gối", log.ExerciseAt(1).Note);
    }

    // @BR-f12-nhat-ky-checkin-021
    [Fact]
    public void BR021_RecordSetOnSkipped_BackToDraft()
    {
        var log = Started();
        log.Skip(T);
        log.RecordSet(1, 1, 26m, 10, T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-022
    [Fact]
    public void BR022_ChangeSetsOfCompleted_StaysCompletedWhileSetsRemain()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.RecordSet(1, 2, 26m, 9, T);
        log.Complete(T);

        log.RecordSet(1, 1, 28m, 10, T);
        log.RecordSet(2, 1, 40m, 12, T);
        log.RemoveSet(1, 2, T);

        Assert.Equal(SessionLogStatus.Completed, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-023
    [Fact]
    public void BR023_CompletedWithoutSets_BackToDraft()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        log.RemoveSet(1, 1, T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-024
    [Fact]
    public void BR024_ReopenFromCompletedOrSkipped_KeepsSets()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 10, T);
        log.Complete(T);
        log.Reopen(T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Single(log.Sets);

        log.Skip(T);
        log.Reopen(T);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
    }

    // @BR-f12-nhat-ky-checkin-027
    [Fact]
    public void BR027_Progress_ExercisesWithSetsOverPlanned()
    {
        var log = Started();
        Assert.Equal((0, 5), log.Progress);
        log.RecordSet(1, 1, 26m, 9, T);
        log.RecordSet(1, 2, 26m, 8, T);
        log.RecordSet(2, 1, 40m, 12, T);
        log.RecordSet(3, 1, 7.5m, 15, T);
        Assert.Equal((3, 5), log.Progress);
    }
}
