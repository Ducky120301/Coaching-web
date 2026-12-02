using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Coaching.Infrastructure.Persistence;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015: chỉ mục duy nhất (PhaseId, Weekday) được
/// SQL Server kiểm theo từng câu lệnh, nên đổi chỗ thứ giữa các buổi trong một lần "Lưu nháp" đụng chỉ mục giữa chừng (EF báo vòng
/// phụ thuộc) dù kết quả cuối hợp lệ — Domain đã bảo đảm mỗi thứ tối đa một buổi. Khi có buổi mới/được đổi thứ sang một thứ cụ thể:
/// lượt 1 ghi mọi thay đổi với thứ của các buổi đó để trống, lượt 2 đặt thứ thật; cả hai trong một transaction.
/// </summary>
internal static class WeekdaySlots
{
    public static async Task<int> SaveAsync(AppDbContext db, CancellationToken ct)
    {
        db.ChangeTracker.DetectChanges();
        var moves = db.ChangeTracker.Entries<PhaseSession>()
            .Where(e => e.State == EntityState.Added
                || (e.State == EntityState.Modified && e.Property(s => s.Weekday).IsModified))
            .Select(e => new Move(e, e.Property(s => s.Weekday).CurrentValue))
            .Where(m => m.Weekday is not null)
            .ToList();
        if (moves.Count == 0)
            return await db.SaveChangesAsync(ct);

        try
        {
            var written = db.Database.CurrentTransaction is not null
                ? await WriteAsync(db, moves, ct)
                : await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
                {
                    await using var transaction = await db.Database.BeginTransactionAsync(token);
                    var count = await WriteAsync(db, moves, token);
                    await transaction.CommitAsync(token);
                    return count;
                }, ct);
            Restore(moves);
            db.ChangeTracker.AcceptAllChanges();
            return written;
        }
        catch
        {
            Restore(moves); // tracker trở lại như trước khi lưu (lỗi phiên bản/chỉ mục được map ở IUnitOfWork)
            throw;
        }
    }

    private static async Task<int> WriteAsync(AppDbContext db, IReadOnlyList<Move> moves, CancellationToken ct)
    {
        foreach (var move in moves)
            move.Entry.Property(s => s.Weekday).CurrentValue = null;

        // Không accept để lần thử lại (execution strategy) ghi lại y hệt; accept sau khi commit
        var written = await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, ct);
        foreach (var move in moves)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [PhaseSessions] SET [Weekday] = {move.Weekday} WHERE [Id] = {move.Entry.Entity.Id}", ct);
        return written;
    }

    private static void Restore(IReadOnlyList<Move> moves)
    {
        foreach (var move in moves)
            move.Entry.Property(s => s.Weekday).CurrentValue = move.Weekday;
    }

    private sealed record Move(EntityEntry<PhaseSession> Entry, int? Weekday);
}
