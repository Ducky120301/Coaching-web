namespace Coaching.Infrastructure.Seeding;

/// <summary>@ADR-f04-thu-vien-thuc-pham-006: coach đã được xét nạp thư viện thực phẩm ban đầu (FoodsAdded = 0 khi thư viện đã có thực phẩm).</summary>
internal sealed class FoodLibrarySeed(Guid coachId, DateTimeOffset seededAt, int foodsAdded)
{
    public Guid CoachId { get; private set; } = coachId;

    public DateTimeOffset SeededAt { get; private set; } = seededAt;

    public int FoodsAdded { get; private set; } = foodsAdded;
}
