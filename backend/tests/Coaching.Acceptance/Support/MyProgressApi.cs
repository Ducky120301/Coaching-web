using System.Net;
using System.Text.Json;
using Coaching.Application.Client;

namespace Coaching.Acceptance.Support;

/// <summary>F13: GET /api/client/me/progress của học viên đăng nhập web học viên (MyPlanApi.Me) — hoặc bằng token coach (NFR-f13-tien-do-hoc-vien-001).</summary>
public sealed class MyProgressApi(AcceptanceContext ctx, MyPlanApi myPlan, StudentApi students)
{
    public const string Url = "/api/client/me/progress";

    public MyProgressDto Last { get; private set; } = default!;

    public string LastJson { get; private set; } = "";

    public HttpStatusCode? LastStatus { get; private set; }

    public async Task ViewAsync(string? fullName = null)
    {
        var response = await myPlan.GetAsync(Url, fullName);
        await KeepAsync(response);
        Assert.True(response.StatusCode == HttpStatusCode.OK, LastJson);
    }

    /// <summary>Coach gọi chức năng phía học viên bằng token coach (như "coach xem trang hôm nay dành cho học viên" của F11).</summary>
    public async Task ViewAsCoachAsync() => await KeepAsync(await ctx.GetAsync(Url, students.AdminToken));

    private async Task KeepAsync(HttpResponseMessage response)
    {
        LastStatus = response.StatusCode;
        LastJson = await response.Content.ReadAsStringAsync();
        if (response.StatusCode == HttpStatusCode.OK)
            Last = JsonSerializer.Deserialize<MyProgressDto>(LastJson, JsonSerializerOptions.Web)!;
    }
}
