namespace Coaching.Domain.Plans;

public enum MilestoneKind
{
    Published,
    Changed,
}

/// <summary>Một mốc: ngày hiệu lực, loại, các dòng hiển thị; <see cref="CreatedAt"/> = thời điểm coach tạo phiên bản (null với mốc phát hành).</summary>
public sealed record PlanMilestone(DateOnly EffectiveDate, MilestoneKind Kind, IReadOnlyList<string> Lines, DateTimeOffset? CreatedAt);

/// <summary>@ADR-f13-tien-do-hoc-vien-004: mốc thay đổi giáo án của học viên — mốc phát hành mỗi phase có nội dung + mốc mỗi phiên bản sau Bản 1.</summary>
public static class PlanMilestones
{
    public const string GenericChange = "Cập nhật giáo án.";

    public static IReadOnlyList<PlanMilestone> Of(ProgramPhases phases, IReadOnlyList<PhaseVersionInfo> versions)
    {
        ArgumentNullException.ThrowIfNull(phases);
        ArgumentNullException.ThrowIfNull(versions);
        var withContent = phases.Items.Where(i => i.Stage != PhaseStage.Scheduled).ToList();
        var ids = withContent.Select(i => i.Phase.Id).ToHashSet();

        // @BR-f13-tien-do-hoc-vien-018: mốc phát hành ở ngày bắt đầu phase, có cả khi chưa có phiên bản nào; không nêu ngày coach phát hành
        var published = withContent.Select(i =>
            new PlanMilestone(i.Start, MilestoneKind.Published, [$"Phát hành phase {i.Number}: {i.Phase.Name}."], null));

        // @BR-f13-tien-do-hoc-vien-016: phiên bản sau Bản 1, đang chờ / đang áp dụng / đã được thay (Applied) của phase có nội dung
        var changed = versions
            .Where(v => ids.Contains(v.PhaseId) && v.Number > 1 && v.Status is PhaseVersionStatus.Pending or PhaseVersionStatus.Applied)
            .Select(v => new PlanMilestone(v.EffectiveDate, MilestoneKind.Changed, LinesOf(v.Changes), v.CreatedAt));

        // @BR-f13-tien-do-hoc-vien-017: ngày hiệu lực mới nhất trước; cùng ngày (chỉ phiên bản tạo đúng ngày bắt đầu) mốc phiên bản trước mốc phát hành
        return changed.Concat(published)
            .OrderByDescending(m => m.EffectiveDate)
            .ThenBy(m => m.Kind == MilestoneKind.Published ? 1 : 0)
            .ThenByDescending(m => m.CreatedAt)
            .ToList();
    }

    /// <summary>@BR-f13-tien-do-hoc-vien-019: bỏ dòng thực đơn gốc; không còn dòng nào → "Cập nhật giáo án."</summary>
    private static IReadOnlyList<string> LinesOf(IReadOnlyList<string> changes)
    {
        var lines = changes.Where(c => c != PhaseContentDiff.OriginalMenuLine).ToList();
        return lines.Count == 0 ? [GenericChange] : lines;
    }
}
