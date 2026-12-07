using Coaching.Application.Common;

namespace Coaching.Application.Tracking;

public static class TrackingErrors
{
    public static readonly Error FilterInvalid = new("dashboard.filter_invalid", "Bộ lọc không hợp lệ.");
}
