using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Emailing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Emailing;

[Collection(ApiCollection.Name)]
public sealed class CaptureProviderTests(ApiFactory factory)
{
    /// <summary>
    /// Kiểm "không có endpoint" bằng client đã đăng nhập: route không tồn tại + ẩn danh → 401 (fallback policy bắt buộc
    /// đăng nhập), đã đăng nhập → 404.
    /// </summary>
    private async Task<HttpClient> AuthenticatedClientAsync(WebApplicationFactory<Program> host)
    {
        var tokens = await factory.LoginAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    private static string NewAddress() => $"mail-{Guid.NewGuid():N}@test.local";

    private async Task SendAsync(string to, string subject)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IEmailSender>()
            .SendAsync(new EmailMessage(to, subject, $"<p>{subject}</p>", $"Thân thư {subject}"));
    }

    // @ADR-f01-p1-tai-khoan-hoc-vien-007: chốt 1 — Capture chỉ được bật ở môi trường dev/e2e (allowlist);
    // môi trường khác (Production, Staging, tên lạ…) thì API không khởi động
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Demo")]
    public void Capture_provider_outside_dev_environments_stops_startup(string environment)
    {
        var ex = Assert.ThrowsAny<Exception>(() =>
        {
            using var host = factory.WithWebHostBuilder(b =>
            {
                b.UseEnvironment(environment);
                b.UseSetting("Email:Provider", "Capture");
                b.UseSetting("TestEndpoints:Enabled", "false");
            });
            host.CreateClient();
        });

        Assert.Contains("Email:Provider=Capture", ex.ToString());
    }

    // @ADR-f01-p1-tai-khoan-hoc-vien-007: Development / Local (compose e2e) / Testing (test host) được bật Capture
    [Theory]
    [InlineData("Development")]
    [InlineData("Local")]
    [InlineData("Testing")]
    public async Task Capture_provider_is_allowed_in_dev_environments(string environment)
    {
        await using var host = factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment(environment);
            b.UseSetting("Email:Provider", "Capture");
        });

        var response = await host.CreateClient().GetAsync("/api/test/emails?to=a@test.local");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @ADR-f01-p1-tai-khoan-hoc-vien-007: chốt 2 — provider khác Capture thì không có endpoint đọc thư (kể cả khi bật cờ)
    [Theory]
    [InlineData("Log")]
    [InlineData("Resend")]
    [InlineData("Smtp")]
    public async Task Test_emails_endpoint_is_absent_for_other_providers(string provider)
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Email:Provider", provider));

        var response = await (await AuthenticatedClientAsync(host)).GetAsync("/api/test/emails?to=a@test.local");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(host.Services.GetService<EmailOutbox>());
    }

    // Yêu cầu PO 2026-12-23: Email:Provider=Smtp gửi thật qua SMTP (vd. Gmail + App Password)
    [Fact]
    public void Smtp_provider_sends_through_the_smtp_sender()
    {
        using var host = factory.WithWebHostBuilder(b => b.UseSetting("Email:Provider", "Smtp"));
        host.CreateClient();
        using var scope = host.Services.CreateScope();

        Assert.IsType<SmtpEmailSender>(scope.ServiceProvider.GetRequiredService<IEmailSender>());
    }

    // Capture nhưng không bật rõ TestEndpoints:Enabled → không có endpoint đọc thư (hộp thư vẫn chạy cho test trong process)
    [Fact]
    public async Task Test_emails_endpoint_is_absent_without_explicit_flag()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("TestEndpoints:Enabled", "false"));

        var response = await (await AuthenticatedClientAsync(host)).GetAsync("/api/test/emails?to=a@test.local");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotNull(host.Services.GetService<EmailOutbox>());
    }

    // TestEndpoints:Enabled=true ngoài dev/e2e (vd. VPS chạy Production) → API không khởi động
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Test_endpoints_flag_outside_dev_environments_stops_startup(string environment)
    {
        var ex = Assert.ThrowsAny<Exception>(() =>
        {
            using var host = factory.WithWebHostBuilder(b =>
            {
                b.UseEnvironment(environment);
                b.UseSetting("Email:Provider", "Log");
                b.UseSetting("TestEndpoints:Enabled", "true");
            });
            host.CreateClient();
        });

        Assert.Contains("TestEndpoints:Enabled=true", ex.ToString());
    }

    // @ADR-f01-p1-tai-khoan-hoc-vien-007: e2e đọc thư theo người nhận, không cần đăng nhập, không trả HTML
    [Fact]
    public async Task Test_emails_endpoint_lists_captured_mail_of_recipient()
    {
        var to = NewAddress();
        await SendAsync(to, "Thư một");
        await SendAsync(NewAddress(), "Thư người khác");
        await SendAsync(to.ToUpperInvariant(), "Thư hai");

        var response = await factory.CreateClient().GetAsync($"/api/test/emails?to={Uri.EscapeDataString(to)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var mails = json.RootElement.EnumerateArray().ToList();
        Assert.Equal(new[] { "Thư một", "Thư hai" }, mails.Select(m => m.GetProperty("subject").GetString()).ToList());
        Assert.Equal("Thân thư Thư một", mails[0].GetProperty("textBody").GetString());
        Assert.Equal(to, mails[0].GetProperty("to").GetString());
        Assert.True(mails[0].TryGetProperty("sentAt", out _));
        Assert.False(mails[0].TryGetProperty("htmlBody", out _));
    }

    // @ADR-f01-p1-tai-khoan-hoc-vien-007: FailNext mô phỏng dịch vụ email lỗi đúng một lần
    [Fact]
    public async Task FailNext_fails_exactly_one_send_and_captures_nothing()
    {
        var to = NewAddress();
        factory.Outbox.FailNext = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(to, "Lỗi"));
        Assert.False(factory.Outbox.FailNext);
        Assert.DoesNotContain(factory.Outbox.All, m => m.To == to);

        await SendAsync(to, "Lần sau");
        var mail = await factory.Outbox.WaitForAsync(to);
        Assert.Equal("Lần sau", mail.Subject);
    }
}
