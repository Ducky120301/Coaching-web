namespace Coaching.Domain.Common;

/// <summary>
/// Vi phạm business rule. <see cref="Code"/> nên gắn mã BR-xx khi có. <see cref="Field"/> (tuỳ chọn) là ô gây lỗi để web đặt
/// câu báo cạnh ô (vd. chỉ tiêu "steps" — @ADR-f05b-thuc-don-chi-tieu-009).
/// </summary>
public sealed class DomainException(string code, string message, string? field = null) : Exception(message)
{
    public string Code { get; } = code;

    public string? Field { get; } = field;
}
