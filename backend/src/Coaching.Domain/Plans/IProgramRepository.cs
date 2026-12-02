namespace Coaching.Domain.Plans;

public interface IProgramRepository
{
    /// <summary>@BR-f05a-phase-buoi-tap-001: chương trình (duy nhất) của học viên thuộc coach; null = chưa có phase nào.</summary>
    Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    void Add(Program p);
}
