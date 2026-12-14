using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewDraftTests
{
    // @BR-f09-review-tuan-016 @ADR-f09-review-tuan-002: nháp không cần stress, lưu lại thay nội dung
    [Fact]
    public void BR016_Draft_saves_content_without_stress()
    {
        var draft = ReviewDraft.Create(Guid.NewGuid(), Guid.NewGuid(), 2, ReviewContent.Create(null, "Vai trái hơi mỏi", null, [], []), Vn(D(11, 23), 7));
        draft.Save(ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [], []), Vn(D(11, 23), 8));

        Assert.Equal((4, (string?)null, "https://drive.google.com/drive/folders/1aX"), (draft.Stress, draft.Note, draft.PhotoUrl));
        Assert.Equal(Vn(D(11, 23), 8), draft.UpdatedAt);
    }
}
