using Coaching.Domain.Common;

namespace Coaching.Domain.Students;

/// <summary>
/// Câu trả lời form đăng ký đã kiểm.
/// @ADR-f02-ho-so-hoc-vien-002: owned value object lưu một cột JSON.
/// @ADR-f02-ho-so-hoc-vien-006: một nguồn luật kiểm cho tạo, sửa và import.
/// @ADR-f02-import-excel-001: mục theo câu hỏi Google Form (không Lịch rảnh/Dụng cụ; mỡ + cách đo, cân nặng + chiều cao
/// trước khi tập, 4 ảnh → 1 link là mục gộp; Số năm tập luyện là chữ tự do).
/// @ADR-f02-import-excel-003: <see cref="Validate"/> gom MỌI lỗi (import báo từng ô); <see cref="Create"/> ném lỗi đầu tiên như cũ.
/// PO đổi 2026-12-27: mọi mục là chữ tự do (giữ nguyên văn đã nhập) — chỉ kiểm độ dài <see cref="TextMaxLength"/>.
/// Văn bản đã trim; chuỗi chỉ có khoảng trắng coi là trống (null).
/// </summary>
public sealed class RegistrationForm
{
    /// <summary>
    /// PO đổi 2026-12-27: mọi mục là chữ tự do (không danh sách, không khoảng số, không kiểm ngày/link) — chỉ giới hạn độ dài.
    /// @ADR-f02-ho-so-hoc-vien-009
    /// </summary>
    public const int TextMaxLength = 2000;

    public string? Pack { get; private set; }
    public string? Price { get; private set; }
    public string? TransferDate { get; private set; }
    public string? Address { get; private set; }
    public string? Age { get; private set; }
    public string? HeightCm { get; private set; }
    public string? WeightKg { get; private set; }
    public string? ChestCm { get; private set; }
    public string? BellyCm { get; private set; }
    public string? WaistCm { get; private set; }
    public string? HipCm { get; private set; }
    public string? RightArmCm { get; private set; }
    public string? LeftArmCm { get; private set; }
    public string? RightThighCm { get; private set; }
    public string? LeftThighCm { get; private set; }
    public string? BodyFatAndMethod { get; private set; }
    public string? TrainingYears { get; private set; }
    public string? WeeklyTrainingTime { get; private set; }
    public string? WeightHeightBeforeLifting { get; private set; }
    public string? TrainingGoal { get; private set; }
    public string? CurrentTraining { get; private set; }
    public string? MedicalHistory { get; private set; }
    public string? FoodBudgetReadiness { get; private set; }
    public string? Occupation { get; private set; }
    public string? ActivityLevel { get; private set; }
    public string? StressLevel { get; private set; }
    public string? SleepDuration { get; private set; }
    public string? Caffeine { get; private set; }
    public string? Supplements { get; private set; }
    public string? CurrentDiet { get; private set; }
    public string? MealAndTrainingTimes { get; private set; }
    public string? SessionsPerWeek { get; private set; }
    public string? ProgramStyle { get; private set; }
    public string? BodyPhotoUrl { get; private set; }
    public string? Expectations { get; private set; }
    public string? PreviousCoaching { get; private set; }
    public string? InvestmentReason { get; private set; }

    private RegistrationForm() { }

    /// <summary>Form trống (mỗi lần một instance mới — owned entity không dùng chung giữa các hồ sơ).</summary>
    public static RegistrationForm CreateEmpty() => new();

    /// <summary>
    /// @ADR-f02-import-excel-003: kiểm mọi mục, gom MỌI lỗi theo thứ tự form. <c>Form</c> = null khi có ít nhất 1 lỗi.
    /// </summary>
    public static (RegistrationForm? Form, IReadOnlyList<RegistrationFieldError> Errors) Validate(
        RegistrationInput input)
    {
        var (form, failures) = Check(input);
        return (form, failures.Select(f => f.ToFieldError()).ToList());
    }

    /// <summary>
    /// @ADR-f02-ho-so-hoc-vien-006: lỗi đầu tiên → DomainException (mã + câu chữ không đổi) → 400; BUG-10: kèm mọi lỗi (Errors) theo thứ tự form.
    /// </summary>
    public static RegistrationForm Create(RegistrationInput input)
    {
        var (form, failures) = Check(input);
        if (failures.Count == 0)
            return form!;
        var errors = new DomainErrors();
        foreach (var failure in failures)
            errors.Run(() => throw failure.ToException());
        errors.ThrowIfAny();
        return form!;
    }

    private static (RegistrationForm? Form, List<Failure> Failures) Check(RegistrationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var check = new Checker();
        // Object initializer chạy theo thứ tự viết = thứ tự form → lỗi đầu tiên giống bản trước
        var form = new RegistrationForm
        {
            Pack = check.Text("pack", input.Pack),
            Price = check.Text("price", input.Price), // @BR-f02-ho-so-hoc-vien-008: chữ tự do (PO đổi 2026-12-26)
            TransferDate = check.Text("transferDate", input.TransferDate),
            Address = check.Text("address", input.Address),
            Age = check.Text("age", input.Age),
            HeightCm = check.Text("heightCm", input.HeightCm),
            WeightKg = check.Text("weightKg", input.WeightKg), // cân nặng + số đo: chữ tự do, không đọc số
            ChestCm = check.Text("chestCm", input.ChestCm),
            BellyCm = check.Text("bellyCm", input.BellyCm),
            WaistCm = check.Text("waistCm", input.WaistCm),
            HipCm = check.Text("hipCm", input.HipCm),
            RightArmCm = check.Text("rightArmCm", input.RightArmCm),
            LeftArmCm = check.Text("leftArmCm", input.LeftArmCm),
            RightThighCm = check.Text("rightThighCm", input.RightThighCm),
            LeftThighCm = check.Text("leftThighCm", input.LeftThighCm),
            BodyFatAndMethod = check.Text("bodyFatAndMethod", input.BodyFatAndMethod), // @BR-f02-import-excel-004
            TrainingYears = check.Text("trainingYears", input.TrainingYears), // @BR-f02-import-excel-003
            WeeklyTrainingTime = check.Text("weeklyTrainingTime", input.WeeklyTrainingTime),
            WeightHeightBeforeLifting = check.Text("weightHeightBeforeLifting", input.WeightHeightBeforeLifting), // @BR-f02-import-excel-005
            TrainingGoal = check.Text("trainingGoal", input.TrainingGoal),
            CurrentTraining = check.Text("currentTraining", input.CurrentTraining),
            MedicalHistory = check.Text("medicalHistory", input.MedicalHistory),
            FoodBudgetReadiness = check.Text("foodBudgetReadiness", input.FoodBudgetReadiness),
            Occupation = check.Text("occupation", input.Occupation),
            ActivityLevel = check.Text("activityLevel", input.ActivityLevel),
            StressLevel = check.Text("stressLevel", input.StressLevel),
            SleepDuration = check.Text("sleepDuration", input.SleepDuration),
            Caffeine = check.Text("caffeine", input.Caffeine),
            Supplements = check.Text("supplements", input.Supplements),
            CurrentDiet = check.Text("currentDiet", input.CurrentDiet),
            MealAndTrainingTimes = check.Text("mealAndTrainingTimes", input.MealAndTrainingTimes),
            SessionsPerWeek = check.Text("sessionsPerWeek", input.SessionsPerWeek),
            ProgramStyle = check.Text("programStyle", input.ProgramStyle),
            BodyPhotoUrl = check.Text("bodyPhotoUrl", input.BodyPhotoUrl), // @BR-f02-import-excel-006
            Expectations = check.Text("expectations", input.Expectations),
            PreviousCoaching = check.Text("previousCoaching", input.PreviousCoaching),
            InvestmentReason = check.Text("investmentReason", input.InvestmentReason),
        };
        return (check.Failures.Count == 0 ? form : null, check.Failures);
    }

    /// <summary>@BR-f02-ho-so-hoc-vien-004 @BR-f02-import-excel-007: mã các mục bắt buộc còn trống, theo thứ tự form.</summary>
    public IReadOnlyList<string> MissingRequired()
    {
        var values = ValuesByCode();
        return RegistrationFields.All.Where(f => f.Required && values[f.Code] is null).Select(f => f.Code).ToList();
    }

    public RegistrationInput ToInput() => new()
    {
        Pack = Pack, Price = Price, TransferDate = TransferDate, Address = Address, Age = Age, HeightCm = HeightCm,
        WeightKg = WeightKg, ChestCm = ChestCm, BellyCm = BellyCm, WaistCm = WaistCm, HipCm = HipCm,
        RightArmCm = RightArmCm, LeftArmCm = LeftArmCm, RightThighCm = RightThighCm, LeftThighCm = LeftThighCm,
        BodyFatAndMethod = BodyFatAndMethod, TrainingYears = TrainingYears, WeeklyTrainingTime = WeeklyTrainingTime,
        WeightHeightBeforeLifting = WeightHeightBeforeLifting, TrainingGoal = TrainingGoal, CurrentTraining = CurrentTraining,
        MedicalHistory = MedicalHistory, FoodBudgetReadiness = FoodBudgetReadiness, Occupation = Occupation,
        ActivityLevel = ActivityLevel, StressLevel = StressLevel, SleepDuration = SleepDuration, Caffeine = Caffeine,
        Supplements = Supplements, CurrentDiet = CurrentDiet, MealAndTrainingTimes = MealAndTrainingTimes,
        SessionsPerWeek = SessionsPerWeek, ProgramStyle = ProgramStyle, BodyPhotoUrl = BodyPhotoUrl,
        Expectations = Expectations, PreviousCoaching = PreviousCoaching, InvestmentReason = InvestmentReason,
    };

    private Dictionary<string, object?> ValuesByCode() => new()
    {
        ["pack"] = Pack, ["price"] = Price, ["transferDate"] = TransferDate, ["address"] = Address, ["age"] = Age,
        ["heightCm"] = HeightCm, ["weightKg"] = WeightKg, ["chestCm"] = ChestCm, ["bellyCm"] = BellyCm,
        ["waistCm"] = WaistCm, ["hipCm"] = HipCm, ["rightArmCm"] = RightArmCm, ["leftArmCm"] = LeftArmCm,
        ["rightThighCm"] = RightThighCm, ["leftThighCm"] = LeftThighCm, ["bodyFatAndMethod"] = BodyFatAndMethod,
        ["trainingYears"] = TrainingYears, ["weeklyTrainingTime"] = WeeklyTrainingTime,
        ["weightHeightBeforeLifting"] = WeightHeightBeforeLifting, ["trainingGoal"] = TrainingGoal,
        ["currentTraining"] = CurrentTraining, ["medicalHistory"] = MedicalHistory,
        ["foodBudgetReadiness"] = FoodBudgetReadiness, ["occupation"] = Occupation, ["activityLevel"] = ActivityLevel,
        ["stressLevel"] = StressLevel, ["sleepDuration"] = SleepDuration, ["caffeine"] = Caffeine,
        ["supplements"] = Supplements, ["currentDiet"] = CurrentDiet, ["mealAndTrainingTimes"] = MealAndTrainingTimes,
        ["sessionsPerWeek"] = SessionsPerWeek, ["programStyle"] = ProgramStyle, ["bodyPhotoUrl"] = BodyPhotoUrl,
        ["expectations"] = Expectations, ["previousCoaching"] = PreviousCoaching, ["investmentReason"] = InvestmentReason,
    };

    /// <summary>Một lỗi: <c>Reason</c> cho import (không kèm tên mục), <c>Message</c> cho DomainException (giữ câu cũ).</summary>
    private sealed record Failure(string Field, string Error, string Reason, string Message)
    {
        public RegistrationFieldError ToFieldError() => new(Field, Reason);

        public DomainException ToException() => new($"student.{Field}.{Error}", Message, Field);
    }

    /// <summary>@ADR-f02-import-excel-003: các luật kiểm của F02, ghi lỗi thay vì ném để gom đủ.</summary>
    private sealed class Checker
    {
        public List<Failure> Failures { get; } = [];

        private void Fail(string field, string error, string reason) =>
            Failures.Add(new Failure(field, error, reason, $"{RegistrationFields.LabelOf(field)} {reason}."));

        // @ADR-f02-ho-so-hoc-vien-009
        public string? Text(string code, string? raw)
        {
            var value = raw?.Trim();
            if (string.IsNullOrEmpty(value))
                return null; // @BR-f02-ho-so-hoc-vien-004: chỉ khoảng trắng = trống
            if (value.Length <= TextMaxLength)
                return value;
            Fail(code, "too_long", $"tối đa {TextMaxLength} ký tự");
            return null;
        }
    }
}
