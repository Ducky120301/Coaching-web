namespace Coaching.Infrastructure.Logging;

/// <summary>Che dữ liệu cá nhân trước khi ghi log: email chỉ giữ ký tự đầu + tên miền (vd. h***@gmail.com).</summary>
public static class LogMask
{
    public static string Email(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return "(trống)";
        var value = email.Trim();
        var at = value.LastIndexOf('@');
        if (at <= 0 || at == value.Length - 1)
            return "***";
        return $"{value[0]}***{value[at..]}";
    }
}
