using Coaching.Application.Reviews;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f09-review-tuan-004: bản chụp số liệu tuần ↔ JSON (cùng tuỳ chọn ReviewJson).</summary>
internal sealed class ReviewSnapshotSerializer : IReviewSnapshotSerializer
{
    public string Serialize(WeekReport report) => ReviewJson.Serialize(report);

    public WeekReport? Deserialize(string? json) => string.IsNullOrEmpty(json) ? null : ReviewJson.Deserialize<WeekReport>(json);
}
