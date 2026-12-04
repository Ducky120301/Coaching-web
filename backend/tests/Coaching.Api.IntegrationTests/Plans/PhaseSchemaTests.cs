using Coaching.Api.IntegrationTests.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSchemaTests(ApiFactory factory)
{
    private async Task<string[]> ColumnsAsync(AppDbContext db, string table) =>
        (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();

    // @ADR-f05a-phase-buoi-tap-001 @BR-f05a-phase-buoi-tap-001: changeset v0.7.0-0001 tạo 4 bảng; một chương trình mỗi học viên
    // (unique StudentId); buổi/bài xoá theo phase (CASCADE); bài trỏ thư viện bằng FK NO ACTION (ADR-f05a-phase-buoi-tap-006)
    [Fact]
    public async Task Changelog_v0_7_0_creates_the_plan_tables()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.7.0-0001-phases"}")
            .SingleAsync());

        Assert.Equal(new[] { "CoachId", "CreatedAt", "Id", "StudentId" }, await ColumnsAsync(db, "Programs"));
        // v0.8.0 (F05b) thêm cột chỉ tiêu + CheckInMetrics → chỉ kiểm cột của v0.7.0 còn đủ
        Assert.Subset(
            (await ColumnsAsync(db, "Phases")).ToHashSet(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal)
            {
                "CoachId", "Goal", "Id", "Name", "ProgramId", "ScheduleNote", "SessionsPerWeek", "StartDate", "Status", "StudentId",
                "Version", "Weeks",
            });
        Assert.Equal(
            new[] { "DurationMinutes", "Id", "MuscleGroups", "Name", "Note", "PhaseId", "Position", "Type", "Weekday" },
            await ColumnsAsync(db, "PhaseSessions"));
        Assert.Equal(
            new[]
            {
                "Equipment", "ExerciseId", "Id", "MuscleGroup", "Name", "Note", "Position", "Reps", "RestSeconds", "Rir", "SessionId",
                "Sets", "VideoUrl",
            },
            await ColumnsAsync(db, "SessionExercises"));

        var types = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME, ':', DATA_TYPE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE (TABLE_NAME = 'Phases' AND COLUMN_NAME = 'StartDate') OR (TABLE_NAME = 'PhaseSessions' AND COLUMN_NAME = 'Weekday') OR (TABLE_NAME = 'SessionExercises' AND COLUMN_NAME IN ('Sets', 'RestSeconds'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "PhaseSessions.Weekday:tinyint", "Phases.StartDate:date", "SessionExercises.RestSeconds:smallint",
                "SessionExercises.Sets:tinyint",
            },
            types);

        var foreignKeys = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] IN (OBJECT_ID(N'Programs'), OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions'), OBJECT_ID(N'SessionExercises'))")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "FK_PhaseSessions_Phases_PhaseId:CASCADE", "FK_Phases_Programs_ProgramId:NO_ACTION",
                "FK_Programs_Coaches_CoachId:NO_ACTION", "FK_Programs_Students_StudentId:NO_ACTION",
                "FK_SessionExercises_Exercises_ExerciseId:NO_ACTION", "FK_SessionExercises_PhaseSessions_SessionId:CASCADE",
            },
            foreignKeys);

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [name] = {"IX_Programs_StudentId"} AND [is_unique] = 1")
            .SingleAsync());
        // @ADR-f05a-phase-buoi-tap-002 (Task 3 gắn BR-014): mỗi thứ tối đa một buổi — unique lọc bỏ buổi chưa xếp ngày
        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [name] = {"IX_PhaseSessions_PhaseId_Weekday"} AND [is_unique] = 1 AND [has_filter] = 1")
            .SingleAsync());

        // v0.9.0 (F06a) thêm CK_Phases_EndedOn → loại khỏi danh sách ràng buộc của v0.7.0 (kiểm ở Changelog_v0_9_0_…)
        var checks = (await db.Database.SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions')) AND [name] NOT LIKE {"CK_Phases_%Kind"} AND [name] <> {"CK_Phases_CheckInMetrics"} AND [name] <> {"CK_Phases_EndedOn"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[] { "CK_PhaseSessions_DurationMinutes", "CK_PhaseSessions_Weekday", "CK_Phases_SessionsPerWeek", "CK_Phases_Weeks" },
            checks);
    }

    // tag v0.7.0 là changeset cuối của v0.7.0 (v0.8.0 trở đi chạy sau nó)
    [Fact]
    public async Task Changelog_v0_7_0_ends_with_its_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var v070 = await db.Database
            .SqlQuery<string>($"SELECT [ID] AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] LIKE {"v0.7.0-%"} ORDER BY [ORDEREXECUTED]")
            .ToListAsync();
        Assert.Equal("v0.7.0-tag", v070[^1]);
    }

    // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: changeset v0.9.0-0001 thêm Phases.EndedOn (date NULL) và CHECK
    // "chỉ Ended mới có EndedOn"; @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: filtered unique index tối đa một
    // phase Running mỗi chương trình; @ADR-f06a-phat-hanh-vong-doi-005: index (Status, StartDate) INCLUDE (ProgramId) cho worker
    [Fact]
    public async Task Changelog_v0_9_0_adds_the_phase_lifecycle_schema()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.9.0-0001-phase-lifecycle"}")
            .SingleAsync());
        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.9.0-tag"}")
            .SingleAsync());

        Assert.Equal("date:YES", await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(DATA_TYPE, ':', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Phases' AND COLUMN_NAME = 'EndedOn'")
            .SingleAsync());

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] = 'CK_Phases_EndedOn' AND [parent_object_id] = OBJECT_ID(N'Phases')")
            .SingleAsync());

        var running = await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(CAST([is_unique] AS int), ':', CAST([has_filter] AS int), ':', [filter_definition]) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'UX_Phases_ProgramId_Running'")
            .SingleAsync();
        Assert.StartsWith("1:1:", running);                    // unique + có filter
        Assert.Contains("[Status]", running);
        Assert.Contains("'Running'", running);                  // SQL Server lưu dạng ([Status]='Running') hoặc ([Status]=N'Running')

        Assert.Equal(1, await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'Phases') AND [name] = 'IX_Phases_Status_StartDate'")
            .SingleAsync());
    }

    // @ADR-f06a-phat-hanh-vong-doi-012 @BR-f06a-phat-hanh-vong-doi-020: Ended thiếu EndedOn (hoặc Draft có EndedOn) bị CHECK chặn
    [Fact]
    public async Task CK_Phases_EndedOn_requires_ended_on_only_for_ended_phases()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.CreateAsync(admin, student.Id);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var endedWithoutDate = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [Status] = 'Ended', [EndedOn] = NULL WHERE [Id] = {phase.Id}"));
        Assert.Equal(547, endedWithoutDate.Number);

        var draftWithDate = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Phases] SET [EndedOn] = '2026-12-04' WHERE [Id] = {phase.Id}"));
        Assert.Equal(547, draftWithDate.Number);
    }
}
