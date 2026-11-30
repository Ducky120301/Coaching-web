using Coaching.Domain.Common;

namespace Coaching.Domain.Tests.Common;

public sealed class LibraryNameKeyTests
{
    // @ADR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-002: một định nghĩa "trùng tên" cho mọi thư viện —
    // hoa/thường, dấu tiếng Việt, khoảng trắng thừa, kiểu dấu gạch không làm khác khoá
    [Theory]
    [InlineData("Ức gà (cân sống)", "uc ga (can song)")]
    [InlineData("uc ga (CÂN  SỐNG)", "uc ga (can song)")]
    [InlineData("  Ức   gà (cân sống) ", "uc ga (can song)")]
    [InlineData("Cá ngừ – hộp", "ca ngu - hop")]
    [InlineData("ca ngu - hop", "ca ngu - hop")]
    [InlineData("Cá ngừ — hộp", "ca ngu - hop")]
    [InlineData("Cá ngừ ‐ hộp", "ca ngu - hop")]
    [InlineData("Đậu hũ", "dau hu")]
    [InlineData("Ép ngực", "ep nguc")]
    [InlineData("T–Bar Row", "t-bar row")]
    [InlineData("Lat\tPulldown", "lat pulldown")]
    public void ADR002_Library_name_key_ignores_case_marks_extra_spaces_and_dash_style(string name, string key) =>
        Assert.Equal(key, LibraryNameKey.For(name));

    // @ADR-f04-thu-vien-thuc-pham-002
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ADR002_Library_name_key_of_blank_is_empty(string? name) => Assert.Equal(string.Empty, LibraryNameKey.For(name));

    // @ADR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-002: tên khác nhau thật sự cho khoá khác nhau
    [Theory]
    [InlineData("Khoai lang luộc (cân chín)", "Khoai lang (cân sống)")]
    [InlineData("Cơm trắng", "Cơm gạo lứt (cân chín)")]
    public void ADR002_Different_names_have_different_keys(string first, string second) =>
        Assert.NotEqual(LibraryNameKey.For(first), LibraryNameKey.For(second));
}
