using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Coaching.Application.Students;
using Coaching.Infrastructure.Persistence;
using Coaching.TestSupport;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Students;

/// <summary>
/// @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): changeset Liquibase v0.15.0-0002 chuyển giá, cân nặng, số đo đã lưu
/// dạng số JSON (EF ghi từ long/decimal cũ) thành chuỗi JSON. Template DB chạy Liquibase khi bảng Students còn trống →
/// test seed JSON số rồi chạy lại đúng file script của changeset.
/// v0.15.0-0004 (PO đổi 2026-12-27): tuổi, chiều cao (số JSON) và ngày chuyển khoản (yyyy-MM-dd) thành chữ.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RegistrationFreeTextMigrationTests(ApiFactory factory)
{
    [Theory]
    [InlineData("v0.15.0-0002-registration-free-text")]
    [InlineData("v0.15.0-0004-registration-all-free-text")]
    public async Task Changesets_are_applied_by_liquibase(string changeSetId) =>
        Assert.Equal(1, await ScalarAsync<int>("SELECT COUNT(*) FROM [DATABASECHANGELOG] WHERE [ID] = @id",
            new SqlParameter("@id", changeSetId)));

    [Fact]
    public async Task Numeric_json_values_load_as_text_after_the_script_and_rerun_changes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var created = await StudentRequests.CreateAsync(admin);
        await ExecAsync("UPDATE [Students] SET [Registration] = @json WHERE [Id] = @id",
            new SqlParameter("@json", """
                {"Pack":"Pack 2","Price":3500000,"WeightKg":72.5,"ChestCm":98,"BellyCm":86.0,
                 "WaistCm":82,"HipCm":96,"RightArmCm":34,"LeftArmCm":33.5,"RightThighCm":56,"LeftThighCm":null}
                """),
            new SqlParameter("@id", created.Id));

        await RunScriptAsync(Script0002);
        var afterFirst = await RawAsync(created.Id);
        await RunScriptAsync(Script0002);

        Assert.Equal(afterFirst, await RawAsync(created.Id));
        var r = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{created.Id}"))!.Registration;
        Assert.Equal(("3500000", "72,5", "98", "86,0", "33,5"), (r.Price, r.WeightKg, r.ChestCm, r.BellyCm, r.LeftArmCm));
        Assert.Null(r.LeftThighCm);
    }

    // v0.15.0-0004 (PO đổi 2026-12-27): mọi mục hồ sơ là chữ tự do
    [Fact]
    public async Task Age_height_and_transfer_date_load_as_text_after_script_0004_and_rerun_changes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var created = await StudentRequests.CreateAsync(admin);
        await ExecAsync("UPDATE [Students] SET [Registration] = @json WHERE [Id] = @id",
            new SqlParameter("@json", """{"Pack":"Pack 2","Age":28,"HeightCm":172.5,"TransferDate":"2026-11-01"}"""),
            new SqlParameter("@id", created.Id));

        await RunScriptAsync(Script0004);
        var afterFirst = await RawAsync(created.Id);
        await RunScriptAsync(Script0004);

        Assert.Equal(afterFirst, await RawAsync(created.Id));
        var r = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{created.Id}"))!.Registration;
        Assert.Equal(("28", "172,5", "01/11/2026"), (r.Age, r.HeightCm, r.TransferDate));
    }

    private const string Script0002 = "0002-registration-free-text.sql";
    private const string Script0004 = "0004-registration-all-free-text.sql";

    private Task<string> RawAsync(Guid id) =>
        ScalarAsync<string>("SELECT [Registration] FROM [Students] WHERE [Id] = @id", new SqlParameter("@id", id));

    /// <summary>Chạy đúng file script của changeset, tách batch theo dòng `GO` như Liquibase (endDelimiter "\nGO").</summary>
    private async Task RunScriptAsync(string script)
    {
        var path = Path.Combine(DatabaseFixture.FindChangelogDirectory(), "v0.15.0", "scripts", script);
        var sql = await File.ReadAllTextAsync(path);
        foreach (var batch in Regex.Split(sql, @"^\s*GO\s*$", RegexOptions.Multiline).Where(b => !string.IsNullOrWhiteSpace(b)))
            await ExecAsync(batch);
    }

    private string ConnectionString()
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
    }

    private async Task ExecAsync(string sql, params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString());
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<T> ScalarAsync<T>(string sql, params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString());
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        command.Parameters.AddRange(parameters);
        return (T)(await command.ExecuteScalarAsync())!;
    }
}
