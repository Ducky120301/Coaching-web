using Coaching.Application.Abstractions;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Client.Commands;

public sealed record SaveCheckInCommand(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm, string? Note);

/// <summary>
/// @ADR-f12-nhat-ky-checkin-006: thân PUT check-in. Số bước và điểm tuân thủ nhận dạng số thập phân để số lẻ / ngoài khoảng của kiểu số nguyên báo
/// 400 <c>checkin.value_invalid</c> (kèm tên chỉ số) thay vì lỗi bind chung "request.invalid".
/// </summary>
public sealed record SaveCheckInRequest(decimal? WeightKg, decimal? Steps, decimal? SleepHours, decimal? TrainingAdherence, decimal? DietAdherence,
    decimal? WaistCm, string? Note)
{
    public Result<SaveCheckInCommand> ToCommand()
    {
        if (Steps is { } s && (s != decimal.Truncate(s) || s < 0 || s > int.MaxValue))
            return Invalid("Bước", "từ 0 đến 100.000");
        if (TrainingAdherence is { } t && (t != decimal.Truncate(t) || t < 0 || t > byte.MaxValue))
            return Invalid("Tuân thủ tập", "từ 1 đến 10");
        if (DietAdherence is { } d && (d != decimal.Truncate(d) || d < 0 || d > byte.MaxValue))
            return Invalid("Tuân thủ ăn", "từ 1 đến 10");
        return new SaveCheckInCommand(WeightKg, (int?)Steps, SleepHours, (byte?)TrainingAdherence, (byte?)DietAdherence, WaistCm, Note);
    }

    private static Error Invalid(string metric, string range) => new("checkin.value_invalid", $"{metric} phải {range}.");
}

/// <summary>
/// @ADR-f12-nhat-ky-checkin-006 @BR-f12-nhat-ky-checkin-029: PUT check-in một ngày — chưa có thì tạo, có thì thay toàn bộ giá trị. Lưu trong transaction
/// (tự ChangeTracker.Clear khi lỗi); hai request tạo cùng lúc → UX_CheckIns_StudentId_Date bắn → chạy lại một lần (lần hai Correct). Trả lại GET.
/// </summary>
public sealed class SaveMyCheckInHandler(StudentPlanReader reader, ICheckInRepository checkIns, IUnitOfWork unitOfWork, IClock clock,
    GetMyCheckInHandler get)
{
    public async Task<Result<MyCheckInDto>> HandleAsync(DateOnly date, SaveCheckInCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await reader.LoadAsync(ct);
        if (!loaded.IsSuccess)
            return loaded.Error!;
        var student = loaded.Value.Student;
        var values = new CheckInValues(command.WeightKg, command.Steps, command.SleepHours, command.TrainingAdherence, command.DietAdherence,
            command.WaistCm, command.Note);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var saved = await unitOfWork.ExecuteInTransactionAsync<bool>(async token =>
                {
                    try
                    {
                        // @BR-f12-nhat-ky-checkin-039: ngày đã qua ghi / sửa được không giới hạn; chỉ chặn tương lai và coaching Đã kết thúc
                        TrainingLogPolicy.CheckCheckIn(date, loaded.Value.Today, student.CoachingStatus);
                        if (await checkIns.GetForUpdateAsync(student.Id, date, token) is { } existing)
                            existing.Correct(values, clock.UtcNow); // @BR-f12-nhat-ky-checkin-029: thay toàn bộ, chỉ số bỏ trống thành chưa nhập
                        else
                            checkIns.Add(CheckIn.Record(student.Id, date, values, clock.UtcNow));
                    }
                    catch (DomainException e)
                    {
                        return MyTrackingErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return true;
                }, ct);
                if (!saved.IsSuccess)
                    return saved.Error!;
                return await get.HandleAsync(date, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // NFR-f12-nhat-ky-checkin-004: request khác vừa tạo check-in ngày này → lần hai Correct
            }
        }
    }
}
