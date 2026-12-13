using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// @ADR-f11-hom-nay-lich-dinh-duong-007: GET /api/client/me/today — phase hiện tại (StudentPhases), phase sắp tới, dải tuần, buổi hôm nay, chỉ tiêu hôm nay
/// (chỉ phase Đang chạy), tóm tắt thực đơn, buổi kế tiếp. Không có tham số → validator rỗng.
/// </summary>
public sealed class GetMyTodayHandler(StudentPlanReader reader)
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

        if (await reader.LoadCurrentAsync(context, ct) is not { } view)
            return new MyTodayDto(today, greeting, null, upcomingDto, null, null, null, null, null);

        var schedule = view.Schedule;
        var phase = view.Phase;
        var content = MyPlanViews.ContentShown(schedule);
        // @BR-f11-hom-nay-lich-dinh-duong-005: buổi hôm nay theo phiên bản hiệu lực hôm nay (StudentSchedule); @BR-f11-hom-nay-lich-dinh-duong-007 ngày dừng
        // không có buổi; @BR-f11-hom-nay-lich-dinh-duong-008 phase quá hạn vẫn có buổi; @BR-f11-hom-nay-lich-dinh-duong-009 sau kết thúc không có buổi
        var session = schedule.SessionsOn(today).FirstOrDefault();
        return new MyTodayDto(today, greeting,
            MyPlanViews.Phase(phase, content, schedule),
            upcomingDto,
            phase.Status.IsLive() ? MyPlanViews.Strip(schedule) : null,
            session is null ? null : MyPlanViews.Session(session, canMove: false, []),
            phase.Status == PhaseStatus.Running ? MyPlanViews.Targets(content.Targets) : null,
            MyPlanViews.Menu(content),
            // @BR-f11-hom-nay-lich-dinh-duong-010
            schedule.Next() is { } next ? new MyNextSessionDto(next.Content.Name, next.Date) : null);
    }
}
