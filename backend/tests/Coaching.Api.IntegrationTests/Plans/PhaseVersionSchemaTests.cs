using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseVersionSchemaTests(ApiFactory factory)
{
    // @ADR-f06b-phien-ban-giao-an-004 @ADR-f06b-phien-ban-giao-an-001: changeset v0.10.0-0001 tạo PhaseVersions, 2 filtered unique index (BR-011,
    // BR-012), index cho worker, FK xoá theo phase
    [Fact]
    public async Task ADR004_Changelog_v0_10_0_creates_phase_versions()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.10.0-0001-phase-versions"}")
            .SingleAsync());
        Assert.Equal(
            new[] { "Changes", "Content", "CreatedAt", "CreatedByUserId", "EffectiveDate", "Id", "Number", "PhaseId", "Reason", "Status", "UpdatedAt" },
            (await db.Database
                .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"PhaseVersions"}")
                .ToListAsync()).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(
            new[]
            {
                "IX_PhaseVersions_Status_EffectiveDate:0:0", "PK_PhaseVersions:1:0", "UX_PhaseVersions_PhaseId_EffectiveDate:1:1",
                "UX_PhaseVersions_PhaseId_Number:1:0", "UX_PhaseVersions_PhaseId_Pending:1:1",
            },
            (await db.Database.SqlQuery<string>(
                    $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [is_unique], ':', [has_filter]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhaseVersions') AND [name] IS NOT NULL")
                .ToListAsync()).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal("FK_PhaseVersions_Phases_PhaseId:CASCADE", await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'PhaseVersions')")
            .SingleAsync());
    }
}
