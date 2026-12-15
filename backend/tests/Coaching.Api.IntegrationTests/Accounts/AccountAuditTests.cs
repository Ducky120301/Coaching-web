using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Accounts;

/// <summary>Audit log (người thực hiện + thời điểm) cho thao tác tài khoản của coach: gửi thông tin đăng nhập, sửa email, gửi link đặt lại.</summary>
[Collection(ApiCollection.Name)]
public sealed class AccountAuditTests(ApiFactory factory)
{
    private sealed record Entry(string Action, string? Details, Guid? ActorUserId, string? ActorEmail);

    private async Task<List<Entry>> AuditAsync(Guid studentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = studentId.ToString();
        return await db.AuditLogs.Where(a => a.EntityType == "Student" && a.EntityId == id && a.Action.StartsWith("student."))
            .OrderBy(a => a.OccurredAt)
            .Select(a => new Entry(a.Action, a.Details, a.ActorUserId, a.ActorEmail))
            .ToListAsync();
    }

    private static async Task<StudentDetailDto> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{id}"))!;

    [Fact]
    public async Task Send_resend_credentials_and_email_change_are_audited_with_actor()
    {
        var admin = await factory.CaptureAdminClientAsync();
        var student = await AccountRequests.CreateCompleteAsync(admin);

        await AccountRequests.SendCredentialsOkAsync(factory, admin, student);
        await AccountRequests.SendCredentialsOkAsync(factory, admin, student);
        var newEmail = $"s{Guid.NewGuid():N}@test.local";
        Assert.Equal(HttpStatusCode.OK,
            (await AccountRequests.ChangeEmailAsync(admin, student.Id, newEmail, (await GetAsync(admin, student.Id)).Version)).StatusCode);

        var audit = await AuditAsync(student.Id);
        Assert.Equal(
            ["student.credentials_sent", "student.credentials_sent", "student.email_changed"],
            audit.Select(a => a.Action));
        Assert.Equal(["Gửi lần đầu", "Gửi lại"], audit.Take(2).Select(a => a.Details));
        Assert.All(audit, a =>
        {
            Assert.NotNull(a.ActorUserId);
            Assert.Equal(ApiFactory.AdminEmail, a.ActorEmail);
            Assert.DoesNotContain(newEmail, a.Details ?? string.Empty); // không ghi địa chỉ email vào audit
        });
    }

    [Fact]
    public async Task Coach_sending_reset_link_is_audited()
    {
        var student = await AccountRequests.CreateActivatedAsync(factory);
        var admin = await factory.CaptureAdminClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await AccountRequests.SendResetLinkAsync(admin, student.Id)).StatusCode);

        var entry = Assert.Single(await AuditAsync(student.Id), a => a.Action == "student.reset_link_sent");
        Assert.Equal(ApiFactory.AdminEmail, entry.ActorEmail);
    }

    // Gửi thư lỗi → rollback: không có dòng audit cho lần gửi thất bại
    [Fact]
    public async Task Failed_send_leaves_no_audit_entry()
    {
        var admin = await factory.CaptureAdminClientAsync();
        var student = await AccountRequests.CreateCompleteAsync(admin);
        factory.Outbox.FailNext = true;

        var response = await AccountRequests.SendCredentialsAsync(admin, student.Id);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await AuditAsync(student.Id));
    }
}
