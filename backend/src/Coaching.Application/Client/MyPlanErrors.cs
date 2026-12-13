using Coaching.Application.Common;

namespace Coaching.Application.Client;

/// <summary>Lỗi riêng của API học viên (tech-design §3). Phase không thuộc học viên / không có nội dung dùng PhaseErrors.NotFound (phase.not_found).</summary>
public static class MyPlanErrors
{
    /// <summary>Tuần ngoài 1…số tuần của phase → 400.</summary>
    public static readonly Error WeekInvalid = new("plan.week_invalid", "Tuần không thuộc phase này.", ErrorKind.Validation);
}
