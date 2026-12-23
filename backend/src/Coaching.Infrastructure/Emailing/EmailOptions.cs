namespace Coaching.Infrastructure.Emailing;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>"Log" (chỉ ghi log), "Resend" / "Smtp" (gửi thật) hoặc "Capture" (dev/e2e: hộp thư trong bộ nhớ, cấm ở Production).</summary>
    public string Provider { get; set; } = "Log";

    /// <summary>Địa chỉ gửi, ví dụ "Duobexiuuu Coaching &lt;no-reply@your-domain.vn&gt;". Gmail SMTP: phải là chính địa chỉ Gmail đăng nhập.</summary>
    public string From { get; set; } = "Duobexiuuu Coaching <no-reply@example.com>";

    public string? ResendApiKey { get; set; }

    /// <summary>Provider=Smtp: máy chủ SMTP, vd. "smtp.gmail.com".</summary>
    public string? SmtpHost { get; set; }

    /// <summary>Provider=Smtp: cổng; 587 = STARTTLS (Gmail).</summary>
    public int SmtpPort { get; set; } = 587;

    public string? SmtpUsername { get; set; }

    /// <summary>Provider=Smtp: mật khẩu SMTP — với Gmail là App Password (16 ký tự), không phải mật khẩu tài khoản.</summary>
    public string? SmtpPassword { get; set; }

    /// <summary>Provider=Smtp: bật TLS (STARTTLS trên 587). Chỉ tắt cho máy chủ SMTP nội bộ không hỗ trợ TLS.</summary>
    public bool SmtpEnableSsl { get; set; } = true;
}
