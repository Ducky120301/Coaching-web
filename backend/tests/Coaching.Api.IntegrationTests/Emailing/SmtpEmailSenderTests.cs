using System.Net;
using System.Net.Sockets;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Emailing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Coaching.Api.IntegrationTests.Emailing;

/// <summary>Email:Provider=Smtp — gửi qua SMTP miễn phí (vd. Gmail + App Password), yêu cầu PO 2026-12-23.</summary>
public sealed class SmtpEmailSenderTests
{
    [Fact]
    public void Builds_message_with_sender_recipient_subject_and_html_plus_text_bodies()
    {
        using var mail = SmtpEmailSender.BuildMessage(
            "Duobexiuuu Coaching <coach@gmail.com>",
            new EmailMessage("hv@test.local", "Tài khoản của bạn", "<p>Xin chào</p>", "Xin chào"));

        Assert.Equal("coach@gmail.com", mail.From!.Address);
        Assert.Equal("Duobexiuuu Coaching", mail.From.DisplayName);
        Assert.Equal("hv@test.local", Assert.Single(mail.To).Address);
        Assert.Equal("Tài khoản của bạn", mail.Subject);
        Assert.Equal("Xin chào", mail.Body);
        Assert.False(mail.IsBodyHtml);
        var html = Assert.Single(mail.AlternateViews);
        Assert.Equal("text/html", html.ContentType.MediaType);
    }

    // @NFR-f01-p1-tai-khoan-hoc-vien-001: lỗi máy chủ SMTP để lại dấu vết chẩn đoán nhưng không lộ thân thư / mật khẩu tạm
    [Fact]
    public async Task Server_failure_logs_warning_with_recipient_and_subject_but_never_body()
    {
        var logger = new SpyLogger();
        var sender = new SmtpEmailSender(
            Options.Create(new EmailOptions
            {
                From = "coach@gmail.com",
                SmtpHost = "127.0.0.1",
                SmtpPort = ClosedPort(),
                SmtpUsername = "coach@gmail.com",
                SmtpPassword = "app-password",
            }),
            logger);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync(new EmailMessage("hv@test.local", "Tài khoản của bạn", "<p>TEMP-SECRET-123</p>", "TEMP-SECRET-123")));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("h***@test.local", entry.Text);
        Assert.DoesNotContain("hv@test.local", entry.Text);
        Assert.Contains("Tài khoản của bạn", entry.Text);
        Assert.DoesNotContain("TEMP-SECRET-123", entry.Text);
        Assert.DoesNotContain("app-password", entry.Text);
        Assert.DoesNotContain("TEMP-SECRET-123", ex.Message);
    }

    /// <summary>Cổng TCP trên loopback chắc chắn không có ai nghe (mở rồi đóng ngay).</summary>
    private static int ClosedPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private sealed class SpyLogger : ILogger<SmtpEmailSender>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
