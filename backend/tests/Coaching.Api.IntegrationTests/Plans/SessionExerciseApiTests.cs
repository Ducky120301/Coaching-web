using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using static Coaching.Api.IntegrationTests.Plans.SessionExerciseRequests;

namespace Coaching.Api.IntegrationTests.Plans;

[Collection(ApiCollection.Name)]
public sealed class SessionExerciseApiTests(ApiFactory factory)
{
    private const string OldVideo = "https://www.youtube.com/watch?v=hacksquat01";
    private const string NewVideo = "https://www.youtube.com/watch?v=hacksquat02";

    private static string Name(string label) => ExerciseRequests.UniqueName(label);

    private static Task<HttpResponseMessage> HideAsync(HttpClient admin, Guid id) =>
        admin.PostAsync($"{ExerciseRequests.Url}/{id}/hide", null);

    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
    // dòng mới không gửi liều → server chụp bản từ thư viện và áp liều mặc định của bài
    [Fact]
    public async Task BR034_New_row_gets_a_snapshot_and_the_library_default_dose()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo, Sets = 3, RepsMin = 10, RepsMax = 12, RirMin = 1, RirMax = 2, RestSeconds = 90 });
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase, [Legs(Row(exercise.Id))]);

        var row = Assert.Single(Rows(saved));
        Assert.Equal((exercise.Id, exercise.Name, "Đùi trước", "Machine"), (row.ExerciseId, row.Name, row.MuscleGroup, row.Equipment));
        Assert.Equal(OldVideo, row.VideoUrl);
        Assert.Equal((3, "10-12", "1-2", "8-9", 90), (row.Sets, row.Reps, row.Rir, row.Rpe, row.RestSeconds));
        Assert.Equal(1, row.Position);
    }

    // @BR-f05a-phase-buoi-tap-032: đổi tên/video rồi ẩn bài trong thư viện → giáo án giữ bản chụp; lưu lại dòng cũ vẫn được
    [Fact]
    public async Task BR032_Library_changes_do_not_change_the_plan()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo });
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), [Legs(Row(exercise.Id))]);
        var original = Assert.Single(Rows(saved));

        var edited = await ExerciseRequests.UpdateAsync(admin, await ExerciseRequests.GetAsync(admin, exercise.Id),
            c => c with { Name = Name("Hack Squat Machine"), VideoUrl = NewVideo });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, exercise.Id)).StatusCode);

        var reopened = await GetAsync(admin, saved.Id);
        var row = Assert.Single(Rows(reopened));
        Assert.Equal(exercise.Name, row.Name);
        Assert.Equal(OldVideo, row.VideoUrl);

        var again = await SaveOkAsync(admin, reopened, Drafts(reopened));
        var kept = Assert.Single(Rows(again));
        Assert.Equal((original.Id, exercise.Name), (kept.Id, kept.Name));
        Assert.Equal(OldVideo, kept.VideoUrl);
    }

    // @BR-f05a-phase-buoi-tap-020: bài đang ẩn, của coach khác hoặc không có → 400 plan.exercise_unavailable, phase không đổi
    [Fact]
    public async Task BR020_Hidden_foreign_or_unknown_exercise_cannot_be_added()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, hidden.Id)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await ExerciseRequests.CreateAsync(other, Name("Riêng"));
        var phase = await NewPhaseAsync(admin);

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
            await AssertProblemAsync(await SaveAsync(admin, phase, [Legs(Row(id))]), HttpStatusCode.BadRequest,
                "plan.exercise_unavailable");

        Assert.Empty((await GetAsync(admin, phase.Id)).Sessions);
    }

    // @BR-f05a-phase-buoi-tap-021 @BR-f05a-phase-buoi-tap-022: cùng bài hai lần, liều/ghi chú riêng; thứ tự giữ khi lưu và đổi được
    [Fact]
    public async Task BR021_BR022_Duplicates_are_allowed_and_order_is_kept()
    {
        var admin = await factory.AdminClientAsync();
        var squat = await ExerciseRequests.CreateAsync(admin, Name("Barbell Back Squat"), "Đùi trước", "Barbell");
        var press = await ExerciseRequests.CreateAsync(admin, Name("Leg Press"), "Đùi trước", "Machine");
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase,
            [Legs(Row(squat.Id, 3, "6–8"), Row(press.Id), Row(squat.Id, 2, "10–12", note: "Back-off"))]);

        Assert.Equal(
            new[] { $"{squat.Name}|3|6-8|", $"{press.Name}|3|8-10|", $"{squat.Name}|2|10-12|Back-off" },
            Rows(saved).Select(r => $"{r.Name}|{r.Sets}|{r.Reps}|{r.Note}"));

        var drafts = Drafts(saved);
        var rows = drafts[0].Exercises;
        var reordered = await SaveOkAsync(admin, saved, [drafts[0] with { Exercises = [rows[2], rows[0], rows[1]] }]);

        Assert.Equal(new[] { rows[2].Id!.Value, rows[0].Id!.Value, rows[1].Id!.Value }, Rows(reordered).Select(r => r.Id));
        Assert.Equal(new[] { 1, 2, 3 }, Rows(reordered).Select(r => r.Position));
    }

    // @BR-f05a-phase-buoi-tap-023 @BR-f05a-phase-buoi-tap-024 @BR-f05a-phase-buoi-tap-025 @BR-f05a-phase-buoi-tap-026
    // @BR-f05a-phase-buoi-tap-027 @BR-f05a-phase-buoi-tap-028: giá trị ngoài danh sách → 400 kèm mã, phase không đổi
    [Theory]
    [InlineData(7, null, null, null, null, 0, "plan.sets_invalid")]
    [InlineData(null, "10–15", null, null, null, 0, "plan.reps_invalid")]
    [InlineData(null, null, "5", null, null, 0, "plan.rir_invalid")]
    [InlineData(null, null, "2", "9", null, 0, "plan.rpe_mismatch")]
    [InlineData(null, null, null, null, 100, 0, "plan.rest_invalid")]
    [InlineData(null, null, null, null, null, 501, "plan.note_too_long")]
    public async Task BR023_BR028_Values_outside_the_lists_are_rejected(int? sets, string? reps, string? rir, string? rpe,
        int? rest, int noteLength, string code)
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        var phase = await NewPhaseAsync(admin);
        var note = noteLength == 0 ? null : new string('x', noteLength);

        var response = await SaveAsync(admin, phase, [Legs(Row(exercise.Id, sets, reps, rir, rpe, rest, note))]);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.Empty((await GetAsync(admin, phase.Id)).Sessions);
    }

    // @BR-f05a-phase-buoi-tap-023 … @BR-f05a-phase-buoi-tap-028: giá trị trong danh sách được lưu; chỉ gửi RPE 9–10 → RIR 0–1
    [Fact]
    public async Task BR026_Values_from_the_lists_are_saved_and_rpe_alone_sets_rir()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Incline Chest Press"));
        var phase = await NewPhaseAsync(admin);

        var saved = await SaveOkAsync(admin, phase, [Legs(Row(exercise.Id, 6, "AMRAP", null, "9–10", 240, "  Ghế dốc lên 30°  "))]);

        var row = Assert.Single(Rows(saved));
        Assert.Equal((6, "AMRAP", "0-1", "9-10", 240), (row.Sets, row.Reps, row.Rir, row.Rpe, row.RestSeconds));
        Assert.Equal("Ghế dốc lên 30°", row.Note);
    }

    // @BR-f05a-phase-buoi-tap-019: bỏ buổi khỏi danh sách → dòng bài của buổi đó bị xoá cùng (FK cascade), buổi khác giữ bài
    [Fact]
    public async Task BR019_Omitting_a_session_deletes_its_exercise_rows_with_it()
    {
        var admin = await factory.AdminClientAsync();
        var squat = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        var press = await ExerciseRequests.CreateAsync(admin, Name("Chest Press"));
        var saved = await SaveOkAsync(admin, await NewPhaseAsync(admin), [
            Legs(Row(squat.Id), Row(squat.Id, 2), Row(squat.Id, 3)),
            new SessionDraft(null, "Push", null, null, null, null, null, [Row(press.Id)]),
        ]);
        Assert.Equal(4, await ExerciseRowsAsync(factory, saved.Id));

        await SaveOkAsync(admin, saved, Drafts(saved).Where(s => s.Name == "Push").ToList());

        Assert.Equal(1, await ExerciseRowsAsync(factory, saved.Id));
        Assert.Equal(press.Name, Assert.Single(Rows(await GetAsync(admin, saved.Id), "Push")).Name);
    }
    // @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: xem trước — 8 sets, 10–15, RIR 1, 100 giây → 3, 8–10, RIR 1, 120 giây
    [Fact]
    public async Task BR034_Defaults_endpoint_maps_the_library_dose_value_by_value()
    {
        var admin = await factory.AdminClientAsync();
        var exercise = await ExerciseRequests.CreateAsync(admin, Name("Leg Extension"), "Đùi trước", "Machine",
            c => c with { VideoUrl = OldVideo, Sets = 8, RepsMin = 10, RepsMax = 15, RirMin = 1, RirMax = 1, RestSeconds = 100 });

        var response = await admin.GetAsync($"{DefaultsUrl}/{exercise.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new PhaseExerciseDefaultsDto(exercise.Id, exercise.Name, "Đùi trước", "Machine", OldVideo, 3, "8-10", "1", "9", 120),
            await response.Content.ReadFromJsonAsync<PhaseExerciseDefaultsDto>());
    }

    // @BR-f05a-phase-buoi-tap-020 NFR-f05a-phase-buoi-tap-002: bài ẩn / của coach khác / không có → 404; học viên → 403
    [Fact]
    public async Task BR020_Defaults_endpoint_is_404_for_unavailable_exercises_and_403_for_students()
    {
        var admin = await factory.AdminClientAsync();
        var hidden = await ExerciseRequests.CreateAsync(admin, Name("Hack Squat"));
        Assert.Equal(HttpStatusCode.OK, (await HideAsync(admin, hidden.Id)).StatusCode);
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory);
        var foreign = await ExerciseRequests.CreateAsync(other, Name("Riêng"));

        foreach (var id in new[] { hidden.Id, foreign.Id, Guid.NewGuid() })
            await AssertProblemAsync(await admin.GetAsync($"{DefaultsUrl}/{id}"), HttpStatusCode.NotFound, "exercise.not_found");

        var student = await ExerciseRequests.StudentClientAsync(factory);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync($"{DefaultsUrl}/{foreign.Id}")).StatusCode);
    }
}
