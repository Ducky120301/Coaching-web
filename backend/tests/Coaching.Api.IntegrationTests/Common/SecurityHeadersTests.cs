using System.Net;

namespace Coaching.Api.IntegrationTests.Common;

[Collection(ApiCollection.Name)]
public sealed class SecurityHeadersTests(ApiFactory factory)
{
    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    [Fact]
    public async Task Successful_response_has_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Error_response_has_security_headers()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/students");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    // Ngoài Development: phản hồi HTTPS (sau proxy TLS) có HSTS
    [Fact]
    public async Task Https_response_has_hsts_outside_development()
    {
        var client = factory.CreateClient();
        client.BaseAddress = new Uri("https://api.test");

        var response = await client.GetAsync("/health");

        Assert.StartsWith("max-age=", Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }
}
