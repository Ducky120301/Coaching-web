namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-036 @ADR-f05b-thuc-don-chi-tieu-009: một số (Exact), khoảng có cả "từ" và "đến" (Range), khoảng chỉ có
/// "từ" (AtLeast). Không có kiểu "chỉ có đến".
/// </summary>
public enum TargetKind
{
    Exact,
    Range,
    AtLeast,
}
