using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Emailing;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Coaching.Api.IntegrationTests.Emailing;

public sealed class LoggingEmailSenderTests
{
    private static readonly EmailMessage Mail =
        new("lan@gmail.com", "Thông tin đăng nhập Duobexiuuu Coaching", "<p>Mật khẩu tạm: K7m-PqR4</p>", "Mật khẩu tạm: K7m-PqR4");

    // @NFR-f01-p1-tai-khoan-hoc-vien-001: ngoài máy dev (Production, Staging trên Render, Testing…) chỉ ghi người nhận đã che
    // + tiêu đề, không ghi thân thư
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public async Task Outside_dev_machine_logs_masked_recipient_and_subject_only(string environment)
    {
        var logger = new ListLogger();

        await new LoggingEmailSender(logger, new Env(environment)).SendAsync(Mail);

        var line = Assert.Single(logger.Messages);
        Assert.Contains("l***@gmail.com", line);
        Assert.DoesNotContain("lan@gmail.com", line);
        Assert.Contains("Thông tin đăng nhập Duobexiuuu Coaching", line);
        Assert.DoesNotContain("K7m-PqR4", line);
    }

    // @NFR-f01-p1-tai-khoan-hoc-vien-001: máy dev (dotnet run, compose Local) ghi cả thân thư để kiểm tra
    [Theory]
    [InlineData("Development")]
    [InlineData("Local")]
    public async Task Dev_machine_logs_body_for_testing(string environment)
    {
        var logger = new ListLogger();

        await new LoggingEmailSender(logger, new Env(environment)).SendAsync(Mail);

        Assert.Contains("K7m-PqR4", Assert.Single(logger.Messages));
    }

    [Theory]
    [InlineData("hoang@gmail.com", "h***@gmail.com")]
    [InlineData("  a@b.vn ", "a***@b.vn")]
    [InlineData("khong-co-a-cong", "***")]
    [InlineData(null, "(trống)")]
    public void Email_is_masked_for_logs(string? email, string expected) =>
        Assert.Equal(expected, Coaching.Infrastructure.Logging.LogMask.Email(email));

    private sealed class ListLogger : ILogger<LoggingEmailSender>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }

    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Coaching.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
