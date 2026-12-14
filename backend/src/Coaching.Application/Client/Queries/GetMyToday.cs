using Coaching.Application.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-007: GET /api/client/me/today — phase hiện tại (StudentPhases), phase sắp tới, dải tuần, buổi hôm nay, chỉ tiêu hôm nay
/// (chỉ phase Đang chạy), tóm tắt thực đơn, buổi kế tiếp; @ADR-f12-nhat-ky-checkin-007 thêm việc còn thiếu + bước chân, nạp nhật ký / check-in bằng một truy vấn mỗi loại. Không có tham số → validator rỗng.
/// </summary>
public sealed class GetMyTodayHandler(StudentPlanReader reader, ICheckInRepository checkIns, ISessionLogRepository sessionLogs)
{
    public async Task<Result<MyTodayDto>> HandleAsync(CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var today = context.Today;
        var greeting = MyPlanViews.GreetingName(context.Student.FullName);

        // @BR-f11-hom-nay-lich-dinh-duong-002: phase Đã lên lịch (là phase hiện tại hoặc phase sau phase hiện tại) chỉ lộ tên + ngày hẹn
        var current = context.Current;
        var upcoming = current?.Status == PhaseStatus.Scheduled ? current : context.Upcoming;
        var upcomingDto = upcoming is null
            ? null
            : new MyUpcomingDto(upcoming.Name, upcoming.StartDate, StudentPhases.WaitsForCurrent(upcoming, current, today));

        // @BR-f12-nhat-ky-checkin-041 @BR-f12-nhat-ky-checkin-042: check-in hôm nay (không phụ thuộc phase) — một truy vấn
        var todayCheckIn = (await checkIns.ListAsync(context.Student.Id, today, today, ct)).FirstOrDefault();
        var todaySteps = todayCheckIn?.Steps ?? 0;

        if (await reader.LoadCurrentAsync(context, ct) is not { } view)
            return new MyTodayDto(today, greeting, null, upcomingDto, null, null, null, null, null,
                new MyTodosDto(null, todayCheckIn is null), new MyStepsDto(todaySteps, null, null, null));

        var schedule = view.Schedule;
        var phase = view.Phase;
        var content = MyPlanViews.ContentShown(schedule);
        // @BR-f11-hom-nay-lich-dinh-duong-005: buổi hôm nay theo phiên bản hiệu lực hôm nay (StudentSchedule); @BR-f11-hom-nay-lich-dinh-duong-007 ngày dừng
        // không có buổi; @BR-f11-hom-nay-lich-dinh-duong-008 phase quá hạn vẫn có buổi; @BR-f11-hom-nay-lich-dinh-duong-009 sau kết thúc không có buổi
        var session = schedule.SessionsOn(today).FirstOrDefault();

        // @BR-f12-nhat-ky-checkin-040: nhật ký buổi hôm nay khi Chưa ghi hoặc Lưu dở, kèm tiến độ ghi
        MyLogTodoDto? logTodo = null;
        if (session is not null)
        {
            var log = view.LogStatuses.ContainsKey(today) ? await sessionLogs.GetAsync(context.Student.Id, today, ct) : null;
            if (log is null)
                logTodo = new MyLogTodoDto(session.Content.Name, today, "NotStarted", 0, session.Content.Exercises.Count);
            else if (log.Status == SessionLogStatus.Draft)
                logTodo = new MyLogTodoDto(log.SessionName, today, "Draft", log.Progress.Logged, log.Progress.Total);
        }

        // @BR-f12-nhat-ky-checkin-042: số bước so với chỉ tiêu tối thiểu (chỉ phase Đang chạy có chỉ tiêu — như Targets của F11)
        var min = phase.Status == PhaseStatus.Running ? content.Targets.Steps?.From : null;
        var stepsDto = min is { } m and > 0
            ? new MyStepsDto(todaySteps, m, Math.Max(0, m - todaySteps), (int)Math.Min(100, Math.Floor(todaySteps * 100m / m)))
            : new MyStepsDto(todaySteps, null, null, null);

        return new MyTodayDto(today, greeting,
            MyPlanViews.Phase(phase, content, schedule),
            upcomingDto,
            phase.Status.IsLive() ? MyPlanViews.Strip(schedule, view.LogStatuses) : null,
            session is null ? null : MyPlanViews.Session(session, canMove: false, [], view.LogStatuses.TryGetValue(today, out var status) ? status.ToString() : null),
            phase.Status == PhaseStatus.Running ? MyPlanViews.Targets(content.Targets) : null,
            MyPlanViews.Menu(content),
            // @BR-f11-hom-nay-lich-dinh-duong-010
            schedule.Next() is { } next ? new MyNextSessionDto(next.Content.Name, next.Date) : null,
            new MyTodosDto(logTodo, todayCheckIn is null),
            stepsDto);
    }
}
