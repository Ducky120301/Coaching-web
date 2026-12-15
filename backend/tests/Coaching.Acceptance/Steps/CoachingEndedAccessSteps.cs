using System.Net;
using System.Net.Http.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Auth;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// @BR-f01-p1-tai-khoan-hoc-vien-028: kết thúc coaching thu hồi các phiên đang có; học viên vẫn đăng nhập lại, gia hạn phiên
/// và xem lịch sử (chỉ đọc); Tạm dừng không ảnh hưởng.
/// </summary>
[Binding]
public sealed class CoachingEndedAccessSteps(AcceptanceContext ctx, StudentApi api, AccountApi account)
{
    [When(@"^coach đổi trạng thái coaching của học viên đó sang ""([^""]*)""$")]
    public async Task CoachChangesStatus(string label)
    {
        await api.LoginCoachAsync();
        var changed = await api.TryChangeStatusAsync(AccountApi.StudentName, StudentApi.CoachingStatuses[label], "Kịch bản tài khoản");
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
    }

    [Then("học viên đó đăng nhập được web học viên bằng mật khẩu riêng")]
    public async Task StudentCanLogIn()
    {
        await account.StudentLoginAsync(account.OwnPassword!);
        await account.AssertStudentSessionAsync();
    }

    [Then("phiên đăng nhập mới của học viên đó gia hạn được")]
    public async Task NewSessionRefreshes()
    {
        var refresh = await ctx.PostJsonAsync("/api/auth/refresh", new { refreshToken = ctx.Tokens!.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        ctx.Tokens = (await refresh.Content.ReadFromJsonAsync<AuthTokens>())!;
    }

    [Then("học viên đó vẫn xem được lịch sử review và tiến độ của mình")]
    public async Task StudentStillReadsHistory()
    {
        foreach (var path in new[] { "/api/client/me/reviews", "/api/client/me/progress", "/api/client/me/phase-conclusions" })
        {
            var response = await ctx.GetAsync(path, ctx.Tokens!.AccessToken);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} → {(int)response.StatusCode}");
        }
    }
}
