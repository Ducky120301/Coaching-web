namespace Coaching.Domain.Plans;

public interface IProgramRepository
{
    /// <summary>@BR-f05a-phase-buoi-tap-001: chương trình (duy nhất) của học viên thuộc coach; null = chưa có phase nào.</summary>
    Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-004: chương trình theo Id, KHÔNG lọc coach — chỉ PhaseActivation.RunAsync (Hệ thống) dùng để biết
    /// học viên + coach của chương trình; không lộ ra endpoint.
    /// </summary>
    Task<Program?> GetAsync(Guid programId, CancellationToken ct = default);

    void Add(Program p);
}
