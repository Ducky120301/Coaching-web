using System.Net.Http.Json;
using Coaching.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodSchemaTests(ApiFactory factory)
{
    // @ADR-f04-thu-vien-thuc-pham-001 @ADR-f04-thu-vien-thuc-pham-004: changeset v0.6.0-0001 tạo bảng Foods đủ cột,
    // chỉ mục duy nhất (CoachId, NameKey) — không gồm Unit — và check constraint số liệu
    [Fact]
    public async Task Changelog_v0_6_0_creates_the_foods_table()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.6.0-0001-food-library"}")
            .SingleAsync());

        var columns = (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"Foods"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(
            new[]
            {
                "Carb", "CoachId", "Fat", "Group", "Id", "IsHidden", "Kcal", "Name", "NameKey", "Protein", "SearchKey", "Unit",
                "Version",
            },
            columns);

        var nutritionTypes = await db.Database.SqlQuery<string>(
                $"SELECT CONCAT(DATA_TYPE, '(', NUMERIC_PRECISION, ',', NUMERIC_SCALE, ')', IS_NULLABLE) AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"Foods"} AND COLUMN_NAME IN ('Kcal', 'Carb', 'Fat', 'Protein')")
            .ToListAsync();
        Assert.Equal(4, nutritionTypes.Count);
        Assert.All(nutritionTypes, t => Assert.Equal("decimal(9,2)YES", t));

        var indexes = (await db.Database.SqlQuery<string>(
                $"SELECT CONCAT([name], ':', [is_unique]) AS [Value] FROM sys.indexes WHERE [is_primary_key] = 0 AND [name] IS NOT NULL AND [object_id] = OBJECT_ID(N'Foods')")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "IX_Foods_CoachId_IsHidden:0", "IX_Foods_CoachId_NameKey:1" }, indexes);

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE [name] = {"CK_Foods_Nutrition"}")
            .SingleAsync());
    }

    // @ADR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006: DB tự chặn số liệu
    // thiếu một phần hoặc âm (chốt chặn cuối, ngoài aggregate)
    [Theory]
    [InlineData("UPDATE [Foods] SET [Kcal] = 120 WHERE [Id] = @id")]
    [InlineData("UPDATE [Foods] SET [Kcal] = -1, [Carb] = 0, [Fat] = 0, [Protein] = 0 WHERE [Id] = @id")]
    public async Task Check_constraint_rejects_partial_or_negative_nutrition(string sql)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Kiểm ràng buộc"));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlRawAsync(sql, new SqlParameter("@id", food.Id)));

        Assert.Equal(547, error.Number); // vi phạm CHECK constraint
        Assert.Null((await admin.GetFromJsonAsync<Coaching.Application.Foods.FoodDetailDto>($"{FoodRequests.Url}/{food.Id}"))!.Kcal);
    }

    // @ADR-f04-thu-vien-thuc-pham-006: changeset v0.6.0-0002 tạo bảng đánh dấu FoodLibrarySeeds; tag v0.6.0 vẫn là changeset cuối
    [Fact]
    public async Task Changelog_v0_6_0_creates_the_food_library_seed_marker_and_ends_with_the_tag()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(1, await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] = {"v0.6.0-0002-food-library-seeds"}")
            .SingleAsync());
        var columns = (await db.Database
            .SqlQuery<string>($"SELECT COLUMN_NAME AS [Value] FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = {"FoodLibrarySeeds"}")
            .ToListAsync()).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "CoachId", "FoodsAdded", "SeededAt" }, columns);

        // tag v0.6.0 là changeset cuối của v0.6.0 (v0.7.0 trở đi chạy sau nó)
        var v060 = await db.Database
            .SqlQuery<string>($"SELECT [ID] AS [Value] FROM [DATABASECHANGELOG] WHERE [ID] LIKE {"v0.6.0-%"} ORDER BY [ORDEREXECUTED]")
            .ToListAsync();
        Assert.Equal("v0.6.0-tag", v060[^1]);
    }
}
