using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class TrackingEntityTests
{
    private static readonly Guid Student = Guid.NewGuid();
    private static readonly Guid Phase = Guid.NewGuid();
    private static readonly Guid Exercise = Guid.NewGuid();
    private static readonly DateOnly Day = new(2026, 12, 6);
    private static readonly DateTimeOffset At = new(2026, 12, 6, 19, 0, 0, TimeSpan.FromHours(7));

    // @ADR-f08-dashboard-tien-do-001: nhật ký buổi giữ set theo thứ tự ghi; set được thiếu kg hoặc reps (spec §1)
    [Fact]
    public void ADR001_Session_log_keeps_sets_in_order_and_allows_a_missing_kg_or_reps()
    {
        var log = SessionLog.Record(Student, Phase, Day, " Pull ", SessionLogStatus.Draft,
            [
                new SetEntry(Exercise, "Lat pulldown", 20m, 10),
                new SetEntry(Exercise, "Lat pulldown", 26m, null),
                new SetEntry(Exercise, "Lat pulldown", null, 12),
            ], At);

        Assert.Equal("Pull", log.SessionName);
        Assert.Equal(SessionLogStatus.Draft, log.Status);
        Assert.Equal(Day, log.Date);
        Assert.Equal(At, log.CreatedAt);
        Assert.Equal(At, log.UpdatedAt);
        Assert.Equal(new[] { 1, 2, 3 }, log.Sets.Select(s => s.Position));
        Assert.Equal(new decimal?[] { 20m, 26m, null }, log.Sets.Select(s => s.Kg));
        Assert.Equal(new int?[] { 10, null, 12 }, log.Sets.Select(s => s.Reps));
    }

    // @ADR-f08-dashboard-tien-do-001: kg ≥ 0, reps nguyên ≥ 0 (spec §1)
    [Theory]
    [InlineData(-1, 10, "set_log.kg_invalid")]
    [InlineData(20, -1, "set_log.reps_invalid")]
    public void ADR001_Negative_kg_or_reps_is_rejected(int kg, int reps, string code)
    {
        var error = Assert.Throws<DomainException>(() => SessionLog.Record(Student, Phase, Day, "Pull", SessionLogStatus.Completed,
            [new SetEntry(Exercise, "Lat pulldown", kg, reps)], At));

        Assert.Equal(code, error.Code);
    }

    // @ADR-f08-dashboard-tien-do-001: chỉ số check-in nào cũng được trống; sửa lại dời thời điểm thao tác (dùng cho BR-f08-dashboard-tien-do-016)
    [Fact]
    public void ADR001_Check_in_keeps_empty_values_and_a_correction_moves_updated_at()
    {
        var checkIn = CheckIn.Record(Student, Day, new CheckInValues(72.5m, null, null, null, null, null), At);
        var later = At.AddHours(14);

        checkIn.Correct(new CheckInValues(72.3m, 8000, null, null, null, null), later);

        Assert.Equal(72.3m, checkIn.WeightKg);
        Assert.Equal(8000, checkIn.Steps);
        Assert.Null(checkIn.SleepHours);
        Assert.Equal(At, checkIn.CreatedAt);
        Assert.Equal(later, checkIn.UpdatedAt);
    }

    // @ADR-f08-dashboard-tien-do-001: giá trị âm hoặc tuân thủ > 10 → checkin.value_invalid
    [Fact]
    public void ADR001_Negative_value_or_adherence_over_ten_is_rejected()
    {
        Assert.Equal("checkin.value_invalid", Assert.Throws<DomainException>(() =>
            CheckIn.Record(Student, Day, new CheckInValues(null, -1, null, null, null, null), At)).Code);
        Assert.Equal("checkin.value_invalid", Assert.Throws<DomainException>(() =>
            CheckIn.Record(Student, Day, new CheckInValues(null, null, null, null, 11, null), At)).Code);
    }

    // @ADR-f08-dashboard-tien-do-001: review Đã nộp → Đã xem → Đã phản hồi; Cần bổ sung → nộp lại về Đã nộp; tuần ≥ 1
    [Fact]
    public void ADR001_Weekly_review_moves_through_its_states()
    {
        var review = WeeklyReview.SubmitLegacy(Student, Phase, 2, At);
        review.LegacyTransition(WeeklyReviewStatus.Viewed, At);
        review.LegacyTransition(WeeklyReviewStatus.Responded, At.AddHours(1));
        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        Assert.Equal(At.AddHours(1), review.RespondedAt);

        var other = WeeklyReview.SubmitLegacy(Student, Phase, 3, At);
        other.LegacyTransition(WeeklyReviewStatus.NeedsMoreInfo, At.AddHours(1));
        other.LegacyTransition(WeeklyReviewStatus.Submitted, At.AddHours(2));
        Assert.Equal(WeeklyReviewStatus.Submitted, other.Status);
        Assert.Equal(At.AddHours(2), other.SubmittedAt);

        Assert.Equal("review.week_invalid", Assert.Throws<DomainException>(() => WeeklyReview.SubmitLegacy(Student, Phase, 0, At)).Code);
    }

    // @ADR-f08-dashboard-tien-do-002: dời buổi = (phase, ngày gốc, ngày mới); hai ngày phải khác nhau
    [Fact]
    public void ADR002_A_move_links_two_different_days_of_a_phase()
    {
        var move = SessionMove.Create(Phase, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 7));

        Assert.Equal(Phase, move.PhaseId);
        Assert.Equal(new DateOnly(2026, 12, 5), move.FromDate);
        Assert.Equal(new DateOnly(2026, 12, 7), move.ToDate);
        Assert.Equal("session_move.same_day", Assert.Throws<DomainException>(() => SessionMove.Create(Phase, Day, Day)).Code);
    }
}
