using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 6: POST /api/client/me/phases/{phaseId}/session-moves — ghi đúng một dòng mỗi ngày gốc, khoá chương trình, cô lập học viên.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionMoveApiTests(ApiFactory factory)
{
    private DateOnly Today => PhaseLifecycleRequests.Today(factory);

    private async Task<(HttpClient Student, Guid StudentId, PhaseDetailDto Phase)> RunningFromTodayAsync()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var phase = await SessionMoveRequests.RunningAsync(factory, admin, studentId, Today);
        return (student, studentId, phase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-017 @ADR-f11-hom-nay-lich-dinh-duong-003: dời Push sang ngày nghỉ → 204, một dòng; dời tiếp → vẫn một dòng
    // (ngày gốc giữ nguyên, ngày mới đổi)
    [Fact]
    public async Task ADR003_A_second_move_retargets_the_same_row()
    {
        var (student, _, phase) = await RunningFromTodayAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(2), Today.AddDays(3))).StatusCode);

        Assert.Equal([(Today, Today.AddDays(3))], await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-018: dời về đúng ngày gốc → xoá dòng, lịch như ban đầu
    [Fact]
    public async Task BR018_Moving_back_to_the_original_day_deletes_the_row()
    {
        var (student, _, phase) = await RunningFromTodayAsync();
        await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2));

        var response = await SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(2), Today);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003 @ADR-f11-hom-nay-lich-dinh-duong-004: hai lần dời đồng thời vào cùng ngày nghỉ → một 204, một 409
    // session_move.day_taken; chỉ một dòng được lưu
    [Fact]
    public async Task NFR003_Concurrent_moves_into_the_same_rest_day_save_only_one()
    {
        var (student, _, phase) = await RunningFromTodayAsync();
        var target = Today.AddDays(2);

        var responses = await Task.WhenAll(
            SessionMoveRequests.MoveAsync(student, phase.Id, Today, target),
            SessionMoveRequests.MoveAsync(student, phase.Id, Today.AddDays(1), target));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).OrderBy(s => (int)s));
        var rejected = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        await PhaseRequests.AssertProblemAsync(rejected, HttpStatusCode.Conflict, "session_move.day_taken");
        var row = Assert.Single(await SessionMoveRequests.MovesAsync(factory, phase.Id));
        Assert.Equal(target, row.To);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên khác → 404 phase.not_found (phase coi như không tồn tại), không có dòng nào; coach gọi → 403
    [Fact]
    public async Task NFR001_Other_students_and_coaches_cannot_move()
    {
        var (_, _, phase) = await RunningFromTodayAsync();
        var (other, _) = await SessionMoveRequests.StudentAsync(factory);
        var admin = await factory.AdminClientAsync();

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(other, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await SessionMoveRequests.MoveAsync(admin, phase.Id, Today, Today.AddDays(2))).StatusCode);
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-012: buổi đã có nhật ký → 409 session_move.logged
    [Fact]
    public async Task BR012_A_logged_session_cannot_move()
    {
        var (student, studentId, phase) = await RunningFromTodayAsync();
        await SessionMoveRequests.LogAsync(factory, studentId, phase.Id, Today);

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.Conflict, "session_move.logged");
        Assert.Empty(await SessionMoveRequests.MovesAsync(factory, phase.Id));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching → 409 session_move.coaching_ended
    [Fact]
    public async Task BR020_A_student_who_ended_coaching_cannot_move()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId, phase) = await RunningFromTodayAsync();
        await PhaseRequests.ChangeCoachingStatusAsync(admin, studentId, "Ended");

        await PhaseRequests.AssertProblemAsync(await SessionMoveRequests.MoveAsync(student, phase.Id, Today, Today.AddDays(2)),
            HttpStatusCode.Conflict, "session_move.coaching_ended");
    }

    // validator: thiếu ngày → 400 session_move.dates_required
    [Fact]
    public async Task ADR004_Missing_dates_are_a_bad_request()
    {
        var (student, _, phase) = await RunningFromTodayAsync();

        var response = await student.PostAsJsonAsync(SessionMoveRequests.Url(phase.Id), new { from = Today });

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "session_move.dates_required");
    }
}
