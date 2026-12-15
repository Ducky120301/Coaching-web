namespace Coaching.Domain.Common;

/// <summary>
/// BUG-10: gom lỗi nghiệp vụ của nhiều bước kiểm để báo một lần (web đánh dấu mọi ô sai). Bước ném <see cref="DomainException"/> được ghi lại
/// (kể cả các lỗi nó đã gom); <see cref="ThrowIfAny"/> ném lỗi đầu tiên — giữ mã / câu chữ như khi kiểm từng bước — kèm đủ <see cref="DomainException.Errors"/>.
/// </summary>
public sealed class DomainErrors
{
    private readonly List<DomainException> errors = [];

    public bool Any => errors.Count > 0;

    public T? Run<T>(Func<T> step)
    {
        ArgumentNullException.ThrowIfNull(step);
        try
        {
            return step();
        }
        catch (DomainException error)
        {
            errors.AddRange(error.Errors);
            return default;
        }
    }

    public void Run(Action step)
    {
        ArgumentNullException.ThrowIfNull(step);
        Run(() =>
        {
            step();
            return true;
        });
    }

    public void ThrowIfAny()
    {
        if (errors.Count == 0)
            return;
        var first = errors[0];
        throw errors.Count == 1 ? first : new DomainException(first.Code, first.Message, first.Field, [.. errors]);
    }
}
