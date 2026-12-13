using Coaching.Application.Abstractions;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Audit;

/// <summary>
/// @ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử phase = AuditLogs theo index (EntityType, EntityId), left join Coaches
/// theo UserId để lấy tên hiển thị; actor null → "Hệ thống". Thời điểm trả theo giờ VN. Không trả email. Lý do kết thúc đọc từ Details.reason.
/// </summary>
internal sealed class PhaseHistoryReader(AppDbContext db, IClock clock) : IPhaseHistoryReader
{
    public async Task<IReadOnlyList<PhaseHistoryItemDto>> ListAsync(Guid phaseId, CancellationToken ct = default)
    {
        var entityId = phaseId.ToString();
        var rows = await (
                from entry in db.AuditLogs.AsNoTracking()
                where entry.EntityType == PhaseAudit.EntityType && entry.EntityId == entityId
                join coach in db.Coaches.AsNoTracking() on entry.ActorUserId equals (Guid?)coach.UserId into coaches
                from coach in coaches.DefaultIfEmpty()
                orderby entry.OccurredAt, entry.Id
                select new
                {
                    entry.OccurredAt,
                    entry.ActorUserId,
                    entry.Action,
                    entry.Details,
                    CoachName = coach == null ? null : coach.DisplayName,
                })
            .ToListAsync(ct);

        return rows.Select(row =>
        {
            var details = PhaseAudit.ParseDetails(row.Details);
            var bySystem = row.ActorUserId is null;
            return new PhaseHistoryItemDto(clock.ToVietnamTime(row.OccurredAt), row.Action, details?.From, details?.To,
                details?.StartDate, details?.EndedOn, bySystem,
                bySystem ? PhaseAudit.SystemActorName : row.CoachName ?? string.Empty,
                details?.Reason, // @BR-f06a-phat-hanh-vong-doi-023 lý do kết thúc; @BR-f06b-phien-ban-giao-an-020 lý do phiên bản; F10 lý do thao tác
                details?.Number, details?.EffectiveDate, // @BR-f06b-phien-ban-giao-an-020: số bản, ngày hiệu lực
                PhaseAudit.Label(row.Action), // nhãn tiếng Việt của action
                // @ADR-f10-chuyen-phase-005 @BR-f10-chuyen-phase-029 @BR-f10-chuyen-phase-030
                details?.WeeksAdded, details?.PreviousEnd, details?.NewEnd, details?.PausedDays, details?.PreviousStart, details?.NewStart);
        }).ToList();
    }
}
