namespace Coaching.Domain.Plans;

public interface IPhaseRepository
{
    /// <summary>Phase (kèm buổi tập) của coach; phase của coach khác coi như không tồn tại.</summary>
    Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>Mọi phase của học viên, theo ngày bắt đầu rồi tên.</summary>
    Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    void Add(Phase p);
}
