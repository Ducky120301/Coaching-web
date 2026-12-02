using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: chương trình của một học viên — gốc nhóm các phase, tạo ngầm khi
/// coach tạo phase đầu tiên. Duy nhất theo StudentId (chỉ mục duy nhất trong DB). Phase trỏ tới bằng Id.
/// </summary>
public sealed class Program : AggregateRoot<Guid>
{
    public Guid CoachId { get; private set; }

    public Guid StudentId { get; private set; }

    private Program() { }

    private Program(Guid id) : base(id) { }

    public static Program Create(Guid coachId, Guid studentId)
    {
        if (coachId == Guid.Empty || studentId == Guid.Empty)
            throw new DomainException("program.owner_required", "Chương trình phải thuộc một học viên của coach.");
        return new Program(Guid.CreateVersion7()) { CoachId = coachId, StudentId = studentId };
    }
}
