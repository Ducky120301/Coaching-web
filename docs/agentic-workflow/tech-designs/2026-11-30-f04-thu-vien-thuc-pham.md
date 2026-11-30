---
doc-id: 2026-11-30-f04-thu-vien-thuc-pham
status: ready
---

# Technical Design: F04 — Thư viện thực phẩm

## Meta

| Field | Value |
|-------|-------|
| Author | Hoangduc1203BK (soạn cùng Claude) |
| Date | 2026-11-30 |
| Spec | `docs/agentic-workflow/specs/2026-11-30-f04-thu-vien-thuc-pham.md` |
| BDD | `@BR-f04-thu-vien-thuc-pham-*` trong `features/thu-vien/thuc-pham/thu-vien-thuc-pham.feature` |
| JIRA | N/A — local-only |

---

## 1. Tổng quan

### Vấn đề
Chưa có thư viện thực phẩm. Thực đơn theo bữa (làm cùng F05) cần nguồn thực phẩm có nhóm macro, đơn vị tính và số liệu dinh dưỡng. Prototype chỉ có bộ dữ liệu `FOODS` (95 món), không có màn thư viện.

### Goals
- Aggregate `Food` theo coach, API `/api/admin/foods*` cho BR-f04-thu-vien-thuc-pham-001…014.
- Màn Thư viện thực phẩm và màn Thêm/Sửa thực phẩm; nạp 95 thực phẩm của coach ở mọi môi trường, một lần (NFR-f04-thu-vien-thuc-pham-003).
- Điểm cắm "thực phẩm đang được dùng" để F05 nối vào.

### Non-Goals
Theo spec §5 (thực đơn theo bữa, đổi món, bổ sung, import, thêm nhóm/đơn vị, chặn trần số liệu, audit).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- F03 Thư viện bài tập là mẫu gần nhất: `Coaching.Domain/Exercises/*` (aggregate `Exercise`, `ExerciseNameKey`), `Coaching.Application/Exercises/*` (handler `HandleAsync → Result<T>`, `ExerciseErrors`, `IExerciseUsage` + `NoExerciseUsage`), `Coaching.Api/Controllers/Admin/ExercisesController.cs` (AdminOnly), `Coaching.Infrastructure/Seeding/ExerciseLibrarySeeder.cs` + bảng đánh dấu `ExerciseLibrarySeeds`, cờ `Seed:ExerciseLibrary`.
- `Error.Extensions` → extension ở gốc ProblemDetails (dùng cho `hiddenExerciseId`); `UniqueConstraintException` khi SQL 2601/2627; rowversion `version` base64 → 409.
- Liquibase mới nhất `database/changelog/v0.5.0/`.
- FE admin: `frontend/projects/admin/src/app/exercises/**` (library + form), rail trong `shell/admin-shell.component.ts` (đã có Dashboard, Tạo hồ sơ học viên, Thư viện bài tập).

### Kiến trúc tổng quan
N/A — gói trong API + web admin hiện có, không tích hợp ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f04-thu-vien-thuc-pham-001` — Aggregate `Food` (Domain/Foods): `CoachId`, `Name`, `NameKey`, `SearchKey`, `Group`, `Unit`, `Nutrition?`, `IsHidden`, `Version` (rowversion). Unique index `(CoachId, NameKey)` (không gồm `Unit`).
  - **Lý do:** Quy tắc tên, nhóm, đơn vị, số liệu nằm trong aggregate như F03; index unique chặn trùng kể cả khi hai request đua (BR-f04-thu-vien-thuc-pham-002).
  - **Trade-off:** `NameKey`/`SearchKey` là cột dẫn xuất, chỉ aggregate được ghi.
- `ADR-f04-thu-vien-thuc-pham-002` — Chuyển `ExerciseNameKey` thành `LibraryNameKey` trong `Coaching.Domain/Common` (giữ nguyên hành vi), dùng chung cho `Exercise`, `ExerciseCategory` và `Food`.
  - **Lý do:** Một định nghĩa "trùng tên" cho mọi thư viện (bỏ hoa/thường, dấu, khoảng trắng thừa, kiểu gạch), tránh chép hàm.
  - **Trade-off:** Đổi tên chạm 9 file F03 (thuần đổi tên, test F03 giữ nguyên).
- `ADR-f04-thu-vien-thuc-pham-003` — Nhóm và đơn vị là enum trong Domain, lưu dạng chuỗi: `FoodGroup { Protein, Carb, Fat, Fruit, Vegetable, Other }` (Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác) và `FoodUnit { Gram, Piece, Scoop, Spoon, Teaspoon }` (gram, quả, scoop, muỗng, thìa). API nhận/trả mã enum; FE đổi sang nhãn tiếng Việt và cơ sở tính ("100g", "1 quả", "1 scoop", "1 muỗng", "1 thìa").
  - **Lý do:** Danh sách cố định (spec OQ-03, OQ-04), không cần bảng danh mục như F03; F05 cần mã ổn định để quy đổi khi đổi món.
  - **Trade-off:** Thêm nhóm/đơn vị phải sửa code và nhãn FE (đúng ý PO).
- `ADR-f04-thu-vien-thuc-pham-004` — Value object `FoodNutrition(Kcal, Carb, Fat, Protein)`, mỗi giá trị `decimal` ≥ 0, tối đa 2 chữ số thập phân; `Food.Nutrition` là `null` khi thực phẩm không tính macro. API nhận 4 trường nullable `kcal`, `carb`, `fat`, `protein`: đủ 4 → tạo value object, cả 4 null → `null`, thiếu một phần → 400. DB 4 cột `decimal(9,2) NULL` + check constraint "cả 4 cùng null hoặc cùng có".
  - **Lý do:** BR-f04-thu-vien-thuc-pham-006, 007 nằm trong một kiểu; `decimal` giữ đúng 21,13 (không sai số float) cho phép tính tổng ở F05.
  - **Trade-off:** kcal không suy ra từ macro (BR-f04-thu-vien-thuc-pham-012) — chấp nhận số liệu nguồn lệch công thức.
- `ADR-f04-thu-vien-thuc-pham-005` — Điểm cắm `IFoodUsage.IsUsedAsync(foodId, ct)` (Application). P1 đăng ký `NoFoodUsage` (luôn `false`); `DeleteFoodHandler` gọi nó, `true` → 409 `food.in_use`. F05 thay đăng ký bằng truy vấn thực đơn thật.
  - **Lý do:** BR-f04-thu-vien-thuc-pham-009 kiểm được ngay bằng test với bản giả trả `true`; cùng cách F03.
  - **Trade-off:** Interface chỉ có 1 cài đặt thật ở P1 — F05 chắc chắn thêm cài đặt thứ hai.
- `ADR-f04-thu-vien-thuc-pham-006` — 95 thực phẩm prototype là file JSON nhúng `Coaching.Infrastructure/Seeding/foods.seed.json` (tên, nhóm, đơn vị, kcal/carb/fat/protein hoặc null), sinh một lần từ `FOODS` theo Phụ lục. `FoodLibrarySeeder` được `DatabaseInitializer` gọi ở mọi môi trường, chỉ nạp cho coach có thư viện thực phẩm trống và chưa có dòng trong bảng đánh dấu `FoodLibrarySeeds(CoachId, SeededAt, FoodsAdded)`. Cờ `Seed:FoodLibrary=false` tắt cho host test.
  - **Lý do:** NFR-f04-thu-vien-thuc-pham-003; bảng đánh dấu bảo đảm coach đã xoá hết không bị nạp lại (giống ADR-f03-thu-vien-bai-tap-007).
  - **Trade-off:** Thêm 1 bảng nhỏ; coach tạo khi API đang chạy chỉ được nạp ở lần khởi động sau (MVP 1 coach).

### Component Design
- **Domain** `Coaching.Domain/Foods/`: `Food`, `FoodNutrition`, `FoodGroup`, `FoodUnit`, `IFoodRepository`; `Coaching.Domain/Common/LibraryNameKey`.
- **Application** `Coaching.Application/Foods/`: `Commands/{CreateFood, UpdateFood, HideFood, UnhideFood, DeleteFood}`, `Queries/{ListFoods, GetFood}`, `FoodDtos`, `FoodErrors`, `IFoodUsage` + `NoFoodUsage`.
- **Infrastructure**: `Persistence/Configurations/FoodConfiguration.cs`, `Repositories/FoodRepository.cs`, `Seeding/FoodLibrarySeeder.cs` + `Seeding/foods.seed.json`; M `AppDbContext`, DI, `DatabaseInitializer`, `appsettings.json` (`Seed:FoodLibrary`).
- **Api**: `Controllers/Admin/FoodsController.cs` (kế thừa `AdminControllerBase`; học viên 403 — NFR-f04-thu-vien-thuc-pham-002).

### API Contracts
| Method + route | Body / query | Thành công | Lỗi |
|---|---|---|---|
| `GET /api/admin/foods` | `q`, `group`, `hidden` (mặc định false) | `200 [{ id, name, group, unit, kcal, carb, fat, protein, isHidden }]` sắp theo tên | 400 `request.invalid` khi `group` sai |
| `GET /api/admin/foods/{id}` | — | `200 FoodDetailDto` (các trường trên + `version`) | 404 `food.not_found` |
| `POST /api/admin/foods` | `{ name, group, unit, kcal?, carb?, fat?, protein? }` | `201 FoodDetailDto` | 409 `food.duplicate` "Đã có thực phẩm cùng tên." (+ `hiddenFoodId` khi thực phẩm trùng đang ẩn); 400 `food.name_required`, `food.name_too_long`, `food.group_required`, `food.unit_required`, `food.nutrition_negative`, `food.nutrition_precision`, `food.nutrition_incomplete`, `food.nutrition_too_large` (> 9.999.999,99 — giới hạn cột), `request.invalid` (mã enum/số sai kiểu) |
| `PUT /api/admin/foods/{id}` | như POST + `version` | `200 FoodDetailDto` | như POST; 400 `food.version_required`; 409 `food.version_conflict` "Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất." |
| `POST /api/admin/foods/{id}/hide`, `/unhide` | — | `200 FoodDetailDto` | 404 |
| `DELETE /api/admin/foods/{id}` | — | `204` | 409 `food.in_use` "Thực phẩm đang có trong thực đơn, chỉ ẩn được."; 404 |

### Data Model / Database Changes
Liquibase `database/changelog/v0.6.0/`:
- `v0.6.0-0001` bảng `Foods(Id, CoachId → Coaches, Name nvarchar(100), NameKey nvarchar(200), SearchKey nvarchar(200), [Group] nvarchar(20), Unit nvarchar(20), Kcal/Carb/Fat/Protein decimal(9,2) NULL, IsHidden bit, Version rowversion, CreatedAt, UpdatedAt)`; unique `(CoachId, NameKey)`; index `(CoachId, IsHidden)`; check constraint 4 cột dinh dưỡng cùng null hoặc cùng có và ≥ 0 (ADR-001, 004).
- `v0.6.0-0002` bảng `FoodLibrarySeeds(CoachId PK → Coaches, SeededAt, FoodsAdded)` (ADR-006).
- Tag `v0.6.0`; rollback xoá 2 bảng.

### Thiết kế giao diện (UI)
- **Design link**: prototype `docs/duobexiuuu-coaching-design.html` **chưa có** màn thư viện thực phẩm. *Suy ra* (PO chọn 2026-11-30) theo khung `AdThuVien` (extract `.kv/sdd/proto/AdThuVien.md`) và form `AdTaoHoSo` như F03. Token, font theo CLAUDE.md; 880 px; kiểm 390/1280 px.
- **Màn hình**:
  - **Thư viện thực phẩm** — `/thu-vien/thuc-pham`, mục rail riêng "Thư viện thực phẩm" ngay dưới "Thư viện bài tập". Khung `AdThuVien`: H1 46 px "Thư viện thực phẩm" + dòng tóm tắt "{n} thực phẩm."; nút chính "Thêm thực phẩm" cạnh H1; ô tìm "Tìm thực phẩm" (gõ xong bấm Enter); chip 40 px "Tất cả (n)" + 6 nhóm kèm số + "Đã ẩn". **Bảng đầy đủ, không aside** (PO chọn): cột Thực phẩm, Nhóm, Tính trên ("100g", "1 quả"…), kcal, Carb, Fat, Pro (số 1 chữ số thập phân, dấu phẩy, Barlow tabular-nums, căn phải; thực phẩm không tính macro hiện "—"), cột thao tác trên dòng: "Sửa" (mở trang sửa), "Ẩn"/"Bỏ ẩn", "Xoá" (hỏi xác nhận). Dòng thực phẩm đang ẩn (khi xem "Đã ẩn") có nhãn "Đã ẩn". Trạng thái rỗng/lỗi và thông báo sau ẩn/bỏ ẩn/xoá theo giọng F03.
  - **Thêm / Sửa thực phẩm** — `/thu-vien/thuc-pham/moi`, `/thu-vien/thuc-pham/:id/sua`. Form kiểu `AdTaoHoSo` như form bài tập F03 (nhãn 14 px 600, ô 46 px, viền `--field`): Tên thực phẩm, Nhóm (chọn 6 nhóm), Đơn vị tính (chọn 5 đơn vị); khối "Dinh dưỡng trên {cơ sở}" (cơ sở đổi theo đơn vị) với 4 ô kcal, Carb (g), Fat (g), Protein (g) nhận dấu phẩy hoặc chấm, gợi ý "Để trống cả 4 ô nếu là gia vị không tính macro."; nút "Lưu thực phẩm" và "Huỷ". Trùng với thực phẩm đang ẩn → thông báo kèm nút "Bỏ ẩn thực phẩm đó". 409 phiên bản → câu lỗi trên + "Tải lại".

---

## 4. Các phương án đã cân nhắc
- **Bảng danh mục nhóm/đơn vị như F03** — loại: danh sách cố định theo PO, bảng chỉ thêm truy vấn và seed.
- **Lưu số liệu `float` / chỉ 1 chữ số thập phân** — loại: mất độ chính xác dữ liệu nguồn (21,13), sai lệch khi cộng tổng ở F05.
- **Tự tính kcal từ macro** — loại theo PO (spec OQ-06).

---

## 5. Implementation Map
| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | M `Coaching.Domain/Exercises/ExerciseNameKey.cs` → C `Coaching.Domain/Common/LibraryNameKey.cs` + các chỗ dùng | Prefactor đổi tên | ADR-002 |
| 2 | C `database/changelog/v0.6.0/**`; M master | Bảng `Foods`, `FoodLibrarySeeds` | ADR-001, 004, 006 |
| 3 | C `Coaching.Domain/Foods/**` + tests | Aggregate, số liệu, nhóm, đơn vị | BR-001–007, 012, 013; ADR-001, 003, 004 |
| 4 | C `Coaching.Infrastructure/Persistence/Configurations/FoodConfiguration.cs`, `Repositories/FoodRepository.cs`; M `AppDbContext`, DI | Persist | BR-002; ADR-001 |
| 5 | C `Coaching.Application/Foods/**`, `Coaching.Api/Controllers/Admin/FoodsController.cs` | Use case + API | BR-002, 008–011, 014; ADR-005 |
| 6 | C `Seeding/FoodLibrarySeeder.cs`, `Seeding/foods.seed.json`; M `DatabaseInitializer`, `appsettings.json`, test hosts | Nạp 95 thực phẩm | NFR-003; ADR-006 |
| 7 | C `frontend/projects/admin/src/app/foods/**`; M `app.routes.ts`, `admin-shell.component.ts` | 2 màn + rail | ADR-003 (FE) |
| 8 | C `frontend/e2e/steps/food-library.steps.ts`; M `CLAUDE.md` (route) | `@web` | — |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8.

---

## 6. Test Strategy
### Acceptance / E2E
Scenario `@BR-f04-thu-vien-thuc-pham-*`: `@api` Reqnroll; 2 `@web` CucumberJS + Playwright; 2 `@manual` chờ F05.
### Unit / Integration
| Kiểm | Ở đâu |
|---|---|
| Ví dụ LOẠI: tên đúng 100 ký tự, nhóm/đơn vị ngoài danh sách, số liệu "abc" | Domain test + integration 400 |
| Coach khác cùng tên (BR-f04-thu-vien-thuc-pham-002) và NFR-f04-thu-vien-thuc-pham-002 | Integration: coach B tạo được "Ức gà"; coach khác 404; học viên 403 |
| BR-f04-thu-vien-thuc-pham-009 đang dùng | Integration với `IFoodUsage` giả trả `true` → 409 |
| Đua tạo trùng | Integration: 2 request song song → 1 tạo, 1 409 |
| Check constraint dinh dưỡng | Integration schema (cột, index, constraint) |
| NFR-f04-thu-vien-thuc-pham-003 | Integration host Production: thư viện trống được nạp 95 món (spoon → Spoon, 3 món không macro); khởi động lại không nhân đôi; coach đã có món thì không nạp; xoá hết không nạp lại |
| `LibraryNameKey` (prefactor) | Test F03 hiện có phải xanh nguyên |
### Automated verification
```bash
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
cd frontend && npm run test:ci && npx ng build admin && npm run e2e
```
### Manual verification
So 2 màn với khung `AdThuVien`/`AdTaoHoSo` ở 390/1280 px; đo p95 danh sách/tìm/lọc với 500 thực phẩm (NFR-f04-thu-vien-thuc-pham-001).

---

## 7. Risks & Mitigations
| Risk | Khả năng | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Bảng 7 cột chật ở 390 px | Trung bình | Thấp | Bảng cuộn ngang trong khung (như bảng F03 `min-width`), cột tên dính trái |
| F05 quên nối `IFoodUsage` / bản chụp số liệu | Thấp | Cao | Dependencies trong spec + ghi chú follow-up F03/F04 |

---

## 8. Cross-Cutting Concerns
### Security
AdminOnly; mọi truy vấn lọc `CoachId` từ `CurrentCoach`.
### Performance
Danh sách 1 truy vấn theo `(CoachId, IsHidden)` + LIKE `SearchKey`, trả đủ số liệu; đủ cho 500 thực phẩm.
### Monitoring & Observability
N/A — log mặc định.
### Backward Compatibility
Đổi tên `ExerciseNameKey` là nội bộ Domain, không đổi API/DB của F03.
### Migration & Rollout
Liquibase v0.6.0 khi merge `main`; 95 thực phẩm nạp lúc khởi động ở mọi môi trường (chỉ khi thư viện còn trống).

---

## 9. Open Questions
N/A — các câu hỏi nghiệp vụ đã chốt trong spec §6; kiểu màn hình và mục rail PO chọn 2026-11-30.

---

## Phụ lục — Chuyển dữ liệu `FOODS` sang seed
95 món giữ nguyên tên và số liệu (`c`→carb, `f`→fat, `p`→protein, `k`→kcal).
- Nhóm: Đạm→`Protein`, Tinh bột→`Carb`, Chất béo→`Fat`, Trái cây→`Fruit`, Rau→`Vegetable`, Khác→`Other`.
- Đơn vị: `gram`→`Gram`, `quả`→`Piece`, `scoop`→`Scoop`, `spoon`→`Spoon` (muỗng), `thìa`→`Teaspoon`.
- Món `gram` có `per = 100`; món đơn vị khác có `per = 1` — khớp cơ sở tính của BR-f04-thu-vien-thuc-pham-005.
- 3 món không có số liệu (Organic Lemon juice + 50ml, Bột quế, Muối hồng) → `kcal/carb/fat/protein = null`; "Muối hồng" (`gram`, `per = 1`) thành `Gram` không tính macro nên cơ sở 1 không ảnh hưởng.
