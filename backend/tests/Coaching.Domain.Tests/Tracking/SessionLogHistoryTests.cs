using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class SessionLogHistoryTests
{
    // @BR-f12-nhat-ky-checkin-025
    [Fact]
    public void BR025_Previous_LatestEarlierDayWithSetsOfSameExercise()
    {
        PastSet[] sets =
        [
            new(PecDeck, D(11, 16), 31, 55m, 14),
            new(PecDeck, D(11, 16), 32, 55m, 13),
            new(PecDeck, D(11, 9), 31, 50m, 15),
            new(Incline, D(11, 23), 1, 26m, 10),
        ];

        var previous = SessionLogHistory.Previous(PecDeck, D(11, 30), sets)!;

        Assert.Equal(D(11, 16), previous.Date);
        Assert.Equal([(55m, 14), (55m, 13)], previous.Sets.Select(s => (s.Kg!.Value, s.Reps!.Value)));
    }

    // @BR-f12-nhat-ky-checkin-025: không lấy ngày sau ngày đang ghi; chưa từng ghi → null
    [Fact]
    public void BR025_NoEarlierSets_NoPrevious()
    {
        PastSet[] sets = [new(Incline, D(11, 30), 1, 28m, 10)];
        Assert.Null(SessionLogHistory.Previous(Incline, D(11, 23), sets));
        Assert.Null(SessionLogHistory.Previous(PecDeck, D(11, 23), sets));
    }

    // @BR-f12-nhat-ky-checkin-026
    [Fact]
    public void BR026_Volume_SumKgTimesReps_SetsWithoutKgIgnored()
    {
        var log = Started();
        log.RecordSet(1, 1, 26m, 9, At(D(11, 23)));
        log.RecordSet(1, 2, 26m, 8, At(D(11, 23)));
        log.RecordSet(1, 3, 26m, 8, At(D(11, 23)));
        log.RecordSet(2, 1, null, 15, At(D(11, 23)));

        Assert.Equal(650m, SessionLogHistory.Volume(log, log.ExerciseAt(1)));
        Assert.Equal(0m, SessionLogHistory.Volume(log, log.ExerciseAt(2)));
    }
}
