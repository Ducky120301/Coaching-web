using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Buổi tập của phase (bảng PhaseSessions); chỉ <see cref="Phase"/> tạo/sửa buổi.
/// @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-013: <see cref="Weekday"/> là chỗ của buổi trong lịch tuần mẫu dùng chung
/// cho mọi tuần của phase — 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp ngày. Một cột nên mỗi buổi tối đa một thứ (BR-015).
/// </summary>
public sealed class PhaseSession : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int MuscleGroupsMaxLength = 200;
    public const int NoteMaxLength = 2000;
    public const int Monday = 0;
    public const int Sunday = 6;

    /// <summary>Thời lượng dự kiến được chọn (phút): "Khoảng 45/60/75 phút"; null = chưa chọn.</summary>
    public static readonly IReadOnlyList<int> DurationsAllowed = [45, 60, 75];

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public SessionType? Type { get; private set; }

    public string? MuscleGroups { get; private set; }

    public int? DurationMinutes { get; private set; }

    public string? Note { get; private set; }

    public int? Weekday { get; private set; }

    private readonly List<SessionExercise> _exercises = [];

    /// <summary>@BR-f05a-phase-buoi-tap-022: các dòng bài, sắp theo Position khi đọc.</summary>
    public IReadOnlyList<SessionExercise> Exercises => _exercises.OrderBy(e => e.Position).ToList();

    // @BR-f05a-phase-buoi-tap-022: ghi theo đúng thứ tự gửi lên, Position = 1..n; dòng không còn bị bỏ khỏi buổi
    internal void ReplaceExercises(IReadOnlyList<SessionExercise.Pending> rows)
    {
        var applied = rows.Select((row, index) => row.Apply(index + 1)).ToList();
        _exercises.Clear();
        _exercises.AddRange(applied);
    }

    private PhaseSession() { }

    private PhaseSession(Guid id) : base(id) { }

    /// <summary>@BR-f05a-phase-buoi-tap-013: thứ của một ngày theo quy ước <see cref="Weekday"/> (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public static int WeekdayOf(DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    internal static PhaseSession New() => new(Guid.CreateVersion7());

    /// <summary>@ADR-f06b-phien-ban-giao-an-001: buổi dựng lại từ bản chụp — Id do Phase quyết (Id bản chụp hoặc Id mới).</summary>
    internal static PhaseSession WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi buổi theo bản chụp của phiên bản (không kiểm lại — bản chụp đã hợp lệ lúc soạn).</summary>
    internal void Restore(SessionContent content, int position, IReadOnlyList<SessionExercise> exercises)
    {
        Position = position;
        Name = content.Name;
        Type = content.Type;
        MuscleGroups = content.MuscleGroups;
        DurationMinutes = content.DurationMinutes;
        Note = content.Note;
        Weekday = content.Weekday;
        _exercises.Clear();
        _exercises.AddRange(exercises);
    }

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-001: chép một buổi sang bản nhân bản — Id mới, không đi qua Check/Apply (nguồn đã hợp lệ).
    /// @BR-f05c-nhan-ban-phase-016: tên, kiểu, nhóm cơ chính, thời lượng, ghi chú, vị trí. @BR-f05c-nhan-ban-phase-017: thứ trong
    /// lịch tuần mẫu (null = chưa xếp vẫn null). @BR-f05c-nhan-ban-phase-018: mọi dòng bài theo thứ tự, kể cả bài lặp.
    /// @BR-f05c-nhan-ban-phase-027: đối tượng buổi/dòng mới hoàn toàn — sửa bản không chạm nguồn hay bản khác.
    /// </summary>
    internal static PhaseSession CopyOf(PhaseSession source)
    {
        var copy = new PhaseSession(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            Type = source.Type,
            MuscleGroups = source.MuscleGroups,
            DurationMinutes = source.DurationMinutes,
            Note = source.Note,
            Weekday = source.Weekday,
        };
        copy._exercises.AddRange(source._exercises.OrderBy(e => e.Position).Select(SessionExercise.CopyOf));
        return copy;
    }

    /// <summary>Kiểm một buổi gửi lên; lỗi → DomainException và chưa buổi nào bị đổi.</summary>
    internal static Details Check(SessionDraft? draft)
    {
        // @BR-f05a-phase-buoi-tap-017
        var name = draft?.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("session.name_required", "Nhập tên buổi.");
        if (name.Length > NameMaxLength)
            throw new DomainException("session.name_too_long", $"Tên buổi tối đa {NameMaxLength} ký tự.");

        // @BR-f05a-phase-buoi-tap-018: trống → không có kiểu; mã ngoài 13 kiểu → từ chối
        var type = SessionTypes.Parse(draft!.Type);
        if (type is null && !string.IsNullOrWhiteSpace(draft.Type))
            throw new DomainException("session.type_invalid", "Kiểu buổi không có trong danh sách.");

        var muscleGroups = Optional(draft.MuscleGroups, MuscleGroupsMaxLength, "session.muscle_groups_too_long",
            $"Nhóm cơ chính tối đa {MuscleGroupsMaxLength} ký tự.");

        if (draft.DurationMinutes is { } minutes && !DurationsAllowed.Contains(minutes))
            throw new DomainException("session.duration_invalid", "Thời lượng dự kiến là 45, 60 hoặc 75 phút.");

        var note = Optional(draft.Note, NoteMaxLength, "session.note_too_long",
            $"Ghi chú cho học viên tối đa {NoteMaxLength} ký tự.");

        // @ADR-f05a-phase-buoi-tap-002
        if (draft.Weekday is { } weekday && weekday is < Monday or > Sunday)
            throw new DomainException("session.weekday_invalid", "Ngày trong tuần không hợp lệ.");

        return new Details(name, type, muscleGroups, draft.DurationMinutes, note, draft.Weekday);
    }

    internal void Apply(Details details, int position)
    {
        Position = position;
        Name = details.Name;
        Type = details.Type;
        MuscleGroups = details.MuscleGroups;
        DurationMinutes = details.DurationMinutes;
        Note = details.Note;
        Weekday = details.Weekday;
    }

    private static string? Optional(string? text, int maxLength, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException(code, message);
        return trimmed;
    }

    /// <summary>Buổi đã kiểm hợp lệ, chờ ghi.</summary>
    internal sealed record Details(string Name, SessionType? Type, string? MuscleGroups, int? DurationMinutes, string? Note, int? Weekday);
}
