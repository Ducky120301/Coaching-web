using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Liquibase v0.8.0 (F05b): thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu + chỉ số check-in trên Phases.</summary>
[Collection(ApiCollection.Name)]
public sealed class PhaseNutritionSchemaTests(ApiFactory factory)
{
    private static async Task<string[]> ListAsync(AppDbContext db, FormattableString sql) =>
        (await db.Database.SqlQuery<string>(sql).ToListAsync()).Order(StringComparer.Ordinal).ToArray();

    private static Task<string[]> ColumnsAsync(AppDbContext db, string table) =>
        ListAsync(db, $"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table}");

    /// <summary>"Bảng.Cột:kiểu(cỡ)" + "?" khi NULL, mọi cột trừ Id.</summary>
    private static Task<string[]> TypesAsync(AppDbContext db, string table) =>
        ListAsync(db, $"SELECT CONCAT(TABLE_NAME, '.', COLUMN_NAME, ':', DATA_TYPE, CASE WHEN DATA_TYPE = 'decimal' THEN CONCAT('(', NUMERIC_PRECISION, ',', NUMERIC_SCALE, ')') WHEN DATA_TYPE = 'time' THEN CONCAT('(', DATETIME_PRECISION, ')') WHEN DATA_TYPE = 'nvarchar' THEN CONCAT('(', CHARACTER_MAXIMUM_LENGTH, ')') ELSE '' END, CASE WHEN IS_NULLABLE = 'YES' THEN '?' ELSE '' END) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {table} AND COLUMN_NAME <> 'Id'");

    private static Task<int> CountAsync(AppDbContext db, FormattableString sql) => db.Database.SqlQuery<int>(sql).SingleAsync();

    // @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: changeset v0.8.0-0001 tạo 4 bảng thực đơn; bữa/món xoá theo
    // phase (CASCADE); món trỏ thư viện bằng FK NO ACTION tên cố định (ADR-f05b-thuc-don-chi-tieu-012); lineage không FK (ADR-f05b-thuc-don-chi-tieu-008)
    [Fact]
    public async Task Changelog_v0_8_0_0001_creates_the_menu_tables()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await CountAsync(db,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.8.0-0001-phase-menu"}"));

        Assert.Equal(
            new[]
            {
                "PhaseMeals.EndTime:time(0)?", "PhaseMeals.Name:nvarchar(100)", "PhaseMeals.OriginalMealId:uniqueidentifier?",
                "PhaseMeals.PhaseId:uniqueidentifier", "PhaseMeals.Position:int", "PhaseMeals.StartTime:time(0)?",
            },
            await TypesAsync(db, "PhaseMeals"));
        Assert.Equal(
            new[]
            {
                "PhaseMealItems.Carb:decimal(9,2)?", "PhaseMealItems.Fat:decimal(9,2)?", "PhaseMealItems.FoodGroup:nvarchar(20)",
                "PhaseMealItems.FoodId:uniqueidentifier", "PhaseMealItems.Kcal:decimal(9,2)?", "PhaseMealItems.MealId:uniqueidentifier",
                "PhaseMealItems.Name:nvarchar(100)", "PhaseMealItems.OriginalItemId:uniqueidentifier?", "PhaseMealItems.Position:int",
                "PhaseMealItems.Protein:decimal(9,2)?", "PhaseMealItems.Quantity:decimal(9,1)", "PhaseMealItems.Unit:nvarchar(20)",
            },
            await TypesAsync(db, "PhaseMealItems"));
        Assert.Equal(
            new[]
            {
                "PhaseOriginalMeals.EndTime:time(0)?", "PhaseOriginalMeals.Name:nvarchar(100)", "PhaseOriginalMeals.PhaseId:uniqueidentifier",
                "PhaseOriginalMeals.Position:int", "PhaseOriginalMeals.StartTime:time(0)?",
            },
            await TypesAsync(db, "PhaseOriginalMeals"));
        Assert.Equal(
            new[]
            {
                "PhaseOriginalMealItems.Carb:decimal(9,2)?", "PhaseOriginalMealItems.Fat:decimal(9,2)?",
                "PhaseOriginalMealItems.FoodGroup:nvarchar(20)", "PhaseOriginalMealItems.FoodId:uniqueidentifier",
                "PhaseOriginalMealItems.Kcal:decimal(9,2)?", "PhaseOriginalMealItems.Name:nvarchar(100)",
                "PhaseOriginalMealItems.OriginalMealId:uniqueidentifier", "PhaseOriginalMealItems.Position:int",
                "PhaseOriginalMealItems.Protein:decimal(9,2)?", "PhaseOriginalMealItems.Quantity:decimal(9,1)",
                "PhaseOriginalMealItems.Unit:nvarchar(20)",
            },
            await TypesAsync(db, "PhaseOriginalMealItems"));

        Assert.Equal(
            new[]
            {
                "FK_PhaseMealItems_Foods_FoodId:NO_ACTION", "FK_PhaseMealItems_PhaseMeals_MealId:CASCADE",
                "FK_PhaseMeals_Phases_PhaseId:CASCADE", "FK_PhaseOriginalMealItems_Foods_FoodId:NO_ACTION",
                "FK_PhaseOriginalMealItems_PhaseOriginalMeals_OriginalMealId:CASCADE", "FK_PhaseOriginalMeals_Phases_PhaseId:CASCADE",
            },
            await ListAsync(db, $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems'))"));

        Assert.Equal(
            new[]
            {
                "CK_PhaseMealItems_Nutrition_AllOrNone", "CK_PhaseMealItems_Quantity", "CK_PhaseMeals_Time_EndNeedsStart",
                "CK_PhaseMeals_Time_Order", "CK_PhaseOriginalMealItems_Nutrition_AllOrNone", "CK_PhaseOriginalMealItems_Quantity",
                "CK_PhaseOriginalMeals_Time_EndNeedsStart", "CK_PhaseOriginalMeals_Time_Order",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems'))"));

        Assert.Equal(
            new[]
            {
                "IX_PhaseMealItems_FoodId", "IX_PhaseMealItems_MealId", "IX_PhaseMeals_PhaseId", "IX_PhaseOriginalMealItems_FoodId",
                "IX_PhaseOriginalMealItems_OriginalMealId", "IX_PhaseOriginalMeals_PhaseId",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] IN (OBJECT_ID(N'PhaseMeals'), OBJECT_ID(N'PhaseMealItems'), OBJECT_ID(N'PhaseOriginalMeals'), OBJECT_ID(N'PhaseOriginalMealItems')) AND [is_primary_key] = 0"));
    }

    // @ADR-f05b-thuc-don-chi-tieu-011 @ADR-f05b-thuc-don-chi-tieu-009 @ADR-f05b-thuc-don-chi-tieu-010: changeset 0002 tạo PhaseSupplements;
    // 0003 thêm 13 cột chỉ tiêu + CheckInMetrics tinyint NOT NULL DEFAULT 15 vào Phases (phase cũ nhận mặc định — NFR-f05b-thuc-don-chi-tieu-003)
    [Fact]
    public async Task Changelog_v0_8_0_0002_0003_create_supplements_targets_and_check_in_columns()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(2, await CountAsync(db,
            $"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] IN ({"v0.8.0-0002-phase-supplements"}, {"v0.8.0-0003-phase-targets"})"));

        Assert.Equal(
            new[]
            {
                "PhaseSupplements.Dose:nvarchar(100)?", "PhaseSupplements.Group:nvarchar(20)", "PhaseSupplements.Name:nvarchar(100)",
                "PhaseSupplements.PhaseId:uniqueidentifier", "PhaseSupplements.Position:int", "PhaseSupplements.Timing:nvarchar(100)?",
            },
            await TypesAsync(db, "PhaseSupplements"));
        Assert.Equal(new[] { "FK_PhaseSupplements_Phases_PhaseId:CASCADE" },
            await ListAsync(db, $"SELECT CONCAT([name] COLLATE DATABASE_DEFAULT, ':', [delete_referential_action_desc] COLLATE DATABASE_DEFAULT) AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] = OBJECT_ID(N'PhaseSupplements')"));
        Assert.Equal(new[] { "IX_PhaseSupplements_PhaseId" },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'PhaseSupplements') AND [is_primary_key] = 0"));

        var targetColumns = (await TypesAsync(db, "Phases"))
            .Where(c => c.Contains("Kind", StringComparison.Ordinal) || c.Contains("From", StringComparison.Ordinal)
                || c.Contains("To:", StringComparison.Ordinal) || c.Contains("WeightTarget", StringComparison.Ordinal)
                || c.Contains("CheckInMetrics", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(
            new[]
            {
                "Phases.CheckInMetrics:tinyint", "Phases.SaltFrom:decimal(9,1)?", "Phases.SaltKind:nvarchar(10)?",
                "Phases.SaltTo:decimal(9,1)?", "Phases.SleepFrom:decimal(9,1)?", "Phases.SleepKind:nvarchar(10)?",
                "Phases.SleepTo:decimal(9,1)?", "Phases.StepsFrom:int?", "Phases.StepsKind:nvarchar(10)?", "Phases.StepsTo:int?",
                "Phases.WaterFrom:decimal(9,1)?", "Phases.WaterKind:nvarchar(10)?", "Phases.WaterTo:decimal(9,1)?",
                "Phases.WeightTarget:nvarchar(200)?",
            },
            targetColumns);

        Assert.Equal("((15))", await db.Database.SqlQuery<string>(
                $"SELECT [definition] AS [Value] FROM sys.default_constraints WHERE [name] = {"DF_Phases_CheckInMetrics"}")
            .SingleAsync());
        Assert.Equal(
            new[]
            {
                "CK_PhaseSupplements_Group", "CK_Phases_CheckInMetrics", "CK_Phases_SaltKind", "CK_Phases_SleepKind",
                "CK_Phases_StepsKind", "CK_Phases_WaterKind",
            },
            await ListAsync(db, $"SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN (OBJECT_ID(N'PhaseSupplements'), OBJECT_ID(N'Phases')) AND [name] NOT IN ('CK_Phases_Weeks', 'CK_Phases_SessionsPerWeek', 'CK_Phases_EndedOn')")); // CK_Phases_EndedOn: v0.9.0 (F06a)
    }

    // @ADR-f05b-thuc-don-chi-tieu-010 NFR-f05b-thuc-don-chi-tieu-003: dòng Phases ghi bởi code chưa biết cột mới nhận CheckInMetrics = 15
    [Fact]
    public async Task Phase_rows_written_without_the_new_columns_get_the_default_check_in_metrics()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseSessionRequests.NewPhaseAsync(admin);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(15, await CountAsync(db,
            $"SELECT CAST([CheckInMetrics] AS int) AS [Value] FROM [Phases] WHERE [Id] = {phase.Id}"));
    }

    // CHECK ở DB là lưới an toàn (luật đầy đủ ở Domain): chỉ có giờ kết thúc, giờ ngược, lượng 0 đều bị SQL Server từ chối
    [Theory]
    [InlineData("INSERT INTO [PhaseMeals] ([Id], [PhaseId], [Position], [Name], [StartTime], [EndTime]) VALUES (NEWID(), @phase, 1, N'Bữa sáng', NULL, '08:00')")]
    [InlineData("INSERT INTO [PhaseMeals] ([Id], [PhaseId], [Position], [Name], [StartTime], [EndTime]) VALUES (NEWID(), @phase, 1, N'Bữa sáng', '08:00', '07:00')")]
    public async Task Check_constraints_reject_invalid_meal_times(string sql)
    {
        var admin = await factory.AdminClientAsync();
        var phase = await PhaseSessionRequests.NewPhaseAsync(admin);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var error = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, new Microsoft.Data.SqlClient.SqlParameter("@phase", phase.Id)));
        Assert.Equal(547, error.Number);
    }

    [Fact]
    public async Task Changelog_ends_with_the_v0_8_0_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // tag v0.8.0 là changeset cuối của v0.8.0 (v0.9.0 trở đi chạy sau nó)
        var v080 = await db.Database
            .SqlQuery<string>($"SELECT [ID] AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] LIKE {"v0.8.0-%"} ORDER BY [ORDEREXECUTED]")
            .ToListAsync();
        Assert.Equal("v0.8.0-tag", v080[^1]);
    }
}
