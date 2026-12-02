namespace Coaching.Domain.Plans;

/// <summary>Kiểu buổi tập (13 kiểu cố định). Mã hiển thị/API ở <see cref="SessionTypes"/>; DB lưu tên enum.</summary>
public enum SessionType
{
    Push,
    Pull,
    Legs,
    Upper,
    Lower,
    FullBody,
    Pos,
    Ant,
    Arms,
    ChestBack,
    ShouldersArms,
    Glutes,
    Quads,
}
