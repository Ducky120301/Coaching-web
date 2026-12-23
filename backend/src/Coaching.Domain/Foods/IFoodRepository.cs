namespace Coaching.Domain.Foods;

public interface IFoodRepository
{
    /// <summary>Thực phẩm thuộc coach (được theo dõi để sửa/xoá); thực phẩm của coach khác coi như không tồn tại.</summary>
    Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-014: thực phẩm để sửa; khi lưu so Version trong DB với <paramref name="expectedVersion"/>.</summary>
    Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default);

    /// <summary>@BR-f04-thu-vien-thuc-pham-002: thực phẩm cùng khoá tên (kể cả đang ẩn, bất kể đơn vị), không theo dõi.</summary>
    Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f05b-thuc-don-chi-tieu-003: các thực phẩm của coach có Id trong <paramref name="ids"/> (kể cả đang ẩn — bên gọi lọc),
    /// một truy vấn, không theo dõi. Id của coach khác / không có thì vắng mặt.
    /// </summary>
    Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// @ADR-f15-import-giao-an-claude-005: mọi thực phẩm của coach (kể cả đang ẩn), không theo dõi — một truy vấn cho cả lần import
    /// (NFR-f15-import-giao-an-claude-003).
    /// </summary>
    Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default);

    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: thực phẩm của coach thoả MỌI
    /// điều kiện của <paramref name="filter"/>, sắp theo tên, không theo dõi.
    /// </summary>
    Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default);

    void Add(Food f);

    void Remove(Food f);
}
