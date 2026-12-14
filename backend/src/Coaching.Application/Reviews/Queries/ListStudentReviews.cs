using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Queries;

/// <summary>
/// Mọi tuần có review của các phase học viên (kể cả tuần chưa tới ngày cuối — AD06 hiện chip mờ "Tuần 3" như prototype), mới nhất trước.
/// NFR-f09-review-tuan-001: học viên phải thuộc coach hiện tại. Nháp của học viên không hiện với coach (tuần chỉ có nháp = NotSubmitted).
/// </summary>
public sealed class ListStudentReviewsHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases,
    IWeeklyReviewRepository reviews, IClock clock)
{
    public async Task<Result<IReadOnlyList<AdminReviewWeekDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        var own = await reviews.ListByStudentAsync(student.Id, ct);
        var today = clock.Today;
        var rows = new List<AdminReviewWeekDto>();
        foreach (var phase in (await phases.ListByStudentAsync(student.Id, coach.Id, ct)).OrderByDescending(p => p.StartDate))
        {
            foreach (var week in ReviewWeeks.Of(phase, today).OrderByDescending(w => w.Number))
            {
                var review = own.FirstOrDefault(r => r.PhaseId == phase.Id && r.WeekNumber == week.Number);
                rows.Add(new AdminReviewWeekDto(phase.Id, phase.Name, week.Number, phase.Weeks, week.Start, week.LastDay,
                    review?.Status.ToString() ?? "NotSubmitted", review?.IsLate ?? false, review?.LatestNumber ?? 0, review?.SubmittedAt));
            }
        }
        return rows;
    }
}
