using Coaching.Api.Auth;
using Coaching.Api.Common;
using Coaching.Api.Controllers;
using Coaching.Application;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure;
using Coaching.Infrastructure.Emailing;
using Coaching.Infrastructure.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddJwtAuth(builder.Configuration);
builder.Services.AddCoachingRateLimiting(builder.Configuration);
// @ADR-f00-codebase-004: mặc định lấy hop cuối X-Forwarded-For (ForwardLimit = 1; nginx compose nối IP thật vào cuối).
// Chỉ tin X-Forwarded-For khi kết nối tới từ proxy đã biết: mặc định loopback + mạng riêng (nginx trong mạng docker compose);
// gọi thẳng API từ IP công khai thì header bị bỏ qua → không tự chọn được bucket giới hạn theo IP.
// Chỉnh bằng cấu hình: ForwardedHeaders:ForwardLimit, ForwardedHeaders:KnownProxies:N (IP), ForwardedHeaders:KnownNetworks:N (CIDR).
// Khai KnownProxies/KnownNetworks thì THAY danh sách mặc định (vd. Render: proxy ngoài, container không gọi thẳng được → 0.0.0.0/0, ::/0).
var forwarded = builder.Configuration.GetSection("ForwardedHeaders");
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = forwarded.GetValue("ForwardLimit", 1);
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    var proxies = forwarded.GetSection("KnownProxies").Get<string[]>() ?? [];
    var networks = forwarded.GetSection("KnownNetworks").Get<string[]>() ?? [];
    if (proxies.Length == 0 && networks.Length == 0)
        networks = ForwardedDefaults.PrivateNetworks;
    foreach (var proxy in proxies)
        options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    foreach (var network in networks)
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
});

// @ADR-f01-p1-tai-khoan-hoc-vien-007: chốt 2 — /api/test/emails chỉ tồn tại khi Email:Provider=Capture VÀ bật rõ
// TestEndpoints:Enabled=true (cả hai chỉ hợp lệ ở môi trường dev/e2e — AddInfrastructure dừng khởi động nếu bật sai chỗ)
var captureEmails = EmailProviders.IsCapture(builder.Configuration) && TestEndpoints.IsEnabled(builder.Configuration);
builder.Services.AddControllers()
    .ConfigureApplicationPartManager(parts =>
    {
        if (!captureEmails)
            parts.FeatureProviders.Add(new ExcludeControllersFeatureProvider(typeof(TestEmailsController)));
    })
    .ConfigureApiBehaviorOptions(options =>
    // Lỗi model-binding tự động của [ApiController] cũng phải là ProblemDetails có `code` + tiêu đề tiếng Việt, giữ `errors`.
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Dữ liệu gửi lên không hợp lệ.",
            Type = "request.invalid",
        };
        problem.Extensions["code"] = "request.invalid";
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest };
    });
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (app.Configuration.GetValue("Database:SeedOnStartup", true))
    await app.Services.InitializeDatabaseAsync();

app.UseForwardedHeaders();
// Header bảo mật cho mọi phản hồi API (kể cả lỗi — đặt lúc bắt đầu ghi phản hồi, sau khi exception handler xóa header)
app.Use((context, next) =>
{
    context.Response.OnStarting(static state =>
    {
        var headers = ((HttpContext)state).Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        return Task.CompletedTask;
    }, context);
    return next(context);
});
// HSTS chỉ gửi kèm phản hồi HTTPS (X-Forwarded-Proto=https từ proxy TLS); không áp ở máy dev
if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

await app.RunAsync();

/// <summary>Cho WebApplicationFactory trong integration test.</summary>
public partial class Program;

/// <summary>Proxy mặc định được tin X-Forwarded-For: loopback + mạng riêng (RFC 1918, ULA IPv6).</summary>
internal static class ForwardedDefaults
{
    public static readonly string[] PrivateNetworks =
        ["127.0.0.0/8", "::1/128", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"];
}
