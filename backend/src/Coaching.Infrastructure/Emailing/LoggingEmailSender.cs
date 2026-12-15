using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Hosting;
using Coaching.Infrastructure.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Coaching.Infrastructure.Emailing;

/// <summary>Không gửi email thật, chỉ ghi log.</summary>
internal sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger, IHostEnvironment environment) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        // @NFR-f01-p1-tai-khoan-hoc-vien-001: thân thư có mật khẩu tạm / link đặt lại → chỉ máy dev (Development, Local của
        // compose) mới ghi thân thư; mọi môi trường khác (Staging trên Render, Production…) chỉ ghi người nhận đã che + tiêu đề
        if (IsDevMachine(environment))
            logger.LogInformation("[Email:Log] To={To} Subject={Subject}\n{Body}",
                message.To, message.Subject, message.TextBody ?? message.HtmlBody);
        else
            logger.LogInformation("[Email:Log] To={To} Subject={Subject}", LogMask.Email(message.To), message.Subject);
        return Task.CompletedTask;
    }

    private static bool IsDevMachine(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment(DevEnvironments.Local);
}
