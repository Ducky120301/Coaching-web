using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class DriveLinkTests
{
    // @BR-f09-review-tuan-012 @ADR-f09-review-tuan-009
    [Theory]
    [InlineData("https://drive.google.com/drive/folders/1aX")]
    [InlineData("https://docs.google.com/document/d/7Qp")]
    [InlineData("http://drive.google.com/file/d/7Qp/view")]
    [InlineData("https://DRIVE.Google.com/file/d/7Qp/view")]
    public void BR012_Google_drive_links_are_accepted(string url) => Assert.Equal(url, DriveLink.Parse(url).Url);

    // @BR-f09-review-tuan-012 @ADR-f09-review-tuan-009: so host chính xác
    [Theory]
    [InlineData("https://facebook.com/abc")]
    [InlineData("https://drive.google.com.evil.com/x")]
    [InlineData("https://evil.com/?u=drive.google.com")]
    [InlineData("https://evil.com/drive.google.com")]
    [InlineData("ftp://drive.google.com/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("drive.google.com/x")]
    public void BR012_Other_links_are_rejected(string url) =>
        Assert.Equal(ReviewCodes.LinkInvalid, Assert.Throws<DomainException>(() => DriveLink.Parse(url)).Code);

    // @BR-f09-review-tuan-013
    [Fact]
    public void BR013_Link_up_to_2048_chars()
    {
        var prefix = "https://drive.google.com/file/d/";
        Assert.Equal(2048, DriveLink.Parse(prefix + new string('a', 2048 - prefix.Length)).Url.Length);
        Assert.Equal(ReviewCodes.LinkTooLong,
            Assert.Throws<DomainException>(() => DriveLink.Parse(prefix + new string('a', 2049 - prefix.Length))).Code);
    }

    [Fact]
    public void Blank_optional_link_is_null() => Assert.Null(DriveLink.ParseOptional("  "));
}
