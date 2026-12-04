using Coaching.Application.Plans;
using Coaching.Domain.Exercises;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Tests.Plans;

public sealed class PublishReadinessTests
{
    private const string Video = "https://www.youtube.com/watch?v=landmine";

    private readonly Guid _coachId = Guid.NewGuid();
    private readonly FakeExerciseRepository _library = new();

    private Exercise LibraryExercise(string name, string? video = null)
    {
        var exercise = Exercise.Create(_coachId, name, Guid.NewGuid(), Guid.NewGuid());
        exercise.SetVideo(video);
        _library.Exercises.Add(exercise);
        return exercise;
    }

    /// <summary>
    /// Phase 5 buổi/tuần 4 tuần; <paramref name="sessions"/> = (thứ, Id bài từng dòng); bản chụp lấy tên/video từ
    /// <paramref name="snapshots"/> (mặc định: có video).
    /// </summary>
    private Phase NewPhase((int Weekday, Guid[] Exercises)[] sessions, IReadOnlyDictionary<Guid, ExerciseSnapshot>? snapshots = null,
        int sessionsPerWeek = 5)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), _coachId, Guid.NewGuid(),
            new PhaseInfo("Phase 3", new DateOnly(2026, 12, 8), 4, sessionsPerWeek, null, null));
        phase.ReplaceSessions(
            sessions.Select((s, i) => new SessionDraft(null, $"Buổi {i + 1}", null, null, null, null, s.Weekday,
                s.Exercises.Select(id => new SessionExerciseDraft(null, id, null, null, null, null, null, null)).ToList())).ToList(),
            id => snapshots?.GetValueOrDefault(id) ?? new ExerciseSnapshot("Bài", "Ngực", "Barbell", "https://www.youtube.com/watch?v=x"),
            _ => PlanDose.Default);
        return phase;
    }

    private static void WithMenu(Phase phase) =>
        phase.ReplaceMenu(
            [new MealDraft(null, null, "Bữa sáng", null, null, [new MealItemDraft(null, null, Guid.NewGuid(), 150m)])],
            _ => new FoodSnapshot("Ức gà", FoodGroup.Protein, FoodUnit.Gram, null));

    private Task<PublishReadiness> LoadAsync(Phase phase) => PublishReadiness.LoadAsync(_library, _coachId, phase, CancellationToken.None);

    // @BR-f06a-phat-hanh-vong-doi-008: Landmine press thiếu video có ở 3 buổi → đúng MỘT cảnh báo, mang ExerciseId của bài
    [Fact]
    public async Task BR008_One_warning_per_exercise_even_when_repeated()
    {
        var landmine = LibraryExercise("Landmine press");
        var phase = NewPhase([(0, new[] { landmine.Id }), (1, new[] { landmine.Id }), (3, new[] { landmine.Id }), (4, new[] { Guid.NewGuid() }),
            (5, new[] { Guid.NewGuid() })]);

        var readiness = await LoadAsync(phase);

        var warning = Assert.Single(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal((PublishCheckLevels.Warn, "Landmine press chưa có video mẫu.", (Guid?)landmine.Id),
            (warning.Level, warning.Text, warning.ExerciseId));
    }

    // @BR-f06a-phat-hanh-vong-doi-008 @ADR-f06a-phat-hanh-vong-doi-006 (OQ-02): bản chụp chưa có video nhưng thư viện đã thêm → hết cảnh báo,
    // LibraryVideo trả video thư viện (để điền khi phát hành)
    [Fact]
    public async Task ADR006_Library_video_added_later_clears_the_warning()
    {
        var landmine = LibraryExercise("Landmine press", Video);
        var phase = NewPhase([(0, new[] { landmine.Id })], new Dictionary<Guid, ExerciseSnapshot>
        {
            [landmine.Id] = new("Landmine press", "Vai", "Barbell", null),
        });

        var readiness = await LoadAsync(phase);

        Assert.DoesNotContain(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal(Video, readiness.LibraryVideo(landmine.Id));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: bài đã xoá khỏi thư viện → xét bản chụp (không video → cảnh báo theo tên bản chụp; có video → không)
    [Fact]
    public async Task ADR006_Exercise_gone_from_the_library_is_judged_by_its_snapshot()
    {
        var gone = Guid.NewGuid();
        var goneWithVideo = Guid.NewGuid();
        var phase = NewPhase([(0, new[] { gone, goneWithVideo })], new Dictionary<Guid, ExerciseSnapshot>
        {
            [gone] = new("Cable fly", "Ngực", "Cable", null),
            [goneWithVideo] = new("Dips", "Ngực", "Bodyweight", "https://www.youtube.com/watch?v=dips"),
        }, sessionsPerWeek: 1);

        var readiness = await LoadAsync(phase);

        var warning = Assert.Single(readiness.Items, i => i.Code == PublishCheckCodes.ExerciseWithoutVideo);
        Assert.Equal(("Cable fly chưa có video mẫu.", (Guid?)gone), (warning.Text, warning.ExerciseId));
        Assert.Null(readiness.LibraryVideo(gone));
    }

    // @BR-f06a-phat-hanh-vong-doi-009: khai báo 5 buổi, xếp 4 → cảnh báo "4/5"; xếp đủ 5 → mục đạt
    [Theory]
    [InlineData(4, "warn", "sessions_mismatch", "Lịch mới xếp 4/5 buổi mỗi tuần")]
    [InlineData(5, "ok", "schedule_ok", "Lịch đủ 5 buổi mỗi tuần, 4 tuần")]
    public async Task BR009_Scheduled_sessions_versus_declared(int scheduled, string level, string code, string text)
    {
        var phase = NewPhase(Enumerable.Range(0, scheduled).Select(d => (d, new[] { Guid.NewGuid() })).ToArray());

        var item = (await LoadAsync(phase)).Items[0];

        Assert.Equal((level, code, text), (item.Level, item.Code, item.Text));
    }

    // @BR-f06a-phat-hanh-vong-doi-010 (OQ-03): thực đơn không món → cảnh báo (không chặn); có món → "Thực đơn 1 bữa"
    [Fact]
    public async Task BR010_Empty_menu_warns_and_a_menu_passes()
    {
        var empty = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        var withMenu = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        WithMenu(withMenu);

        Assert.Contains((await LoadAsync(empty)).Items,
            i => (i.Level, i.Code, i.Text) == ("warn", "menu_empty", "Thực đơn chưa có món nào"));
        Assert.Contains((await LoadAsync(withMenu)).Items,
            i => (i.Level, i.Code, i.Text) == ("ok", "menu_ok", "Thực đơn 1 bữa"));
    }

    // @BR-f06a-phat-hanh-vong-doi-011: bỏ cả 5 chỉ số → cảnh báo; theo dõi bước, ngủ, cân nặng → mục đạt liệt kê theo thứ tự prototype
    [Fact]
    public async Task BR011_No_check_in_metric_warns()
    {
        var none = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        none.SetCheckInMetrics(CheckInMetric.None);
        var some = NewPhase([(0, new[] { Guid.NewGuid() })], sessionsPerWeek: 1);
        some.SetCheckInMetrics(CheckInMetric.Steps | CheckInMetric.Sleep | CheckInMetric.Weight);

        Assert.Contains((await LoadAsync(none)).Items,
            i => (i.Level, i.Code, i.Text) == ("warn", "checkin_none", "Chưa theo dõi chỉ số check-in nào"));
        Assert.Contains((await LoadAsync(some)).Items,
            i => (i.Level, i.Code, i.Text) == ("ok", "checkin_ok", "Chỉ tiêu check-in: bước, ngủ, cân nặng"));
    }

    // @ADR-f06a-phat-hanh-vong-doi-006: thứ tự hiển thị — lịch, thực đơn, check-in, rồi cảnh báo video; một truy vấn thư viện cho mọi bài
    [Fact]
    public async Task ADR006_Items_follow_the_prototype_order()
    {
        var landmine = LibraryExercise("Landmine press");
        var phase = NewPhase([(0, new[] { landmine.Id })], sessionsPerWeek: 1);

        var codes = (await LoadAsync(phase)).Items.Select(i => i.Code);

        Assert.Equal(new[] { "schedule_ok", "menu_empty", "checkin_ok", "exercise_without_video" }, codes);
    }
}
