using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Queries;

/// <summary>
/// GET /api/client/me/phases/{phaseId}/weeks/{week} — lịch một tuần của phase có nội dung: mỗi ngày các buổi (nội dung theo phiên bản ngày gốc — Task 1) và
/// @ADR-f11-hom-nay-lich-dinh-duong-005 ngày dời hợp lệ tính sẵn bằng Domain. Validator: tuần trong 1…số tuần (sau khi biết phase).
/// </summary>
public sealed class GetMyWeekHandler(StudentPlanReader reader)
{
    public async Task<Result<MyWeekDto>> HandleAsync(Guid phaseId, int week, CancellationToken ct = default)
    {
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var context = loaded.Value;
        var viewed = await reader.LoadPhaseAsync(context, phaseId, ct);
        if (!viewed.IsSuccess)
            return viewed.Error!;
        var view = viewed.Value;
        var schedule = view.Schedule;
        // @BR-f14-chinh-hanh-vi-nho-004: tuần 1 … tuần xem được (có thể quá số tuần dự kiến)
        if (week < 1 || week > schedule.VisibleWeeks)
            return MyPlanErrors.WeekInvalid;

        var range = schedule.Week(week);
        var coaching = context.Student.CoachingStatus;
        var days = new List<MyDayDto>();
        for (var day = range.Start; day <= range.End; day = day.AddDays(1))
        {
            // @BR-f14-chinh-hanh-vi-nho-006: tuần quá hạn của phase Đang chạy có buổi theo lịch tuần cả sau hôm nay (cùng nguồn với dải 7 ngày)
            var sessions = schedule.ExpectedSessionsOn(day).Select(session =>
            {
                // @ADR-f11-hom-nay-lich-dinh-duong-005: web không nhân đôi luật dời — chỉ hiển thị các ngày này
                var targets = SessionRescheduler.TargetsFor(schedule, view.Moves, view.LoggedDays, coaching, session.Date);
                // @BR-f12-nhat-ky-checkin-043: trạng thái nhật ký của ngày tập
                return MyPlanViews.Session(session, targets.Count > 0, targets,
                    view.LogStatuses.TryGetValue(session.Date, out var status) ? status.ToString() : null);
            }).ToList();
            var paused = schedule.IsPausedOn(day);
            // @BR-f14-chinh-hanh-vi-nho-010 @ADR-f14-chinh-hanh-vi-nho-005
            var targets = paused ? null : MyPlanViews.Targets(schedule.ContentOn(day).Targets);
            days.Add(new MyDayDto(day, day == context.Today, paused, sessions, targets));
        }

        return new MyWeekDto(MyPlanViews.Phase(view.Phase, MyPlanViews.ContentShown(schedule), schedule), week, range.Start, range.End, days);
    }
}
