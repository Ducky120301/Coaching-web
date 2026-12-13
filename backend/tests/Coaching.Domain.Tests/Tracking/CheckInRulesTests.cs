using Coaching.Domain.Common;
using CoachingStatus = Coaching.Domain.Students.CoachingStatus;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrainingLogFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class CheckInRulesTests
{
    private static CheckInValues V(decimal? weight = null, int? steps = null, decimal? sleep = null, byte? training = null, byte? diet = null,
        decimal? waist = null, string? note = null) => new(weight, steps, sleep, training, diet, waist, note);

    private static string Rejected(CheckInValues values) =>
        Assert.Throws<DomainException>(() => CheckIn.Record(Student, D(11, 23), values, At(D(11, 23)))).Code;

    // @BR-f12-nhat-ky-checkin-030
    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(10)]
    public void BR030_AdherenceOneToTen_Saved(byte score)
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(training: score, diet: score), At(D(11, 23)));
        Assert.Equal((score, score), (checkIn.TrainingAdherence!.Value, checkIn.DietAdherence!.Value));
    }

    // @BR-f12-nhat-ky-checkin-030
    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void BR030_AdherenceOutside_Rejected(byte score)
    {
        Assert.Equal("checkin.value_invalid", Rejected(V(training: score)));
        Assert.Equal("checkin.value_invalid", Rejected(V(diet: score)));
    }

    // @BR-f12-nhat-ky-checkin-031
    [Theory]
    [InlineData("72.2", true)]
    [InlineData("20", true)]
    [InlineData("300", true)]
    [InlineData("0", false)]
    [InlineData("19.99", false)]
    [InlineData("301", false)]
    [InlineData("72.255", false)]
    public void BR031_WeightRange(string kg, bool ok) => Check(V(weight: Dec(kg)), ok);

    // @BR-f12-nhat-ky-checkin-032
    [Theory]
    [InlineData("7.5", true)]
    [InlineData("0", true)]
    [InlineData("24", true)]
    [InlineData("25", false)]
    public void BR032_SleepRange(string hours, bool ok) => Check(V(sleep: Dec(hours)), ok);

    // @BR-f12-nhat-ky-checkin-033
    [Theory]
    [InlineData(4210, true)]
    [InlineData(0, true)]
    [InlineData(100_000, true)]
    [InlineData(100_001, false)]
    [InlineData(-1, false)]
    public void BR033_StepsRange(int steps, bool ok) => Check(V(steps: steps), ok);

    // @BR-f12-nhat-ky-checkin-034
    [Theory]
    [InlineData("78.5", true)]
    [InlineData("10", false)]
    [InlineData("301", false)]
    public void BR034_WaistRange(string cm, bool ok) => Check(V(waist: Dec(cm)), ok);

    // @BR-f12-nhat-ky-checkin-035
    [Fact]
    public void BR035_AtLeastOneMetric_NoteAloneRejected()
    {
        Assert.Equal("checkin.empty", Rejected(V()));
        Assert.Equal("checkin.empty", Rejected(V(note: "ăn ngoài")));
        var checkIn = CheckIn.Record(Student, D(11, 23), V(diet: 8), At(D(11, 23)));
        Assert.Null(checkIn.WeightKg);
    }

    [Fact]
    public void Note_TrimmedAndCapped()
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(weight: 72.2m, note: "  ngủ không sâu "), At(D(11, 23)));
        Assert.Equal("ngủ không sâu", checkIn.Note);
        Assert.Equal("checkin.note_too_long", Rejected(V(weight: 72.2m, note: new string('a', 1001))));
    }

    // @BR-f12-nhat-ky-checkin-029 (Task 9 qua API): Correct thay toàn bộ — chỉ số bỏ trống thành chưa nhập
    [Fact]
    public void Correct_ReplacesAllValues()
    {
        var checkIn = CheckIn.Record(Student, D(11, 23), V(weight: 72.2m, sleep: 7m), At(D(11, 23)));
        checkIn.Correct(V(weight: 72.2m), At(D(11, 23), 21));
        Assert.Null(checkIn.SleepHours);
    }

    // @BR-f12-nhat-ky-checkin-028
    [Fact]
    public void BR028_FutureDay_Rejected_TodayAllowed()
    {
        TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Active);
        TrainingLogPolicy.CheckCheckIn(D(11, 20), D(11, 23), CoachingStatus.Active);
        Assert.Equal(TrainingLogCodes.FutureDay,
            Assert.Throws<DomainException>(() => TrainingLogPolicy.CheckCheckIn(D(11, 25), D(11, 23), CoachingStatus.Active)).Code);
    }

    // @BR-f12-nhat-ky-checkin-006
    [Fact]
    public void BR006_CoachingEnded_CannotCheckIn_PausedCan()
    {
        TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Paused);
        Assert.Equal(TrainingLogCodes.CoachingEnded,
            Assert.Throws<DomainException>(() => TrainingLogPolicy.CheckCheckIn(D(11, 23), D(11, 23), CoachingStatus.Ended)).Code);
    }

    private static decimal Dec(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static void Check(CheckInValues values, bool ok)
    {
        if (ok)
            Assert.NotNull(CheckIn.Record(Student, D(11, 23), values, At(D(11, 23))));
        else
            Assert.Equal("checkin.value_invalid", Rejected(values));
    }
}
