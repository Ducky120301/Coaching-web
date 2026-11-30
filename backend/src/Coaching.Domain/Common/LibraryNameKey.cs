using System.Text;
using Coaching.Domain.Students;

namespace Coaching.Domain.Common;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-002 (chuyển từ ExerciseNameKey — @ADR-f03-thu-vien-bai-tap-002): một định nghĩa "trùng tên" cho
/// mọi thư viện của coach — SearchText.Normalize (bỏ dấu, đ → d, lowercase, trim) + đồng nhất mọi kiểu dấu gạch
/// (‐ ‑ ‒ – — ― −) thành "-" + gộp khoảng trắng liên tiếp thành một.
/// Dùng cho Exercise.NameKey/SearchKey, ExerciseCategory.NameKey và Food.NameKey/SearchKey.
/// </summary>
public static class LibraryNameKey
{
    public static string For(string? name)
    {
        var normalized = SearchText.Normalize(name);
        var builder = new StringBuilder(normalized.Length);
        var pendingSpace = false;
        foreach (var c in normalized)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(IsDash(c) ? '-' : c);
        }
        return builder.ToString();
    }

    private static bool IsDash(char c) => c is '‐' or '‑' or '‒' or '–' or '—' or '―' or '−';
}
