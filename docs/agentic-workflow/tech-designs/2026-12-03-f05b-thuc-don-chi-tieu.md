---
doc-id: 2026-12-03-f05b-thuc-don-chi-tieu
status: ready
---

# Technical Design: F05b — Thực đơn và chỉ tiêu

## Meta

| Field | Value |
|-------|-------|
| Author | Hoangduc1203BK (soạn cùng Claude) |
| Date | 2026-12-03 |
| Spec | `docs/agentic-workflow/specs/2026-12-03-f05b-thuc-don-chi-tieu.md` |
| BDD | `@BR-f05b-thuc-don-chi-tieu-*` trong `features/giao-an/soan/thuc-don-chi-tieu.feature` |
| JIRA | N/A — local-only |

> PO đã chốt OQ-07…OQ-23 ngày 2026-12-03 (spec §6): theo đề xuất, trừ OQ-08 (bữa được chỉ có giờ bắt đầu), OQ-12 (lượng món không có mức tối đa) và OQ-16 (chỉ tiêu không có mức trần). Design ghi OQ ở chỗ phụ thuộc.

---

## 1. Tổng quan

### Vấn đề
Phase của F05a mới có thông tin, lịch tuần và buổi tập. F05b thêm vào **cùng aggregate `Phase`** thực đơn (bữa, món có bản chụp thực phẩm), thực đơn gốc, thực phẩm bổ sung, chỉ tiêu hoạt động và chỉ số check-in, lưu cùng lần "Lưu nháp" và cùng khoá lạc quan. Thực đơn làm "đang dùng" thực phẩm thành thật, nên `NoFoodUsage` của F04 phải được thay như F05a đã thay `NoExerciseUsage`.

### Goals
- Mở rộng `Phase` + `PUT /api/admin/phases/{id}` cho BR-f05b-thuc-don-chi-tieu-001…048, giữ tương thích body F05a (NFR-f05b-thuc-don-chi-tieu-003).
- `PhaseFoodUsage : IFoodUsage` + FK NO ACTION: thực phẩm trong thực đơn/thực đơn gốc không xoá được (BR-f05b-thuc-don-chi-tieu-049).
- Hiện hai tab "Dinh dưỡng" và "Check-in và chỉ tiêu" trong màn Soạn phase theo `AdSoanGiaoAn`.

### Non-Goals
Theo spec §5 (thực đơn ngày tập/nghỉ riêng, học viên xem/check-in, nhân bản, phát hành/phiên bản/audit, import Excel, giới hạn số bữa/món).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `Coaching.Domain/Plans/Phase.cs`: aggregate F05a (`UpdateInfo`, `ReplaceSessions` kiểm hết rồi mới ghi; dòng con có Id thì giữ bản chụp — `SessionExercise.Check`). `SavePhaseCommand` có `Sessions` null = giữ nguyên (`Coaching.Application/Plans/Commands/SavePhase.cs:16`). Chặn học viên Ended, rowversion → 409 `phase.version_conflict`, FK 547 → `plan.exercise_unavailable` (`SavePhase.cs:78-89`).
- `PhaseRepository.GetAsync` nạp `Sessions → Exercises` bằng một truy vấn `Include` (`Infrastructure/Persistence/Repositories/PhaseRepository.cs:9`); `GetForUpdateAsync` luôn đánh dấu dòng Phases sửa để rowversion luôn được kiểm.
- F04: `Food` (Group/Unit lưu chuỗi, 4 cột `decimal(9,2)` NULL = không tính macro, `IsHidden`); `IFoodUsage` + `NoFoodUsage` đăng ký ở `Coaching.Application/DependencyInjection.cs:72` (ADR-f04-thu-vien-thuc-pham-005); `DeleteFoodHandler` kiểm `IsUsedAsync` nhưng chưa bắt `ReferenceConstraintException`.
- `AppDbContext.cs:90` map SQL 547 (chỉ FK) → `ReferenceConstraintException` không kèm tên constraint.
- Liquibase mới nhất `database/changelog/v0.7.0/`. FE: `frontend/projects/admin/src/app/plans/phase-editor.component.*` (tab "Tổng quan phase", "Lịch và buổi tập"; cờ `dirty`, `unsaved-changes.guard.ts`), `foods/foods.api.ts` (`list()` mặc định không gồm thực phẩm ẩn, có đủ số liệu).

### Kiến trúc tổng quan
N/A — gói trong API + web admin hiện có; nối vào thư viện thực phẩm cùng process qua `IFoodUsage` và `IFoodRepository`.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f05b-thuc-don-chi-tieu-001` — Mọi phần mới nằm trong aggregate `Phase`: `Meal` (Id, Position, Name, `MealTime?` = giờ bắt đầu + giờ kết thúc tuỳ chọn, OriginalMealId?) sở hữu `MealItem` (Id, Position, FoodId, `FoodSnapshot`, Quantity, OriginalItemId?); thực đơn gốc là cặp entity riêng `OriginalMeal`/`OriginalMealItem` (bản sao bất biến, không lineage); `PhaseSupplement` (Id, Position, Name, Dose?, Group, Timing?); `ActivityTargets` và `CheckInMetrics` là value object trên chính dòng Phases.
  - **Lý do:** Một đơn vị lưu và một rowversion cho cả phase (BR-f05b-thuc-don-chi-tieu-047) như ADR-f05a-phase-buoi-tap-001; thực đơn gốc tách class/bảng vì EF không map hai collection cùng kiểu theo cột phân loại mà không có FK riêng.
  - **Trade-off:** Hai cặp class bữa/món gần giống nhau; chấp nhận vì bản gốc không có hành vi (chỉ chụp và đọc).
- `ADR-f05b-thuc-don-chi-tieu-002` — Lưu qua `PUT /api/admin/phases/{id}` hiện có, body thêm `meals`, `pinOriginalMenu`, `supplements`, `targets`, `checkInMetrics`; mỗi phần **null = giữ nguyên** (như `sessions` của F05a), có giá trị = thay trọn phần đó. Domain: `Phase.ReplaceMenu`, `PinOriginalMenu`, `ReplaceSupplements`, `SetTargets`, `SetCheckInMetrics`, mỗi hàm kiểm hết rồi mới ghi.
  - **Lý do:** Giữ một nút "Lưu nháp", một điểm kiểm phiên bản (BR-f05b-thuc-don-chi-tieu-047) và trạng thái học viên (BR-f05b-thuc-don-chi-tieu-048) đã có ở `SavePhaseHandler`; body cũ của F05a vẫn hợp lệ (NFR-f05b-thuc-don-chi-tieu-003).
  - **Trade-off:** Payload lớn hơn (≤ 8 × 15 món + 20 thực phẩm bổ sung theo NFR-f05b-thuc-don-chi-tieu-001); chấp nhận như ADR-f05a-phase-buoi-tap-003.
- `ADR-f05b-thuc-don-chi-tieu-003` — Bản chụp món `FoodSnapshot(Name, Group, Unit, Nutrition?)` dùng lại `FoodGroup`, `FoodUnit`, `FoodNutrition` của `Coaching.Domain/Foods` (Nutrition null = không tính macro). Server quyết bản chụp từng dòng món theo thứ tự: (a) `id` là món hiện có của chính bữa đó, chưa dòng nào nhận, cùng `foodId` → giữ bản chụp; (b) `originalItemId` trỏ món gốc của phase cùng `foodId` → chép bản chụp của món gốc (về thực đơn gốc); (c) còn lại → chụp từ thư viện, thực phẩm phải đang không ẩn và thuộc coach, không thì 400 `plan.food_unavailable`. Dòng (a) đổi `foodId` (đổi món) vẫn giữ Id và lineage, chỉ thay bản chụp theo (c).
  - **Lý do:** BR-f05b-thuc-don-chi-tieu-008, 010, 027 là quy tắc nghiệp vụ nên server quyết, không tin số liệu client gửi; giữ Id khi đổi món để đánh dấu khác gốc nhận ra "đổi" khác "bỏ + thêm".
  - **Trade-off:** Nhánh (b) cho khôi phục thực phẩm đã ẩn sau khi chốt gốc (đúng BR-f05b-thuc-don-chi-tieu-027); client gọi API trực tiếp có thể dùng nhánh này để "đổi về" thực phẩm ẩn có trong gốc — chấp nhận vì món đó vốn thuộc bản gốc của chính phase.
- `ADR-f05b-thuc-don-chi-tieu-004` — `Quantity` lưu `decimal(9,1)`; value object `FoodQuantity.Create(unit, value)` kiểm theo đơn vị của **bản chụp**: gram số nguyên > 0, đơn vị đếm bội 0,5 và > 0, không có mức tối đa nghiệp vụ (OQ-12). Giá trị vượt khả năng lưu của cột (> 99.999.999,9) bị từ chối như dữ liệu không hợp lệ (cùng mã `menu.quantity_invalid`) — giới hạn kỹ thuật, không phải mức trần nghiệp vụ. Số liệu món, tổng bữa, tổng ngày **không lưu**, tính ở Domain (`MacroAmounts`, `MealItem.Amounts`, `Meal.Totals`, `Phase.MenuTotals`) từ số chưa làm tròn; DTO trả `decimal` chưa làm tròn, web làm tròn 1 chữ số khi trình bày.
  - **Lý do:** BR-f05b-thuc-don-chi-tieu-011…018: tổng luôn tính lại, không sửa tay được (không có cột để sửa); cộng số chưa làm tròn rồi mới làm tròn khi hiển thị.
  - **Trade-off:** Web phải tính lại cùng công thức để tổng nhảy ngay khi sửa (`nutrition-math.ts`); hai nơi cùng công thức, khoá bằng test cùng ví dụ của spec.
- `ADR-f05b-thuc-don-chi-tieu-005` — Đổi món tự tính lượng (BR-f05b-thuc-don-chi-tieu-019…022) chạy **chỉ ở trình soạn** (`frontend/projects/admin/src/app/plans/food-swap.ts`), như RIR↔RPE của F05a. Server không tính và không kiểm "lượng có đúng quy đổi không": nó chỉ nhận `foodId` + `quantity` và kiểm BR-f05b-thuc-don-chi-tieu-008, 011, 012.
  - **Lý do:** Lượng tự tính là gợi ý lúc thao tác; sau đó coach vẫn sửa lượng được, nên dữ liệu lưu chỉ là (thực phẩm, lượng) hợp lệ. BDD đặt các BR này ở `@web`.
  - **Trade-off:** API không chặn lượng "lệch macro" do client khác gửi; chấp nhận vì không BR nào yêu cầu lượng đã lưu phải giữ macro.
- `ADR-f05b-thuc-don-chi-tieu-006` — **Chốt gốc** = cờ `pinOriginalMenu: true` trong PUT: sau khi thay thực đơn, `Phase.PinOriginalMenu()` xoá bản gốc cũ, chép bữa/món hiện tại (bản chụp, lượng, thứ tự, giờ ăn) thành `OriginalMeal/OriginalMealItem` mới và gán `OriginalMealId/OriginalItemId` của bữa/món hiện tại trỏ vào bản chép. **Về thực đơn gốc** chạy ở trình soạn: chép `originalMenu` của DTO vào bản nháp (bữa/món mang `originalMealId/originalItemId`), coach bấm "Lưu nháp" để lưu; server dựng bản chụp theo nhánh (b) của ADR-003.
  - **Lý do:** Cả hai là thay đổi của bản nháp, đi qua cùng lần lưu và cùng khoá phiên bản (BR-f05b-thuc-don-chi-tieu-023, 027, 047); BDD đặt "về gốc" ở `@web`, "chốt gốc" ở `@api`.
  - **Trade-off:** Chốt gốc chỉ có hiệu lực sau "Lưu nháp" (rời trang trước khi lưu thì được hỏi xác nhận — NFR-f05b-thuc-don-chi-tieu-004); PO duyệt ở OQ-21.
- `ADR-f05b-thuc-don-chi-tieu-007` — Đánh dấu khác gốc tính ở Domain `MenuComparison.Compare(meals, originalMeals)` (không lưu), DTO trả `differsFromOriginal` cho từng bữa và món. Mỗi bữa hiện tại ghép với bữa gốc theo `OriginalMealId` (không ghép được → mọi món của bữa là món thêm, OQ-14), rồi: (1) món có `OriginalItemId` thuộc bữa gốc đã ghép nhận món gốc đó, đánh dấu nếu khác `FoodId` hoặc `Quantity`; (2) món còn lại khớp món gốc chưa ai nhận theo (`FoodId`, `Quantity`) → không đánh dấu; (3) món còn lại → đánh dấu (món thêm); (4) bữa còn món gốc chưa được nhận → bữa đánh dấu (món bị bỏ). Chưa có bản gốc → không đánh dấu gì (BR-f05b-thuc-don-chi-tieu-026). Web dùng cùng thuật toán (`menu-diff.ts`) để tô hồng ngay khi sửa.
  - **Lý do:** Bước (1) phân biệt "đổi món" với "bỏ món" (BR-f05b-thuc-don-chi-tieu-024, 025); bước (2) cho "thêm lại như gốc" hết đánh dấu (ví dụ Hạnh nhân của BR-f05b-thuc-don-chi-tieu-025); BDD kiểm cờ qua `@api` nên server phải trả.
  - **Trade-off:** Thuật toán có hai bản (C# và TS), khoá bằng cùng bộ ví dụ BR-024…026 ở cả hai bên. Bỏ cả một bữa sau khi chốt không có đánh dấu riêng; nút "Về thực đơn gốc" vẫn bật và khôi phục bữa đó (OQ-22 (a)).
- `ADR-f05b-thuc-don-chi-tieu-008` — `OriginalMealId`/`OriginalItemId` là cột `uniqueidentifier NULL` **không có FK**; giá trị client gửi chỉ được nhận khi trỏ đúng bữa/món gốc của chính phase (món gốc phải thuộc bữa gốc đã ghép), không thì coi như null.
  - **Lý do:** FK từ bảng món hiện tại sang bảng món gốc tạo hai đường cascade từ `Phases` (SQL Server từ chối), và chốt lại gốc phải xoá bản gốc cũ trong khi món hiện tại còn trỏ tới.
  - **Trade-off:** Toàn vẹn lineage do Domain giữ (chốt gốc luôn gán lại toàn bộ), không do DB.
- `ADR-f05b-thuc-don-chi-tieu-009` — Chỉ tiêu bước/ngủ/nước/muối là `ActivityTarget(Kind, From, To?)` với `Kind ∈ {Exact, Range, AtLeast}` (một số / khoảng từ–đến / chỉ có "từ"), kiểm theo luật từng loại `TargetRule` (không âm, "từ" ≤ "đến"; bước số nguyên; ngủ/nước/muối tối đa 1 chữ số thập phân; không có mức trần — OQ-16; giá trị vượt khả năng lưu của cột (> 99.999.999,9) bị từ chối `target.kind_invalid` như dữ liệu không hợp lệ); cân nặng là chữ ≤ 200. `ActivityTargets` lưu thành cột trên `Phases`. Web giữ **ô chữ** như prototype ("10.000–12.000", "Từ 7 giờ") và chuyển chữ ↔ cấu trúc bằng `target-text.ts`; API nhận/trả dạng cấu trúc.
  - **Lý do:** BR-f05b-thuc-don-chi-tieu-035…042 phân biệt ba dạng nên phải lưu `Kind`; prototype dùng ô chữ, và ví dụ "khoảng 5 gram" bị từ chối đúng là hành vi của bộ phân tích chữ ở web, còn server kiểm số.
  - **Trade-off:** 13 cột thêm vào `Phases` thay vì bảng riêng; chấp nhận vì luôn đọc cùng phase và số loại cố định.
- `ADR-f05b-thuc-don-chi-tieu-010` — Chỉ số check-in là enum `[Flags] CheckInMetric { Weight=1, Steps=2, Sleep=4, Adherence=8, Waist=16 }` lưu cột `CheckInMetrics tinyint NOT NULL DEFAULT 15`; `Phase.CreateDraft` gán mặc định `Weight|Steps|Sleep|Adherence` (BR-f05b-thuc-don-chi-tieu-046, OQ-17). Tần suất suy ra ở Domain (`CheckInMetrics.FrequencyOf`: Waist = Weekly, còn lại Daily — BR-f05b-thuc-don-chi-tieu-044, 045). API nhận mảng mã, trả `[{ code, frequency }]` theo thứ tự cố định.
  - **Lý do:** Tập con của 5 phần tử cố định (BR-f05b-thuc-don-chi-tieu-043); `DEFAULT 15` cho phase có trước F05b nhận mặc định của phase mới ngay khi migrate (NFR-f05b-thuc-don-chi-tieu-003, OQ-20), không cần script dữ liệu.
  - **Trade-off:** Thêm chỉ số mới phải đổi enum và CHECK; đúng phạm vi đóng của spec.
- `ADR-f05b-thuc-don-chi-tieu-011` — Thực phẩm bổ sung được thay trọn danh sách mỗi lần lưu (client không gửi Id); thứ tự danh sách là `Position` 1..n trên toàn phase. Nhóm `SupplementGroup { PreWorkout, PostWorkout, Vitamin, Micronutrient }`; ngày áp dụng suy ra (`TrainingDays` cho Pre/Post-workout, `EveryDay` cho Vitamin/Vi chất — BR-f05b-thuc-don-chi-tieu-032, 033), không lưu.
  - **Lý do:** Thực phẩm bổ sung là chữ tự do, không bản chụp, không ai tham chiếu nên giữ Id không đem lại gì (BR-f05b-thuc-don-chi-tieu-028…034).
  - **Trade-off:** Id đổi sau mỗi lần lưu; F11/F12 không được dựa vào Id thực phẩm bổ sung qua các lần sửa.
- `ADR-f05b-thuc-don-chi-tieu-012` — `PhaseMealItems.FoodId` và `PhaseOriginalMealItems.FoodId` có FK → `Foods` (NO ACTION) + index `FoodId`. `PhaseFoodUsage : IFoodUsage` = EXISTS ở một trong hai bảng; đăng ký sau `NoFoodUsage` (đăng ký sau thắng, ADR-f04-thu-vien-thuc-pham-005). `DeleteFoodHandler` thêm bắt `ReferenceConstraintException` → 409 `food.in_use`. `ReferenceConstraintException` mang thêm `ConstraintName` (AppDbContext đọc từ thông điệp SQL 547) để `SavePhaseHandler` trả `plan.food_unavailable` khi FK `…_Foods_FoodId`, `plan.exercise_unavailable` khi FK tới `Exercises`.
  - **Lý do:** Như ADR-f05a-phase-buoi-tap-006: FK làm "kiểm đang dùng + xoá" nguyên tử; thực phẩm chỉ còn trong thực đơn gốc vẫn tính đang dùng (BR-f05b-thuc-don-chi-tieu-049, OQ-15).
  - **Trade-off:** Phân biệt lỗi FK bằng tên constraint trong thông điệp SQL — phụ thuộc quy ước tên `FK_<Bảng>_<Bảng đích>_<Cột>` đã dùng từ v0.7.0.
- `ADR-f05b-thuc-don-chi-tieu-013` — `PhaseRepository.GetAsync` (dùng cả cho `GetForUpdateAsync`) nạp buổi→bài, bữa→món, bữa gốc→món gốc, thực phẩm bổ sung bằng `AsSplitQuery()`.
  - **Lý do:** Một truy vấn `Include` bốn nhánh sinh tích Descartes (≈ 84 × 120 × 120 × 20 dòng ở mức NFR-f05b-thuc-don-chi-tieu-001); tách truy vấn giữ p95 < 500 ms.
  - **Trade-off:** 5 round-trip thay vì 1, các truy vấn con không cùng snapshot; chấp nhận vì rowversion chặn ghi đè khi lưu.

### Component Design
- **Domain** `Coaching.Domain/Plans/` (mới): `Meal`, `MealItem`, `MealTime` (Start `TimeOnly`, End `TimeOnly?`, BR-f05b-thuc-don-chi-tieu-003, 004), `MealDraft`/`MealItemDraft`, `OriginalMeal`, `OriginalMealItem`, `FoodSnapshot`, `FoodQuantity`, `MacroAmounts`, `MenuComparison`, `PhaseSupplement`, `SupplementDraft`, `SupplementGroup`, `ActivityTarget`, `TargetKind`, `TargetRule`, `ActivityTargets`, `CheckInMetric`, `CheckInMetrics`. Sửa `Phase` (collection `_meals`, `_originalMeals`, `_supplements`; `Targets`, `CheckInMetrics`; các hàm ở ADR-002; `MenuTotals`), `IPhaseRepository` (+ `UsesFoodAsync`). `Coaching.Domain/Foods/IFoodRepository` + `ListByIdsAsync(coachId, ids)`.
- **Application** `Coaching.Application/Plans/`: sửa `Commands/SavePhase.cs` (thêm phần mới, map FK theo `ConstraintName`), `PhaseDtos.cs` (DTO mới ở bảng dưới), `PhaseErrors.cs` (`MenuInvalid`, `FoodUnavailable`); mới `PlanFoodLibrary.cs` (một truy vấn thực phẩm theo Id, chỉ trả bản chụp cho thực phẩm không ẩn — như `PlanExerciseLibrary`), `MenuMapping.cs` (dựng DTO bữa/món + cờ khác gốc), `PhaseFoodUsage.cs`; sửa `Foods/Commands/DeleteFood.cs`, `Common/ReferenceConstraintException.cs` (+ `ConstraintName`), `DependencyInjection.cs` (đăng ký `PhaseFoodUsage`).
- **Infrastructure**: mới `Configurations/{Meal,MealItem,OriginalMeal,OriginalMealItem,PhaseSupplement}Configuration.cs`; sửa `PhaseConfiguration.cs` (navigation + `ComplexProperty` Targets, `CheckInMetrics` tinyint), `Repositories/PhaseRepository.cs` (`AsSplitQuery`, `UsesFoodAsync`), `FoodRepository.cs` (`ListByIdsAsync`), `AppDbContext.cs` (đọc tên constraint).
- **Api**: không thêm controller; `PhasesController` giữ nguyên route, body/DTO mở rộng (AdminOnly — NFR-f05b-thuc-don-chi-tieu-002).
- **Web admin** `frontend/projects/admin/src/app/plans/`: mới `menu-editor.component.*` (tab Dinh dưỡng: KPI, bảng thực đơn, chốt/về gốc), `supplements-editor.component.*`, `targets-editor.component.*` (tab Check-in và chỉ tiêu), hàm thuần `nutrition-math.ts`, `food-swap.ts`, `menu-diff.ts`, `target-text.ts` (+ spec); sửa `plan.models.ts`, `phase-editor.component.*` (hiện 2 tab, `dirty` gồm phần mới).

### API Contracts
| Method + route | Body / query | Thành công | Lỗi |
|---|---|---|---|
| `POST /api/admin/students/{studentId}/phases` | không đổi | `201 PhaseDetailDto` (đã có `checkInMetrics` mặc định) | như F05a |
| `GET /api/admin/phases/{id}` | — | `200 PhaseDetailDto` = F05a + `menu`, `originalMenu`, `supplements`, `targets`, `checkInMetrics` (shape dưới) | 404 `phase.not_found` |
| `PUT /api/admin/phases/{id}` | F05a + `meals?`, `pinOriginalMenu?`, `supplements?`, `targets?`, `checkInMetrics?` (null/thiếu = giữ nguyên) | `200 PhaseDetailDto` | lỗi F05a; bảng lỗi mới bên dưới |
| `DELETE /api/admin/foods/{id}` | không đổi | `204` | 409 `food.in_use` nay xảy ra thật (thực đơn hoặc thực đơn gốc, kể cả khi đua — FK 547) |

```
// PUT body (phần mới)
meals: [{ id?, originalMealId?, name, startTime?: "HH:mm", endTime?: "HH:mm",
          items: [{ id?, originalItemId?, foodId, quantity: number }] }] | null
pinOriginalMenu: boolean               // mặc định false
supplements: [{ name, dose?, group: "PreWorkout"|"PostWorkout"|"Vitamin"|"Micronutrient", timing? }] | null
targets: { steps?, sleep?, water?, salt?: { kind: "Exact"|"Range"|"AtLeast", from: number, to?: number },
           weight?: string } | null
checkInMetrics: ("Weight"|"Steps"|"Sleep"|"Adherence"|"Waist")[] | null

// PhaseDetailDto (phần mới)
menu: { meals: [MealDto], totals: Macro }            // totals ngày, chưa làm tròn (BR-017, 018)
MealDto: { id, position, name, startTime, endTime, originalMealId, differsFromOriginal, totals: Macro,
           items: [{ id, position, foodId, originalItemId, name, group, unit, quantity,
                     per: Macro | null,            // số liệu bản chụp trên 100g / 1 đơn vị; null = không tính macro
                     amounts: Macro,               // BR-013/014/015 (không tính macro → 0)
                     differsFromOriginal }] }
originalMenu: { meals: [MealDto không cờ khác gốc, không lineage], totals } | null   // null = chưa chốt (BR-026, 027)
supplements: [{ position, name, dose, group, timing, schedule: "TrainingDays"|"EveryDay" }]
targets: { steps, sleep, water, salt: { kind, from, to } | null, weight: string | null }
checkInMetrics: [{ code, frequency: "Daily"|"Weekly" }]
Macro: { kcal, carb, fat, protein }  // decimal
```

Lỗi mới của `PUT` (400 trừ khi ghi khác; câu chữ do server trả, web hiện ở dòng lỗi như F05a):

| Mã | Câu chữ | BR |
|---|---|---|
| `phase.menu_invalid` | "Thực đơn không hợp lệ. Tải lại phase rồi thử lại." (phần tử null trong `meals`/`items`/`supplements`) | — |
| `meal.name_required` / `meal.name_too_long` | "Nhập tên bữa." / "Tên bữa tối đa 100 ký tự." | 002 (OQ-07) |
| `meal.time_incomplete` | "Bữa có giờ kết thúc thì phải có giờ bắt đầu." (chỉ có giờ kết thúc) | 003 (OQ-08) |
| `meal.time_reversed` | "Giờ bắt đầu của bữa đang sau giờ kết thúc." (khi có cả hai giờ) | 004 |
| `plan.food_unavailable` | "Thực phẩm không có trong thư viện hoặc đang ẩn." (cả khi FK 547 lúc lưu) | 008, NFR-002 |
| `menu.quantity_invalid` | gram: "Lượng tính theo gram là số nguyên lớn hơn 0."; đơn vị đếm: "Lượng tính theo {quả/scoop/muỗng/thìa} là bội số của 0,5 lớn hơn 0." | 011, 012 (OQ-12) |
| `supplement.name_required` / `supplement.name_too_long` | "Nhập tên thực phẩm bổ sung." / "Tên thực phẩm bổ sung tối đa 100 ký tự." | 028 |
| `supplement.dose_too_long` / `supplement.timing_too_long` | "Liều dùng tối đa 100 ký tự." / "Thời điểm dùng tối đa 100 ký tự." | 029, 031 |
| `supplement.group_required` / `supplement.group_invalid` | "Chọn nhóm thực phẩm bổ sung." / "Nhóm thực phẩm bổ sung không hợp lệ." | 030 (OQ-18) |
| `target.value_required` | "Chỉ tiêu {tên}: nhập giá trị "từ"." (Range/AtLeast thiếu `from`, Range thiếu `to`) | 036 |
| `target.kind_invalid` | "Chỉ tiêu {tên} không hợp lệ." (cả khi giá trị vượt khả năng lưu của cột) | 036 |
| `target.negative` / `target.range_reversed` | "Chỉ tiêu {tên} không được âm." / "Chỉ tiêu {tên}: "từ" đang lớn hơn "đến"." | 037, 038 |
| `target.not_integer` / `target.precision` | "Chỉ tiêu bước là số nguyên." / "Chỉ tiêu {tên} tối đa 1 chữ số thập phân." | 039, 040 |
| `target.weight_too_long` | "Chỉ tiêu cân nặng tối đa 200 ký tự." | 042 |
| `checkin.metric_invalid` | "Chỉ số check-in không hợp lệ." (mã ngoài 5 mã) | 043 |
| 409 `phase.version_conflict`, 409 `phase.student_ended` | như F05a | 047, 048 |

Lỗi `target.*` mang `extensions.field` = `steps|sleep|water|salt|weight` để web đặt lỗi cạnh ô.
**Lý do:** mở rộng body/DTO thay vì endpoint mới để client F05a không vỡ (thêm trường, không đổi trường cũ); số liệu trả chưa làm tròn để web và F11 tự trình bày theo BR-f05b-thuc-don-chi-tieu-018.

### Data Model / Database Changes
Liquibase `database/changelog/v0.8.0/` (master thêm `v0.8.0/changelog.xml`; mỗi changeset có `scripts/*.sql` + `rollback/*.sql`, tag `v0.8.0` cuối):
- `v0.8.0-0001-phase-menu`:
  - `PhaseMeals(Id PK, PhaseId FK → Phases CASCADE, Position int, Name nvarchar(100), StartTime time(0) NULL, EndTime time(0) NULL, OriginalMealId uniqueidentifier NULL)`; CHECK `EndTime IS NULL OR StartTime IS NOT NULL` (không có bữa chỉ có giờ kết thúc), CHECK `StartTime <= EndTime` (khi có cả hai); index `(PhaseId)`.
  - `PhaseMealItems(Id PK, MealId FK → PhaseMeals CASCADE, Position int, FoodId FK → Foods NO ACTION, Name nvarchar(100), FoodGroup nvarchar(20), Unit nvarchar(20), Kcal/Carb/Fat/Protein decimal(9,2) NULL, Quantity decimal(9,1) CHECK Quantity > 0, OriginalItemId uniqueidentifier NULL)`; CHECK 4 cột số liệu cùng null hoặc cùng có; index `(MealId)`, `(FoodId)`.
  - `PhaseOriginalMeals(Id PK, PhaseId FK → Phases CASCADE, Position, Name, StartTime, EndTime)` và `PhaseOriginalMealItems(Id PK, OriginalMealId FK → PhaseOriginalMeals CASCADE, Position, FoodId FK → Foods NO ACTION, snapshot + Quantity như trên)`; index `(PhaseId)`, `(OriginalMealId)`, `(FoodId)`.
- `v0.8.0-0002-phase-supplements`: `PhaseSupplements(Id PK, PhaseId FK → Phases CASCADE, Position int, Name nvarchar(100), Dose nvarchar(100) NULL, [Group] nvarchar(20) CHECK IN ('PreWorkout','PostWorkout','Vitamin','Micronutrient'), Timing nvarchar(100) NULL)`; index `(PhaseId)`.
- `v0.8.0-0003-phase-targets`: `ALTER TABLE Phases ADD` `StepsKind nvarchar(10) NULL, StepsFrom int NULL, StepsTo int NULL`, `{Sleep,Water,Salt}Kind nvarchar(10) NULL`, `{Sleep,Water,Salt}{From,To} decimal(9,1) NULL`, `WeightTarget nvarchar(200) NULL`, `CheckInMetrics tinyint NOT NULL CONSTRAINT DF_Phases_CheckInMetrics DEFAULT 15` + CHECK `CheckInMetrics BETWEEN 0 AND 31`, CHECK mỗi `*Kind IN ('Exact','Range','AtLeast')`.
- Rollback: 0003 xoá CHECK/DEFAULT có tên rồi xoá cột; 0002 xoá `PhaseSupplements`; 0001 xoá 4 bảng theo thứ tự ngược.

**Lý do:** bản chụp là cột của chính dòng món (như `SessionExercises`); `decimal(9,2)` khớp cột `Foods`; `decimal(9,1)` cho lượng món và chỉ tiêu ngủ/nước/muối giữ được giá trị lớn (không có mức tối đa nghiệp vụ — OQ-12, OQ-16) và bước 0,5 / 1 chữ số thập phân; cột mới đều NULL hoặc có DEFAULT nên phase cũ không cần script dữ liệu (NFR-f05b-thuc-don-chi-tieu-003). CHECK ở DB chỉ là lưới an toàn, luật đầy đủ ở Domain.

### Data Flow
- **Lưu**: `SavePhaseHandler` → version + trạng thái học viên (như F05a) → `UpdateInfo`/`ReplaceSessions` → nếu `meals` khác null: `PlanFoodLibrary.LoadAsync` (1 truy vấn `Foods` theo Id của dòng mới/đổi món) → `phase.ReplaceMenu(meals, library.SnapshotFor)` → nếu `pinOriginalMenu`: `phase.PinOriginalMenu()` → `ReplaceSupplements`/`SetTargets`/`SetCheckInMetrics` khi khác null → overlap (F05a) → `SaveChanges` (409 version / FK 547 theo tên constraint) → `PhaseDetailDto.From(phase)` tính tổng + `MenuComparison`.
- **Xoá thực phẩm**: `DeleteFoodHandler` → `PhaseFoodUsage.IsUsedAsync` (EXISTS 2 bảng) → 409 hoặc xoá; FK 547 lúc đua → 409 `food.in_use`.

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html`, page `AdSoanGiaoAn`, nhánh `isDD` (tab "Dinh dưỡng") và `isCI` (tab "Check-in và chỉ tiêu"); thực phẩm bổ sung lấy khung từ `window.__CLIENT__.suppGroups` (HvDinhDuong). Token/font theo CLAUDE.md; 880 px; kiểm 390/1280 px. Phần ghi *suy ra* là chỗ prototype không có — PO đã duyệt 2026-12-03 (OQ-21).
- **Tab "Dinh dưỡng"** (`menu-editor`, `supplements-editor`):
  - Section card (radius 12, padding 20, gap 16) — H2 "Thực đơn theo bữa" (Barlow 800, 28px) + nút "Về thực đơn gốc" (36px, viền `--field`, 13px/600; tắt khi chưa có bản gốc hoặc thực đơn đang soạn giống hệt bản gốc — `menu-diff.ts` trả thêm cờ `identical`, tính cả bữa bị xoá (BR-f05b-thuc-don-chi-tieu-027, OQ-22). *Suy ra*: nút "Chốt làm thực đơn gốc" cùng kiểu, đứng trước, bấm thì bản gốc = thực đơn đang soạn, hết đánh dấu, phase thành "có thay đổi chưa lưu" (ADR-006).
  - Câu dẫn đúng prototype: "Đổi món thì lượng tự tính lại để giữ đúng lượng đạm, tinh bột hoặc chất béo như món cũ. Dòng tô hồng là món đã đổi hoặc món thêm."
  - 4 ô KPI `<dl>` Carb / Fat / Protein / Calo (nền `--bg`, radius 12, số Barlow 800 30px `--navInk`, đơn vị g/kcal) = tổng ngày (BR-f05b-thuc-don-chi-tieu-017).
  - Bảng (min-width 760, khung `--line` radius 12) cột Lượng / Thực phẩm / Carb / Fat / Pro / Calo; mỗi bữa một `<tbody>`: hàng tiêu đề nền `--bg` gồm tên bữa (16px/700), "Giờ ăn" 2 ô `type=time` (34px; được để trống ô giờ kết thúc — OQ-08) và kcal bữa. Dòng món: ô lượng (64px, `inputmode=decimal`, nhận dấu phẩy) + đơn vị; select thực phẩm (min 240 / max 360) — optgroup cùng nhóm trước rồi các nhóm khác (spec cho đổi khác nhóm, BR-f05b-thuc-don-chi-tieu-022; prototype chỉ cùng nhóm — PO duyệt 2026-12-03), luôn có lựa chọn của món hiện tại kể cả khi thực phẩm đã ẩn, cuối danh sách "✕ Không chọn (xoá dòng này)" / "✕ Bỏ món thêm này"; dòng phụ 12px "{nhóm}" + ", món thêm"; dòng khác gốc nền `--soft`. Cuối mỗi bữa "Thêm món:" + nút "+ Đạm", "+ Tinh bột", "+ Chất béo", "+ Trái cây", "+ Rau" (thêm thực phẩm hiện đầu tiên của nhóm, 100 gram hoặc 1 đơn vị như prototype). `<tfoot>` "Tổng".
  - Số trình bày: 1 chữ số thập phân luôn hiện, dấu phẩy ("46,0") theo BR-f05b-thuc-don-chi-tieu-018 (prototype `f1` bỏ ",0" — spec thắng, PO duyệt 2026-12-03).
  - *Suy ra*: tên bữa sửa trong ô ở hàng tiêu đề; nút ↑ ↓ ✕ (32px như bảng bài F05a) cho bữa và cho món; "+ Thêm bữa" (nút viền đứt `--dashed` như "+ Thêm bài"); bữa có món bị bỏ so với gốc: hàng tiêu đề nền `--soft` + chữ 12px "Có món bị bỏ so với thực đơn gốc" (BR-f05b-thuc-don-chi-tieu-025).
  - Đổi món: chọn thực phẩm khác → `food-swap.ts` trả lượng tự tính (BR-f05b-thuc-don-chi-tieu-019…021) hoặc `null` (BR-f05b-thuc-don-chi-tieu-022) → ô lượng để trống, focus và báo "Nhập lượng cho món mới."; tổng chỉ tính lại khi lượng hợp lệ.
  - *Suy ra* — section "Thực phẩm bổ sung" (card như trên, H2 28px) dưới thực đơn: 4 nhóm theo thứ tự Pre-workout, Post-workout, Vitamin, Vi chất; tiêu đề nhóm + chữ phụ "Chỉ ngày tập" / "Hằng ngày" (BR-f05b-thuc-don-chi-tieu-032, 033); mỗi dòng 3 ô Tên / Liều dùng / Thời điểm (38px) + ↑ ↓ ✕; "+ Thêm" mỗi nhóm. Gửi lên = các nhóm nối theo thứ tự trên, giữ thứ tự trong nhóm (BR-f05b-thuc-don-chi-tieu-034).
- **Tab "Check-in và chỉ tiêu"** (`targets-editor`): card lưới `repeat(auto-fit, minmax(220px,1fr))` gap 14, padding 22; ô 48px radius 14 font 15px: "Chỉ tiêu bước mỗi ngày", "Giấc ngủ", "Cân nặng" như prototype, *suy ra* thêm "Nước" và "Muối" cùng kiểu (placeholder "Vd: 3 lít", "Vd: Từ 5 gram"). `target-text.ts` đọc "8000", "10.000–12.000", "Từ 7 giờ", "2,5 lít" (bỏ chữ đơn vị cuối; với bước dấu "." là phân cách nghìn) và viết lại theo đúng mẫu đó; chữ không đọc được → lỗi ngay dưới ô, không gửi. Fieldset "Học viên check-in hằng ngày" với 5 checkbox 18px: Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn, "Vòng eo (mỗi tuần)".
- Rời trang khi còn thay đổi ở 2 tab mới → hỏi xác nhận qua `dirty` + `unsaved-changes.guard` hiện có (NFR-f05b-thuc-don-chi-tieu-004). Học viên đã kết thúc: mọi ô/nút ở 2 tab bị tắt như tab F05a.

---

## 4. Các phương án đã cân nhắc
- **Phương án đề xuất** — mở rộng aggregate `Phase` + PUT trọn phase, tính tổng/khác gốc ở Domain, quy đổi đổi món ở web — vì sao thắng: giữ nguyên một điểm lưu/khoá phiên bản và quy tắc trạng thái của F05a, không thêm endpoint.
- **Đã loại — endpoint riêng cho thực đơn/chỉ tiêu (`PUT /phases/{id}/menu`…)** — loại vì: hai rowversion hoặc khoá rời rạc cho cùng phase, trái "Lưu nháp" một lần của prototype (BR-f05b-thuc-don-chi-tieu-047).
- **Đã loại — lưu thực đơn gốc dạng JSON trên `Phases`** — loại vì: không có FK nên "thực phẩm chỉ còn trong gốc" (BR-f05b-thuc-don-chi-tieu-049) phải quét JSON và không chặn được đua khi xoá.
- **Đã loại — server tính lượng khi đổi món (gửi "đổi từ món X")** — loại vì: lượng sau đó coach vẫn sửa được, server không có trạng thái để kiểm; thêm hợp đồng mà không thêm bảo đảm.
- **Đã loại — đánh dấu khác gốc chỉ theo lineage hoặc chỉ theo nội dung** — loại vì: chỉ lineage thì "thêm lại như gốc" vẫn bị đánh dấu; chỉ nội dung thì đổi món bị tính là bỏ món và làm bữa bị đánh dấu (BR-f05b-thuc-don-chi-tieu-024, 025).
- **Đã loại — lưu số liệu/tổng của món** — loại vì: tổng phải luôn tính lại và không sửa tay (BR-f05b-thuc-don-chi-tieu-016); bản chụp số liệu trên 100g/đơn vị đã đủ để tính.

---

## 5. Implementation Map
| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | C `database/changelog/v0.8.0/**` (3 changeset + rollback + tag); M `db.changelog-master.xml` | Bảng thực đơn, thực đơn gốc, thực phẩm bổ sung; cột chỉ tiêu, check-in | ADR-001, 008, 009, 010, 012 |
| 2 | C `Coaching.Domain/Plans/{Meal,MealItem,MealTime,MealDraft,FoodSnapshot,FoodQuantity,MacroAmounts}.cs` + tests | Thực đơn, món, lượng, số liệu, tổng | BR-001–018; ADR-003, 004 |
| 3 | C `Coaching.Domain/Plans/{OriginalMeal,OriginalMealItem,MenuComparison}.cs`; M `Phase.cs` + tests | Chốt gốc, về gốc (nhánh b), khác gốc | BR-023–027; ADR-006, 007, 008 |
| 4 | C `Coaching.Domain/Plans/{PhaseSupplement,SupplementDraft,SupplementGroup,ActivityTarget,TargetKind,TargetRule,ActivityTargets,CheckInMetric,CheckInMetrics}.cs`; M `Phase.cs` + tests | Thực phẩm bổ sung, chỉ tiêu, check-in, mặc định phase mới | BR-028–046; ADR-009, 010, 011 |
| 5 | C `Configurations/{Meal,MealItem,OriginalMeal,OriginalMealItem,PhaseSupplement}Configuration.cs`; M `PhaseConfiguration.cs`, `PhaseRepository.cs`, `FoodRepository.cs`, `IFoodRepository.cs`, `IPhaseRepository.cs`, `AppDbContext.cs`, `ReferenceConstraintException.cs` | Persist, split query, tên constraint | ADR-001, 012, 013; NFR-001, 003 |
| 6 | C `Coaching.Application/Plans/{PlanFoodLibrary,MenuMapping}.cs`; M `SavePhase.cs`, `PhaseDtos.cs`, `PhaseErrors.cs` | Use case + DTO + lỗi | BR-008, 010, 047, 048; ADR-002, 003; NFR-002 |
| 7 | C `Coaching.Application/Plans/PhaseFoodUsage.cs`; M `DependencyInjection.cs`, `Foods/Commands/DeleteFood.cs` | Thực phẩm đang dùng | BR-049; ADR-012 |
| 8 | C `frontend/projects/admin/src/app/plans/{nutrition-math,food-swap,menu-diff,target-text}.ts` + spec; M `plan.models.ts` | Hàm thuần + model/DTO | BR-013–027, 036–041; ADR-004, 005, 007, 009 |
| 9 | C `plans/{menu-editor,supplements-editor,targets-editor}.component.*`; M `phase-editor.component.*` | 2 tab, dirty | BR-001–046 (UI); NFR-004 |
| 10 | C `frontend/e2e/steps/menu-editor.steps.ts`; C `backend/tests/Coaching.Acceptance/Steps/{PhaseMenuSteps,PhaseTargetSteps,FoodInMenuSteps}.cs` | Acceptance `@web` / `@api` | mọi BR |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10.

---

## 6. Test Strategy
### Acceptance / E2E
Scenario `@BR-f05b-thuc-don-chi-tieu-*` trong `features/giao-an/soan/thuc-don-chi-tieu.feature`: `@api` Reqnroll (PUT/GET phase, DELETE food); 8 `@web` CucumberJS + Playwright (BR-018 làm tròn, BR-019…022 đổi món, BR-027 về thực đơn gốc). Không có `@manual`.
### Unit / Integration
| Kiểm | Ở đâu |
|---|---|
| Ví dụ LOẠI BR-002…004, 011, 012, 028…031, 036…043 (tên 101, chỉ có giờ kết thúc, 08:00–07:00, 0/150,5 gram, 0/1,3 quả, nhóm "Protein", "đến 12.000", −1, 12.000–10.000, 8.000,5, 2,25, chọn Nước); ví dụ ĐÚNG giá trị lớn (6000 gram, 60,5 muỗng, bước 150.000, nước 21 lít) và chỉ có giờ bắt đầu | Domain test + integration 400 đúng mã |
| BR-013…017 số liệu/tổng; BR-024…026 khác gốc (đủ ví dụ spec, gồm đổi về như gốc và thêm lại như gốc) | Domain test `MealItem`/`MenuComparison`; cùng ví dụ ở `nutrition-math.spec.ts`, `menu-diff.spec.ts` |
| BR-019…022 quy đổi (Ức gà 200 → Cá trắng 230; 233,5 → 234; khác nhóm/khác đơn vị/macro 0/ra 0 gram → null) | `food-swap.spec.ts` |
| BR-036…041 đọc/viết chữ chỉ tiêu ("khoảng 5 gram" bị từ chối, "Từ 7 giờ", "10.000–12.000") | `target-text.spec.ts` |
| BR-027 nhánh (b): về gốc với thực phẩm đã ẩn / đã sửa số liệu → giữ bản chụp lúc chốt | Domain test + integration |
| BR-049 + FK | Integration: món trong thực đơn / chỉ trong gốc → DELETE food 409; xoá phase → 204; bỏ món rồi lưu → 204; đua FK 547 → 409; FK 547 khi lưu phase → `plan.food_unavailable` |
| NFR-002 | Integration: học viên 403; phase coach khác 404; `foodId` của coach khác → `plan.food_unavailable` |
| NFR-003 | Integration: phase tạo bằng body F05a (không trường mới) → GET thực đơn rỗng, `originalMenu` null, chỉ tiêu null, check-in mặc định; PUT body F05a không xoá phần mới đã có |
| NFR-001 | Manual: phase 52 tuần × 7 buổi × 12 bài + 8 bữa × 15 món + gốc cùng cỡ + 20 thực phẩm bổ sung, đo p95 GET/PUT |
### Automated verification
```bash
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
cd frontend && npm run test:ci && npx ng build admin && npm run e2e
```
### Manual verification
So tab "Dinh dưỡng" và "Check-in và chỉ tiêu" với `AdSoanGiaoAn` ở 390/1280 px; đo p95 NFR-001; hỏi xác nhận khi rời trang còn thay đổi ở 2 tab mới; phase tạo trước khi migrate v0.8.0 mở và lưu được trên staging.

---

## 7. Risks & Mitigations
| Risk | Khả năng | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Công thức tổng/khác gốc lệch giữa C# và TS | Trung bình | Trung bình | Cùng bộ ví dụ spec ở hai bộ test; sau khi lưu, web lấy cờ/tổng từ DTO của server |
| Sai tách lỗi FK theo tên constraint | Thấp | Thấp | Integration test đua cho cả bài tập và thực phẩm; mặc định không khớp → `plan.exercise_unavailable` như cũ |
| `phase-editor` phình to | Cao | Trung bình | Tab mới là component con nhận/trả model qua `model()`; logic thuần ở 4 file `.ts` có test riêng |
| PO đổi ý các OQ đã chốt (độ dài, mặc định, UI suy ra) | Trung bình | Thấp | Hằng số ở Domain (`TargetRule`, `MaxLength`) và CHECK DB một chỗ; UI suy ra gom trong 3 component mới |

---

## 8. Cross-Cutting Concerns
### Security
AdminOnly; phase lọc `CoachId`; `PlanFoodLibrary` chỉ nạp thực phẩm `CoachId` của coach (NFR-f05b-thuc-don-chi-tieu-002); không có dữ liệu mới trong `/api/client` ở F05b.
### Performance
GET: 5 truy vấn split theo index `PhaseId`/`MealId`/`OriginalMealId`; PUT: 1 truy vấn `Foods` theo Id + replace trong 1 transaction; tổng/khác gốc tính trong bộ nhớ O(số món) (NFR-f05b-thuc-don-chi-tieu-001).
### Monitoring & Observability
N/A — log mặc định.
### Backward Compatibility
Body PUT của F05a hợp lệ, phần mới null = giữ nguyên; DTO chỉ thêm trường. `DELETE /api/admin/foods/{id}` nay có thể trả 409 `food.in_use` thật — đúng hợp đồng F04. Phase cũ nhận check-in mặc định qua `DEFAULT 15` (OQ-20).
### Migration & Rollout
Liquibase v0.8.0 khi merge `main` (staging); không seed dữ liệu; rollback theo từng changeset.

---

## 9. Open Questions
Không có câu hỏi kỹ thuật mở. Câu hỏi nghiệp vụ OQ-07…OQ-23 đã được PO chốt 2026-12-03 (spec §6).
