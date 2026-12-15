namespace Coaching.Domain.Common;

/// <summary>
/// Vi phạm business rule. <see cref="Code"/> nên gắn mã BR-xx khi có. <see cref="Field"/> (tuỳ chọn) là ô gây lỗi để web đặt
/// câu báo cạnh ô (vd. chỉ tiêu "steps" — @ADR-f05b-thuc-don-chi-tieu-009).
/// <see cref="Errors"/> (BUG-10): mọi lỗi khi gom nhiều lỗi một lần (<see cref="DomainErrors"/>) — lỗi này là lỗi đầu tiên; không gom → chỉ chính nó.
/// </summary>
public sealed class DomainException(string code, string message, string? field = null, IReadOnlyList<DomainException>? errors = null)
    : Exception(message)
{
    private readonly IReadOnlyList<DomainException>? errors = errors;

    public string Code { get; } = code;

    public string? Field { get; } = field;

    public IReadOnlyList<DomainException> Errors => errors is { Count: > 0 } ? errors : [this];
}
