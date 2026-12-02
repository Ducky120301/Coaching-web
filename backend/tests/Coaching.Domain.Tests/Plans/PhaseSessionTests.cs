using Coaching.Domain.Common;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseSessionTests
{
    /// <summary>Thứ Ba 10/11/2026 — tuần của phase không trùng tuần lịch (BR-f05a-phase-buoi-tap-006).</summary>
    private static readonly DateOnly Start = new(2026, 11, 10);

    private static readonly string[] AllTypeCodes =
    [
        "PUSH", "PULL", "LEGS", "UPPER", "LOWER", "FULL BODY", "POS", "ANT", "ARMS", "CHEST + BACK", "SHOULDERS + ARMS",
        "GLUTES", "QUADS",
    ];

    private static Phase NewPhase(int weeks = 4, int sessionsPerWeek = 4) =>
        Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", Start, weeks, sessionsPerWeek, null, null));

    private static SessionDraft Draft(string? name, int? weekday = null, Guid? id = null, string? type = null,
        string? muscleGroups = null, int? duration = null, string? note = null) =>
        new(id, name, type, muscleGroups, duration, note, weekday, []);

    private static SessionDraft Keep(PhaseSession s, int? weekday) =>
        Draft(s.Name, weekday, s.Id, s.Type is { } type ? SessionTypes.ToCode(type) : null, s.MuscleGroups, s.DurationMinutes, s.Note);

    private static PhaseSession Named(Phase phase, string name) => phase.Sessions.Single(s => s.Name == name);

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05a-phase-buoi-tap-012: 1–7 buổi mỗi tuần lưu được
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    public void BR012_Sessions_per_week_from_1_to_7_is_kept(int sessionsPerWeek)
    {
        var phase = NewPhase(sessionsPerWeek: sessionsPerWeek);

        Assert.Equal(sessionsPerWeek, phase.SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-012: ngoài 1–7 → không tạo/không lưu, phase giữ số cũ
    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    public void BR012_Sessions_per_week_outside_1_to_7_is_rejected(int sessionsPerWeek)
    {
        Assert.Equal("phase.sessions_per_week_out_of_range", ErrorOf(() => NewPhase(sessionsPerWeek: sessionsPerWeek)));

        var phase = NewPhase(sessionsPerWeek: 4);
        Assert.Equal("phase.sessions_per_week_out_of_range",
            ErrorOf(() => phase.UpdateInfo(new PhaseInfo("PPL + Upper", Start, 4, sessionsPerWeek, null, null))));
        Assert.Equal(4, phase.SessionsPerWeek);
    }

    // @ADR-f05a-phase-buoi-tap-002: thứ tự gửi lên là Position 1..n; chữ bỏ khoảng trắng đầu/cuối, trống → null
    [Fact]
    public void ADR002_Sessions_take_positions_in_the_order_sent_with_trimmed_details()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([
            Draft("  Push ", 0, type: "PUSH", muscleGroups: " Ngực + Vai + Tay sau ", duration: 60, note: " Khởi động vai kỹ. "),
            Draft("Pull", null, muscleGroups: "   ", note: ""),
        ]);

        Assert.Equal(new[] { "Push", "Pull" }, phase.Sessions.OrderBy(s => s.Position).Select(s => s.Name));
        Assert.Equal(new[] { 1, 2 }, phase.Sessions.OrderBy(s => s.Position).Select(s => s.Position));
        var push = Named(phase, "Push");
        Assert.NotEqual(Guid.Empty, push.Id);
        Assert.Equal(SessionType.Push, push.Type);
        Assert.Equal("Ngực + Vai + Tay sau", push.MuscleGroups);
        Assert.Equal(60, push.DurationMinutes);
        Assert.Equal("Khởi động vai kỹ.", push.Note);
        Assert.Equal(0, push.Weekday);
        var pull = Named(phase, "Pull");
        Assert.Null(pull.Type);
        Assert.Null(pull.MuscleGroups);
        Assert.Null(pull.Note);
        Assert.Null(pull.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-013: phase 4 tuần bắt đầu thứ Ba, Push thứ Hai + Pull thứ Ba → tuần nào cũng vậy; ngoài phase → không buổi
    [Fact]
    public void BR013_Weekly_template_repeats_in_every_week()
    {
        var phase = NewPhase(weeks: 4);
        phase.ReplaceSessions([Draft("Push", PhaseSession.Monday), Draft("Pull", 1)]);

        foreach (var (_, weekStart, weekEnd) in PhaseCalendar.Weeks(phase.StartDate, phase.Weeks))
        {
            var days = Enumerable.Range(0, 7).Select(weekStart.AddDays).ToList();
            Assert.Equal(weekEnd, days[^1]);
            Assert.Equal("Push", phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 0))?.Name);
            Assert.Equal("Pull", phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 1))?.Name);
            Assert.Null(phase.SessionOn(days.Single(d => PhaseSession.WeekdayOf(d) == 2)));
        }

        Assert.Null(phase.SessionOn(new DateOnly(2026, 11, 9)));   // thứ Hai trước ngày bắt đầu
        Assert.Equal("Push", phase.SessionOn(new DateOnly(2026, 12, 7))?.Name); // thứ Hai = ngày kết thúc
        Assert.Null(phase.SessionOn(new DateOnly(2026, 12, 8)));   // thứ Ba sau ngày kết thúc
    }

    // @BR-f05a-phase-buoi-tap-013: Weekday 0 = Thứ Hai … 6 = Chủ nhật
    [Fact]
    public void BR013_Weekday_of_a_date_counts_from_Monday()
    {
        Assert.Equal(0, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 9)));
        Assert.Equal(1, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 10)));
        Assert.Equal(6, PhaseSession.WeekdayOf(new DateOnly(2026, 11, 15)));
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Sáu có một buổi → lưu được
    [Fact]
    public void BR014_One_session_on_a_weekday_is_saved()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Legs", 4)]);

        Assert.Equal(4, Named(phase, "Legs").Weekday);
    }

    // @BR-f05a-phase-buoi-tap-014: thứ Hai có cả Push và Pull → không lưu, phase giữ nguyên
    [Fact]
    public void BR014_Two_sessions_on_one_weekday_are_rejected_and_phase_is_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Legs", 4)]);

        Assert.Equal("session.weekday_taken", ErrorOf(() => phase.ReplaceSessions([Draft("Push", 0), Draft("Pull", 0)])));

        var only = Assert.Single(phase.Sessions);
        Assert.Equal(("Legs", (int?)4), (only.Name, only.Weekday));
    }

    // @BR-f05a-phase-buoi-tap-015: Push thứ Hai → thứ Năm: vẫn là buổi đó (giữ Id), thứ Hai thành ngày nghỉ
    [Fact]
    public void BR015_Moving_a_session_keeps_it_and_frees_the_old_weekday()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0), Draft("Legs", 3)]);
        var push = Named(phase, "Push");
        var legs = Named(phase, "Legs");

        phase.ReplaceSessions([Keep(push, 3), Keep(legs, null)]);

        Assert.Same(push, Named(phase, "Push"));
        Assert.Equal(3, push.Weekday);
        Assert.Null(legs.Weekday);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == 0);
    }

    // @BR-f05a-phase-buoi-tap-015: cùng buổi gửi hai lần (thứ Hai và thứ Năm) → không lưu
    [Fact]
    public void BR015_Same_session_on_two_weekdays_is_rejected()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push")]);
        var push = Named(phase, "Push");

        Assert.Equal("session.duplicate", ErrorOf(() => phase.ReplaceSessions([Keep(push, 0), Keep(push, 3)])));

        Assert.Null(push.Weekday);
    }

    // @BR-f05a-phase-buoi-tap-016: 4 buổi mỗi tuần nhưng mới xếp 3, thêm buổi thứ 5 chưa xếp → nháp vẫn lưu được
    [Fact]
    public void BR016_Draft_keeps_unscheduled_sessions_whatever_the_sessions_per_week()
    {
        var phase = NewPhase(sessionsPerWeek: 4);

        phase.ReplaceSessions([Draft("Push", 0), Draft("Pull", 1), Draft("Legs", 3), Draft("Upper"), Draft("Arms")]);

        Assert.Equal(5, phase.Sessions.Count);
        Assert.Null(Named(phase, "Upper").Weekday);
        Assert.Equal(4, phase.SessionsPerWeek);
    }

    // @BR-f05a-phase-buoi-tap-017: buổi không có tên → báo thiếu tên buổi
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BR017_Session_name_is_required(string? name)
    {
        var phase = NewPhase();

        Assert.Equal("session.name_required", ErrorOf(() => phase.ReplaceSessions([Draft(name)])));
        Assert.Empty(phase.Sessions);
    }

    // @BR-f05a-phase-buoi-tap-017: 100 ký tự lưu được, 101 → không lưu
    [Fact]
    public void BR017_Session_name_is_at_most_100_characters()
    {
        var phase = NewPhase();

        Assert.Equal("session.name_too_long", ErrorOf(() => phase.ReplaceSessions([Draft(new string('a', 101))])));
        phase.ReplaceSessions([Draft(new string('a', 100))]);

        Assert.Equal(100, Assert.Single(phase.Sessions).Name.Length);
    }

    // @BR-f05a-phase-buoi-tap-018: không chọn kiểu → lưu được; 13 mã trong danh sách đều lưu được
    [Fact]
    public void BR018_Session_type_is_optional_or_one_of_the_13_codes()
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Không kiểu", type: null), Draft("Kiểu trống", type: "  "),
            .. AllTypeCodes.Select(code => Draft($"Buổi {code}", type: code))]);

        Assert.Null(Named(phase, "Không kiểu").Type);
        Assert.Null(Named(phase, "Kiểu trống").Type);
        foreach (var code in AllTypeCodes)
            Assert.Equal(code, SessionTypes.ToCode(Named(phase, $"Buổi {code}").Type!.Value));
    }

    // @BR-f05a-phase-buoi-tap-018: kiểu "CARDIO" → không lưu
    [Theory]
    [InlineData("CARDIO")]
    [InlineData("PUSH PULL")]
    public void BR018_Unknown_session_type_is_rejected(string type)
    {
        var phase = NewPhase();

        Assert.Equal("session.type_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Cardio", type: type)])));
    }

    // @BR-f05a-phase-buoi-tap-019: xoá Legs đang ở thứ Sáu → không còn Legs, thứ Sáu là ngày nghỉ
    [Fact]
    public void BR019_Omitted_session_is_removed_and_its_weekday_freed()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0), Draft("Legs", 4)]);
        var push = Named(phase, "Push");

        phase.ReplaceSessions([Keep(push, 0)]);

        Assert.Equal("Push", Assert.Single(phase.Sessions).Name);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == 4);
        Assert.Null(phase.SessionOn(new DateOnly(2026, 11, 13))); // thứ Sáu tuần 1
    }

    // @ADR-f05a-phase-buoi-tap-002: thứ ngoài 0–6 → không lưu
    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void ADR002_Weekday_outside_Monday_to_Sunday_is_rejected(int weekday)
    {
        var phase = NewPhase();

        Assert.Equal("session.weekday_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Push", weekday)])));
    }

    // Thời lượng dự kiến: Khoảng 45/60/75 phút hoặc trống
    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(null)]
    public void Duration_is_45_60_75_minutes_or_empty(int? duration)
    {
        var phase = NewPhase();

        phase.ReplaceSessions([Draft("Push", duration: duration)]);

        Assert.Equal(duration, Assert.Single(phase.Sessions).DurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(90)]
    public void Other_durations_are_rejected(int duration)
    {
        var phase = NewPhase();

        Assert.Equal("session.duration_invalid", ErrorOf(() => phase.ReplaceSessions([Draft("Push", duration: duration)])));
    }

    // Nhóm cơ chính ≤ 200, ghi chú cho học viên ≤ 2000 ký tự
    [Fact]
    public void Muscle_groups_and_note_have_length_limits()
    {
        var phase = NewPhase();

        Assert.Equal("session.muscle_groups_too_long",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push", muscleGroups: new string('m', 201))])));
        Assert.Equal("session.note_too_long",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push", note: new string('n', 2001))])));
        phase.ReplaceSessions([Draft("Push", muscleGroups: new string('m', 200), note: new string('n', 2000))]);

        var push = Assert.Single(phase.Sessions);
        Assert.Equal((200, 2000), (push.MuscleGroups!.Length, push.Note!.Length));
    }

    // @ADR-f05a-phase-buoi-tap-003: kiểm hết rồi mới ghi — một buổi lỗi thì không buổi nào bị đổi
    [Fact]
    public void ADR003_Invalid_session_leaves_every_session_unchanged()
    {
        var phase = NewPhase();
        phase.ReplaceSessions([Draft("Push", 0)]);
        var push = Named(phase, "Push");

        Assert.Equal("session.name_required",
            ErrorOf(() => phase.ReplaceSessions([Draft("Push A", 2, push.Id), Draft(null)])));

        Assert.Same(push, Assert.Single(phase.Sessions));
        Assert.Equal(("Push", (int?)0, 1), (push.Name, push.Weekday, push.Position));
    }

    // NFR-f05a-phase-buoi-tap-002: Id không thuộc phase → buổi mới do server sinh Id
    [Fact]
    public void Unknown_session_id_creates_a_new_session()
    {
        var phase = NewPhase();
        var foreign = Guid.NewGuid();

        phase.ReplaceSessions([Draft("Push", 0, foreign)]);

        Assert.NotEqual(foreign, Assert.Single(phase.Sessions).Id);
    }
}
