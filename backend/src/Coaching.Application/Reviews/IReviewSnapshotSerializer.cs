using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

/// <summary>@ADR-f09-review-tuan-004: JSON bản chụp — hiện thực ở Infrastructure (ReviewJson).</summary>
public interface IReviewSnapshotSerializer
{
    string Serialize(WeekReport report);

    WeekReport? Deserialize(string? json);
}
