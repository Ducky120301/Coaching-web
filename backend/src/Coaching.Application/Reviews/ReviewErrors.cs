using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public static class ReviewErrors
{
    public static readonly Error NotFound = new(ReviewCodes.NotFound, "Không tìm thấy review.", ErrorKind.NotFound);
    public static readonly Error NotSubmitted = new(ReviewCodes.NotSubmitted, "Học viên chưa nộp review tuần này.", ErrorKind.NotFound);
    public static readonly Error Stale = new(ReviewCodes.Stale, "Review đã có bản mới, hãy tải lại.", ErrorKind.Conflict);

    private static readonly HashSet<string> Conflicts = [ReviewCodes.WeekNotEnded, ReviewCodes.CoachingEnded, ReviewCodes.AlreadyResponded,
        ReviewCodes.NotPending, ReviewCodes.Stale];

    /// <summary>tech-design §3: mã review.* → 400 / 404 / 409.</summary>
    public static Error From(DomainException e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var kind = e.Code == ReviewCodes.NotFound ? ErrorKind.NotFound : Conflicts.Contains(e.Code) ? ErrorKind.Conflict : ErrorKind.Validation;
        return new Error(e.Code, e.Message, kind);
    }
}
