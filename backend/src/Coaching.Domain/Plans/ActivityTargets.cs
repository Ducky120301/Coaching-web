using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-035: chỉ tiêu hoạt động của phase — mọi phần không bắt buộc (null = chưa
/// đặt). Cân nặng là chữ tự do (@BR-f05b-thuc-don-chi-tieu-042). Complex type trên dòng Phases (EF).
/// </summary>
public sealed record ActivityTargets(ActivityTarget? Steps, ActivityTarget? Sleep, ActivityTarget? Water, ActivityTarget? Salt, string? Weight)
{
    public const int WeightMaxLength = 200;

    public static readonly ActivityTargets Empty = new(null, null, null, null, null);

    // EF dựng complex type qua constructor không tham số rồi gán thuộc tính (constructor vị trí nhận complex type con)
    private ActivityTargets() : this(null, null, null, null, null) { }

    /// <summary>Dựng từ dữ liệu coach gửi: cân nặng bỏ khoảng trắng đầu/cuối, trống → null; kiểm trọn trước khi trả.</summary>
    public static ActivityTargets Create(ActivityTarget? steps, ActivityTarget? sleep, ActivityTarget? water, ActivityTarget? salt,
        string? weight)
    {
        var text = string.IsNullOrWhiteSpace(weight) ? null : weight.Trim();
        var targets = new ActivityTargets(steps, sleep, water, salt, text);
        targets.Check();
        return targets;
    }

    /// <summary>Kiểm trọn: 4 chỉ tiêu số theo <see cref="TargetRule"/>, cân nặng ≤ 200.</summary>
    internal void Check()
    {
        foreach (var (type, target) in new[]
                 {
                     (TargetType.Steps, Steps), (TargetType.Sleep, Sleep), (TargetType.Water, Water), (TargetType.Salt, Salt),
                 })
        {
            if (target is not null)
                TargetRule.For(type).Check(target);
        }

        // @BR-f05b-thuc-don-chi-tieu-042
        if (Weight is { Length: > WeightMaxLength })
            throw new DomainException("target.weight_too_long", $"Chỉ tiêu cân nặng tối đa {WeightMaxLength} ký tự.", "weight");
    }
}
