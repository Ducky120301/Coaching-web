using System.Reflection;
using Coaching.Api.Controllers.Client;
using Microsoft.AspNetCore.Mvc;

namespace Coaching.Api.IntegrationTests.Architecture;

/// <summary>
/// @NFR-f02-ho-so-hoc-vien-001 @ADR-f02-ho-so-hoc-vien-007 @BR-f02-ho-so-hoc-vien-016:
/// mọi type trả về từ Controllers/Client/** không có property nào chứa "Note" (kể cả type lồng nhau).
/// </summary>
public sealed class ClientDtoTests
{
    // @ADR-f11-hom-nay-lich-dinh-duong-007: ghi chú của CHÍNH giáo án (lưu ý lịch tập, ghi chú buổi / bài) coach soạn cho học viên đọc — không phải ghi chú nội bộ
    // của coach (ghi chú hồ sơ, lý do và mục tiêu phase tiếp theo, lý do sửa phiên bản không có trong DTO nào — NFR-f11-hom-nay-lich-dinh-duong-002).
    // @ADR-f12-nhat-ky-checkin-008: ghi chú giáo án cho học viên (MyLogExerciseDto.CoachNote) / ghi chú do chính học viên viết (MyLogExerciseDto.Note)
    private static readonly HashSet<string> PlanNotesForStudent = ["Coaching.Application.Client.MyPhaseDto.ScheduleNote", "Coaching.Application.Client.MySessionDto.Note", "Coaching.Application.Client.MyExerciseDto.Note",
        "Coaching.Application.Client.MyLogExerciseDto.CoachNote", "Coaching.Application.Client.MyLogExerciseDto.Note",
        // ghi chú do học viên viết cho ngày check-in — ADR-f12-nhat-ky-checkin-008
        "Coaching.Application.Client.MyCheckInDto.Note",
        // @ADR-f09-review-tuan-008: ghi chú cho coach do chính học viên viết trong review (ghi chú nội bộ của coach không có trong DTO học viên)
        "Coaching.Application.Reviews.MyReviewFormDto.Note"];

    [Fact]
    public void Client_api_dtos_never_expose_a_note()
    {
        var actions = typeof(ClientControllerBase).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ClientControllerBase)) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .ToList();
        Assert.NotEmpty(actions);

        var offenders = new List<string>();
        foreach (var action in actions)
        {
            var where = $"{action.DeclaringType!.Name}.{action.Name}";
            var produced = action.GetCustomAttributes<ProducesResponseTypeAttribute>()
                .Select(a => a.Type)
                .Where(t => t != typeof(void))
                .ToList();
            Assert.True(produced.Count > 0, $"{where} phải khai báo [ProducesResponseType<T>] để test quét được DTO.");
            foreach (var type in produced)
                Collect(type, where, offenders, []);
        }

        Assert.Empty(offenders);
    }

    private static void Collect(Type type, string path, List<string> offenders, HashSet<Type> seen)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type.IsPrimitive || type.IsEnum || !seen.Add(type))
            return;
        if (type.IsArray)
        {
            Collect(type.GetElementType()!, path, offenders, seen);
            return;
        }
        if (type.Namespace?.StartsWith("System", StringComparison.Ordinal) == true)
        {
            foreach (var argument in type.GetGenericArguments())
                Collect(argument, path, offenders, seen);
            return;
        }

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.Name.Contains("Note", StringComparison.OrdinalIgnoreCase) && !PlanNotesForStudent.Contains($"{type.FullName}.{property.Name}"))
                offenders.Add($"{path}: {type.Name}.{property.Name}");
            Collect(property.PropertyType, $"{path} > {type.Name}.{property.Name}", offenders, seen);
        }
    }
}
