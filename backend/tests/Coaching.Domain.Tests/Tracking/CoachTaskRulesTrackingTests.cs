using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>"Hôm nay" thứ Hai 07/12/2026 — hôm qua Chủ nhật 06/12, hôm kia thứ Bảy 05/12.</summary>
public sealed class CoachTaskRulesTrackingTests
{
    private static readonly DateOnly Today = D(12, 7);
    private static readonly IReadOnlyList<(string, int)> MondayOnly = [("Push", 0)];

    private static CoachTask? TaskOf(StudentSnapshot student, CoachTaskKind kind) =>
        CoachTaskRules.Evaluate(student, Today).Tasks.SingleOrDefault(t => t.Kind == kind);

    private static StudentSnapshot WeightTracked(DateOnly start, IEnumerable<DateOnly>? checkIns = null, CoachingStatus coaching = CoachingStatus.Active)
    {
        var running = Running(start);
        return Tracked(running, Fixed(running, CheckInMetric.Weight, MondayOnly, Today), checkIns, coaching: coaching);
    }

    // @BR-f08-dashboard-tien-do-006: không check-in hôm kia và hôm qua (kể cả Chủ nhật nghỉ tập) → "Thiếu check-in 2 ngày"
    [Fact]
    public void BR006_Missing_check_ins_count_yesterday_and_the_day_before_even_on_rest_days()
    {
        Assert.Equal(2, TaskOf(WeightTracked(D(11, 23)), CoachTaskKind.MissingCheckIn)!.Days);
        Assert.Null(TaskOf(WeightTracked(D(11, 23)), CoachTaskKind.MissingLog));
    }

    // @BR-f08-dashboard-tien-do-006: phase bắt đầu hôm qua → chỉ xét hôm qua; bắt đầu hôm nay → không ngày nào để xét
    [Fact]
    public void BR006_Only_days_inside_the_phase_are_checked()
    {
        Assert.Equal(1, TaskOf(WeightTracked(D(12, 6)), CoachTaskKind.MissingCheckIn)!.Days);
        Assert.Null(TaskOf(WeightTracked(D(12, 7)), CoachTaskKind.MissingCheckIn));
    }

    // @BR-f08-dashboard-tien-do-006: có check-in (dù chỉ một chỉ số) là đã check-in; hôm nay không xét
    [Fact]
    public void BR006_Any_check_in_counts_and_today_is_not_checked() =>
        Assert.Null(TaskOf(WeightTracked(D(11, 23), [D(12, 5), D(12, 6)]), CoachTaskKind.MissingCheckIn));

    // @BR-f08-dashboard-tien-do-006: chỉ theo dõi vòng eo / Tạm dừng → không xét thiếu check-in
    [Fact]
    public void BR006_Waist_only_phase_or_paused_student_is_not_checked()
    {
        var running = Running(D(11, 23));

        Assert.Null(TaskOf(Tracked(running, Fixed(running, CheckInMetric.Waist, MondayOnly, Today)), CoachTaskKind.MissingCheckIn));
        Assert.Null(TaskOf(WeightTracked(D(11, 23), coaching: CoachingStatus.Paused), CoachTaskKind.MissingCheckIn));
    }

    // @BR-f08-dashboard-tien-do-029 (qua dashboard): phase đang chạy quá hạn — ngày quá hạn vẫn xét thiếu check-in
    [Fact]
    public void BR006_Overdue_days_of_a_running_phase_are_still_checked()
    {
        var running = Running(D(11, 10)); // kết thúc dự kiến 07/12
        var today = D(12, 10);
        var student = Tracked(running, Fixed(running, CheckInMetric.Weight, MondayOnly, today));

        Assert.Equal(2, CoachTaskRules.Evaluate(student, today).Tasks.Single(t => t.Kind == CoachTaskKind.MissingCheckIn).Days);
    }

    // @BR-f08-dashboard-tien-do-007: buổi dự kiến hôm kia / hôm qua chưa có nhật ký (mọi trạng thái là đã ghi); buổi dời xét theo ngày mới; hôm nay không xét
    [Fact]
    public void BR007_Planned_session_without_any_log_is_missing()
    {
        var running = Running(D(11, 23));
        var sunday = Fixed(running, CheckInMetric.Weight, [("Pull", 6)], Today);
        var saturdayMovedToToday = Fixed(running, CheckInMetric.Weight, [("Lower", 5)], Today, [SessionMove.Create(running.Id, D(12, 5), Today)]);
        var todayOnly = Fixed(running, CheckInMetric.Weight, MondayOnly, Today);
        DateOnly[] checkedIn = [D(12, 5), D(12, 6)];

        Assert.Equal(1, TaskOf(Tracked(running, sunday, checkedIn), CoachTaskKind.MissingLog)!.Sessions);
        Assert.Null(TaskOf(Tracked(running, sunday, checkedIn, logged: [D(12, 6)]), CoachTaskKind.MissingLog));
        Assert.Null(TaskOf(Tracked(running, saturdayMovedToToday, checkedIn), CoachTaskKind.MissingLog));
        Assert.Null(TaskOf(Tracked(running, todayOnly, checkedIn), CoachTaskKind.MissingLog));
    }

    // @BR-f08-dashboard-tien-do-008: nhiều review Đã nộp → một việc, các tuần theo thời điểm nộp (@BR-f09-review-tuan-058); Tạm dừng vẫn có; đã kết thúc
    // coaching thì không
    [Fact]
    public void BR008_Submitted_reviews_make_one_task_with_their_weeks()
    {
        var running = Running(D(11, 23));
        var schedule = Fixed(running, CheckInMetric.None, MondayOnly, Today);

        Assert.Equal(new[] { 2, 3 }, TaskOf(Tracked(running, schedule, reviews: [2, 3]), CoachTaskKind.Review)!.Weeks);
        Assert.NotNull(TaskOf(Tracked(running, schedule, reviews: [2], coaching: CoachingStatus.Paused), CoachTaskKind.Review));
        Assert.Null(TaskOf(Tracked(running, schedule, reviews: [2], coaching: CoachingStatus.Ended), CoachTaskKind.Review));
    }

    // @BR-f08-dashboard-tien-do-010: review chờ xem → thiếu check-in → sắp hết phase → chưa có phase kế tiếp
    [Fact]
    public void BR010_Review_comes_first_then_missing_check_in_then_ending_then_no_next()
    {
        var running = Running(D(11, 14)); // kết thúc 11/12 — còn 4 ngày
        var student = Tracked(running, Fixed(running, CheckInMetric.Weight, MondayOnly, Today), [D(12, 5)], reviews: [3]);

        Assert.Equal(new[] { CoachTaskKind.Review, CoachTaskKind.MissingCheckIn, CoachTaskKind.Ending, CoachTaskKind.NoNext },
            Kinds(CoachTaskRules.Evaluate(student, Today)));
    }

    // @BR-f08-dashboard-tien-do-016: hành động mới nhất của học viên; chưa kích hoạt → lần gửi thông tin đăng nhập; đã kích hoạt chưa làm gì → không có
    [Fact]
    public void BR016_Last_activity_is_the_latest_student_action_or_the_last_credentials_for_a_pending_account()
    {
        var sent = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.FromHours(7));
        var review = new StudentAction(StudentActionKind.ReviewSubmitted, new DateTimeOffset(2026, 11, 23, 7, 30, 0, TimeSpan.FromHours(7)), Week: 2);

        Assert.Equal(new StudentAction(StudentActionKind.CredentialsSent, sent),
            CoachTaskRules.Evaluate(Student(account: AccountStatus.PendingActivation) with { CredentialsSentAt = sent }, Today).LastActivity);
        Assert.Equal(review, CoachTaskRules.Evaluate(Student() with { LastAction = review }, Today).LastActivity);
        Assert.Null(CoachTaskRules.Evaluate(Student(), Today).LastActivity);
    }

    // @BR-f09-review-tuan-057: tuần 2 của hai phase là hai review
    [Fact]
    public void BR057_Same_week_number_in_two_phases_counts_twice()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var student = Student() with { SubmittedReviews = [new PendingReview(p1, 2, Vn(D(11, 9))), new PendingReview(p2, 2, Vn(D(11, 23)))] };

        var task = Assert.Single(CoachTaskRules.Evaluate(student, D(11, 23)).Tasks, t => t.Kind == CoachTaskKind.Review);

        Assert.Equal([2, 2], task.Weeks!);
    }

    // @BR-f09-review-tuan-058: đích là review nộp sớm nhất
    [Fact]
    public void BR058_Target_is_earliest_submitted()
    {
        var phase = Guid.NewGuid();
        var student = Student() with { SubmittedReviews = [new PendingReview(phase, 3, Vn(D(11, 30))), new PendingReview(phase, 2, Vn(D(11, 23)))] };

        var task = Assert.Single(CoachTaskRules.Evaluate(student, D(11, 30)).Tasks, t => t.Kind == CoachTaskKind.Review);

        Assert.Equal(new ReviewRef(phase, 2), task.Review);
        Assert.Equal([2, 3], task.Weeks!);
    }
}
