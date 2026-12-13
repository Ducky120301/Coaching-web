using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>@BR-f12-nhat-ky-checkin-015: RIR thực tế của một bài (lưu tinyint 0…4; 4 = "4+").</summary>
public enum ActualRir : byte
{
    Zero = 0,
    One = 1,
    Two = 2,
    Three = 3,
    FourPlus = 4,
}

/// <summary>@BR-f12-nhat-ky-checkin-015: chữ "0", "1", "2", "3", "4+" ↔ <see cref="ActualRir"/>; trống → null; khác → exercise_log.rir_invalid.</summary>
public static class ActualRirText
{
    public static ActualRir? Parse(string? text) => text?.Trim() switch
    {
        null or "" => null,
        "0" => ActualRir.Zero,
        "1" => ActualRir.One,
        "2" => ActualRir.Two,
        "3" => ActualRir.Three,
        "4+" => ActualRir.FourPlus,
        _ => throw new DomainException("exercise_log.rir_invalid", "RIR thực tế là 0, 1, 2, 3 hoặc 4+."),
    };

    public static string? Format(ActualRir? rir) => rir switch
    {
        null => null,
        ActualRir.FourPlus => "4+",
        { } value => ((byte)value).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
