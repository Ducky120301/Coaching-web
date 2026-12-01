namespace Coaching.Acceptance.Support;

/// <summary>
/// Kết quả tìm gần nhất của scenario (Reqnroll tạo mới mỗi scenario). Step chung "kết quả tìm rỗng" dùng cho cả thư viện bài tập
/// (BR-f03-thu-vien-bai-tap-018) và thư viện thực phẩm (BR-f04-thu-vien-thuc-pham-010) — một câu chỉ có một binding.
/// </summary>
public sealed class LibrarySearch
{
    public IReadOnlyList<string>? LastNames { get; set; }
}
