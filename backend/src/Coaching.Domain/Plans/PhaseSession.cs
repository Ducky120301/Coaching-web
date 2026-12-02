using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Một buổi tập của phase (bảng PhaseSessions). <see cref="Weekday"/>: 0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp ngày.
/// Chỉ Phase tạo/sửa buổi.
/// </summary>
public sealed class PhaseSession : Entity<Guid>
{
    public const int NameMaxLength = 100;
    public const int MuscleGroupsMaxLength = 200;
    public const int NoteMaxLength = 2000;

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    public SessionType? Type { get; private set; }

    public string? MuscleGroups { get; private set; }

    public int? DurationMinutes { get; private set; }

    public string? Note { get; private set; }

    public int? Weekday { get; private set; }

    private PhaseSession() { }

    private PhaseSession(Guid id) : base(id) { }
}
