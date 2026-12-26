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
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class RegistrationFreeTextMigrationTests(ApiFactory factory)
{
    private const string ChangeSetId = "v0.15.0-0002-registration-free-text";

    [Fact]
    public async Task Changeset_v0_15_0_0002_is_applied_by_liquibase() =>
        Assert.Equal(1, await ScalarAsync<int>("SELECT COUNT(*) FROM [DATABASECHANGELOG] WHERE [ID] = @id",
            new SqlParameter("@id", ChangeSetId)));

    [Fact]
    public async Task Numeric_json_values_load_as_text_after_the_script_and_rerun_changes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var created = await StudentRequests.CreateAsync(admin);
        await ExecAsync("UPDATE [Students] SET [Registration] = @json WHERE [Id] = @id",
            new SqlParameter("@json", """
                {"Pack":"Pack 2","Price":3500000,"HeightCm":172,"WeightKg":72.5,"ChestCm":98,"BellyCm":86.0,
                 "WaistCm":82,"HipCm":96,"RightArmCm":34,"LeftArmCm":33.5,"RightThighCm":56,"LeftThighCm":null}
                """),
            new SqlParameter("@id", created.Id));

        await RunScriptAsync();
        var afterFirst = await RawAsync(created.Id);
        await RunScriptAsync();

        Assert.Equal(afterFirst, await RawAsync(created.Id));
        var r = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{created.Id}"))!.Registration;
        Assert.Equal(("3500000", "72,5", "98", "86,0", "33,5"), (r.Price, r.WeightKg, r.ChestCm, r.BellyCm, r.LeftArmCm));
        Assert.Null(r.LeftThighCm);
        Assert.Equal(172m, r.HeightCm); // chiều cao vẫn là số
    }

    private Task<string> RawAsync(Guid id) =>
        ScalarAsync<string>("SELECT [Registration] FROM [Students] WHERE [Id] = @id", new SqlParameter("@id", id));

    /// <summary>Chạy đúng file script của changeset, tách batch theo dòng `GO` như Liquibase (endDelimiter "\nGO").</summary>
    private async Task RunScriptAsync()
    {
        var path = Path.Combine(DatabaseFixture.FindChangelogDirectory(),
            "v0.15.0", "scripts", "0002-registration-free-text.sql");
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
