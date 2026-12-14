using System.Globalization;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Reviews;
using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Students.Commands;

public sealed record SetReviewDeadlineCommand(int? OffsetDays, string? Time, string? Version);

/// <summary>@ADR-f09-review-tuan-010 @ADR-f09-review-tuan-013: đặt / bỏ hạn review riêng của học viên (rowversion hồ sơ như F02), audit student.review_deadline.</summary>
public sealed class SetReviewDeadlineHandler(CurrentCoach currentCoach, IStudentRepository students, IUnitOfWork unitOfWork, IAuditLog audit, IClock clock)
{
    public Task<Result<StudentDetailDto>> HandleAsync(Guid id, SetReviewDeadlineCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.OffsetDays is not { } days || !TimeOnly.TryParseExact(command.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return Task.FromResult<Result<StudentDetailDto>>(new Error(ReviewCodes.DeadlineInvalid, "Hạn review là 0 đến 6 ngày sau ngày cuối tuần.", ErrorKind.Validation));
        ReviewDeadline deadline;
        try
        {
            deadline = ReviewDeadline.Create(days, time);
        }
        catch (DomainException e)
        {
            return Task.FromResult<Result<StudentDetailDto>>(ReviewErrors.From(e));
        }
        return ApplyAsync(id, command.Version, deadline, ct);
    }

    public Task<Result<StudentDetailDto>> ClearAsync(Guid id, string? version, CancellationToken ct = default) => ApplyAsync(id, version, null, ct);

    private async Task<Result<StudentDetailDto>> ApplyAsync(Guid id, string? versionText, ReviewDeadline? deadline, CancellationToken ct)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(versionText) is not { } version)
            return StudentErrors.VersionRequired;
        if (await students.GetForUpdateAsync(id, coach.Id, version, ct) is not { } student)
            return StudentErrors.NotFound;
        student.SetReviewDeadline(deadline, clock.UtcNow);
        audit.Record("student.review_deadline", "Student", student.Id.ToString(),
            deadline is null ? null : JsonSerializer.Serialize(new { offsetDays = deadline.OffsetDays, time = deadline.Time.ToString("HH:mm", CultureInfo.InvariantCulture) }));
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return StudentErrors.VersionConflict;
        }
        return StudentDetailDto.From(student, coach, clock.UtcNow);
    }
}
