namespace Coaching.Domain.Plans;

/// <summary>Một thực phẩm bổ sung gửi lên (chưa kiểm). <see cref="Group"/> là mã enum "PreWorkout"…; không có Id (ADR-f05b-thuc-don-chi-tieu-011).</summary>
public sealed record SupplementDraft(string? Name, string? Dose, string? Group, string? Timing);
