using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record AdminReviewContext(Student Student, Phase Phase, ReviewWeekData Data, WeeklyReview? Review, DateOnly Today, int PhaseNumber);

/// <summary>NFR-f09-review-tuan-001: học viên thuộc coach hiện tại (khác → student.not_found); phase thuộc học viên đó (khác → phase.not_found).</summary>
public sealed class AdminReviewLoader(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases, ReviewWeekLoader loader,
    IWeeklyReviewRepository reviews, IReviewSnapshotSerializer snapshots, IClock clock)
{
    public async Task<Result<AdminReviewContext>> LoadAsync(Guid studentId, Guid phaseId, int week, bool forUpdate, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        if (await phases.GetAsync(phaseId, coach.Id, ct) is not { } phase || phase.StudentId != student.Id)
            return PhaseErrors.NotFound;
        var today = clock.Today;
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        var review = forUpdate ? await reviews.GetForUpdateAsync(student.Id, phase.Id, week, ct) : await reviews.GetAsync(student.Id, phase.Id, week, ct);
        return new AdminReviewContext(student, phase, data, review, today, await PhaseNumberAsync(student, phase, today, ct));
    }

    /// <summary>
    /// Tech-design F09 (UI Admin-Review) "Phase {n}: {tên}": số thứ tự phase như trang Tiến độ — theo ngày bắt đầu trong các phase không Nháp
    /// của học viên (@BR-f13-tien-do-hoc-vien-002 @BR-f13-tien-do-hoc-vien-003, <see cref="ProgramPhases"/>).
    /// </summary>
    private async Task<int> PhaseNumberAsync(Student student, Phase phase, DateOnly today, CancellationToken ct)
    {
        var visible = (await phases.ListByStudentAsync(student.Id, student.CoachId, ct)).Where(StudentPhases.IsVisible).ToList();
        return ProgramPhases.Of(visible, today).Items.FirstOrDefault(i => i.Phase.Id == phase.Id)?.Number ?? 0;
    }

    /// <summary>Bản <paramref name="number"/> (mặc định bản mới nhất) của review đã nộp; bản không có → DomainException review.not_found.</summary>
    public AdminReviewDto Build(AdminReviewContext c, int? number)
    {
        ArgumentNullException.ThrowIfNull(c);
        var review = c.Review ?? throw new InvalidOperationException("Review chưa nộp.");
        var shown = review.Version(number ?? review.LatestNumber);
        var links = new List<AdminReviewLinkDto>();
        if (shown.PhotoUrl is { } photo)
            links.Add(new AdminReviewLinkDto("photo", $"Ảnh bốn góc tuần {review.WeekNumber} (Drive)", photo, shown.PhotoMark.ToString()));
        links.AddRange(shown.Videos.Select(v => new AdminReviewLinkDto(v.ExerciseId.ToString(), $"Video form: {v.ExerciseName}", v.Link.Url, v.Mark.ToString())));
        var responded = review.Responses.Where(r => r.SubmissionNumber == shown.Number && r.Kind == ReviewResponseKind.Responded).MaxBy(r => r.At);
        var asked = review.Responses.Where(r => r.SubmissionNumber == shown.Number && r.Kind == ReviewResponseKind.MoreInfo).MaxBy(r => r.At);
        // @ADR-f09-review-tuan-007: gợi ý chỉ cho bản mới nhất, tính trên dữ liệu hiện tại
        var suggestions = shown.Number == review.LatestNumber
            ? MoreInfoSuggestions.For(c.Phase, c.Data.Moves, c.Data.Week, c.Data.Logs, c.Data.CheckIns, shown, c.Today)
            : [];
        // NFR-f09-review-tuan-003: số liệu từ bản chụp của bản đang xem, không đọc dữ liệu gốc
        var report = snapshots.Deserialize(shown.Snapshot) is { } snap ? WeekReportDto.From(snap) : null;
        // BUG-04: gợi ý cập nhật giáo án từ tuần n+1 chỉ khi phase nhận được phiên bản hiệu lực từ ngày đó (phase kết thúc / ngày đã qua → không)
        var nextWeekStart = c.Data.Week.LastDay.AddDays(1);
        DateOnly? planUpdateFrom = c.Phase.AcceptsVersionFrom(nextWeekStart, c.Today) ? nextWeekStart : null;
        // "tuần n/{số tuần}": phase Đã kết thúc → số tuần thực tế đã chạy (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te)
        return new AdminReviewDto(new AdminStudentRefDto(c.Student.Id, c.Student.FullName), c.Phase.Id, c.PhaseNumber, c.Phase.Name,
            review.WeekNumber, c.Phase.EndedWeeks ?? c.Phase.Weeks, c.Data.Week.Start, c.Data.Week.LastDay,
            review.DeadlineAt ?? c.Student.EffectiveReviewDeadline.DeadlineFor(c.Data.Week.LastDay), review.IsLate, review.Status.ToString(),
            review.LatestNumber, shown.Number, shown.SubmittedAt, review.Submissions.Select(s => new AdminVersionDto(s.Number, s.SubmittedAt)).ToList(),
            shown.Stress, shown.Note, links, report,
            c.Data.Exercises.Select(e => new AdminExerciseDto(e.ExerciseId, e.Name)).ToList(),
            responded is null ? null : new AdminReviewResponseDto(responded.WeekComment,
                responded.ExerciseComments.Select(x => new AdminExerciseCommentDto(x.ExerciseId, x.ExerciseName, x.Comment)).ToList(),
                responded.InternalNote, responded.At, responded.ByUserId),
            asked is null ? null : new AdminMoreInfoDto(asked.Items, asked.At, asked.ByUserId), suggestions, planUpdateFrom);
    }
}
