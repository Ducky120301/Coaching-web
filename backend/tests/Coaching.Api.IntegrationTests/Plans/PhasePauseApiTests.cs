using Coaching.Api.IntegrationTests.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhasePauseApiTests(ApiFactory factory)
{
    private async Task<string> ScalarAsync(FormattableString sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<string>(sql).SingleAsync();
    }

    // @ADR-f10-chuyen-phase-001 @ADR-f10-chuyen-phase-002 @ADR-f10-chuyen-phase-004: changeset v0.12.0-0001 — 4 cột kết luận trên Phases, bảng
    // PhasePauses (unique lọc khoảng mở), UX_Phases_ProgramId_Live thay UX_Phases_ProgramId_Running
    [Fact]
    public async Task ADR002_Changelog_v0_12_0_adds_pauses_conclusion_columns_and_the_live_index()
    {
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] IN ('v0.12.0-0001-phase-pause-conclusion')"));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = 'v0.12.0-tag'"));
        foreach (var (column, expected) in new[]
                 {
                     ("Conclusion", "nvarchar:2000:YES"), ("NextPhaseNote", "nvarchar:2000:YES"),
                     ("ConclusionUpdatedAt", "datetimeoffset::YES"), ("ConclusionUpdatedByUserId", "uniqueidentifier::YES"),
                 })
            Assert.Equal(expected, await ScalarAsync(
                $"SELECT CONCAT(DATA_TYPE, ':', CHARACTER_MAXIMUM_LENGTH, ':', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Phases' AND COLUMN_NAME = {column}"));

        Assert.Equal(1, await PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE [name] = 'PhasePauses'"));
        var open = await ScalarAsync(
            $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhasePauses') AND [name] = 'UX_PhasePauses_PhaseId_Open'");
        Assert.StartsWith("1:1:", open);
        Assert.Contains("[ResumedOn] IS NULL", open);

        var live = await ScalarAsync(
            $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Live'");
        Assert.StartsWith("1:1:", live);
        Assert.Contains("'Running'", live);
        Assert.Contains("'Paused'", live);
        Assert.Equal(0, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'"));
    }

    // @ADR-f10-chuyen-phase-001 NFR-f10-chuyen-phase-002: ghi tay phase Tạm dừng thứ hai bên cạnh phase Đang chạy cùng chương trình → SQL 2601
    [Fact]
    public async Task ADR001_Unique_index_rejects_a_second_live_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1"));
        var second = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, first.Id, "Running");

        var error = await Assert.ThrowsAsync<SqlException>(() => PhaseRequests.SetStatusAsync(factory, second.Id, "Paused"));

        Assert.Contains(error.Number, new[] { 2601, 2627 });
        Assert.Contains("UX_Phases_ProgramId_Live", error.Message);
    }

    // @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015 @ADR-f10-chuyen-phase-005: POST …/pause → Tạm dừng từ hôm nay; một khoảng dừng mở; lịch sử
    // có dòng "Tạm dừng phase" kèm lý do và ngày kết thúc dự kiến
    [Fact]
    public async Task BR014_Pause_endpoint_pauses_from_today_and_writes_history()
    {
        var admin = await factory.AdminClientAsync();
        var today = PhaseLifecycleRequests.Today(factory);
        var (_, running) = await PhaseChangeRequests.RunningAsync(factory, admin, today.AddDays(-7));

        var paused = await PhaseChangeRequests.PauseOkAsync(admin, running, "Đi công tác");

        Assert.Equal(("Paused", (DateOnly?)today), (paused.Status, paused.PausedSince));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(*) AS [Value] FROM [PhasePauses] WHERE [PhaseId] = {running.Id} AND [ResumedOn] IS NULL"));
        var row = Assert.Single(await PhaseLifecycleRequests.HistoryAsync(admin, running.Id), r => r.Action == "phase.paused");
        Assert.Equal(("Running", "Paused", "Đi công tác", "Tạm dừng phase", (DateOnly?)running.EndDate),
            (row.From, row.To, row.Reason, row.Label, row.NewEnd));
    }
}
