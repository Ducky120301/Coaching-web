using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseOverlapApiTests(ApiFactory factory)
{
    // @BR-f05a-phase-buoi-tap-008 @ADR-f05a-phase-buoi-tap-007: có phase Đã lên lịch / Đang chạy 10/11–07/12 → phase mới bắt
    // đầu 05/12 bị từ chối (409 kèm tên + khoảng ngày); bắt đầu 08/12 thì tạo được
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    public async Task BR008_New_phase_may_not_overlap_a_scheduled_or_running_phase(string status)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 2", new DateOnly(2026, 11, 10), weeks: 4));
        await PhaseRequests.SetStatusAsync(factory, published.Id, status);

        var rejected = await admin.PostAsJsonAsync(PhaseRequests.StudentPhasesUrl(student.Id),
            PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 5)));

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal("Trùng ngày với phase Phase 2 (10/11–07/12).", await PhaseRequests.TitleAsync(rejected));
        Assert.Single(await PhaseRequests.ListAsync(admin, student.Id));

        var after = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 8)));
        Assert.Equal("Draft", after.Status);
    }

    // @BR-f05a-phase-buoi-tap-008: lưu nháp dời vào khoảng ngày của phase Đã lên lịch → 409; nháp giữ ngày cũ
    [Fact]
    public async Task BR008_Saving_a_draft_into_a_scheduled_range_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var published = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command("Phase 2", new DateOnly(2026, 11, 10), weeks: 4));
        await PhaseRequests.SetStatusAsync(factory, published.Id, "Scheduled");
        var draft = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 3", new DateOnly(2026, 12, 8)));

        var rejected = await PhaseRequests.SaveAsync(admin, draft.Id,
            PhaseRequests.SaveCommand(draft) with { StartDate = new DateOnly(2026, 12, 1) });

        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(new DateOnly(2026, 12, 8), (await PhaseRequests.GetAsync(admin, draft.Id)).StartDate);
        // đổi thông tin khác, giữ ngày không chồng → lưu được
        Assert.Equal("Tăng cơ", (await PhaseRequests.SaveOkAsync(admin, draft, c => c with { Goal = "Tăng cơ" })).Goal);
    }

    // @BR-f05a-phase-buoi-tap-009: các phase Nháp chồng ngày nhau thoải mái; phase Đã lên lịch của học viên khác (chương trình
    // khác) không chặn
    [Fact]
    public async Task BR009_Drafts_may_overlap_each_other_and_phases_of_other_programs()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var other = await StudentRequests.CreateAsync(admin);
        var otherScheduled = await PhaseRequests.CreateAsync(admin, other.Id,
            PhaseRequests.Command("Của học viên khác", new DateOnly(2026, 12, 8)));
        await PhaseRequests.SetStatusAsync(factory, otherScheduled.Id, "Scheduled");

        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("PPL + Upper", new DateOnly(2026, 12, 8)));
        await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Thử Full body", new DateOnly(2026, 12, 8)));

        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Equal(new[] { "PPL + Upper", "Thử Full body" }, list.Select(p => p.Name));
        Assert.All(list, p => Assert.Equal("Draft", p.Status));
    }
}
