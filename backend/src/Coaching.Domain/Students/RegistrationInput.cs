namespace Coaching.Domain.Students;

/// <summary>
/// Câu trả lời form đăng ký thô (chưa kiểm) — cũng là hình dạng JSON `registration` của API.
/// @ADR-f02-import-excel-001: theo câu hỏi Google Form; khoá cũ (availability, equipment, bodyFatPercent, bodyFatMethod,
/// weightBeforeLiftingKg, heightThenCm, photo*Url) gửi lên bị bỏ qua.
/// </summary>
public sealed record RegistrationInput
{
    // 1. Tài khoản và gói
    public string? Pack { get; init; }
    public string? Price { get; init; }
    public DateOnly? TransferDate { get; init; }
    public string? Address { get; init; }
    public int? Age { get; init; }
    public decimal? HeightCm { get; init; }

    // 2. Số đo cơ thể hiện tại — @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá, cân nặng, số đo là chữ tự do
    public string? WeightKg { get; init; }
    public string? ChestCm { get; init; }
    public string? BellyCm { get; init; }
    public string? WaistCm { get; init; }
    public string? HipCm { get; init; }
    public string? RightArmCm { get; init; }
    public string? LeftArmCm { get; init; }
    public string? RightThighCm { get; init; }
    public string? LeftThighCm { get; init; }
    public string? BodyFatAndMethod { get; init; } // @BR-f02-import-excel-004

    // 3. Tập luyện hiện tại
    public string? TrainingYears { get; init; } // @BR-f02-import-excel-003
    public string? WeeklyTrainingTime { get; init; }
    public string? WeightHeightBeforeLifting { get; init; } // @BR-f02-import-excel-005
    public string? TrainingGoal { get; init; }
    public string? CurrentTraining { get; init; }
    public string? MedicalHistory { get; init; }

    // 4. Ăn uống, sinh hoạt
    public string? FoodBudgetReadiness { get; init; }
    public string? Occupation { get; init; }
    public string? ActivityLevel { get; init; }
    public string? StressLevel { get; init; }
    public string? SleepDuration { get; init; }
    public string? Caffeine { get; init; }
    public string? Supplements { get; init; }
    public string? CurrentDiet { get; init; }
    public string? MealAndTrainingTimes { get; init; }

    // 5. Chương trình tập sắp tới
    public string? SessionsPerWeek { get; init; }
    public string? ProgramStyle { get; init; }
    public string? BodyPhotoUrl { get; init; } // @BR-f02-import-excel-006

    // 6. Kỳ vọng
    public string? Expectations { get; init; }
    public string? PreviousCoaching { get; init; }
    public string? InvestmentReason { get; init; }
}
