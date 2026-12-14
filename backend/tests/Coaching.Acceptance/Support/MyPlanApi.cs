using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Identity;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F11: học viên dùng web học viên — tạo học viên đăng nhập được (tên do scenario đặt), gọi /api/client/me/* bằng token học viên (đăng nhập lại mỗi lần
/// vì "hôm nay là …" có thể tua lùi = dựng lại host, token cũ hết dùng), dựng phase cho học viên (API coach + PhaseStateSeeder), phiên bản qua method
/// nghiệp vụ. Nhớ body mọi GET phía học viên (NFR-f11-hom-nay-lich-dinh-duong-002).
/// </summary>
public sealed class MyPlanApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises, PhaseStateSeeder seeder)
{
    public const string TodayUrl = "/api/client/me/today";

    public const string StudentPassword = "Student@123";

    public const string DefaultExercise = "Bench press";

    private readonly Dictionary<string, string> _emails = new();

    private string? _me;

    /// <summary>"Học viên đó" của living doc F11 — học viên đã đăng nhập ở Background.</summary>
    public string Me => _me ?? throw new InvalidOperationException("Scenario chưa có học viên đăng nhập web học viên.");

    /// <summary>Scenario đã có "học viên đó" của web học viên chưa (file coach F09 không có — "học viên đó" là học viên của Background).</summary>
    public bool HasMe => _me is not null;

    public List<string> Received { get; } = [];

    public MyTodayDto? LastToday { get; private set; }

    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>Tài khoản học viên (mật khẩu riêng, Đã kích hoạt) + hồ sơ Student của coach seed; ghi vào StudentApi.Ids; đăng nhập coach nếu chưa.</summary>
    public async Task<Guid> SignUpAsync(string fullName)
    {
        if (students.AdminToken is null)
            await students.LoginCoachAsync();
        var email = $"hv-{Guid.NewGuid():N}@acceptance.local";
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        var created = await users.CreateAsync(user, StudentPassword);
        if (!created.Succeeded)
            throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, Roles.Student);

        var db = sp.GetRequiredService<AppDbContext>();
        var adminEmail = Email.Create(AcceptanceContext.AdminEmail);
        var coach = await db.Coaches.SingleAsync(c => c.Email == adminEmail);
        var now = sp.GetRequiredService<IClock>().UtcNow;
        var student = Student.Create(coach.Id, user.Id, fullName, Email.Create(email), now);
        student.Activate(now);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        students.Ids[fullName] = student.Id;
        _emails[fullName] = email;
        _me = fullName;
        phases.CurrentStudent = fullName;
        return student.Id;
    }

    public async Task<string> TokenAsync(string? fullName = null)
    {
        var name = fullName ?? Me;
        if (!_emails.TryGetValue(name, out var email))
            email = await EnableLoginAsync(name);
        return (await ctx.LoginOkAsync(email, StudentPassword, "client")).AccessToken;
    }

    /// <summary>
    /// F09: học viên đã có hồ sơ (vd. dựng qua API coach ở Background file coach) nhưng chưa đăng nhập web học viên — đặt mật khẩu riêng + kích hoạt
    /// trực tiếp (như StudentNoteSteps) để gọi được /api/client. Học viên không có trong StudentApi.Ids → lỗi như trước.
    /// </summary>
    private async Task<string> EnableLoginAsync(string fullName)
    {
        if (!students.Ids.TryGetValue(fullName, out var studentId))
            throw new InvalidOperationException($"Học viên \"{fullName}\" chưa đăng nhập web học viên.");
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var student = await db.Students.SingleAsync(s => s.Id == studentId);
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(student.UserId.ToString()))!;
        if (await users.HasPasswordAsync(user))
            Assert.True((await users.RemovePasswordAsync(user)).Succeeded);
        Assert.True((await users.AddPasswordAsync(user, StudentPassword)).Succeeded);
        if (student.AccountStatus != AccountStatus.Activated)
        {
            // kích hoạt trước hành động đầu tiên của học viên (một phút trước đồng hồ) — không trùng thời điểm với bản nộp đầu tiên trong hoạt động
            // gần đây (@BR-f09-review-tuan-059: cùng thời điểm thì "account" đứng trước "reviewSubmitted")
            student.Activate(sp.GetRequiredService<IClock>().UtcNow.AddMinutes(-1));
            await db.SaveChangesAsync();
        }
        _emails[fullName] = user.Email!;
        return user.Email!;
    }

    /// <summary>GET bằng token học viên (ghi ctx.LastResponse) và nhớ body.</summary>
    public async Task<HttpResponseMessage> GetAsync(string url, string? fullName = null)
    {
        var token = await TokenAsync(fullName);
        var response = await ctx.GetAsync(url, token);
        Received.Add(await response.Content.ReadAsStringAsync());
        return response;
    }

    /// <summary>Gửi lệnh bằng token học viên (ghi ctx.LastResponse) — Task 6 dùng cho POST dời buổi.</summary>
    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body, string? fullName = null) =>
        await ctx.SendJsonAsync(method, url, body, await TokenAsync(fullName));

    /// <summary>Gửi lệnh bằng token đã lấy sẵn — request song song (NFR-f11-hom-nay-lich-dinh-duong-003) không đăng nhập trong từng task.</summary>
    public Task<HttpResponseMessage> SendWithTokenAsync(HttpMethod method, string url, object? body, string accessToken) =>
        ctx.SendJsonAsync(method, url, body, accessToken);

    public async Task<MyTodayDto> TodayAsync()
    {
        var response = await GetAsync(TodayUrl);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastToday = (await response.Content.ReadFromJsonAsync<MyTodayDto>())!;
        return LastToday;
    }

    public static string WeekUrl(Guid phaseId, int week) => $"/api/client/me/phases/{phaseId}/weeks/{week}";

    public MyWeekDto? LastWeek { get; private set; }

    public HttpStatusCode? LastWeekStatus { get; private set; }

    /// <summary>Ảnh chụp các lần dời của phase ngay trước lệnh dời (Task 6 gọi <see cref="SnapshotMovesAsync"/>).</summary>
    public IReadOnlyList<(DateOnly From, DateOnly To)>? MovesSnapshot { get; private set; }

    public async Task<HttpResponseMessage> TryWeekAsync(Guid phaseId, int week, string? fullName = null)
    {
        var response = await GetAsync(WeekUrl(phaseId, week), fullName);
        LastWeekStatus = response.StatusCode;
        LastWeek = response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<MyWeekDto>() : null;
        return response;
    }

    public async Task<MyWeekDto> WeekAsync(Guid phaseId, int week)
    {
        var response = await TryWeekAsync(phaseId, week);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return LastWeek!;
    }

    /// <summary>Ngày <paramref name="day"/> trong lịch học viên — đọc lần lượt tuần 1, 2… tới tuần chứa ngày đó (luôn đọc mới).</summary>
    public async Task<MyDayDto> DayAsync(Guid phaseId, DateOnly day)
    {
        for (var week = 1; ; week++)
        {
            var response = await TryWeekAsync(phaseId, week);
            Assert.True(response.StatusCode == HttpStatusCode.OK,
                $"Không tuần nào của phase chứa ngày {day:dd/MM/yyyy}: {await response.Content.ReadAsStringAsync()}");
            if (LastWeek!.Days.FirstOrDefault(d => d.Date == day) is { } found)
                return found;
        }
    }

    /// <summary>"Xem giáo án": trang hôm nay + lịch tuần 1 của phase (phase không xem được → LastWeekStatus 404).</summary>
    public async Task ViewPlanAsync(Guid phaseId)
    {
        await TodayAsync();
        await TryWeekAsync(phaseId, 1);
    }

    public async Task RangeAsync(Guid phaseId, DateOnly from, DateOnly to)
    {
        for (var day = from; day <= to; day = day.AddDays(1))
            await DayAsync(phaseId, day);
    }

    public async Task<IReadOnlyList<(DateOnly From, DateOnly To)>> MovesAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.SessionMoves.Where(m => m.PhaseId == phaseId).OrderBy(m => m.FromDate)
            .Select(m => new { m.FromDate, m.ToDate }).ToListAsync();
        return rows.Select(r => (r.FromDate, r.ToDate)).ToList();
    }

    public async Task SnapshotMovesAsync(Guid phaseId) => MovesSnapshot = await MovesAsync(phaseId);

    /// <summary>
    /// Phase của <paramref name="student"/> với lịch tuần (buổi, thứ, một bài mỗi buổi) và chỉ tiêu: nháp ở ngày an toàn qua API coach rồi đặt ngày bắt đầu +
    /// trạng thái bằng DB (PhaseStateSeeder — không lịch sử, không phiên bản). Học viên không Đang coaching được tạm đưa về Đang coaching lúc dựng (API
    /// coach chặn tạo phase cho học viên Đã kết thúc) rồi trả lại trạng thái cũ. Đặt PhaseApi.CurrentStudent / CurrentPhase.
    /// </summary>
    public async Task<Guid> SeedAsync(string student, string phase, DateOnly start, int weeks,
        IReadOnlyList<(string Session, int Weekday, string Exercise)> sessions, PhaseStatus status, int? sessionsPerWeek = null,
        TargetsCommand? targets = null, DateOnly? endedOn = null, DateOnly? pausedOn = null)
    {
        var studentId = await students.EnsureAsync(student);
        var held = await CoachingStatusAsync(studentId);
        if (held != CoachingStatus.Active)
            await SetCoachingAsync(studentId, CoachingStatus.Active);
        try
        {
            var perWeek = sessionsPerWeek ?? Math.Clamp(sessions.Count, 1, 7);
            await phases.CreateOkAsync(student, new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, perWeek, PhaseLifecycleApi.Goal, null));
            var drafts = new List<SessionDraft>();
            foreach (var (session, weekday, exercise) in sessions)
                drafts.Add(PhaseSessionApi.NewSession(session, weekday,
                    exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise))]));
            var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts, Targets = targets });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

            var phaseId = phases.IdOf(phase);
            await seeder.SetStartAsync(phaseId, start);
            switch (status)
            {
                case PhaseStatus.Draft:
                    break;
                case PhaseStatus.Scheduled:
                    await seeder.ScheduledAsync(phaseId, start);
                    break;
                case PhaseStatus.Running:
                    await seeder.RunningAsync(phaseId, start);
                    break;
                case PhaseStatus.Paused:
                    await seeder.RunningAsync(phaseId, start);
                    await seeder.PausedAsync(phaseId, pausedOn ?? throw new ArgumentNullException(nameof(pausedOn)));
                    break;
                case PhaseStatus.Ended:
                    await seeder.EndedAsync(phaseId, start, endedOn ?? throw new ArgumentNullException(nameof(endedOn)));
                    break;
            }
            phases.CurrentStudent = student;
            phases.CurrentPhase = phase;
            return phaseId;
        }
        finally
        {
            if (held != CoachingStatus.Active)
                await SetCoachingAsync(studentId, held);
        }
    }

    /// <summary>
    /// Phiên bản hiệu lực <paramref name="effectiveDate"/> tạo "hôm nay" của scenario qua Phase.CreateVersion (coach phụ trách là người sửa): hiệu lực hôm nay
    /// → áp dụng ngay; sau hôm nay → chờ. Phase dựng bằng DB chưa có phiên bản → Domain tự dựng Bản 1, bản mới là Bản 2. Không ghi lịch sử phase.
    /// </summary>
    /// F13: <paramref name="createdOn"/> = ngày coach tạo phiên bản (khác "hôm nay" của scenario) — không tua đồng hồ.
    public async Task<Guid> CreateVersionAsync(Guid phaseId, DateOnly effectiveDate, Func<PhaseContent, PhaseContent> change, string reason = "Kịch bản F11",
        DateOnly? createdOn = null)
    {
        var created = Guid.Empty;
        var today = createdOn ?? Today;
        await ChangePhaseAsync(phaseId, (phase, coachUserId) =>
            created = phase.CreateVersion(change(phase.CaptureContent()), effectiveDate, reason, today, coachUserId, TrackingSeeder.Vn(today, 8)).Id);
        return created;
    }

    /// <summary>
    /// F13: phiên bản chỉ chốt lại thực đơn gốc (phase Đang chạy không gọi được Phase.PinOriginalMenu — EnsureEditable): bản chụp hiện tại + thực đơn gốc
    /// chép từ thực đơn đang dùng, tạo ngày <paramref name="createdOn"/>. Tóm tắt thay đổi chỉ có <see cref="PhaseContentDiff.OriginalMenuLine"/>.
    /// </summary>
    public async Task<Guid> PinOriginalMenuVersionAsync(Guid phaseId, DateOnly effectiveDate, DateOnly createdOn)
    {
        PhaseVersion? created = null;
        await ChangePhaseAsync(phaseId, (phase, coachUserId) =>
        {
            var content = phase.CaptureContent();
            Assert.NotEmpty(content.Meals);
            var pinned = content with
            {
                OriginalMeals = content.Meals.Select(m => new OriginalMealContent(Guid.CreateVersion7(), m.Name, m.StartTime, m.EndTime,
                    m.Items.Select(i => new OriginalMealItemContent(Guid.CreateVersion7(), i.FoodId, i.Snapshot, i.Quantity)).ToList())).ToList(),
            };
            created = phase.CreateVersion(pinned, effectiveDate, "Kịch bản F13", createdOn, coachUserId, TrackingSeeder.Vn(createdOn, 8));
        });
        Assert.Equal([PhaseContentDiff.OriginalMenuLine], created!.Changes);
        return created.Id;
    }

    /// <summary>F13: chỉ số check-in của phase (ghi DB — phase dựng bằng SeedAsync chưa có phiên bản, Bản 1 sau này chụp lại cột này).</summary>
    public async Task SetCheckInMetricsAsync(Guid phaseId, CheckInMetric metrics)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CheckInMetrics, metrics));
        Assert.Equal(1, rows);
    }

    /// <summary>F13 NFR-f13-tien-do-hoc-vien-002: mục tiêu phase tiếp theo (thông tin nội bộ của coach) — ghi DB.</summary>
    public async Task SetNextPhaseNoteAsync(Guid phaseId, string note)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s.SetProperty(p => p.NextPhaseNote, note));
        Assert.Equal(1, rows);
    }

    /// <summary>F13: phase có phiên bản nào chưa (phase dựng bằng DB chưa có — Bản 1 dựng khi tạo phiên bản đầu tiên).</summary>
    public async Task<bool> HasVersionsAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Set<PhaseVersion>().AnyAsync(v => v.PhaseId == phaseId);
    }

    /// <summary>
    /// Một phần của Phase.End (@BR-f06b-phien-ban-giao-an-016) cho phase kết thúc bằng DB (PhaseStateSeeder.EndedAsync): bản chờ hiệu lực SAU ngày kết thúc
    /// → Không áp dụng. KHÔNG làm phần "áp dụng bản đã tới hạn" của Phase.End (ApplyDueVersion) — bản chờ hiệu lực ≤ ngày kết thúc vẫn Chờ; kịch bản dùng
    /// helper này không có bản như vậy. Phase chưa có bản chờ → không đổi gì.
    /// </summary>
    public async Task PendingNotAppliedAfterAsync(Guid phaseId, DateOnly endedOn)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Set<PhaseVersion>().Where(v => v.PhaseId == phaseId && v.Status == PhaseVersionStatus.Pending && v.EffectiveDate > endedOn)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, PhaseVersionStatus.NotApplied));
    }

    /// <summary>
    /// Như Phase.Resume (@BR-f10-chuyen-phase-022) cho khoảng dừng đã đóng dựng bằng DB (PhaseStateSeeder.PastPauseAsync): bản chờ hiệu lực từ ngày tạm
    /// dừng trở đi lùi đúng số ngày đã dừng. Phase chưa có bản chờ → không đổi gì.
    /// </summary>
    public async Task ShiftPendingAsync(Guid phaseId, DateOnly pausedOn, int days)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = await db.Set<PhaseVersion>()
            .Where(v => v.PhaseId == phaseId && v.Status == PhaseVersionStatus.Pending && v.EffectiveDate >= pausedOn)
            .Select(v => new { v.Id, v.EffectiveDate }).ToListAsync();
        foreach (var v in pending)
            await db.Set<PhaseVersion>().Where(x => x.Id == v.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EffectiveDate, v.EffectiveDate.AddDays(days)));
    }

    public Task CancelVersionAsync(Guid phaseId, Guid versionId)
    {
        var today = Today;
        return ChangePhaseAsync(phaseId, (phase, _) => phase.CancelPendingVersion(versionId, today, ctx.Clock.GetUtcNow()));
    }

    /// <summary>
    /// NFR-f11-hom-nay-lich-dinh-duong-002: phase Đã kết thúc có thực đơn gốc và Bản 2 kèm lý do sửa — dựng lại đúng thứ tự đời thật bằng DB (Nháp → chốt
    /// thực đơn gốc → Đang chạy → Bản 2 hiệu lực ngày thứ 8 của phase → Đã kết thúc như cũ). Không lịch sử.
    /// </summary>
    public async Task OriginalMenuAndRevisionAsync(Guid phaseId, string reason)
    {
        DateOnly start;
        DateOnly endedOn;
        await using (var scope = ctx.Host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Phases.Where(p => p.Id == phaseId).Select(p => new { p.StartDate, p.EndedOn, p.Status }).SingleAsync();
            Assert.Equal(PhaseStatus.Ended, row.Status);
            (start, endedOn) = (row.StartDate, row.EndedOn!.Value);
            await db.Phases.Where(p => p.Id == phaseId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft).SetProperty(p => p.EndedOn, (DateOnly?)null));
        }
        await ChangePhaseAsync(phaseId, (phase, _) => phase.PinOriginalMenu());
        await seeder.RunningAsync(phaseId, start);
        var inside = start.AddDays(7);
        await ChangePhaseAsync(phaseId, (phase, coachUserId) =>
            phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản 2 sau khi học viên báo" }, inside, reason, inside, coachUserId,
                TrackingSeeder.Vn(inside, 8)));
        await seeder.EndedAsync(phaseId, start, endedOn);
    }

    public async Task<CoachingStatus> CoachingStatusAsync(Guid studentId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Students.Where(s => s.Id == studentId).Select(s => s.CoachingStatus).SingleAsync();
    }

    /// <summary>Trạng thái coaching ghi thẳng DB (không lịch sử) — dựng tiền đề, không phải hành vi đang kiểm.</summary>
    public async Task SetCoachingAsync(Guid studentId, CoachingStatus status)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s.SetProperty(x => x.CoachingStatus, status));
        Assert.Equal(1, rows);
    }

    public async Task<int> LogCountAsync(Guid phaseId, DateOnly date)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.SessionLogs.CountAsync(l => l.PhaseId == phaseId && l.Date == date);
    }

    /// <summary>Mọi tên trường và chuỗi của JSON đã giải mã (body mặc định escape tiếng Việt thành \uXXXX); body rỗng → rỗng.</summary>
    public static IReadOnlyList<string> Strings(string json)
    {
        var all = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
            return all;
        using var document = JsonDocument.Parse(json);
        Walk(document.RootElement, all);
        return all;

        static void Walk(JsonElement element, List<string> all)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        all.Add(property.Name);
                        Walk(property.Value, all);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        Walk(item, all);
                    break;
                case JsonValueKind.String:
                    all.Add(element.GetString()!);
                    break;
            }
        }
    }

    private async Task ChangePhaseAsync(Guid phaseId, Action<Phase, Guid> change)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var coachUserId = await db.Coaches.Where(c => c.Id == coachId).Select(c => c.UserId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        change(phase, coachUserId);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }
}
