namespace Coaching.Domain.Exercises;

public interface IExerciseRepository
{
    /// <summary>Bài thuộc coach (được theo dõi để sửa/xoá); bài của coach khác coi như không tồn tại.</summary>
    Task<Exercise?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>@BR-f03-thu-vien-bai-tap-020: bài để sửa; khi lưu so Version trong DB với <paramref name="expectedVersion"/>.</summary>
    Task<Exercise?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default);

    /// <summary>@BR-f03-thu-vien-bai-tap-001: bài cùng khoá tên + dụng cụ (kể cả đang ẩn), không theo dõi.</summary>
    Task<Exercise?> FindByKeyAsync(Guid coachId, string nameKey, Guid equipmentId, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f05a-phase-buoi-tap-005: các bài của coach theo Id (kể cả bài ẩn), không theo dõi — một truy vấn cho mọi dòng của lần
    /// lưu phase. Id không có hoặc của coach khác bị bỏ qua.
    /// </summary>
    Task<IReadOnlyList<Exercise>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f15-import-giao-an-claude-005: mọi bài của coach (kể cả bài ẩn — để biết lý do "đang ẩn"), không theo dõi — một truy vấn cho cả
    /// lần import (NFR-f15-import-giao-an-claude-003).
    /// </summary>
    Task<IReadOnlyList<Exercise>> ListAllAsync(Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f03-thu-vien-bai-tap-016 @BR-f03-thu-vien-bai-tap-018 @BR-f03-thu-vien-bai-tap-019: bài của coach thoả MỌI điều kiện
    /// của <paramref name="filter"/>, sắp theo tên.
    /// </summary>
    Task<IReadOnlyList<ExerciseListRow>> ListAsync(Guid coachId, ExerciseFilter filter, CancellationToken ct = default);

    void Add(Exercise e);

    void Remove(Exercise e);
}
