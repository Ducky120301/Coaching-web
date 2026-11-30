namespace Coaching.Domain.Foods;

public interface IFoodRepository
{
    /// <summary>Thực phẩm thuộc coach (được theo dõi để sửa/xoá); thực phẩm của coach khác coi như không tồn tại.</summary>
    Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-014: thực phẩm để sửa; khi lưu so Version trong DB với <paramref name="expectedVersion"/>.</summary>
    Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-002: thực phẩm cùng khoá tên (kể cả đang ẩn, bất kể đơn vị), không theo dõi.</summary>
    Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default);

    void Add(Food f);

    void Remove(Food f);
}
