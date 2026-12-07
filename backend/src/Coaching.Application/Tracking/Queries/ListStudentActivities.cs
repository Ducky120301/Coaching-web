using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking.Queries;

/// <summary>
/// @BR-f08-dashboard-tien-do-028: hoạt động gần đây của học viên — hành động của học viên (nộp review, check-in, nhật ký, kích hoạt), của coach (phản hồi /
/// yêu cầu bổ sung review, lịch sử phase do coach làm, gửi thông tin tài khoản) và của hệ thống (lịch sử phase không người thực hiện), mới nhất trước.
/// NFR-f08-dashboard-tien-do-002: học viên của coach khác → 404.
/// </summary>
public sealed class ListStudentActivitiesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    ITrackingRepository tracking, IPhaseHistoryReader history, IClock clock)
{
    public const int DefaultTake = 20;
    public const int MaxTake = 100;

    public async Task<Result<IReadOnlyList<ActivityDto>>> HandleAsync(Guid studentId, int? take, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        var own = await phases.ListByStudentAsync(studentId, coach.Id, ct);
        var items = new List<ActivityItem>();

        foreach (var review in await tracking.ListReviewsAsync(studentId, ct))
        {
            items.Add(Item(review.Id.ToString(), review.SubmittedAt, "reviewSubmitted", "student", week: review.WeekNumber));
            if (review.RespondedAt is { } responded)
                items.Add(Item($"{review.Id}:coach", responded, review.Status == WeeklyReviewStatus.Responded ? "reviewResponded" : "reviewMoreInfo",
                    "coach", week: review.WeekNumber));
        }

        foreach (var checkIn in await tracking.ListCheckInsAsync(studentId, DateOnly.MinValue, DateOnly.MaxValue, ct))
            items.Add(Item(checkIn.Id.ToString(), checkIn.UpdatedAt, "checkIn", "student", date: checkIn.Date));

        foreach (var log in await tracking.ListLogsAsync(own.Select(p => p.Id).ToList(), ct))
            items.Add(Item(log.Id.ToString(), log.UpdatedAt, "sessionLogged", "student", date: log.Date, session: log.SessionName,
                sessionStatus: log.Status.ToString()));

        foreach (var phase in own)
        {
            foreach (var row in await history.ListAsync(phase.Id, ct))
                items.Add(Item($"{phase.Id}:{row.Action}:{row.OccurredAt.UtcTicks}", row.OccurredAt, "phase", row.BySystem ? "system" : "coach",
                    phaseName: phase.Name, action: row.Action, label: row.Label, to: row.To));
        }

        foreach (var accountEvent in student.AccountEvents)
            items.Add(Item(accountEvent.Id.ToString(), accountEvent.At, "account",
                accountEvent.Type == AccountEventType.Activated ? "student" : "coach", accountEvent: accountEvent.Type.ToString()));

        return Result<IReadOnlyList<ActivityDto>>.Success(ActivityTimeline.Order(items, Math.Clamp(take ?? DefaultTake, 1, MaxTake)));
    }

    private ActivityItem Item(string key, DateTimeOffset at, string kind, string actor, int? week = null, DateOnly? date = null, string? session = null,
        string? sessionStatus = null, string? phaseName = null, string? action = null, string? label = null, string? to = null,
        string? accountEvent = null) =>
        new(key, new ActivityDto(clock.ToVietnamTime(at), kind, actor, week, date, session, sessionStatus, phaseName, action, label, to, accountEvent));
}
