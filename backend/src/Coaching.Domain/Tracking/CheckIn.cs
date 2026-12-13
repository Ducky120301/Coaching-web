using Coaching.Domain.Common;

namespace Coaching.Domain.Tracking;

/// <summary>Các chỉ số của một check-in ngày (chỉ số nào cũng được trống) + ghi chú (F12).</summary>
public sealed record CheckInValues(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm, string? Note = null);

/// <summary>
/// @ADR-f08-dashboard-tien-do-001: check-in một ngày của học viên (tối đa một mỗi ngày — UX_CheckIns_StudentId_Date). F08 chỉ đọc; F12 thêm
/// lệnh ghi. <see cref="Correct"/> có để dựng dữ liệu "sửa check-in ngày cũ" (@BR-f08-dashboard-tien-do-016).
/// </summary>
public sealed class CheckIn : AggregateRoot<Guid>
{
    public const byte AdherenceMax = 10;
    public const byte AdherenceMin = 1;
    public const decimal MinWeightKg = 20m;
    public const decimal MaxWeightKg = 300m;
    public const decimal MaxSleepHours = 24m;
    public const int MaxSteps = 100_000;
    public const decimal MinWaistCm = 30m;
    public const decimal MaxWaistCm = 300m;
    public const int NoteMaxLength = 1000;

    /// <summary>F12: ghi chú của học viên cho ngày.</summary>
    public string? Note { get; private set; }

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
        Note = string.IsNullOrWhiteSpace(values.Note) ? null : values.Note.Trim();
        UpdatedAt = at;
    }

    private static void Check(CheckInValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        // @BR-f12-nhat-ky-checkin-035
        if (values is { WeightKg: null, Steps: null, SleepHours: null, TrainingAdherence: null, DietAdherence: null, WaistCm: null })
            throw new DomainException("checkin.empty", "Nhập ít nhất một chỉ số.");
        // @BR-f12-nhat-ky-checkin-031
        if (values.WeightKg is { } w && (w < MinWeightKg || w > MaxWeightKg || !TwoDecimals(w)))
            throw Invalid("Cân nặng", "từ 20 đến 300 kg");
        // @BR-f12-nhat-ky-checkin-033
        if (values.Steps is { } s && (s < 0 || s > MaxSteps))
            throw Invalid("Bước", "từ 0 đến 100.000");
        // @BR-f12-nhat-ky-checkin-032
        if (values.SleepHours is { } h && (h < 0m || h > MaxSleepHours || !TwoDecimals(h)))
            throw Invalid("Ngủ", "từ 0 đến 24 giờ");
        // @BR-f12-nhat-ky-checkin-030
        if (values.TrainingAdherence is { } t && (t < AdherenceMin || t > AdherenceMax))
            throw Invalid("Tuân thủ tập", "từ 1 đến 10");
        if (values.DietAdherence is { } d && (d < AdherenceMin || d > AdherenceMax))
            throw Invalid("Tuân thủ ăn", "từ 1 đến 10");
        // @BR-f12-nhat-ky-checkin-034
        if (values.WaistCm is { } c && (c < MinWaistCm || c > MaxWaistCm || !TwoDecimals(c)))
            throw Invalid("Vòng eo", "từ 30 đến 300 cm");
        if (values.Note?.Trim() is { Length: > NoteMaxLength })
            throw new DomainException("checkin.note_too_long", "Ghi chú tối đa 1000 ký tự.");
    }

    private static bool TwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    private static DomainException Invalid(string metric, string range) =>
        new("checkin.value_invalid", $"{metric} phải {range}.", metric);
}
