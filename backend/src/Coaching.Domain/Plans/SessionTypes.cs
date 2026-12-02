using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>Mã kiểu buổi trên API/web ↔ <see cref="SessionType"/>.</summary>
public static class SessionTypes
{
    private static readonly IReadOnlyList<(SessionType Type, string Code)> Map =
    [
        (SessionType.Push, "PUSH"),
        (SessionType.Pull, "PULL"),
        (SessionType.Legs, "LEGS"),
        (SessionType.Upper, "UPPER"),
        (SessionType.Lower, "LOWER"),
        (SessionType.FullBody, "FULL BODY"),
        (SessionType.Pos, "POS"),
        (SessionType.Ant, "ANT"),
        (SessionType.Arms, "ARMS"),
        (SessionType.ChestBack, "CHEST + BACK"),
        (SessionType.ShouldersArms, "SHOULDERS + ARMS"),
        (SessionType.Glutes, "GLUTES"),
        (SessionType.Quads, "QUADS"),
    ];

    public static IReadOnlyList<string> AllCodes { get; } = Map.Select(m => m.Code).ToList();

    public static string ToCode(SessionType type) => Map.Single(m => m.Type == type).Code;

    /// <summary>Trống → không có kiểu; mã khác danh sách → session.type_invalid. Không phân biệt hoa/thường.</summary>
    public static SessionType? Parse(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        var trimmed = code.Trim();
        foreach (var (type, value) in Map)
        {
            if (string.Equals(value, trimmed, StringComparison.OrdinalIgnoreCase))
                return type;
        }
        throw new DomainException("session.type_invalid", "Kiểu buổi không có trong danh sách.");
    }
}
