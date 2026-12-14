namespace Coaching.Acceptance.Support;

/// <summary>F09: nhãn trạng thái review trên living doc ↔ giá trị "status" của API.</summary>
public static class ReviewLabels
{
    public static string Status(string label) => label switch
    {
        "Chưa nộp" => "NotSubmitted",
        "Nháp" => "Draft",
        "Đã nộp" => "Submitted",
        "Đã xem" => "Viewed",
        "Cần bổ sung" => "NeedsMoreInfo",
        "Đã phản hồi" => "Responded",
        _ => throw new ArgumentOutOfRangeException(nameof(label), label, "Nhãn trạng thái review không có trong living doc."),
    };
}
