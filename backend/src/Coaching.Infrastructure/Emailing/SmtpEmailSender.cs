using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Coaching.Infrastructure.Emailing;

/// <summary>
/// Email:Provider=Smtp — gửi qua máy chủ SMTP (vd. smtp.gmail.com:587 + App Password), dùng khi chưa có tên miền riêng cho Resend.
/// Mỗi lần gửi mở một kết nối (lưu lượng email của hệ thống rất thấp).
/// </summary>
internal sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private const int TimeoutMs = 30_000;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var opts = options.Value;
        using var mail = BuildMessage(opts.From, message);
        using var client = new SmtpClient(opts.SmtpHost, opts.SmtpPort)
        {
            EnableSsl = opts.SmtpEnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(opts.SmtpUsername, opts.SmtpPassword),
            Timeout = TimeoutMs,
        };

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or IOException)
        {
            // @NFR-f01-p1-tai-khoan-hoc-vien-001: chỉ log người nhận (đã che) + tiêu đề + loại lỗi; không log thân thư/mật khẩu tạm,
            // không log thông điệp của máy chủ (có thể lặp lại nội dung) hay thông tin đăng nhập SMTP.
            var status = ex is SmtpException smtp ? smtp.StatusCode.ToString() : ex.GetType().Name;
            logger.LogWarning("[Email:Smtp] Gửi thất bại To={To} Subject={Subject} Status={Status}",
                LogMask.Email(message.To), message.Subject, status);
            throw new InvalidOperationException($"SMTP gửi thất bại ({status})");
        }
    }

    /// <summary>Thư 2 phần: text (thân chính) + html (alternate view) — trình đọc thư chọn phần hiển thị được.</summary>
    internal static MailMessage BuildMessage(string from, EmailMessage message)
    {
        var mail = new MailMessage(new MailAddress(from), new MailAddress(message.To))
        {
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.TextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false,
        };
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        return mail;
    }
}
