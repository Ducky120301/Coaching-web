using Coaching.Application.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PhaseAuditLabelTests
{
    // @BR-f06b-phien-ban-giao-an-020 @BR-f06a-phat-hanh-vong-doi-034: mỗi dòng lịch sử phase có nhãn tiếng Việt; action lạ → không nhãn
    [Theory]
    [InlineData(PhaseAudit.VersionCreated, "Tạo phiên bản")]
    [InlineData(PhaseAudit.VersionUpdated, "Sửa phiên bản")]
    [InlineData(PhaseAudit.VersionCancelled, "Huỷ phiên bản")]
    [InlineData(PhaseAudit.VersionApplied, "Áp dụng phiên bản")]
    [InlineData(PhaseAudit.Published, "Phát hành")]
    [InlineData(PhaseAudit.Activated, "Bắt đầu chạy")]
    [InlineData(PhaseAudit.Ended, "Kết thúc phase")]
    [InlineData(PhaseAudit.Unscheduled, "Thu hồi về nháp")]
    [InlineData(PhaseAudit.ScheduledEdited, "Sửa phase đã lên lịch")]
    [InlineData("phase.unknown", null)]
    public void BR020_History_actions_have_vietnamese_labels(string action, string? label) =>
        Assert.Equal(label, PhaseAudit.Label(action));
}
