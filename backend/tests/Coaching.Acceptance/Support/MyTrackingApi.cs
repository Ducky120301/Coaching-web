using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Client;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F12: học viên đọc / ghi nhật ký buổi tập bằng token của "học viên đó" (đăng nhập qua <see cref="MyPlanApi"/> — nhớ body mọi GET để kiểm
/// NFR-f12-nhat-ky-checkin-002). Task 7–9 thêm phương thức ghi set, RIR, trạng thái, check-in.
/// </summary>
public sealed class MyTrackingApi(MyPlanApi myPlan)
{
    public static string SessionLogUrl(DateOnly date) => $"/api/client/me/session-logs/{date:yyyy-MM-dd}";

    /// <summary>Phản hồi gần nhất của API nhật ký / check-in học viên.</summary>
    public HttpResponseMessage? LastResponse { get; private set; }

    /// <summary>Nhật ký gần nhất đọc được (null khi lần đọc gần nhất không 200).</summary>
    public MySessionLogDto? LastLog { get; private set; }

    public async Task<HttpResponseMessage> TrySessionLogAsync(DateOnly date, string? fullName = null)
    {
        var response = await myPlan.GetAsync(SessionLogUrl(date), fullName);
        LastResponse = response;
        LastLog = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<MySessionLogDto>() : null;
        return response;
    }

    public async Task<MySessionLogDto> SessionLogAsync(DateOnly date)
    {
        var response = await TrySessionLogAsync(date);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return LastLog!;
    }
}
