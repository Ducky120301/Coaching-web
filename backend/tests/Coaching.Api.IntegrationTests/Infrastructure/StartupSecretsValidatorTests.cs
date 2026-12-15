using Coaching.Infrastructure.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Coaching.Api.IntegrationTests.Infrastructure;

/// <summary>Ngoài dev/e2e, API không khởi động với khóa JWT / mật khẩu admin mẫu.</summary>
public sealed class StartupSecretsValidatorTests
{
    private const string StrongKey = "q7Vn2xR9mK4pL8sT1wY6zB3cF5hJ0dG2aE7uI9oP4rS=";
    private const string StrongPassword = "Kx9!long-and-unique";

    private static IReadOnlyList<string> Validate(string environment, Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return StartupSecretsValidator.Validate(configuration, new HostingEnvironment { EnvironmentName = environment });
    }

    private static Dictionary<string, string?> Valid() => new()
    {
        ["Jwt:SigningKey"] = StrongKey,
        ["AdminSeed:Password"] = StrongPassword,
        ["ConnectionStrings:Default"] = "Server=db;Database=Coaching;User Id=sa;Password=Real_Passw0rd!",
    };

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Strong_secrets_pass(string environment) => Assert.Empty(Validate(environment, Valid()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-key-31-bytes-xxxxxxxxxxxx")]
    [InlineData("CHANGE_ME_jwt_signing_key_at_least_32_bytes")]
    [InlineData("local-dev-signing-key-change-me-0123456789")]
    [InlineData("dev-only-signing-key-change-me-0123456789abcdef")]
    [InlineData("e2e-ci-signing-key-not-a-secret-0123456789abcdef")]
    public void Missing_short_or_sample_signing_key_is_rejected_in_production(string? key)
    {
        var settings = Valid();
        settings["Jwt:SigningKey"] = key;

        var problem = Assert.Single(Validate("Production", settings));
        Assert.Contains("Jwt:SigningKey", problem);
    }

    [Fact]
    public void Key_length_is_counted_in_bytes()
    {
        var settings = Valid();
        settings["Jwt:SigningKey"] = new string('ộ', 11); // 11 ký tự nhưng 33 byte UTF-8

        Assert.Empty(Validate("Production", settings));
    }

    [Theory]
    [InlineData("Admin@12345")]
    [InlineData("CHANGE_ME_admin_password")]
    public void Sample_admin_password_is_rejected_in_production(string password)
    {
        var settings = Valid();
        settings["AdminSeed:Password"] = password;

        var problem = Assert.Single(Validate("Production", settings));
        Assert.Contains("AdminSeed:Password", problem);
    }

    [Fact]
    public void Sample_demo_password_is_rejected_only_when_demo_seed_enabled()
    {
        var settings = Valid();
        settings["DemoSeed:Password"] = "Demo@12345";
        Assert.Empty(Validate("Production", settings));

        settings["DemoSeed:Enabled"] = "true";
        Assert.Contains("DemoSeed:Password", Assert.Single(Validate("Production", settings)));
    }

    [Fact]
    public void Placeholder_in_connection_string_is_rejected()
    {
        var settings = Valid();
        settings["ConnectionStrings:Default"] = "Server=db;Password=CHANGE_ME_Sa_Passw0rd!";

        Assert.Contains("ConnectionStrings:Default", Assert.Single(Validate("Production", settings)));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Local")]
    [InlineData("Testing")]
    public void Dev_environments_may_use_sample_values(string environment)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "local-dev-signing-key-change-me-0123456789",
            ["AdminSeed:Password"] = "Admin@12345",
        };

        Assert.Empty(Validate(environment, settings));
    }
}

[Collection(ApiCollection.Name)]
public sealed class StartupSecretsGuardTests(ApiFactory factory)
{
    // Host thật ở Staging với khóa JWT mẫu → không khởi động, thông báo không chứa giá trị khóa
    [Fact]
    public void Sample_signing_key_outside_dev_environments_stops_startup()
    {
        const string sampleKey = "local-dev-signing-key-change-me-0123456789";
        var ex = Assert.ThrowsAny<Exception>(() =>
        {
            using var host = factory.WithWebHostBuilder(b =>
            {
                b.UseEnvironment(Environments.Staging);
                b.UseSetting("Email:Provider", "Log");
                b.UseSetting("TestEndpoints:Enabled", "false");
                b.UseSetting("Jwt:SigningKey", sampleKey);
            });
            host.CreateClient();
        });

        Assert.Contains("Jwt:SigningKey", ex.ToString());
        Assert.DoesNotContain(sampleKey, ex.ToString());
    }
}
