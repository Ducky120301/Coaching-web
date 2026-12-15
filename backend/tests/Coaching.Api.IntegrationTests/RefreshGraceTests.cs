using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Auth;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class RefreshGraceTests(ApiFactory factory)
{
    private async Task<HttpResponseMessage> Refresh(string token) =>
        await factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(token));

    private async Task<AuthTokens> RefreshOk(string token)
    {
        var response = await Refresh(token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthTokens>())!;
    }

    // @ADR-f00-codebase-003
    [Fact]
    public async Task Repeated_grace_replays_keep_a_single_live_refresh_token()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var rt1 = await factory.LoginAsync(email, password);
        var rt2 = await RefreshOk(rt1.RefreshToken);
        _ = rt2;
        _ = await RefreshOk(rt1.RefreshToken);
        var replay2 = await RefreshOk(rt1.RefreshToken);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var live = await db.RefreshTokens.CountAsync(t => t.UserId == rt1.User.Id && t.RevokedAt == null);
            Assert.Equal(1, live);
        }

        // Mã cũ trong 30s vẫn được chấp nhận (grace) nhưng luôn chỉ còn một nhánh sống.
        await RefreshOk(replay2.RefreshToken);
    }

    // Xoay vòng nguyên tử: nhiều request gia hạn cùng một mã chạy song song không tạo ra hai phiên sống, không thu hồi mọi phiên
    [Fact]
    public async Task Concurrent_refreshes_with_same_token_keep_a_single_live_refresh_token()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var login = await factory.LoginAsync(email, password);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Refresh(login.RefreshToken)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.RefreshTokens.CountAsync(t => t.UserId == login.User.Id && t.RevokedAt == null));
        Assert.Equal(0, await db.RefreshTokens.CountAsync(t => t.UserId == login.User.Id
            && t.RevokedReason == Coaching.Infrastructure.Identity.RefreshTokenRevokedReason.ReuseDetected));
    }

    // @BR-f00-codebase-013
    [Fact]
    public async Task Logout_replay_does_not_revoke_other_sessions()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var a = await factory.LoginAsync(email, password);
        var b = await factory.LoginAsync(email, password);

        var logout = await factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new RefreshRequest(a.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(a.RefreshToken)).StatusCode);
        await RefreshOk(b.RefreshToken);
    }

    // @BR-f00-codebase-013: đăng xuất bằng mã vừa bị xoay (trong 30s) → lá sống của chuỗi cũng bị thu hồi, không còn phiên sống
    [Fact]
    public async Task Logout_with_just_rotated_token_revokes_the_live_successor()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var a = await factory.LoginAsync(email, password);
        var other = await factory.LoginAsync(email, password);
        var rotated = await RefreshOk(a.RefreshToken);

        var logout = await factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new RefreshRequest(a.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(rotated.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(a.RefreshToken)).StatusCode);
        await RefreshOk(other.RefreshToken); // phiên khác không bị ảnh hưởng
    }

    // @BR-f00-codebase-013: đăng xuất và gia hạn cùng mã chạy song song → không còn phiên sống nào của chuỗi đó
    [Fact]
    public async Task Concurrent_logout_and_refresh_leave_no_live_token_in_the_chain()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var login = await factory.LoginAsync(email, password);

        var refresh = Refresh(login.RefreshToken);
        var logout = factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new RefreshRequest(login.RefreshToken));
        await Task.WhenAll(refresh, logout);

        Assert.Equal(HttpStatusCode.NoContent, (await logout).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(0, await db.RefreshTokens.CountAsync(t => t.UserId == login.User.Id && t.RevokedAt == null));
    }

    // @BR-f00-codebase-011
    [Fact]
    public async Task Grace_replay_does_not_revoke_other_sessions()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var a = await factory.LoginAsync(email, password);
        var b = await factory.LoginAsync(email, password);

        await RefreshOk(a.RefreshToken);
        await RefreshOk(a.RefreshToken);

        await RefreshOk(b.RefreshToken);
    }

    // @BR-f00-codebase-007 @BR-f00-codebase-010: khóa đăng nhập không làm chết phiên đang có
    [Fact]
    public async Task Refresh_still_works_while_account_is_locked_by_failed_logins()
    {
        var (email, password) = await factory.CreateStudentAsync();
        var tokens = await factory.LoginAsync(email, password);

        for (var i = 0; i < 5; i++)
            await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "wrong-password", ClientApp.Client));
        var locked = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password, ClientApp.Client));
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);

        await RefreshOk(tokens.RefreshToken);
    }
}
