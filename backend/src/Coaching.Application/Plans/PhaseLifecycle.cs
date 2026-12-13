using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-001: GlobalExceptionHandler biến mọi DomainException thành 400, còn lỗi "sai trạng thái" của vòng đời phase
/// phải ra 409 — handler gọi method chuyển trạng thái của Phase qua đây. Mã ngoài <see cref="PhaseErrors.StateConflictCodes"/> (vd.
/// phase.not_publishable, phase.next_start_invalid) ném lại để ra 400 như mọi lỗi Domain.
/// </summary>
internal static class PhaseLifecycle
{
    public static Result<PhaseTransition> Try(Func<PhaseTransition> transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        try
        {
            return transition();
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }

    /// <summary>Như <see cref="Try"/> cho thao tác không đổi trạng thái (vd. Phase.EnsureEditable — Task 5); null = hợp lệ.</summary>
    public static Error? Check(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            action();
            return null;
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-003: chạy hàm kiểm đầu vào của Domain (vd. Phase.ConclusionText) TRƯỚC khoá / transaction — DomainException trả về
    /// thành lỗi Validation (400) cùng mã và câu chữ với Domain; null = hợp lệ.
    /// </summary>
    public static Error? Validate(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            action();
            return null;
        }
        catch (DomainException e)
        {
            return new Error(e.Code, e.Message);
        }
    }

    /// <summary>F06b: như <see cref="Try"/> cho method nghiệp vụ trả giá trị khác PhaseTransition (vd. Phase.CreateVersion).</summary>
    public static Result<T> Attempt<T>(Func<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            return Result<T>.Success(action());
        }
        catch (DomainException e) when (PhaseErrors.StateConflictCodes.Contains(e.Code))
        {
            return new Error(e.Code, e.Message, ErrorKind.Conflict);
        }
    }
}
