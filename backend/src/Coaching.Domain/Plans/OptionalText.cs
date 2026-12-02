using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

internal static class OptionalText
{
    /// <summary>Trống/chỉ khoảng trắng → null; còn lại bỏ khoảng trắng đầu/cuối và không dài quá <paramref name="maxLength"/>.</summary>
    public static string? Normalize(string? text, int maxLength, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException(code, message);
        return trimmed;
    }
}
