namespace Coaching.Infrastructure.Plans;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-005: cấu hình worker tự chuyển phase (mục "PhaseActivation").</summary>
public sealed class PhaseActivationOptions
{
    public const string SectionName = "PhaseActivation";

    /// <summary>false = tắt worker nền (test; tắt khẩn cấp bằng PhaseActivation__Enabled=false — tính lại khi đọc vẫn chạy).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Chu kỳ quét (phút). Nhỏ hơn 1 được coi là 1.</summary>
    public int IntervalMinutes { get; set; } = 15;
}
