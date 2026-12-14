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

    /// <summary>Reps của lệnh PUT set gần nhất (để phân biệt reps thập phân bị model binding từ chối với reps nguyên ngoài khoảng).</summary>
    public decimal? LastReps { get; private set; }

    /// <summary>Nhật ký gần nhất đọc được (null khi lần đọc gần nhất không 200).</summary>
    public MySessionLogDto? LastLog { get; private set; }

    public async Task<HttpResponseMessage> TrySessionLogAsync(DateOnly date, string? fullName = null)
    {
        var response = await myPlan.GetAsync(SessionLogUrl(date), fullName);
        LastResponse = response;
        LastLog = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<MySessionLogDto>() : null;
        return response;
    }

    public static string SetUrl(DateOnly date, int slot, int setNumber) => $"{SessionLogUrl(date)}/exercises/{slot}/sets/{setNumber}";

    /// <summary>Mã lỗi (ProblemDetails.code) của phản hồi ghi gần nhất; null khi thành công hoặc lỗi ràng buộc dữ liệu của model binding (không có code).</summary>
    public Task<string?> LastErrorAsync() =>
        LastResponse is null || LastResponse.IsSuccessStatusCode ? Task.FromResult<string?>(null) : StudentApi.ErrorCodeAsync(LastResponse);

    /// <summary>
    /// Slot của bài theo tên trong nhật ký / buổi dự kiến của ngày (đọc bằng GET, không đổi <see cref="LastLog"/>). Bài không có trong buổi → 99 (API trả
    /// training_log.exercise_not_found); ngày không có buổi → 1 (API trả training_log.no_session trước khi xét bài).
    /// </summary>
    public async Task<int> SlotOfAsync(DateOnly date, string exercise, string? fullName = null)
    {
        var response = await myPlan.GetAsync(SessionLogUrl(date), fullName);
        if (response.StatusCode != HttpStatusCode.OK)
            return 1;
        var log = (await response.Content.ReadFromJsonAsync<MySessionLogDto>())!;
        return log.Exercises.FirstOrDefault(e => e.Name == exercise)?.Slot ?? 99;
    }

    /// <summary>PUT một set bằng token học viên (kg / reps là số JSON; reps thập phân để thử lỗi dữ liệu). Nhớ phản hồi.</summary>
    public async Task<HttpResponseMessage> PutSetAsync(DateOnly date, string exercise, int setNumber, decimal? kg, decimal? reps, string? fullName = null)
    {
        var slot = await SlotOfAsync(date, exercise, fullName);
        LastReps = reps;
        LastResponse = await myPlan.SendAsync(HttpMethod.Put, SetUrl(date, slot, setNumber), new { kg, reps }, fullName);
        return LastResponse;
    }

    /// <summary>Như <see cref="PutSetAsync"/> nhưng phải thành công (200).</summary>
    public async Task SaveSetOkAsync(DateOnly date, string exercise, int setNumber, decimal? kg, decimal? reps, string? fullName = null)
    {
        var response = await PutSetAsync(date, exercise, setNumber, kg, reps, fullName);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    public async Task<HttpResponseMessage> DeleteSetAsync(DateOnly date, string exercise, int setNumber, string? fullName = null)
    {
        var slot = await SlotOfAsync(date, exercise, fullName);
        LastResponse = await myPlan.SendAsync(HttpMethod.Delete, SetUrl(date, slot, setNumber), null, fullName);
        return LastResponse;
    }

    public static string ExerciseUrl(DateOnly date, int slot) => $"{SessionLogUrl(date)}/exercises/{slot}";

    public static string StatusUrl(DateOnly date) => $"{SessionLogUrl(date)}/status";

    /// <summary>Ngày của lệnh PUT RIR / ghi chú / trạng thái gần nhất (để bước Then đọc lại đúng nhật ký).</summary>
    public DateOnly? LastDate { get; private set; }

    /// <summary>PUT RIR thực tế + ghi chú của một bài (thay cả hai — như thân API). Nhớ phản hồi.</summary>
    public async Task<HttpResponseMessage> SaveExerciseAsync(DateOnly date, string exercise, string? actualRir, string? note, string? fullName = null)
    {
        var slot = await SlotOfAsync(date, exercise, fullName);
        LastDate = date;
        LastResponse = await myPlan.SendAsync(HttpMethod.Put, ExerciseUrl(date, slot), new { actualRir, note }, fullName);
        return LastResponse;
    }

    /// <summary>Như <see cref="SaveExerciseAsync"/> nhưng phải thành công (200).</summary>
    public async Task SaveExerciseOkAsync(DateOnly date, string exercise, string? actualRir, string? note)
    {
        var response = await SaveExerciseAsync(date, exercise, actualRir, note);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    /// <summary>PUT trạng thái buổi ("Draft" | "Completed" | "Skipped"). Nhớ phản hồi.</summary>
    public async Task<HttpResponseMessage> SetStatusAsync(DateOnly date, string status, string? fullName = null)
    {
        LastDate = date;
        LastResponse = await myPlan.SendAsync(HttpMethod.Put, StatusUrl(date), new { status }, fullName);
        return LastResponse;
    }

    /// <summary>Như <see cref="SetStatusAsync"/> nhưng phải thành công (200).</summary>
    public async Task SetStatusOkAsync(DateOnly date, string status)
    {
        var response = await SetStatusAsync(date, status);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    public async Task<MySessionLogDto> SessionLogAsync(DateOnly date)
    {
        var response = await TrySessionLogAsync(date);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return LastLog!;
    }

    public static string CheckInUrl(DateOnly date) => $"/api/client/me/check-ins/{date:yyyy-MM-dd}";

    /// <summary>Check-in gần nhất đọc được (null khi lần đọc gần nhất không 200).</summary>
    public MyCheckInDto? LastCheckIn { get; private set; }

    /// <summary>GET check-in của ngày bằng token học viên. Nhớ phản hồi.</summary>
    public async Task<HttpResponseMessage> TryCheckInAsync(DateOnly date, string? fullName = null)
    {
        var response = await myPlan.GetAsync(CheckInUrl(date), fullName);
        LastResponse = response;
        LastCheckIn = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<MyCheckInDto>() : null;
        return response;
    }

    public async Task<MyCheckInDto> CheckInAsync(DateOnly date, string? fullName = null)
    {
        var response = await TryCheckInAsync(date, fullName);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return LastCheckIn!;
    }

    /// <summary>PUT check-in của ngày (thân JSON do bước dựng — số thập phân giữ nguyên để thử lỗi dữ liệu). Nhớ phản hồi.</summary>
    public async Task<HttpResponseMessage> SaveCheckInAsync(DateOnly date, IReadOnlyDictionary<string, object?> body, string? fullName = null)
    {
        LastResponse = await myPlan.SendAsync(HttpMethod.Put, CheckInUrl(date), body, fullName);
        return LastResponse;
    }

    /// <summary>Như <see cref="SaveCheckInAsync"/> nhưng phải thành công (200).</summary>
    public async Task SaveCheckInOkAsync(DateOnly date, IReadOnlyDictionary<string, object?> body, string? fullName = null)
    {
        var response = await SaveCheckInAsync(date, body, fullName);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }
}
