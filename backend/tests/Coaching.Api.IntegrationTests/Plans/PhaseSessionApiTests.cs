using System.Net;
using static Coaching.Api.IntegrationTests.Plans.PhaseSessionRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseSessionApiTests(ApiFactory factory)
{
    // @ADR-f05a-phase-buoi-tap-002 @ADR-f05a-phase-buoi-tap-003: buổi lưu theo thứ tự gửi (Position 1..n), kiểu trả mã ("FULL BODY",
    // "CHEST + BACK"), chi tiết + thứ khứ hồi; bài trong buổi rỗng (Task 4)
    [Fact]
    public async Task ADR002_Sessions_round_trip_in_order_with_details()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await SaveOkAsync(admin, phase,
            Session(" Push ", 0, type: "PUSH", muscleGroups: "Ngực + Vai + Tay sau", durationMinutes: 60, note: "Khởi động vai kỹ."),
            Session("Full", type: "FULL BODY"),
            Session("Pull", 1, type: "CHEST + BACK"));

        var read = await GetAsync(admin, phase.Id);
        var ordered = read.Sessions.OrderBy(s => s.Position).ToList();
        Assert.Equal(new[] { "Push", "Full", "Pull" }, ordered.Select(s => s.Name));
        Assert.Equal(new[] { 1, 2, 3 }, ordered.Select(s => s.Position));
        var push = Named(read, "Push");
        Assert.Equal(("PUSH", "Ngực + Vai + Tay sau", (int?)60, "Khởi động vai kỹ.", (int?)0),
            (push.Type, push.MuscleGroups, push.DurationMinutes, push.Note, push.Weekday));
        Assert.Equal(("FULL BODY", (int?)null), (Named(read, "Full").Type, Named(read, "Full").Weekday));
        Assert.Equal("CHEST + BACK", Named(read, "Pull").Type);
        Assert.All(read.Sessions, s => Assert.Empty(s.Exercises));
    }

    // @ADR-f05a-phase-buoi-tap-003: PUT không gửi "sessions" → giữ nguyên buổi (chỉ đổi thông tin phase)
    [Fact]
    public async Task ADR003_Save_without_sessions_keeps_sessions()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0));

        var response = await SaveAsync(admin, saved, null, sessionsPerWeek: 5);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(5, read.SessionsPerWeek);
        Assert.Equal((int?)0, Named(read, "Push").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-012: 0 / 8 buổi mỗi tuần → 400; 1, 4, 7 → lưu được
    [Fact]
    public async Task BR012_Sessions_per_week_must_be_1_to_7()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        foreach (var wrong in new[] { 0, 8 })
            await AssertProblemAsync(await SaveAsync(admin, phase, null, wrong), HttpStatusCode.BadRequest,
                "phase.sessions_per_week_out_of_range");
        foreach (var ok in new[] { 1, 4, 7 })
        {
            var response = await SaveAsync(admin, phase, null, ok);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            phase = await GetAsync(admin, phase.Id);
            Assert.Equal(ok, phase.SessionsPerWeek);
        }
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Sáu có Legs → lưu; thứ Hai có cả Push và Pull → 400, phase giữ nguyên
    [Fact]
    public async Task BR014_Two_sessions_on_the_same_weekday_are_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Legs", 4));

        await AssertProblemAsync(await SaveAsync(admin, saved, [Session("Push", 0), Session("Pull", 0)]),
            HttpStatusCode.BadRequest, "session.weekday_taken");

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal("Legs", NameOn(read, 4));
        Assert.Single(read.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-015: Push thứ Hai → thứ Năm (Legs đang ở thứ Năm thành chưa xếp): giữ Id, thứ Hai là ngày nghỉ
    [Fact]
    public async Task BR015_Moving_a_session_frees_the_old_weekday()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 3));
        var push = Named(saved, "Push");

        await SaveOkAsync(admin, saved, Keep(push, 3), Keep(Named(saved, "Legs"), null));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(push.Id, Named(read, "Push").Id);
        Assert.Equal("Push", NameOn(read, 3));
        Assert.Null(NameOn(read, 0));
        Assert.Null(Named(read, "Legs").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi Push gửi hai lần (thứ Hai và thứ Năm) → 400
    [Fact]
    public async Task BR015_The_same_session_on_two_weekdays_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push"));
        var push = Named(saved, "Push");

        await AssertProblemAsync(await SaveAsync(admin, saved, [Keep(push, 0), Keep(push, 3)]),
            HttpStatusCode.BadRequest, "session.duplicate");

        Assert.Null(Named(await GetAsync(admin, saved.Id), "Push").Weekday);
    }

    // @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: đổi chỗ (Push thứ Hai ↔ Legs thứ Năm) và
    // xoay vòng ba buổi trong một lần lưu — kết quả cuối hợp lệ nên phải lưu được dù chỉ mục (PhaseId, Weekday) duy nhất
    [Fact]
    public async Task ADR002_Swapping_weekdays_between_sessions_saves()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 3));

        saved = await SaveOkAsync(admin, saved, Keep(Named(saved, "Push"), 3), Keep(Named(saved, "Legs"), 0));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal(("Legs", "Push"), (NameOn(read, 0), NameOn(read, 3)));

        var rotated = await SaveOkAsync(admin, read,
            Keep(Named(read, "Legs"), 1), Keep(Named(read, "Push"), 0), Session("Pull", 3));
        rotated = await SaveOkAsync(admin, rotated,
            Keep(Named(rotated, "Legs"), 3), Keep(Named(rotated, "Push"), 1), Keep(Named(rotated, "Pull"), 0));

        var final = await GetAsync(admin, rotated.Id);
        Assert.Equal(("Pull", "Push", "Legs"), (NameOn(final, 0), NameOn(final, 1), NameOn(final, 3)));
        Assert.Equal(3, await SessionRowsAsync(factory, final.Id));
    }

    // @BR-f05a-phase-buoi-tap-016: 4 buổi mỗi tuần, mới xếp 3, có buổi chưa xếp/chưa có bài, tổng 5 buổi → nháp lưu được
    [Fact]
    public async Task BR016_Draft_with_unscheduled_and_empty_sessions_saves()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin, sessionsPerWeek: 4);

        await SaveOkAsync(admin, phase,
            Session("Push", 0), Session("Pull", 1), Session("Legs", 3), Session("Upper"), Session("Arms"));

        var read = await GetAsync(admin, phase.Id);
        Assert.Equal(5, read.Sessions.Count);
        Assert.Null(Named(read, "Upper").Weekday);
        Assert.Empty(Named(read, "Upper").Exercises);
    }

    // @BR-f05a-phase-buoi-tap-017: không tên / chỉ khoảng trắng → session.name_required; 101 ký tự → session.name_too_long; 100 → lưu
    [Fact]
    public async Task BR017_Session_name_is_required_and_at_most_100_characters()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        foreach (var blank in new[] { null, "", "   " })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Session(blank)]),
                HttpStatusCode.BadRequest, "session.name_required");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session(new string('a', 101))]),
            HttpStatusCode.BadRequest, "session.name_too_long");

        var saved = await SaveOkAsync(admin, phase, Session(new string('a', 100)));
        Assert.Equal(100, Assert.Single(saved.Sessions).Name.Length);
    }

    // @BR-f05a-phase-buoi-tap-018: "CARDIO" → 400; không kiểu → null; đủ 13 mã khứ hồi đúng chữ
    [Fact]
    public async Task BR018_Session_type_is_one_of_the_13_codes_or_empty()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Cardio", type: "CARDIO")]),
            HttpStatusCode.BadRequest, "session.type_invalid");

        await SaveOkAsync(admin, phase,
            [Session("Không kiểu"), Session("Kiểu trống", type: ""), .. AllTypeCodes.Select(code => Session($"Buổi {code}", type: code))]);

        var read = await GetAsync(admin, phase.Id);
        Assert.Null(Named(read, "Không kiểu").Type);
        Assert.Null(Named(read, "Kiểu trống").Type);
        Assert.Equal(AllTypeCodes, AllTypeCodes.Select(code => Named(read, $"Buổi {code}").Type));
    }

    // Giới hạn còn lại của buổi: nhóm cơ ≤ 200, ghi chú ≤ 2000, thời lượng 45/60/75, thứ 0–6
    [Fact]
    public async Task Session_field_limits_are_enforced()
    {
        var admin = await factory.AdminClientAsync();
        var phase = await NewPhaseAsync(admin);

        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", muscleGroups: new string('m', 201))]),
            HttpStatusCode.BadRequest, "session.muscle_groups_too_long");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", note: new string('n', 2001))]),
            HttpStatusCode.BadRequest, "session.note_too_long");
        await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", durationMinutes: 50)]),
            HttpStatusCode.BadRequest, "session.duration_invalid");
        foreach (var weekday in new[] { -1, 7 })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Session("Push", weekday)]),
                HttpStatusCode.BadRequest, "session.weekday_invalid");

        var saved = await SaveOkAsync(admin, phase,
            Session("Push", 6, muscleGroups: new string('m', 200), durationMinutes: 45, note: new string('n', 2000)),
            Session("Pull", durationMinutes: 75));
        Assert.Equal((200, 2000, (int?)45, (int?)6),
            (Named(saved, "Push").MuscleGroups!.Length, Named(saved, "Push").Note!.Length, Named(saved, "Push").DurationMinutes,
                Named(saved, "Push").Weekday));
        Assert.Equal((int?)75, Named(saved, "Pull").DurationMinutes);
    }

    // @BR-f05a-phase-buoi-tap-019: bỏ Legs (thứ Sáu) khỏi danh sách → dòng PhaseSessions bị xoá, thứ Sáu là ngày nghỉ
    [Fact]
    public async Task BR019_Omitted_session_is_deleted_and_its_weekday_freed()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0), Session("Legs", 4));
        Assert.Equal(2, await SessionRowsAsync(factory, saved.Id));

        await SaveOkAsync(admin, saved, Keep(Named(saved, "Push"), 0));

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal("Push", Assert.Single(read.Sessions).Name);
        Assert.Null(NameOn(read, 4));
        Assert.Equal(1, await SessionRowsAsync(factory, saved.Id));
    }

    // @ADR-f05a-phase-buoi-tap-003: một buổi lỗi → 400 và không buổi nào bị đổi
    [Fact]
    public async Task ADR003_Rejected_save_changes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0));
        var push = Named(saved, "Push");

        await AssertProblemAsync(
            await SaveAsync(admin, saved, [Session("Push A", 2, push.Id), Session(null)]),
            HttpStatusCode.BadRequest, "session.name_required");

        var read = Named(await GetAsync(admin, saved.Id), "Push");
        Assert.Equal((push.Id, "Push", (int?)0), (read.Id, read.Name, read.Weekday));
    }

    // NFR-f05a-phase-buoi-tap-002: gửi Id buổi của phase khác → thành buổi mới của phase này, phase kia không đổi
    [Fact]
    public async Task NFR002_Session_id_of_another_phase_creates_a_new_session()
    {
        var admin = await factory.AdminClientAsync();
        var other = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push"));
        var foreign = Named(other, "Push");

        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Push", 0, foreign.Id));

        Assert.NotEqual(foreign.Id, Named(saved, "Push").Id);
        var untouched = Named(await GetAsync(admin, other.Id), "Push");
        Assert.Equal((foreign.Id, (int?)null), (untouched.Id, untouched.Weekday));
    }

    // Thân lưu có phần tử null trong danh sách buổi / bài → 400 phase.sessions_invalid (không 500), phase giữ nguyên
    [Fact]
    public async Task Null_session_or_exercise_entries_are_rejected_with_400()
    {
        var admin = await factory.AdminClientAsync();
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), Session("Legs", 4));

        await AssertProblemAsync(await SaveAsync(admin, saved, [null!]), HttpStatusCode.BadRequest, "phase.sessions_invalid");
        await AssertProblemAsync(await SaveAsync(admin, saved, [new { name = "Push", weekday = 0, exercises = new object?[] { null } }]),
            HttpStatusCode.BadRequest, "phase.sessions_invalid");

        var read = await GetAsync(admin, saved.Id);
        Assert.Equal("Legs", NameOn(read, 4));
        Assert.Single(read.Sessions);
    }
}
