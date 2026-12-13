namespace Coaching.Acceptance.Support;

/// <summary>
/// F10: lệnh tạm dừng / tiếp tục / gia hạn / kết thúc kèm kết luận bằng phiên coach (hoặc token khác). Lệnh ghi ctx.LastResponse (qua
/// PhaseLifecycleApi.PostAsync); trước lệnh nhớ số dòng lịch sử của phase để Then "không có dòng mới".
/// </summary>
public sealed class PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts)
{
    private string? _otherCoachToken;

    /// <summary>Số dòng lịch sử của phase vừa nhận lệnh, đọc ngay trước lệnh.</summary>
    public int HistoryBefore { get; private set; }

    public async Task RememberHistoryAsync(string phase) => HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;

    // @BR-f10-chuyen-phase-014: POST …/pause { version, reason }
    public async Task<HttpResponseMessage> PauseAsync(string phase, string? reason = null, string? accessToken = null)
    {
        await RememberHistoryAsync(phase);
        return await lifecycle.PostAsync(phase, "pause", new Dictionary<string, object?> { ["reason"] = reason }, accessToken);
    }

    /// <summary>NFR-f10-chuyen-phase-001: token của một coach không phụ trách học viên (tạo một lần mỗi scenario).</summary>
    public async Task<string> OtherCoachTokenAsync()
    {
        if (_otherCoachToken is not null)
            return _otherCoachToken;
        var email = $"coach-{Guid.NewGuid():N}@acceptance.local";
        await accounts.CreateCoachAccountAsync(email);
        _otherCoachToken = (await ctx.LoginOkAsync(email, "Coach@12345", "admin")).AccessToken;
        return _otherCoachToken;
    }
}
