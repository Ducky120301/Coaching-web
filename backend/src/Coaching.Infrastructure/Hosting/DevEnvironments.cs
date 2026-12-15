using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Coaching.Infrastructure.Hosting;

/// <summary>
/// @ADR-f01-p1-tai-khoan-hoc-vien-007: môi trường dev/e2e — Development (dotnet run), Local (docker compose dev/e2e),
/// Testing (host test). Chỉ ở đây mới được bật Capture, endpoint test và bỏ qua kiểm khóa/mật khẩu mẫu.
/// </summary>
public static class DevEnvironments
{
    public const string Local = "Local";
    public const string Testing = "Testing";

    public static readonly IReadOnlyList<string> Names = [Environments.Development, Local, Testing];

    public static bool Contains(IHostEnvironment environment) =>
        Names.Any(name => string.Equals(name, environment.EnvironmentName, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Cờ bật endpoint chỉ dành cho test (GET /api/test/emails). Mặc định TẮT; dev/e2e phải đặt rõ
/// <c>TestEndpoints:Enabled=true</c> (env <c>TestEndpoints__Enabled</c>) VÀ chạy ở môi trường dev/e2e.
/// </summary>
public static class TestEndpoints
{
    public const string EnabledKey = "TestEndpoints:Enabled";

    public static bool IsEnabled(IConfiguration configuration) => configuration.GetValue(EnabledKey, false);
}
