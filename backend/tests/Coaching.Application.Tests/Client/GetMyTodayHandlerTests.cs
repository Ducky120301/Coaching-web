using Coaching.Application.Client;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Tests.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Client;

/// <summary>F11 Task 4 — GET /api/client/me/today (@ADR-f11-hom-nay-lich-dinh-duong-007): phase hiện tại, buổi hôm nay, dải tuần, buổi kế tiếp.</summary>
public sealed class GetMyTodayHandlerTests
{
    private readonly ClientFixture _f = new();

    private static DateOnly D(int month, int day) => ClientFixture.D(month, day);

    private Task<Result<MyTodayDto>> TodayAsync(DateOnly today, bool anonymous = false) =>
        new GetMyTodayHandler(_f.Reader(today, anonymous), new FakeCheckInRepository(), new FakeSessionLogRepository()).HandleAsync();

    // @ADR-f11-hom-nay-lich-dinh-duong-007 @BR-f11-hom-nay-lich-dinh-duong-004 @BR-f11-hom-nay-lich-dinh-duong-010: phase Đang chạy → tên, tuần, buổi hôm nay,
    // dải 7 ngày của tuần, buổi kế tiếp (thứ Hai tuần sau — phase chỉ có buổi Push thứ Hai); lời chào bằng tên gọi
    [Fact]
    public async Task ADR007_Running_phase_shows_today_week_and_next_session()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));

        var result = await TodayAsync(D(11, 30));

        Assert.True(result.IsSuccess, result.Error?.Code);
        var today = result.Value;
        Assert.Equal(("Quân", "Phase 1", "Running", (int?)1), (today.GreetingName, today.Phase!.Name, today.Phase.Status, today.Phase.WeekNumber));
        Assert.Equal(("Push", D(11, 30), D(11, 30)), (today.Session!.Name, today.Session.Date, today.Session.Origin));
        Assert.Equal("Bench press", Assert.Single(today.Session.Exercises).Name);
        Assert.Equal(7, today.Week!.Days.Count);
        Assert.Equal((D(11, 30), true, "Push"), (today.Week.Days[0].Date, today.Week.Days[0].IsToday, today.Week.Days[0].SessionName));
        Assert.Equal(new MyNextSessionDto("Push", D(12, 7)), today.NextSession);
        Assert.Null(today.Upcoming);
        Assert.Null(today.Menu); // phase chưa có thực đơn
    }

    // @BR-f11-hom-nay-lich-dinh-duong-008 @BR-f11-hom-nay-lich-dinh-duong-010: phase 1 tuần bắt đầu thứ Năm 03/12 (Push thứ Hai) kết thúc dự kiến 09/12,
    // hôm nay thứ Năm 10/12 vẫn Đang chạy → dải tuần quá hạn 10/12–16/12 có Push thứ Hai 14/12 theo lịch tuần, buổi kế tiếp là Push 14/12
    [Fact]
    public async Task BR008_Overdue_running_phase_strip_and_next_session_follow_the_weekly_template()
    {
        _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(12, 3), weeks: 1));

        var today = (await TodayAsync(D(12, 10))).Value;

        Assert.Equal((D(12, 10), D(12, 16)), (today.Week!.Start, today.Week.End));
        Assert.Equal(new[] { null, null, null, null, "Push", null, null }, today.Week.Days.Select(d => d.SessionName));
        Assert.Equal(new MyNextSessionDto("Push", D(12, 14)), today.NextSession);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007: phase Tạm dừng từ 04/12 → hôm nay 07/12 không có buổi, không có buổi kế tiếp, biết ngày tạm dừng
    [Fact]
    public async Task ADR007_Paused_phase_has_no_session_today()
    {
        var phase = _f.Add(LifecyclePhases.Running(_f.Program, "Phase 1", D(11, 30)));
        phase.Pause(D(12, 4));

        var today = (await TodayAsync(D(12, 7))).Value;

        Assert.Equal(("Paused", (DateOnly?)D(12, 4)), (today.Phase!.Status, today.Phase.PausedSince));
        Assert.Null(today.Session);
        Assert.Null(today.NextSession);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002 @ADR-f11-hom-nay-lich-dinh-duong-007: phase Đã lên lịch chỉ lộ tên + ngày hẹn, không nội dung
    [Fact]
    public async Task ADR007_Scheduled_phase_only_shows_name_and_start()
    {
        _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 3", D(12, 8)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Null(today.Phase);
        Assert.Null(today.Session);
        Assert.Null(today.Week);
        Assert.Equal(new MyUpcomingDto("Phase 3", D(12, 8), false), today.Upcoming);
    }

    // @ADR-f06a-phat-hanh-vong-doi-005 (dùng lại): phase Đã lên lịch tới hẹn, không có phase sống → tự chạy khi học viên đọc
    [Fact]
    public async Task ADR007_Due_scheduled_phase_starts_when_read()
    {
        _f.Add(LifecyclePhases.Scheduled(_f.Program, "Phase 1", D(11, 30)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Equal(("Phase 1", "Running"), (today.Phase!.Name, today.Phase.Status));
        Assert.Equal("Push", today.Session!.Name);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-003 @BR-f11-hom-nay-lich-dinh-duong-004: chỉ có phase Nháp → không có phase hiện tại, không lộ phase Nháp
    [Fact]
    public async Task ADR007_Draft_phase_is_invisible()
    {
        _f.Add(LifecyclePhases.Draft(_f.Program, "Phase 1", D(12, 8)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Equal(((MyPhaseDto?)null, (MyUpcomingDto?)null), (today.Phase, today.Upcoming));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: phase của học viên khác (cùng coach) không bao giờ là phase của học viên đang đăng nhập
    [Fact]
    public async Task NFR001_Other_students_phases_are_not_visible()
    {
        var other = PlanFakes.Student(_f.CoachId, "Hoàng Minh Đức");
        _f.Students.Students.Add(other);
        _f.Add(LifecyclePhases.Running(Program.Create(_f.CoachId, other.Id), "Phase 1", D(11, 30)));

        var today = (await TodayAsync(D(11, 30))).Value;

        Assert.Null(today.Phase);
        Assert.Null(today.Session);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: không có học viên trong token → 401 auth.unauthenticated
    [Fact]
    public async Task NFR001_Anonymous_request_is_unauthorized()
    {
        var result = await TodayAsync(D(11, 30), anonymous: true);

        Assert.Equal(("auth.unauthenticated", ErrorKind.Unauthorized), (result.Error!.Code, result.Error.Kind));
    }
}
