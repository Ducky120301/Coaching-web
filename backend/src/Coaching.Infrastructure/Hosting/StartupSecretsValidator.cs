using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Coaching.Infrastructure.Hosting;

/// <summary>
/// Chặn khởi động khi bí mật còn là giá trị mẫu. Ngoài Development/Local/Testing: khóa ký JWT phải có, dài ≥ 32 byte
/// và không phải khóa mẫu từng có trong repo; mật khẩu admin (và học viên demo khi bật) không phải mật khẩu mẫu;
/// chuỗi kết nối không còn chỗ CHANGE_ME. Dev/e2e được dùng giá trị mẫu cho tiện.
/// </summary>
public static class StartupSecretsValidator
{
    public const int MinSigningKeyBytes = 32;

    /// <summary>Dấu hiệu chỗ cần thay trong deploy/.env.example.</summary>
    public const string PlaceholderMarker = "CHANGE_ME";

    // Khóa ký từng xuất hiện trong repo (appsettings.Development, .env.example cũ, CI e2e, host test) — ai đọc repo cũng biết.
    private static readonly string[] KnownSampleSigningKeys =
    [
        "dev-only-signing-key-change-me-0123456789abcdef",
        "local-dev-signing-key-change-me-0123456789",
        "e2e-ci-signing-key-not-a-secret-0123456789abcdef",
        "integration-test-signing-key-0123456789abcdef",
        "acceptance-signing-key-0123456789abcdef",
    ];

    // Mật khẩu mẫu từng xuất hiện trong repo (appsettings.Development, .env.example cũ, CI e2e, e2e/support/env.ts).
    private static readonly string[] KnownSamplePasswords = ["Admin@12345", "Demo@12345"];

    /// <summary>Danh sách vấn đề (rỗng = hợp lệ). Môi trường dev/e2e luôn hợp lệ.</summary>
    public static IReadOnlyList<string> Validate(IConfiguration configuration, IHostEnvironment environment)
    {
        if (DevEnvironments.Contains(environment))
            return [];

        var problems = new List<string>();

        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey))
            problems.Add("Thiếu Jwt:SigningKey.");
        else if (Encoding.UTF8.GetByteCount(signingKey) < MinSigningKeyBytes)
            problems.Add($"Jwt:SigningKey phải dài ít nhất {MinSigningKeyBytes} byte.");
        else if (IsSample(signingKey, KnownSampleSigningKeys))
            problems.Add("Jwt:SigningKey đang là khóa mẫu — hãy đặt khóa ngẫu nhiên riêng.");

        if (configuration["AdminSeed:Password"] is { Length: > 0 } adminPassword && IsSample(adminPassword, KnownSamplePasswords))
            problems.Add("AdminSeed:Password đang là mật khẩu mẫu — hãy đặt mật khẩu riêng.");

        if (configuration.GetValue("DemoSeed:Enabled", false)
            && configuration["DemoSeed:Password"] is { Length: > 0 } demoPassword && IsSample(demoPassword, KnownSamplePasswords))
            problems.Add("DemoSeed:Password đang là mật khẩu mẫu — hãy đặt mật khẩu riêng.");

        if (configuration.GetConnectionString("Default") is { } connectionString
            && connectionString.Contains(PlaceholderMarker, StringComparison.OrdinalIgnoreCase))
            problems.Add("ConnectionStrings:Default còn giá trị mẫu CHANGE_ME.");

        return problems;
    }

    /// <summary>Có vấn đề → dừng khởi động (không in giá trị bí mật).</summary>
    public static void EnsureValid(IConfiguration configuration, IHostEnvironment environment)
    {
        var problems = Validate(configuration, environment);
        if (problems.Count > 0)
            throw new InvalidOperationException(
                $"Cấu hình bí mật không an toàn ở môi trường '{environment.EnvironmentName}': {string.Join(" ", problems)} " +
                "Hệ thống không khởi động.");
    }

    private static bool IsSample(string value, IEnumerable<string> samples) =>
        value.Contains(PlaceholderMarker, StringComparison.OrdinalIgnoreCase)
        || samples.Any(sample => string.Equals(sample, value.Trim(), StringComparison.Ordinal));
}
