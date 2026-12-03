using Coaching.Infrastructure.Persistence;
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

        var checks = (await db.Database.SqlQuery<string>(
                $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'Phases'), OBJECT_ID(N'PhaseSessions')) AND [name] NOT LIKE {"CK_Phases_%Kind"} AND [name] <> {"CK_Phases_CheckInMetrics"}")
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
}
