using System.Net;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseLifecycleConcurrencyTests(ApiFactory factory)
{
    // NFR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-003: N nháp cùng bắt đầu hôm nay (chồng ngày nhau) của MỘT chương trình
    // phát hành song song → đúng một 200 (Đang chạy), còn lại 409; chương trình không có hai phase Đang chạy và không có phase đã phát hành
    // chồng ngày
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task NFR002_Parallel_publishes_leave_exactly_one_running_phase(int count)
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var today = PhaseLifecycleRequests.Today(factory);
        var drafts = new List<PhaseDetailDto>();
        for (var i = 1; i <= count; i++)
            drafts.Add(await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, today, name: $"Phase {i}"));

        var responses = await Task.WhenAll(drafts.Select(d => PhaseLifecycleRequests.PublishAsync(admin, d)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        var list = await PhaseRequests.ListAsync(admin, student.Id);
        Assert.Single(list, p => p.Status == "Running");
        Assert.Equal(count - 1, list.Count(p => p.Status == "Draft"));
    }

    // NFR-f06a-phat-hanh-vong-doi-002 @ADR-f06a-phat-hanh-vong-doi-012: ghi tay phase Running thứ hai của cùng chương trình → SQL 2601 trên
    // UX_Phases_ProgramId_Live (lưới an toàn kể cả đường ghi quên khoá)
    [Fact]
    public async Task NFR002_Unique_index_rejects_a_second_running_phase()
    {
        var admin = await factory.AdminClientAsync();
        var student = await StudentRequests.CreateAsync(admin);
        var first = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 1"));
        var second = await PhaseRequests.CreateAsync(admin, student.Id, PhaseRequests.Command("Phase 2"));
        await PhaseRequests.SetStatusAsync(factory, first.Id, "Running");

        var error = await Assert.ThrowsAsync<SqlException>(() => PhaseRequests.SetStatusAsync(factory, second.Id, "Running"));

        Assert.Contains(error.Number, new[] { 2601, 2627 });
        Assert.Contains("UX_Phases_ProgramId_Live", error.Message); // @ADR-f10-chuyen-phase-001
    }

    // @ADR-f06a-phat-hanh-vong-doi-003: khoá chương trình chỉ có nghĩa trong transaction — gọi ngoài transaction → InvalidOperationException
    [Fact]
    public async Task ADR003_Locking_a_program_requires_a_transaction()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var phases = scope.ServiceProvider.GetRequiredService<IPhaseRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => phases.LockProgramAsync(Guid.NewGuid()));
    }
}
