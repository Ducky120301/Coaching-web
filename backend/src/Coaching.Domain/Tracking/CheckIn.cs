using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>Sáu chỉ số của một check-in ngày; chỉ số nào cũng được trống (spec §1).</summary>
public sealed record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm);

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: check-in một ngày của học viên (tối đa một mỗi ngày — UX_CheckIns_StudentId_Date). F08 chỉ đọc; F12 thêm
/// lệnh ghi. <see cref="Correct"/> có để dựng dữ liệu "sửa check-in ngày cũ" (@BR-f08-dashboard-tien-do-016).
/// </summary>
public sealed class CheckIn : AggregateRoot<Guid>
{
    public const byte AdherenceMax = 10;

    public Guid StudentId { get; private set; }

    public DateOnly Date { get; private set; }

    public decimal? WeightKg { get; private set; }

    public int? Steps { get; private set; }

    public decimal? SleepHours { get; private set; }

    public byte? TrainingAdherence { get; private set; }

    public byte? DietAdherence { get; private set; }

    public decimal? WaistCm { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>@BR-f08-dashboard-tien-do-016: thời điểm học viên ghi hoặc sửa check-in gần nhất.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    private CheckIn() { }

    private CheckIn(Guid id) : base(id) { }

    public static CheckIn Record(Guid studentId, DateOnly date, CheckInValues values, DateTimeOffset at)
    {
        if (studentId == Guid.Empty)
            throw new DomainException("checkin.owner_required", "Check-in phải thuộc một học viên.");
        Check(values);
        var checkIn = new CheckIn(Guid.CreateVersion7()) { StudentId = studentId, Date = date, CreatedAt = at };
        checkIn.Apply(values, at);
        return checkIn;
    }

    public void Correct(CheckInValues values, DateTimeOffset at)
    {
        Check(values);
        Apply(values, at);
    }

    private void Apply(CheckInValues values, DateTimeOffset at)
    {
        WeightKg = values.WeightKg;
        Steps = values.Steps;
        SleepHours = values.SleepHours;
        TrainingAdherence = values.TrainingAdherence;
        DietAdherence = values.DietAdherence;
        WaistCm = values.WaistCm;
        UpdatedAt = at;
    }

    private static void Check(CheckInValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.WeightKg is < 0m || values.Steps is < 0 || values.SleepHours is < 0m || values.WaistCm is < 0m
            || values.TrainingAdherence is > AdherenceMax || values.DietAdherence is > AdherenceMax)
            throw new DomainException("checkin.value_invalid", "Giá trị check-in không hợp lệ.");
    }
}
