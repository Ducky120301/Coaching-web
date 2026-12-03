using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class PhaseCloneApiTests(ApiFactory factory)
{
    private static readonly DateOnly Start = PhaseCloneRequests.CloneStart;

    /// <summary>Học viên nguồn + phase nháp "PPL + Upper" (03/11/2026, 4 tuần, 4 buổi, có mục tiêu + ghi chú).</summary>
    private static async Task<PhaseDetailDto> SourceAsync(HttpClient admin)
    {
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        return await PhaseRequests.CreateAsync(admin, owner.Id,
            new CreatePhaseCommand("PPL + Upper", new DateOnly(2026, 11, 3), 4, 4, "Recomp · giảm mỡ, tăng cơ",
                "Nghỉ Thứ 4 và Chủ nhật."));
    }

    private Task<int> PhasesOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Phases] WHERE [StudentId] = {studentId}");

    private Task<int> ProgramsOfAsync(Guid studentId) =>
        PhaseRequests.CountAsync(factory, $"SELECT COUNT(*) AS [Value] FROM [Programs] WHERE [StudentId] = {studentId}");

    // @ADR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-009 @BR-f05c-nhan-ban-phase-011
    // @BR-f05c-nhan-ban-phase-014 @BR-f05c-nhan-ban-phase-015: (schema sẵn có đủ chỗ cho bản nhân bản) 201 + Location, body là phase Nháp mới của học viên đích, ngày coach nhập, thông tin như nguồn
    [Fact]
    public async Task ADR003_Clone_creates_a_draft_for_the_target_student()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var clone = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        Assert.Equal(PhaseRequests.PhaseUrl(clone.Id), response.Headers.Location!.AbsolutePath, ignoreCase: true);
        Assert.NotEqual(source.Id, clone.Id);
        Assert.Equal((target.Id, "PPL + Upper", "Draft"), (clone.StudentId, clone.Name, clone.Status));
        Assert.Equal((Start, new DateOnly(2027, 1, 4), 4, 4), (clone.StartDate, clone.EndDate, clone.Weeks, clone.SessionsPerWeek));
        Assert.Equal(("Recomp · giảm mỡ, tăng cơ", "Nghỉ Thứ 4 và Chủ nhật."), (clone.Goal, clone.ScheduleNote));
        Assert.NotEmpty(clone.Version);
        Assert.Equivalent(clone, await PhaseRequests.GetAsync(admin, clone.Id), strict: true);
        Assert.Equivalent(source, await PhaseRequests.GetAsync(admin, source.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-009 @ADR-f05c-nhan-ban-phase-003: học viên đích chưa có chương trình → tạo ngầm đúng 1 chương trình
    [Fact]
    public async Task BR009_Target_without_program_gets_one_program_with_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        var only = Assert.Single(await PhaseRequests.ListAsync(admin, target.Id));
        Assert.Equal(("PPL + Upper", "Draft"), (only.Name, only.Status));
    }

    // @BR-f05c-nhan-ban-phase-007: học viên đích đã có chương trình → dùng lại chương trình đó, thêm đúng 1 phase; nguồn vẫn chỉ
    // có phase của mình
    [Fact]
    public async Task BR007_Clone_adds_exactly_one_phase_to_the_existing_program()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Phase sẵn có"));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(2, await PhasesOfAsync(target.Id));
        Assert.Equal(1, await ProgramsOfAsync(target.Id));
        Assert.Equal(1, await PhaseRequests.CountAsync(factory,
            $"SELECT COUNT(DISTINCT [ProgramId]) AS [Value] FROM [Phases] WHERE [StudentId] = {target.Id}"));
        Assert.Equal(1, await PhasesOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-008 @BR-f05c-nhan-ban-phase-014: đích = chủ nguồn → hai phase cùng tên, nguồn còn nguyên
    [Fact]
    public async Task BR008_Clone_for_the_source_owner_gives_two_phases_with_the_same_name()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, source.StudentId, source.Id, new DateOnly(2027, 1, 5));

        var list = await PhaseRequests.ListAsync(admin, source.StudentId);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("PPL + Upper", "Draft"), (p.Name, p.Status)));
        Assert.Contains(list, p => p.Id == source.Id && p.StartDate == new DateOnly(2026, 11, 3));
        Assert.Contains(list, p => p.Id == clone.Id && p.StartDate == new DateOnly(2027, 1, 5));
        Assert.Equal(1, await ProgramsOfAsync(source.StudentId));
    }

    // @BR-f05c-nhan-ban-phase-009: nguồn ở trạng thái khác Nháp (Đã kết thúc — đặt thẳng trong DB) → bản vẫn là Nháp
    [Fact]
    public async Task BR009_Clone_of_an_ended_phase_is_a_draft()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        await PhaseRequests.SetStatusAsync(factory, source.Id, "Ended");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal("Draft", clone.Status);
        Assert.Equal("Ended", (await PhaseRequests.GetAsync(admin, source.Id)).Status);
    }

    // @ADR-f05c-nhan-ban-phase-003: thiếu nguồn hoặc Id nguồn lạ → 404 phase.not_found, không tạo gì
    [Fact]
    public async Task ADR003_Missing_or_unknown_source_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, null, Start),
            HttpStatusCode.NotFound, "phase.not_found");
        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, target.Id, Guid.NewGuid(), Start),
            HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-005: học viên đích không tồn tại → 404 student.not_found
    [Fact]
    public async Task BR005_Unknown_target_student_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, Guid.NewGuid(), source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
    }

    // @BR-f05c-nhan-ban-phase-005 NFR-f05c-nhan-ban-phase-003: học viên đích của coach khác → như không tồn tại, không tạo phase
    [Fact]
    public async Task BR005_Target_student_of_another_coach_is_not_found()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreign = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");

        await PhaseRequests.AssertProblemAsync(await PhaseCloneRequests.CloneAsync(admin, foreign.Id, source.Id, Start),
            HttpStatusCode.NotFound, "student.not_found");
        Assert.Equal(0, await PhasesOfAsync(foreign.Id));
        Assert.Equal(0, await ProgramsOfAsync(foreign.Id));
    }

    // NFR-f05c-nhan-ban-phase-003: AdminOnly — học viên gọi POST clone → 403, không tạo phase
    [Fact]
    public async Task NFR003_Student_cannot_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        var response = await PhaseCloneRequests.CloneAsync(student, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đã kết thúc coaching → 409 phase.student_ended, không có phase/chương trình mới
    [Fact]
    public async Task BR006_Target_who_ended_coaching_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Đỗ Gia Huy");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Ended");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.student_ended");
        Assert.Equal("Học viên đã kết thúc coaching.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-006: học viên đích đang tạm dừng → nhân bản được
    [Fact]
    public async Task BR006_Paused_target_gets_the_clone()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Lê Minh Khoa");
        await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Paused");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal((target.Id, "Draft"), (clone.StudentId, clone.Status));
    }

    // @BR-f05c-nhan-ban-phase-010: thiếu ngày bắt đầu → 400 phase.start_required, không có phase/chương trình mới (lỗi Domain
    // ném trước Add/SaveChanges — ADR-f05c-nhan-ban-phase-003)
    [Fact]
    public async Task BR010_Clone_without_start_date_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, null);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "phase.start_required");
        Assert.Equal("Chọn ngày bắt đầu phase.", await PhaseRequests.TitleAsync(response));
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-010: ngày quá khứ vẫn được
    [Fact]
    public async Task BR010_Clone_may_start_in_the_past()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, new DateOnly(2025, 1, 6));

        Assert.Equal(new DateOnly(2025, 1, 6), clone.StartDate);
    }

    // @BR-f05c-nhan-ban-phase-012: khoảng ngày bản (ngày mới + số tuần nguồn) chồng phase Đã lên lịch / Đang chạy của đích →
    // 409 phase.overlaps đúng câu chữ, không có phase mới; bắt đầu sau ngày kết thúc phase đó thì được
    [Theory]
    [InlineData("Scheduled")]
    [InlineData("Running")]
    public async Task BR012_Clone_overlapping_a_published_phase_is_rejected(string status)
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var published = await PhaseRequests.CreateAsync(admin, target.Id,
            PhaseRequests.Command("Phase đã lên lịch", new DateOnly(2026, 11, 10)));   // 10/11–07/12
        await PhaseRequests.SetStatusAsync(factory, published.Id, status);

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, new DateOnly(2026, 12, 5));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal("Trùng ngày với phase Phase đã lên lịch (10/11–07/12).", await PhaseRequests.TitleAsync(response));
        Assert.Equal(1, await PhasesOfAsync(target.Id));

        var after = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);   // 08/12 > 07/12
        Assert.Equal(Start, after.StartDate);
        Assert.Equal(2, await PhasesOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-013: chồng phase Nháp của đích thì được
    [Fact]
    public async Task BR013_Clone_may_overlap_a_draft_of_the_target()
    {
        var admin = await factory.AdminClientAsync();
        var source = await SourceAsync(admin);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Thử Full body", Start));

        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var list = await PhaseRequests.ListAsync(admin, target.Id);
        Assert.Equal(2, list.Count);
        Assert.All(list, p => Assert.Equal(("Draft", Start), (p.Status, p.StartDate)));
    }

    /// <summary>
    /// Phase nguồn có Push (thứ Hai) + Legs (thứ Sáu: <paramref name="hackSquat"/> 3 sets 6–8 RIR 1–2 nghỉ 150 ghi chú, rồi
    /// <paramref name="legCurl"/> 3 sets 10–12) + Upper (chưa xếp ngày, chưa có bài).
    /// </summary>
    private static async Task<PhaseDetailDto> SourceWithSessionsAsync(HttpClient admin, Guid hackSquat, Guid legCurl)
    {
        var source = await SourceAsync(admin);
        return await SessionExerciseRequests.SaveOkAsync(admin, source,
        [
            new SessionDraft(null, "Push", "PUSH", "Ngực, vai trước", 60, "Khởi động vai", 0, []),
            new SessionDraft(null, "Legs", "LEGS", "Đùi trước, mông", 75, "Giữ lưng thẳng", 4,
            [
                SessionExerciseRequests.Row(hackSquat, 3, "6-8", "1-2", rest: 150, note: "Chân hẹp"),
                SessionExerciseRequests.Row(legCurl, 3, "10-12"),
            ]),
            new SessionDraft(null, "Upper", "UPPER", null, null, null, null, []),
        ]);
    }

    private static object SessionShape(PhaseSessionDto s) =>
        (s.Position, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday, s.Exercises.Count);

    private static object RowShape(SessionExerciseDto e) =>
        (e.Position, e.ExerciseId, e.Name, e.MuscleGroup, e.Equipment, e.VideoUrl, e.Sets, e.Reps, e.Rir, e.Rpe, e.RestSeconds, e.Note);

    private static List<SessionExerciseDto> Rows(PhaseDetailDto phase, string session) =>
        phase.Sessions.Single(s => s.Name == session).Exercises.OrderBy(e => e.Position).ToList();

    // @BR-f05c-nhan-ban-phase-016 @BR-f05c-nhan-ban-phase-017 @BR-f05c-nhan-ban-phase-018 @ADR-f05c-nhan-ban-phase-001: buổi theo
    // thứ tự với kiểu, nhóm cơ, thời lượng, ghi chú, thứ (chưa xếp vẫn null); bài theo thứ tự với liều + ghi chú; Id mới hết
    [Fact]
    public async Task BR016_BR017_BR018_Clone_copies_sessions_schedule_and_rows()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var sourceSessions = source.Sessions.OrderBy(s => s.Position).ToList();
        var cloneSessions = clone.Sessions.OrderBy(s => s.Position).ToList();
        Assert.Equal(new[] { "Push", "Legs", "Upper" }, cloneSessions.Select(s => s.Name));
        Assert.Equal(sourceSessions.Select(SessionShape), cloneSessions.Select(SessionShape));
        Assert.Equal(new int?[] { 0, 4, null }, cloneSessions.Select(s => s.Weekday));
        Assert.Equal(Rows(source, "Legs").Select(RowShape), Rows(clone, "Legs").Select(RowShape));
        Assert.Equal(("6-8", "1-2", 150, "Chân hẹp"),
            (Rows(clone, "Legs")[0].Reps, Rows(clone, "Legs")[0].Rir, Rows(clone, "Legs")[0].RestSeconds, Rows(clone, "Legs")[0].Note));
        Assert.Empty(sourceSessions.Select(s => s.Id).Intersect(cloneSessions.Select(s => s.Id)));
        Assert.Empty(Rows(source, "Legs").Select(r => r.Id).Intersect(Rows(clone, "Legs").Select(r => r.Id)));
        Assert.Equivalent(clone, await PhaseRequests.GetAsync(admin, clone.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-018: bài lặp hai lần trong buổi → chép cả hai dòng với liều riêng
    [Fact]
    public async Task BR018_Clone_copies_a_repeated_exercise_twice()
    {
        var admin = await factory.AdminClientAsync();
        var squat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Squat"), "Đùi trước");
        var source = await SessionExerciseRequests.SaveOkAsync(admin, await SourceAsync(admin),
        [
            SessionExerciseRequests.Legs(
                SessionExerciseRequests.Row(squat.Id, 3, "5-6", "1-2", rest: 180),
                SessionExerciseRequests.Row(squat.Id, 2, "12-15", "2-3", rest: 90)),
        ]);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var rows = Rows(clone, "Legs");
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(squat.Id, r.ExerciseId));
        Assert.Equal(new[] { (3, "5-6", "1-2", 180), (2, "12-15", "2-3", 90) }, rows.Select(r => (r.Sets, r.Reps, r.Rir, r.RestSeconds)));
    }

    // @BR-f05c-nhan-ban-phase-019 @ADR-f05c-nhan-ban-phase-001: bài đã sửa tên/link video trong thư viện và bài đang ẩn → bản giữ
    // bản chụp cũ của nguồn (tên, nhóm cơ, dụng cụ, link video), không lấy lại từ thư viện, không bị từ chối vì bài ẩn (OQ-06)
    [Fact]
    public async Task BR019_Clone_keeps_old_snapshots_of_edited_and_hidden_exercises()
    {
        var admin = await factory.AdminClientAsync();
        var oldVideo = $"https://www.youtube.com/watch?v={Guid.NewGuid():N}";
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước",
            change: c => c with { VideoUrl = oldVideo });
        var sissy = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Sissy Squat"), "Đùi trước");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, sissy.Id);
        var renamed = await ExerciseRequests.UpdateAsync(admin, hackSquat,
            c => c with { Name = ExerciseRequests.UniqueName("Hack Squat máy"), VideoUrl = "https://www.youtube.com/watch?v=moi" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{ExerciseRequests.Url}/{sissy.Id}/hide", null)).StatusCode);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        var rows = Rows(clone, "Legs");
        Assert.Equal((hackSquat.Name, oldVideo), (rows[0].Name, rows[0].VideoUrl));
        Assert.Equal(sissy.Id, rows[1].ExerciseId);
        Assert.Equal(sissy.Name, rows[1].Name);
        Assert.Equal(Rows(source, "Legs").Select(r => (r.Name, r.MuscleGroup, r.Equipment, r.VideoUrl)),
            rows.Select(r => (r.Name, r.MuscleGroup, r.Equipment, r.VideoUrl)));
    }

    // @BR-f05c-nhan-ban-phase-027: PUT bản A (Hack Squat 4 sets) → nguồn và bản B vẫn 3 sets
    [Fact]
    public async Task BR027_Saving_one_clone_changes_neither_the_source_nor_another_clone()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var cloneA = await PhaseCloneRequests.CloneOkAsync(admin, (await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân")).Id,
            source.Id, Start);
        var cloneB = await PhaseCloneRequests.CloneOkAsync(admin, (await StudentRequests.CreateAsync(admin, "Lê Minh Khoa")).Id,
            source.Id, Start);

        var drafts = SessionExerciseRequests.Drafts(cloneA)
            .Select(s => s with { Exercises = s.Exercises.Select(e => e.ExerciseId == hackSquat.Id ? e with { Sets = 4 } : e).ToList() })
            .ToList();
        var savedA = await SessionExerciseRequests.SaveOkAsync(admin, cloneA, drafts);

        Assert.Equal(4, Rows(savedA, "Legs")[0].Sets);
        Assert.Equal(3, Rows(await PhaseRequests.GetAsync(admin, source.Id), "Legs")[0].Sets);
        Assert.Equal(3, Rows(await PhaseRequests.GetAsync(admin, cloneB.Id), "Legs")[0].Sets);
        Assert.Equivalent(source, await PhaseRequests.GetAsync(admin, source.Id), strict: true);
    }

    // @BR-f05c-nhan-ban-phase-029 @ADR-f05c-nhan-ban-phase-007 (hồi quy PhaseExerciseUsage, không đổi code): bài còn trong bản
    // nhân bản Nháp không xoá được dù nguồn đã xoá (409 exercise.in_use); xoá cả nguồn và bản thì xoá được
    [Fact]
    public async Task BR029_Exercise_in_a_clone_cannot_be_deleted_until_both_phases_are_gone()
    {
        var admin = await factory.AdminClientAsync();
        var hackSquat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"), "Đùi trước");
        var legCurl = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Leg Curl"), "Đùi sau");
        var source = await SourceWithSessionsAsync(admin, hackSquat.Id, legCurl.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, Start);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);
        var blocked = await admin.DeleteAsync($"{ExerciseRequests.Url}/{hackSquat.Id}");
        await PhaseRequests.AssertProblemAsync(blocked, HttpStatusCode.Conflict, "exercise.in_use");
        Assert.Equal("Bài đang có trong giáo án, chỉ ẩn được.", await PhaseRequests.TitleAsync(blocked));
        Assert.Equal(hackSquat.Id, (await ExerciseRequests.GetAsync(admin, hackSquat.Id)).Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(clone.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{ExerciseRequests.Url}/{hackSquat.Id}")).StatusCode);
    }

    // ===== Task 3: thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu; độc lập khi xoá nguồn; thực phẩm đang dùng =====

    private static readonly DateOnly MenuCloneStart = new(2026, 12, 8);

    private static MealCommand MenuMeal(string name, string? start, string? end, params (Guid Food, decimal Quantity)[] items) =>
        new(null, null, name, start, end, items.Select(i => (MealItemCommand?)new MealItemCommand(null, null, i.Food, i.Quantity)).ToList());

    /// <summary>Thực đơn đang lưu thành lệnh giữ Id bữa/món + lineage (như web "Lưu nháp"); <paramref name="edit"/> sửa từng món.</summary>
    private static List<MealCommand?> MenuKeep(MenuDto menu, Func<MealItemDto, MealItemCommand?>? edit = null) =>
        menu.Meals.OrderBy(m => m.Position).Select(m => (MealCommand?)new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.OrderBy(i => i.Position)
                .Select(i => edit is null ? new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity) : edit(i))
                .Where(c => c is not null).ToList()))
            .ToList();

    private static Task<FoodDetailDto> MenuFoodAsync(HttpClient admin, string label, string group, decimal kcal, decimal carb, decimal fat,
        decimal protein) =>
        FoodRequests.CreateAsync(admin, FoodRequests.UniqueName(label), group, "Gram",
            c => c with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    /// <summary>Cờ khác gốc theo vị trí: (bữa, khác gốc, [món khác gốc]).</summary>
    private static List<string> MenuFlags(PhaseDetailDto phase) => phase.Menu.Meals.OrderBy(m => m.Position)
        .Select(m => $"{m.Position}:{m.DiffersFromOriginal}:" + string.Join(",", m.Items.OrderBy(i => i.Position).Select(i => i.DiffersFromOriginal)))
        .ToList();

    /// <summary>Nội dung phase không kể định danh (Id dòng, lineage, version, ngày, học viên) — để so nguồn ↔ bản qua JSON.</summary>
    private static string MenuContent(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.Select(s => s with { Id = Guid.Empty, Exercises = s.Exercises.Select(e => e with { Id = Guid.Empty }).ToList() }),
        Meals = p.Menu.Meals.Select(m => new { m.Position, m.Name, m.StartTime, m.EndTime, m.DiffersFromOriginal, m.Totals,
            Items = m.Items.Select(i => i with { Id = Guid.Empty, OriginalItemId = null }) }),
        p.Menu.Totals,
        Original = p.OriginalMenu?.Meals.Select(m => new { m.Position, m.Name, m.StartTime, m.EndTime, m.Totals,
            Items = m.Items.Select(i => i with { Id = Guid.Empty, OriginalItemId = null }) }),
        p.Supplements, p.Targets, p.CheckInMetrics,
    });

    // @BR-f05c-nhan-ban-phase-021: thực phẩm đã sửa Protein + thực phẩm đang ẩn trong thư viện → bản giữ bản chụp cũ, tổng ngày bằng nguồn
    [Fact]
    public async Task BR021_Clone_keeps_old_food_snapshots_after_library_edit_and_hide()
    {
        var admin = await factory.AdminClientAsync();
        var ucGa = await MenuFoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m);
        var dua = await MenuFoodAsync(admin, "Dứa", "Fruit", 50m, 13.1m, 0.1m, 0.5m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa trưa", null, null, (ucGa.Id, 200m)), MenuMeal("Bữa phụ", null, null, (dua.Id, 100m))] });
        Assert.Equal(HttpStatusCode.OK, (await FoodRequests.UpdateAsync(admin, ucGa, c => c with { Protein = 23m })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{FoodRequests.Url}/{dua.Id}/hide", null)).StatusCode);

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        var chicken = clone.Menu.Meals.Single(m => m.Name == "Bữa trưa").Items.Single();
        Assert.Equal(22.5m, chicken.Per!.Protein);
        Assert.Equal(ucGa.Name, chicken.Name);
        var pineapple = clone.Menu.Meals.Single(m => m.Name == "Bữa phụ").Items.Single();
        Assert.Equal((dua.Id, dua.Name, 100m), (pineapple.FoodId, pineapple.Name, pineapple.Quantity));
        Assert.Equal(source.Menu.Totals, clone.Menu.Totals);
    }

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023 @ADR-f05c-nhan-ban-phase-002: GET bản ngay sau khi tạo có đúng thực đơn gốc
    // và đúng cờ khác gốc như nguồn; lưu lại bản không đổi gì (giữ Id + lineage) thì cờ vẫn y nguyên
    [Fact]
    public async Task BR023_Clone_shows_the_same_differs_from_original_flags_as_the_source()
    {
        var admin = await factory.AdminClientAsync();
        var trung = await MenuFoodAsync(admin, "Trứng gà", "Protein", 72m, 0.4m, 4.8m, 6.3m);
        var hanhNhan = await MenuFoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m);
        var ucGa = await MenuFoodAsync(admin, "Ức gà", "Protein", 120m, 0m, 2.6m, 22.5m);
        var caTrang = await MenuFoodAsync(admin, "Cá trắng", "Protein", 90m, 0m, 1m, 19.6m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var pinned = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [MenuMeal("Bữa sáng", "07:00", "08:00", (trung.Id, 100m), (hanhNhan.Id, 20m)), MenuMeal("Bữa trưa", null, null, (ucGa.Id, 200m))],
            PinOriginalMenu = true,
        });
        var source = await PhaseRequests.SaveOkAsync(admin, pinned, c => c with
        {
            Meals = MenuKeep(pinned.Menu, i => i.FoodId == hanhNhan.Id ? null
                : i.FoodId == ucGa.Id ? new MealItemCommand(i.Id, i.OriginalItemId, caTrang.Id, i.Quantity)
                : new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)),
        });
        Assert.Equal(new[] { "1:True:False", "2:False:True" }, MenuFlags(source));

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(MenuFlags(source), MenuFlags(clone));
        // so với nguồn đọc lại từ DB (response của PUT giữ decimal chưa qua cột DB → khác scale khi serialize)
        Assert.Equal(MenuContent(await PhaseRequests.GetAsync(admin, source.Id)), MenuContent(clone));
        Assert.All(clone.Menu.Meals, m => Assert.Contains(m.OriginalMealId!.Value, clone.OriginalMenu!.Meals.Select(o => o.Id)));
        Assert.DoesNotContain(clone.OriginalMenu!.Meals.Select(o => o.Id), id => source.OriginalMenu!.Meals.Any(o => o.Id == id));

        var resaved = await PhaseRequests.SaveOkAsync(admin, clone, c => c with { Meals = MenuKeep(clone.Menu) });
        Assert.Equal(MenuFlags(source), MenuFlags(resaved));
    }

    // @BR-f05c-nhan-ban-phase-024 @BR-f05c-nhan-ban-phase-025: thực phẩm bổ sung, chỉ tiêu, tập chỉ số check-in rỗng chép qua API
    [Fact]
    public async Task BR025_Clone_copies_supplements_targets_and_empty_check_in_metrics()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Supplements = [new SupplementCommand("Creatine", "5 gram", "PreWorkout", "Trước buổi tập"), new SupplementCommand("Omega 3", null, "Micronutrient", null)],
            Targets = new TargetsCommand(new TargetCommand("Range", 10000, 12000), new TargetCommand("AtLeast", 7, null), null, null, "Giảm 0,2–0,3 kg/tuần"),
            CheckInMetrics = [],
        });
        Assert.Empty(source.CheckInMetrics);

        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);

        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(source.Supplements, clone.Supplements);
        Assert.Equal(source.Targets, clone.Targets);
        Assert.Empty(clone.CheckInMetrics);
    }

    // @BR-f05c-nhan-ban-phase-028: xoá phase nguồn → bản còn nguyên (GET 200, nội dung bằng lúc vừa nhân bản)
    [Fact]
    public async Task BR028_Deleting_the_source_leaves_the_clone_intact()
    {
        var admin = await factory.AdminClientAsync();
        var com = await MenuFoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [MenuMeal("Bữa trưa", "12:00", null, (com.Id, 250m))],
            PinOriginalMenu = true,
            Supplements = [new SupplementCommand("Creatine", "5 gram", "PreWorkout", null)],
        });
        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        var before = await PhaseRequests.GetAsync(admin, created.Id);
        var saved = await PhaseRequests.GetAsync(admin, source.Id); // nguồn đọc từ DB (cùng scale decimal với bản)

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);

        var after = await PhaseRequests.GetAsync(admin, created.Id);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(after));
        Assert.Equal(MenuContent(saved), MenuContent(after));
    }

    private static async Task MenuAssertFoodInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("food.in_use", await StudentRequests.ErrorCodeAsync(response));
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", await PhaseRequests.TitleAsync(response));
    }

    // @BR-f05c-nhan-ban-phase-030 @ADR-f05c-nhan-ban-phase-007: thực phẩm còn trong thực đơn bản nhân bản (Nháp) → 409 dù nguồn đã xoá
    [Fact]
    public async Task BR030_Food_in_the_clone_menu_cannot_be_deleted_after_source_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var com = await MenuFoodAsync(admin, "Cơm trắng", "Carb", 130m, 28.7m, 0.3m, 2.7m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa trưa", null, null, (com.Id, 250m))] });
        await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);

        await MenuAssertFoodInUseAsync(await admin.DeleteAsync($"{FoodRequests.Url}/{com.Id}"));

        Assert.Equal(com.Name, (await FoodRequests.GetAsync(admin, com.Id)).Name);
    }

    // @BR-f05c-nhan-ban-phase-030: thực phẩm chỉ còn trong thực đơn GỐC của bản nhân bản → vẫn 409
    [Fact]
    public async Task BR030_Food_only_in_the_clone_original_menu_cannot_be_deleted()
    {
        var admin = await factory.AdminClientAsync();
        var hanhNhan = await MenuFoodAsync(admin, "Hạnh nhân", "Fat", 579m, 21.6m, 49.9m, 21.2m);
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id),
            c => c with { Meals = [MenuMeal("Bữa sáng", null, null, (hanhNhan.Id, 20m))], PinOriginalMenu = true });
        var created = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, source.Id, MenuCloneStart);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(source.Id))).StatusCode);
        var clone = await PhaseRequests.GetAsync(admin, created.Id);
        var dropped = await PhaseRequests.SaveOkAsync(admin, clone,
            c => c with { Meals = MenuKeep(clone.Menu, i => i.FoodId == hanhNhan.Id ? null : new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)) });
        Assert.DoesNotContain(dropped.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == hanhNhan.Id);
        Assert.Contains(dropped.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == hanhNhan.Id);

        await MenuAssertFoodInUseAsync(await admin.DeleteAsync($"{FoodRequests.Url}/{hanhNhan.Id}"));
    }

    // ===== Task 4: phân quyền, trọn vẹn, nội dung đã lưu gần nhất =====

    // NFR-f05c-nhan-ban-phase-003 (OQ-10): phase nguồn của coach khác = không tồn tại → 404 phase.not_found, không tạo chương trình/phase
    [Fact]
    public async Task NFR003_Source_phase_of_another_coach_is_not_found_and_nothing_is_created()
    {
        var admin = await factory.AdminClientAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreignStudent = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");
        var foreignPhase = await PhaseRequests.CreateAsync(otherCoach, foreignStudent.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, foreignPhase.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "phase.not_found");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
        Assert.Equal(1, await PhasesOfAsync(foreignStudent.Id)); // nguồn của coach khác không bị đụng tới
    }

    // NFR-f05c-nhan-ban-phase-003: học viên đích của coach khác → 404 student.not_found, học viên đó không có chương trình/phase mới
    [Fact]
    public async Task NFR003_Target_of_another_coach_gets_no_program_or_phase()
    {
        var admin = await factory.AdminClientAsync();
        var (_, otherCoach) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var foreignStudent = await StudentRequests.CreateAsync(otherCoach, "Học viên coach khác");
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);

        var response = await PhaseCloneRequests.CloneAsync(admin, foreignStudent.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.NotFound, "student.not_found");
        Assert.Equal(0, await PhasesOfAsync(foreignStudent.Id));
        Assert.Equal(0, await ProgramsOfAsync(foreignStudent.Id));
    }

    // NFR-f05c-nhan-ban-phase-004: bị từ chối sau khi chương trình đã được dựng trong bộ nhớ (thiếu ngày bắt đầu) hoặc trước đó (đã kết
    // thúc coaching) → học viên chưa có chương trình vẫn không có dòng Programs / Phases nào
    [Theory]
    [InlineData(false, HttpStatusCode.BadRequest, "phase.start_required")]
    [InlineData(true, HttpStatusCode.Conflict, "phase.student_ended")]
    public async Task NFR004_Rejected_clone_leaves_no_program_or_phase(bool ended, HttpStatusCode status, string code)
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        if (ended)
            await PhaseRequests.ChangeCoachingStatusAsync(admin, target.Id, "Ended");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, ended ? Start : null);

        await PhaseRequests.AssertProblemAsync(response, status, code);
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // NFR-f05c-nhan-ban-phase-004: chồng ngày phase Đã lên lịch → 409, học viên đích vẫn chỉ có phase đó
    [Fact]
    public async Task NFR004_Overlapping_clone_adds_no_phase()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var source = await PhaseRequests.CreateAsync(admin, owner.Id);
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var scheduled = await PhaseRequests.CreateAsync(admin, target.Id, PhaseRequests.Command("Đang lên lịch", Start));
        await PhaseRequests.SetStatusAsync(factory, scheduled.Id, "Scheduled");

        var response = await PhaseCloneRequests.CloneAsync(admin, target.Id, source.Id, Start.AddDays(7));

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.Conflict, "phase.overlaps");
        Assert.Equal(1, await PhasesOfAsync(target.Id));
        Assert.Equal(1, await ProgramsOfAsync(target.Id));
    }

    // @ADR-f05c-nhan-ban-phase-006 NFR-f05c-nhan-ban-phase-004: thực phẩm bị xoá giữa lúc đọc nguồn và lúc ghi bản (FK 547
    // …_Foods_FoodId) → 400 plan.food_unavailable, không còn dòng Programs / Phases mới của học viên đích
    [Fact]
    public async Task ADR006_Food_deleted_while_cloning_maps_to_food_unavailable_and_writes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var source = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, owner.Id), c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa trưa", null, null, [new MealItemCommand(null, null, food.Id, 250)])],
        });
        // đối thủ: xoá phase nguồn (cascade bỏ món của nguồn) rồi xoá thực phẩm — ngay trước khi lưu món của bản nhân bản
        await using var host = ExerciseRequests.WithRace<MealItem>(factory, new Race(), _ => true, async (sp, _) =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Phases] WHERE [Id] = {source.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [Id] = {food.Id}");
        });
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await PhaseCloneRequests.CloneAsync(racing, target.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.food_unavailable");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @ADR-f05c-nhan-ban-phase-006: bài bị xoá giữa lúc đọc nguồn và lúc ghi bản → 400 plan.exercise_unavailable, không ghi gì
    [Fact]
    public async Task ADR006_Exercise_deleted_while_cloning_maps_to_exercise_unavailable_and_writes_nothing()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Hack Squat"));
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var created = await PhaseRequests.CreateAsync(admin, owner.Id);
        var source = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Sessions = [new SessionDraft(null, "Legs", null, null, null, null, 0,
                [new SessionExerciseDraft(null, exercise.Id, null, null, null, null, null, null)])],
        });
        await using var host = ExerciseRequests.WithRace<SessionExercise>(factory, new Race(), _ => true, async (sp, _) =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Phases] WHERE [Id] = {source.Id}");
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Exercises] WHERE [Id] = {exercise.Id}");
        });
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        var response = await PhaseCloneRequests.CloneAsync(racing, target.Id, source.Id, Start);

        await PhaseRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "plan.exercise_unavailable");
        Assert.Equal(0, await PhasesOfAsync(target.Id));
        Assert.Equal(0, await ProgramsOfAsync(target.Id));
    }

    // @BR-f05c-nhan-ban-phase-026: nhân bản chép bản đã lưu gần nhất của nguồn (lần lưu thứ hai), không phải bản lúc tạo
    [Fact]
    public async Task BR026_Clone_copies_the_latest_saved_version_of_the_source()
    {
        var admin = await factory.AdminClientAsync();
        var owner = await StudentRequests.CreateAsync(admin, "Trần Thu Hà");
        var target = await StudentRequests.CreateAsync(admin, "Phạm Hoàng Quân");
        var created = await PhaseRequests.CreateAsync(admin, owner.Id);
        var saved = await PhaseRequests.SaveOkAsync(admin, created, c => c with
        {
            Goal = "Giảm mỡ giữ cơ",
            Sessions = [.. Enumerable.Range(1, 5).Select(i => new SessionDraft(null, $"Buổi {i}", null, null, null, null, null, []))],
        });

        var clone = await PhaseCloneRequests.CloneOkAsync(admin, target.Id, saved.Id, Start);

        Assert.Equal("Giảm mỡ giữ cơ", clone.Goal);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"Buổi {i}"), clone.Sessions.Select(s => s.Name));
    }
}
