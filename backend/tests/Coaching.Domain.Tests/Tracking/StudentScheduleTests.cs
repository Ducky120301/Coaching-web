using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.StudentPlanFixtures;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>
/// F11: lịch của học viên — Phase 1 bắt đầu thứ Hai 30/11/2026, 4 tuần (kết thúc dự kiến 27/12), Push thứ Hai, Pull thứ Ba, Legs thứ Năm, Upper thứ Bảy.
/// </summary>
public sealed class StudentScheduleTests
{
    private const int Monday = 0;
    private const int Tuesday = 1;
    private const int Thursday = 3;

    // @ADR-f11-hom-nay-lich-dinh-duong-001: Placements cho biết ngày gốc của buổi dời; Sessions (F08) giữ nguyên kết quả
    [Fact]
    public void ADR001_Placements_keep_the_origin_of_a_moved_session()
    {
        var phase = Running();
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var planned = PlannedSchedule.Of(phase, moves, D(11, 30));

        Assert.Equal(new[]
        {
            new SessionPlacement(D(12, 1), D(12, 1), "Pull"),
            new SessionPlacement(D(12, 2), D(11, 30), "Push"),
            new SessionPlacement(D(12, 3), D(12, 3), "Legs"),
            new SessionPlacement(D(12, 5), D(12, 5), "Upper"),
        }, planned.Placements(D(11, 30), D(12, 6)));
        Assert.Equal(
            planned.Placements(D(11, 30), D(12, 6)).Select(p => new PlannedSession(p.Date, p.Name)),
            planned.Sessions(D(11, 30), D(12, 6)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-005: bản 2 chờ hiệu lực từ thứ Năm 03/12 đổi thứ Ba → "Back", thứ Năm → "Lower"; xem hôm 30/11 → thứ Ba 01/12 vẫn
    // "Pull", thứ Năm 03/12 là "Lower", thứ Ba tuần 2 (08/12) là "Back"
    [Fact]
    public void BR005_Week_follows_the_pending_version_from_its_effective_day()
    {
        var phase = Running();
        Version(phase, D(12, 3), c => Rename(Rename(c, Tuesday, "Back"), Thursday, "Lower"), today: D(11, 30));

        var schedule = StudentSchedule.Of(phase, [], D(11, 30));

        Assert.Equal("Pull", NameOn(schedule, D(12, 1)));
        Assert.Equal("Lower", NameOn(schedule, D(12, 3)));
        Assert.Equal("Back", NameOn(schedule, D(12, 8)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006: Push thứ Hai 30/11 (bản 1, bài "Bench press") dời sang thứ Tư 02/12; bản 2 hiệu lực từ 01/12 đổi bài của Push
    // thành "Chest Press" → thứ Tư 02/12 vẫn là bài của bản 1; Push thứ Hai 07/12 theo bản 2
    [Fact]
    public void BR006_Moved_session_keeps_the_content_of_its_origin_day()
    {
        var phase = Running();
        Version(phase, D(12, 1), c => RenameExercise(c, Monday, "Chest Press"), today: D(11, 30));
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var schedule = StudentSchedule.Of(phase, moves, D(11, 30));

        var moved = Assert.Single(schedule.SessionsOn(D(12, 2)));
        Assert.Equal((D(12, 2), D(11, 30), "Push"), (moved.Date, moved.Origin, moved.Content.Name));
        Assert.Equal("Bench press", Assert.Single(moved.Content.Exercises).Snapshot.Name);
        Assert.Empty(schedule.SessionsOn(D(11, 30)));
        Assert.Equal("Chest Press", Assert.Single(Assert.Single(schedule.SessionsOn(D(12, 7))).Content.Exercises).Snapshot.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006: dời cùng phiên bản → thứ Tư có đúng bài của Push
    [Fact]
    public void BR006_Moved_session_in_the_same_version_keeps_its_exercises()
    {
        var phase = Running();
        var push = phase.ContentOn(D(11, 30)).SessionAt(Monday)!;
        var moves = new[] { SessionMove.Create(phase.Id, D(11, 30), D(12, 2)) };

        var moved = Assert.Single(StudentSchedule.Of(phase, moves, D(11, 30)).SessionsOn(D(12, 2)));

        Assert.Equal(push, moved.Content);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: phase tạm dừng từ 04/12, hôm nay 05/12 (thứ Bảy, Upper) → hôm nay và mọi ngày sau không có buổi, không có buổi
    // kế tiếp; ngày trước khi dừng vẫn có buổi
    [Fact]
    public void BR007_Paused_phase_has_no_session_from_the_pause_day()
    {
        var phase = Running();
        phase.Pause(D(12, 4));

        var schedule = StudentSchedule.Of(phase, [], D(12, 5));

        Assert.Empty(schedule.SessionsOn(D(12, 5)));
        Assert.True(schedule.IsPausedOn(D(12, 5)));
        Assert.True(schedule.IsPausedOn(D(12, 10)));
        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 20)));
        Assert.Null(schedule.Next());
        Assert.Equal("Legs", NameOn(schedule, D(12, 3)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: đã dừng 04/12–08/12 rồi tiếp tục 09/12 → 04/12–08/12 không có buổi
    [Fact]
    public void BR007_Past_pause_days_have_no_session()
    {
        var phase = Running();
        phase.Pause(D(12, 4));
        phase.Resume(D(12, 9));

        var schedule = StudentSchedule.Of(phase, [], D(12, 10));

        Assert.Empty(schedule.Sessions(D(12, 4), D(12, 8)));
        Assert.True(schedule.IsPausedOn(D(12, 6)));
        Assert.False(schedule.IsPausedOn(D(12, 9)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-008: kết thúc dự kiến 27/12, hôm nay thứ Hai 28/12, phase vẫn Đang chạy → hôm nay có Push
    [Fact]
    public void BR008_Overdue_running_phase_still_has_a_session_today()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(12, 28));

        Assert.Equal("Push", NameOn(schedule, D(12, 28)));
        Assert.Equal(D(12, 28), schedule.LastDay);
        Assert.Null(schedule.WeekOf(D(12, 28)));
        Assert.Equal(4, schedule.WeekOf(D(12, 27)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-009: phase kết thúc 20/12, hôm nay thứ Hai 21/12 → không có buổi; trước ngày kết thúc vẫn có
    [Fact]
    public void BR009_Ended_phase_has_no_session_after_the_actual_end()
    {
        var phase = Running();
        phase.End(D(12, 20), "Đạt mục tiêu");

        var schedule = StudentSchedule.Of(phase, [], D(12, 21));

        Assert.Empty(schedule.SessionsOn(D(12, 21)));
        Assert.Equal("Upper", NameOn(schedule, D(12, 19)));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: hôm nay thứ Hai 30/11 → buổi kế tiếp Pull thứ Ba 01/12
    [Fact]
    public void BR010_Next_session_is_the_nearest_after_today()
    {
        var next = StudentSchedule.Of(Running(), [], D(11, 30)).Next();

        Assert.Equal((D(12, 1), "Pull"), (next!.Date, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: Pull dời từ thứ Ba 01/12 sang thứ Tư 02/12 → buổi kế tiếp Pull thứ Tư 02/12
    [Fact]
    public void BR010_Next_session_counts_moved_sessions()
    {
        var phase = Running();
        var moves = new[] { SessionMove.Create(phase.Id, D(12, 1), D(12, 2)) };

        var next = StudentSchedule.Of(phase, moves, D(11, 30)).Next();

        Assert.Equal((D(12, 2), D(12, 1), "Pull"), (next!.Date, next.Origin, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010: phase kết thúc hôm nay 20/12 → không có buổi kế tiếp
    [Fact]
    public void BR010_No_next_session_when_the_phase_ended_today()
    {
        var phase = Running();
        phase.End(D(12, 20), "Đạt mục tiêu");

        Assert.Null(StudentSchedule.Of(phase, [], D(12, 20)).Next());
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010 @BR-f11-hom-nay-lich-dinh-duong-008: kết thúc dự kiến 27/12, hôm nay thứ Hai 28/12, phase vẫn Đang chạy → buổi
    // kế tiếp theo lịch tuần là Pull thứ Ba 29/12 (phase chưa được coach kết thúc nên vẫn có buổi)
    [Fact]
    public void BR010_Overdue_running_phase_next_session_follows_the_weekly_template()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(12, 28));

        var next = schedule.Next();

        Assert.Equal((D(12, 29), D(12, 29), "Pull"), (next!.Date, next.Origin, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-010 @BR-f11-hom-nay-lich-dinh-duong-008: hôm nay thứ Bảy 26/12 (Upper), Chủ nhật 27/12 là ngày kết thúc dự kiến
    // không có buổi → buổi kế tiếp là Push thứ Hai 28/12 (phase vẫn Đang chạy)
    [Fact]
    public void BR010_Next_session_after_the_planned_end_of_a_running_phase()
    {
        var next = StudentSchedule.Of(Running(), [], D(12, 26)).Next();

        Assert.Equal((D(12, 28), "Push"), (next!.Date, next.Content.Name));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-008: các ngày sau hôm nay của phase quá hạn có buổi theo lịch tuần (dải 7 ngày của trang Hôm nay)
    [Fact]
    public void BR008_Overdue_running_phase_expects_template_sessions_after_today()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(12, 28));

        Assert.Equal("Pull", Assert.Single(schedule.ExpectedSessionsOn(D(12, 29))).Content.Name);
        Assert.Equal("Legs", Assert.Single(schedule.ExpectedSessionsOn(D(12, 31))).Content.Name);
        Assert.Empty(schedule.ExpectedSessionsOn(D(12, 30)));
        Assert.Empty(schedule.SessionsOn(D(12, 29))); // lịch tuần / dời buổi vẫn dừng ở LastDay
    }

    // @BR-f11-hom-nay-lich-dinh-duong-009: phase Đã kết thúc không có buổi dự kiến sau ngày kết thúc thực tế
    [Fact]
    public void BR009_Ended_phase_expects_no_session_after_the_actual_end()
    {
        var phase = Running();
        phase.End(D(12, 20), "Đạt mục tiêu");

        Assert.Empty(StudentSchedule.Of(phase, [], D(12, 20)).ExpectedSessionsOn(D(12, 21)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: chỉ phase có nội dung cho học viên (Đang chạy, Tạm dừng, Đã kết thúc) mới có lịch
    [Fact]
    public void ADR001_Scheduled_phase_has_no_student_schedule()
    {
        var phase = PhaseFixtures.Publishable(D(12, 28), name: "Phase 2");
        phase.Publish(D(11, 30), programHasRunning: false, startToday: false);

        Assert.Throws<InvalidOperationException>(() => StudentSchedule.Of(phase, [], D(11, 30)));
    }

    // @ADR-f11-hom-nay-lich-dinh-duong-001: tuần theo PhaseTimeline (tuần 1 = 30/11–06/12)
    [Fact]
    public void ADR001_Weeks_follow_the_phase_timeline()
    {
        var schedule = StudentSchedule.Of(Running(), [], D(11, 30));

        Assert.Equal(new PhaseWeek(1, D(11, 30), D(12, 6)), schedule.Week(1));
        Assert.Equal(1, schedule.WeekOf(D(12, 6)));
        Assert.Equal(2, schedule.WeekOf(D(12, 7)));
    }

    // @BR-f14-chinh-hanh-vi-nho-004: chưa quá hạn, buổi kế tiếp ≤ ngày kết thúc dự kiến → N tuần
    [Fact]
    public void BR004_Not_overdue_shows_planned_weeks() =>
        Assert.Equal(4, StudentSchedule.Of(Running(), [], D(12, 16)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: hôm nay 26/12 (Upper), buổi kế tiếp Push 28/12 thuộc tuần 5
    [Fact]
    public void BR004_Next_session_after_planned_end_opens_week_5() =>
        Assert.Equal(5, StudentSchedule.Of(Running(), [], D(12, 26)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: quá hạn, hôm nay 28/12 tuần 5; buổi kế tiếp Pull 29/12 cũng tuần 5
    [Fact]
    public void BR004_Overdue_running_phase_shows_the_week_of_today() =>
        Assert.Equal(5, StudentSchedule.Of(Running(), [], D(12, 28)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: Chủ nhật 03/01 (cuối tuần 5), buổi kế tiếp Push 04/01 → tuần 6
    [Fact]
    public void BR004_Overdue_next_session_in_the_following_week_opens_it() =>
        Assert.Equal(6, StudentSchedule.Of(Running(), [], D(1, 3, 2027)).VisibleWeeks);

    // @BR-f14-chinh-hanh-vi-nho-004: Đã kết thúc 29/12 (sau dự kiến) → tuần chứa ngày kết thúc
    [Fact]
    public void BR004_Ended_after_planned_end_shows_the_week_of_the_actual_end()
    {
        var phase = Running();
        phase.End(D(12, 29), "Đạt mục tiêu");
        Assert.Equal(5, StudentSchedule.Of(phase, [], D(12, 30)).VisibleWeeks);
    }

    // @BR-f14-chinh-hanh-vi-nho-004: Đã kết thúc sớm → vẫn N tuần
    [Fact]
    public void BR004_Ended_early_keeps_planned_weeks()
    {
        var phase = Running();
        phase.End(D(12, 10), "Đạt mục tiêu");
        Assert.Equal(4, StudentSchedule.Of(phase, [], D(12, 11)).VisibleWeeks);
    }

    // @BR-f14-chinh-hanh-vi-nho-004: Tạm dừng từ 29/12 (đang quá hạn) → tuần chứa 28/12
    [Fact]
    public void BR004_Paused_shows_the_week_before_the_pause()
    {
        var phase = Running();
        phase.Pause(D(12, 29));
        Assert.Equal(5, StudentSchedule.Of(phase, [], D(12, 31)).VisibleWeeks);
    }
}
