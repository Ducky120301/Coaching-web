using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-009 @BR-f09-review-tuan-012 @BR-f09-review-tuan-013: link Google Drive — http/https, host đúng drive.google.com hoặc docs.google.com, ≤ 2048 ký tự.</summary>
public sealed record DriveLink
{
    public const int MaxLength = 2048;
    private static readonly string[] Hosts = ["drive.google.com", "docs.google.com"];

    private DriveLink(string url) => Url = url;

    public string Url { get; }

    public static DriveLink Parse(string url)
    {
        ArgumentNullException.ThrowIfNull(url);
        var trimmed = url.Trim();
        // @BR-f09-review-tuan-013
        if (trimmed.Length > MaxLength)
            throw new DomainException(ReviewCodes.LinkTooLong, "Link dài tối đa 2048 ký tự.");
        // @BR-f09-review-tuan-012 @ADR-f09-review-tuan-009
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !Hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
            throw new DomainException(ReviewCodes.LinkInvalid, "Chỉ nhận link Google Drive.");
        return new DriveLink(trimmed);
    }

    public static DriveLink? ParseOptional(string? url) => string.IsNullOrWhiteSpace(url) ? null : Parse(url);
}
