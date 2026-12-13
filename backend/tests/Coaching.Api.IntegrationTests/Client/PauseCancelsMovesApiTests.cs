using Coaching.Api.IntegrationTests.Plans;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 7: POST /api/admin/phases/{id}/pause xoá lần dời có ngày gốc hoặc ngày mới từ ngày tạm dừng (hôm nay).</summary>
[Collection(ApiCollection.Name)]
public sealed class PauseCancelsMovesApiTests(ApiFactory factory)
{
    // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: lần dời đã qua giữ; lần dời tới ngày ≥ hôm nay và lần dời từ ngày ≥ hôm nay bị xoá
    [Fact]
    public async Task BR021_Pause_removes_moves_from_today()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, today.AddDays(-7));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-7), today.AddDays(-5));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-6), today.AddDays(1));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(1), today.AddDays(3));

        await PhaseChangeRequests.PauseOkAsync(admin, phase);

        Assert.Equal([(today.AddDays(-7), today.AddDays(-5))], await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }
    // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: biên — lần dời có ngày gốc ĐÚNG hôm nay (ngày tạm dừng) và lần dời có ngày mới
    // ĐÚNG hôm nay đều bị xoá; lần dời kết thúc trước hôm nay giữ
    [Fact]
    public async Task BR021_Pause_removes_moves_from_or_to_the_pause_day()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, today.AddDays(-7));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-7), today.AddDays(-5));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today, today.AddDays(2));
        await SessionMoveRequests.SeedMoveAsync(factory, phase.Id, today.AddDays(-3), today);

        await PhaseChangeRequests.PauseOkAsync(admin, phase);

        Assert.Equal([(today.AddDays(-7), today.AddDays(-5))], await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }
}
