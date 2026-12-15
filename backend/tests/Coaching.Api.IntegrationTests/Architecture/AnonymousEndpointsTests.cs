using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Architecture;

/// <summary>Fallback policy bắt buộc đăng nhập; chỉ đúng danh sách endpoint công khai được [AllowAnonymous].</summary>
[Collection(ApiCollection.Name)]
public sealed class AnonymousEndpointsTests(ApiFactory factory)
{
    private static readonly string[] ExpectedAnonymous =
    [
        "api/auth/activate",
        "api/auth/forgot-password",
        "api/auth/login",
        "api/auth/logout",
        "api/auth/refresh",
        "api/auth/reset-password",
        "api/test/emails", // chỉ có khi Capture + TestEndpoints:Enabled (host test bật cả hai)
        "health",
    ];

    private IReadOnlyList<RouteEndpoint> Endpoints() =>
        factory.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>().ToList();

    [Fact]
    public void Only_public_endpoints_allow_anonymous()
    {
        var anonymous = Endpoints()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.TrimStart('/'))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(ExpectedAnonymous, anonymous);
    }

    [Fact]
    public async Task Fallback_policy_requires_authenticated_user()
    {
        var options = factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AuthorizationOptions>>().Value;
        var provider = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();

        var fallback = await provider.GetFallbackPolicyAsync();

        Assert.NotNull(fallback);
        Assert.Contains(fallback!.Requirements,
            r => r is Microsoft.AspNetCore.Authorization.Infrastructure.DenyAnonymousAuthorizationRequirement);
        Assert.Same(options.FallbackPolicy, fallback);
    }
}
