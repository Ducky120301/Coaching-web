using Coaching.Application.Coaches;
using Coaching.Application.Tests.Plans;
using Coaching.Application.Tracking;
using Coaching.Application.Tracking.Queries;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tests.Tracking;

/// <summary>"Hôm nay" 07/12/2026 trừ khi test nói khác.</summary>
public sealed class GetDashboardHandlerTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Coach Me = Coach.Create(UserId, "Coach Duobexiuuu", Email.Create("coach@duobexiuuu.vn"));
    private static readonly DateOnly Today = new(2026, 12, 7);

    private readonly FakeSnapshotReader _reader = new();

    private GetDashboardHandler Handler(DateOnly? today = null, TimeOnly? at = null) =>
        new(new CurrentCoach(new FakeCoachRepository(Me), new FakeCurrentUser(UserId)), _reader, new FakeClock(today ?? Today, at));

    private static PhaseSnapshot Phase(PhaseStatus status, DateOnly start, string name = "Phase 2") =>
        new(Guid.NewGuid(), name, status, start, 4, status == PhaseStatus.Ended ? start.AddDays(27) : null);

    private StudentSnapshot Add(string name, string email, CoachingStatus coaching = CoachingStatus.Active,
        AccountStatus account = AccountStatus.Activated, IReadOnlyList<PhaseSnapshot>? phases = null, IReadOnlyList<int>? reviews = null)
    {
        var student = new StudentSnapshot
        {
            Id = Guid.NewGuid(),
            FullName = name,
            Email = email,
            SearchKey = SearchText.Normalize($"{name} {email}"),
            CoachingStatus = coaching,
            AccountStatus = account,
            Phases = phases ?? [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 30)), Phase(PhaseStatus.Draft, new DateOnly(2026, 12, 28), "Phase 3")],
            SubmittedReviews = (reviews ?? []).Select(w => new PendingReview(Guid.NewGuid(), w, DateTimeOffset.UnixEpoch)).ToList(),
        };
        _reader.Students.Add(student);
        return student;
    }

    private async Task<DashboardDto> ViewAsync(string? q = null, string? status = null, string? phase = null, string? group = null)
    {
        var result = await Handler().HandleAsync(new DashboardQuery(q, status, phase, group));
        Assert.True(result.IsSuccess, result.Error?.Code);
        return result.Value;
    }

    private static int Count(DashboardDto d, string key) => d.Groups.Single(g => g.Key == key).Count;

    // @BR-f08-dashboard-tien-do-011: tên hoặc email, không phân biệt hoa thường và dấu
    [Fact]
    public async Task BR011_Search_matches_name_or_email_ignoring_case_and_accents()
    {
        Add("Hoàng Minh Đức", "hmd@gmail.com");
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com");

        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync("duc")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Nguyễn Thu Trang" }, (await ViewAsync("TRANG.NT")).Rows.Select(r => r.FullName));
        var none = await ViewAsync("xyz");
        Assert.Empty(none.Rows);
        Assert.All(none.Groups, g => Assert.Equal(0, g.Count));
    }

    // @BR-f08-dashboard-tien-do-012: "Tất cả" không gồm Đã kết thúc; từng trạng thái lọc đúng
    [Fact]
    public async Task BR012_All_hides_ended_students_and_each_status_filters_its_own()
    {
        Add("Hoàng Minh Đức", "a@x.vn");
        Add("Phạm Gia Huy", "b@x.vn", account: AccountStatus.PendingActivation);
        Add("Ngô Đức Thịnh", "c@x.vn", CoachingStatus.Paused);
        Add("Bùi Ngọc Hân", "d@x.vn", CoachingStatus.Ended);

        Assert.Equal(new[] { "Hoàng Minh Đức", "Ngô Đức Thịnh", "Phạm Gia Huy" }, (await ViewAsync()).Rows.Select(r => r.FullName).Order());
        Assert.Equal(new[] { "Bùi Ngọc Hân" }, (await ViewAsync(status: "ended")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Phạm Gia Huy" }, (await ViewAsync(status: "pending")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Ngô Đức Thịnh" }, (await ViewAsync(status: "paused")).Rows.Select(r => r.FullName));
        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync(status: "active")).Rows.Select(r => r.FullName));
    }

    // @BR-f08-dashboard-tien-do-013: khớp phase hiện tại (đang chạy, nếu không có thì Nháp / Đã lên lịch sớm nhất)
    [Fact]
    public async Task BR013_Phase_filter_matches_the_current_phase()
    {
        Add("Hoàng Minh Đức", "a@x.vn");
        Add("Phạm Gia Huy", "b@x.vn", phases: [Phase(PhaseStatus.Scheduled, new DateOnly(2026, 12, 14), "Phase 1")]);

        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync(phase: "running")).Rows.Select(r => r.FullName));
        Assert.Empty((await ViewAsync(phase: "draft")).Rows);
        Assert.Equal(new[] { "Phạm Gia Huy" }, (await ViewAsync(phase: "scheduled")).Rows.Select(r => r.FullName));
    }

    // @BR-f08-dashboard-tien-do-013 @BR-f10-chuyen-phase-031: bộ lọc "Đang chạy" gồm cả phase Tạm dừng — học viên có phase tạm dừng không biến mất
    [Fact]
    public async Task BR013_Running_filter_includes_students_whose_current_phase_is_paused()
    {
        Add("Hoàng Minh Đức", "a@x.vn", phases: [Phase(PhaseStatus.Paused, new DateOnly(2026, 11, 10))]);
        Add("Phạm Gia Huy", "b@x.vn", phases: [Phase(PhaseStatus.Scheduled, new DateOnly(2026, 12, 14), "Phase 1")]);

        Assert.Equal(new[] { "Hoàng Minh Đức" }, (await ViewAsync(phase: "running")).Rows.Select(r => r.FullName));
    }

    // @BR-f08-dashboard-tien-do-014: số đếm chỉ tính học viên khớp tìm / lọc; nhóm đang chọn chỉ lọc danh sách
    [Fact]
    public async Task BR014_Group_counts_follow_search_and_filters()
    {
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com", reviews: [2]);
        Add("Lê Quốc Bảo", "bao@x.vn", reviews: [2]);
        Add("Hoàng Minh Đức", "duc@x.vn", reviews: [3]);
        var ending = new[] { Phase(PhaseStatus.Running, new DateOnly(2026, 11, 13)), Phase(PhaseStatus.Draft, new DateOnly(2026, 12, 28), "Phase 3") };
        Add("Ngô Đức Thịnh", "thinh@x.vn", CoachingStatus.Paused, phases: ending);
        Add("Vũ Minh Tâm", "tam@x.vn", phases: ending);

        Assert.Equal(1, Count(await ViewAsync("trang"), "review"));
        var paused = await ViewAsync(status: "paused", group: "ending");
        Assert.Equal(new[] { "Ngô Đức Thịnh" }, paused.Rows.Select(r => r.FullName));
        Assert.Equal(1, Count(paused, "ending"));
        Assert.Equal(1, Count(paused, "all"));
    }

    // @BR-f08-dashboard-tien-do-015: thuộc hai nhóm → mỗi nhóm đếm 1, "Tất cả" đếm 1
    [Fact]
    public async Task BR015_A_student_in_two_groups_counts_in_each_and_once_in_all()
    {
        Add("Nguyễn Thu Trang", "trang.nt@gmail.com", phases: [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 14))]);

        var dashboard = await ViewAsync();

        Assert.Equal((1, 1, 1), (Count(dashboard, "ending"), Count(dashboard, "noNext"), Count(dashboard, "all")));
    }

    // giá trị lọc lạ → 400 dashboard.filter_invalid
    [Fact]
    public async Task Unknown_filter_value_is_rejected()
    {
        var result = await Handler().HandleAsync(new DashboardQuery(null, "xyz", null, null));

        Assert.Equal(TrackingErrors.FilterInvalid, result.Error);
    }

    // NFR-f08-dashboard-tien-do-003: handler dùng IClock.Today (ở đây 08/12) cho reader và luật quá hạn; chỉ kiểm chuyển tiếp — phép đổi UTC→giờ VN được chứng minh ở scenario acceptance nửa đêm
    [Fact]
    public async Task NFR003_Handler_uses_the_clock_today_for_reader_and_overdue_rule()
    {
        Add("Hoàng Minh Đức", "hmd@gmail.com", phases: [Phase(PhaseStatus.Running, new DateOnly(2026, 11, 10))]);

        var result = await Handler(new DateOnly(2026, 12, 8), new TimeOnly(0, 30)).HandleAsync(new DashboardQuery(null, null, null, null));

        Assert.Equal(new DateOnly(2026, 12, 8), result.Value.Today);
        Assert.Equal(new DateOnly(2026, 12, 8), _reader.Calls.Single().Today);
        Assert.Contains("overdue", result.Value.Rows.Single().Tasks.Select(t => t.Kind));
        Assert.DoesNotContain("ending", result.Value.Rows.Single().Tasks.Select(t => t.Kind));
    }
}
