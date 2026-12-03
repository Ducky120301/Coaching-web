---
doc-id: 2026-12-03-f05c-nhan-ban-phase
status: draft
---

# Technical Design: F05c — Nhân bản phase

## Meta

| Field | Value |
|-------|-------|
| Author | Hoangduc1203BK (soạn cùng Claude) |
| Date | 2026-12-03 |
| Spec | `docs/agentic-workflow/specs/2026-12-03-f05c-nhan-ban-phase.md` |
| BDD | `@BR-f05c-nhan-ban-phase-*` trong `features/giao-an/soan/nhan-ban-phase.feature` |
| JIRA | N/A — local-only |

> PO đã chốt OQ-01…OQ-10 ngày 2026-12-03 (spec §6), tất cả theo đề xuất; OQ-10 gộp quy tắc 004 cũ vào NFR-f05c-nhan-ban-phase-003. Design ghi OQ ở chỗ phụ thuộc.

---

## 1. Tổng quan

### Vấn đề
Sau F05a + F05b, aggregate `Phase` đã chứa đủ nội dung một giáo án (thông tin, buổi → bài, thực đơn → món, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in). F05c thêm hai thao tác: **tìm** phase nguồn trong mọi học viên của coach và **nhân bản** phase đó thành một phase Nháp mới (Id mới ở mọi dòng) cho một học viên đích, chỉ nhập ngày bắt đầu.

### Goals
- `Phase.CloneTo(...)` chép sâu toàn bộ nội dung đã lưu của phase nguồn, độc lập hai chiều (BR-f05c-nhan-ban-phase-009…028).
- `GET /api/admin/phases?q=` tìm phase nguồn theo tên phase / tên học viên, không phân biệt hoa thường và dấu (BR-f05c-nhan-ban-phase-001…003).
- `POST /api/admin/students/{studentId}/phases/clone` với cùng kiểm tra học viên, trạng thái coaching và chồng ngày như tạo phase của F05a (BR-f05c-nhan-ban-phase-005…013).
- Lối vào "Nhân bản phase cũ" trên màn Giáo án của học viên đích (OQ-09).

### Non-Goals
Theo spec §5 (nhân bản nhiều học viên một lần, thư viện template, chọn phiên bản giáo án — F06, nhân bản một phần, ghi nguồn gốc/audit, nhân bản giữa các coach).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `Coaching.Domain/Plans/Phase.cs`: `CreateDraft(programId, coachId, studentId, PhaseInfo)` (Nháp, check-in mặc định), `UpdateInfo` kiểm tên/ngày/số tuần/số buổi. Các dòng con có factory `internal`: `PhaseSession.New`, `Meal.New`, `OriginalMeal.CopyOf(Meal)`, `OriginalMealItem.CopyOf(MealItem)`, `PhaseSupplement.Create`; bản chụp món/món gốc lưu bằng thuộc tính private (`MealItem.cs:18-30`, `OriginalMealItem.cs:17-31`). Lineage `Meal.OriginalMealId` / `MealItem.OriginalItemId` là cột không FK (ADR-f05b-thuc-don-chi-tieu-008).
- `CreatePhaseHandler` (`Coaching.Application/Plans/Commands/CreatePhase.cs`): coach → học viên của coach (404 `student.not_found`) → Ended (409 `phase.student_ended`) → chương trình (tạo ngầm nếu chưa có) → `Phase.CreateDraft` → `PhaseOverlap.FindAsync` (409 `phase.overlaps`) → `SaveChanges`.
- `PhaseRepository.GetAsync` nạp đủ cây bằng `AsSplitQuery()` (5 truy vấn, ADR-f05b-thuc-don-chi-tieu-013), lọc `CoachId`. `ListByStudentAsync` chỉ đọc dòng `Phases`.
- `SavePhaseHandler` (`SavePhase.cs:166-176`) map `ReferenceConstraintException` theo `ConstraintName` → `plan.food_unavailable` / `plan.exercise_unavailable`.
- Tìm không dấu: `SearchText.Normalize` (`Coaching.Domain/Students/SearchText.cs`, ADR-f02-ho-so-hoc-vien-003 — collation `*_CI_AI` không coi "đ" = "d"). `Student.SearchKey` = chuẩn hoá của "họ tên + email"; `IStudentRepository.ListAsync(coachId, "")` trả `StudentSummary` (Id, FullName, CoachingStatus…).
- Đang dùng: `PhaseExerciseUsage` / `PhaseFoodUsage` = EXISTS trên mọi dòng `SessionExercises` / `PhaseMealItems` / `PhaseOriginalMealItems` (mọi phase, mọi trạng thái), cộng FK NO ACTION.
- FE: `frontend/projects/admin/src/app/plans/phase-list.component.ts` (màn Giáo án `/hoc-vien/:id/giao-an`: nút "Tạo phase mới" mở card form, danh sách phase với `dbx-status-badge`), `plans.api.ts`, `plan.models.ts` (`PHASE_STATUS_LABEL/TONE`, `formatDateRange`, `todayIso`).

### Kiến trúc tổng quan
N/A — gói trong API + web admin hiện có; không thêm integration ngoài, không đổi hợp đồng đang có người dùng.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f05c-nhan-ban-phase-001` — Nhân bản là method nghiệp vụ trên aggregate nguồn: `Phase.CloneTo(Guid programId, Guid coachId, Guid studentId, DateOnly? startDate) : Phase`. Nó dựng phase mới qua cùng đường `CreateDraft` + `UpdateInfo` với `PhaseInfo(Name, startDate, Weeks, SessionsPerWeek, Goal, ScheduleNote)` của nguồn (BR-f05c-nhan-ban-phase-009, 010, 011, 014, 015 — thiếu ngày → `phase.start_required`), rồi chép mỗi phần bằng factory `internal static CopyOf(...)` của từng entity con: `PhaseSession.CopyOf` (tên, kiểu, nhóm cơ, thời lượng, ghi chú, thứ, Position) → `SessionExercise.CopyOf` (ExerciseId, `ExerciseSnapshot`, `PlanDose`, ghi chú, Position); `Meal.CopyOf` → `MealItem.CopyOf` (FoodId, bản chụp, `FoodQuantity`, Position); `OriginalMeal.CopyOf(OriginalMeal)` → `OriginalMealItem.CopyOf(OriginalMealItem)`; `PhaseSupplement.CopyOf`; `Targets` và `CheckInMetrics` gán thẳng (value object, kể cả tập rỗng — BR-f05c-nhan-ban-phase-025). Mọi dòng nhận Id mới `Guid.CreateVersion7()`; `Status = Draft`, `Version` rỗng.
  - **Lý do:** Bất biến "bản sao trọn vẹn, đúng bản chụp, không lấy lại từ thư viện" (BR-f05c-nhan-ban-phase-016…025) nằm trong Domain, test được không cần DB; chép không đi qua `ReplaceSessions/ReplaceMenu` nên bài/thực phẩm đang ẩn vẫn được giữ (BR-f05c-nhan-ban-phase-019, 021, OQ-06).
  - **Trade-off:** Thêm trường mới vào entity con phải nhớ thêm vào `CopyOf`; khoá bằng Domain test so sánh từng trường public của nguồn và bản sao (Id khác, nội dung bằng).
- `ADR-f05c-nhan-ban-phase-002` — Thực đơn gốc được chép **trước**, sinh bảng ánh xạ Id cũ → Id mới cho bữa gốc và món gốc; `Meal.CopyOf`/`MealItem.CopyOf` nhận hàm ánh xạ để gán `OriginalMealId`/`OriginalItemId` mới (Id không có trong bảng → null). Cờ khác gốc không lưu nên tự tính lại đúng trên bản sao qua `MenuComparison` hiện có.
  - **Lý do:** BR-f05c-nhan-ban-phase-022, 023 (OQ-07): bản sao phải đánh dấu đúng món/bữa như nguồn và "về thực đơn gốc" hoạt động, mà lineage cũ trỏ vào dòng của phase nguồn sẽ bị `LinkToOriginal` coi là lạ ở lần lưu đầu.
  - **Trade-off:** Lineage hỏng sẵn ở nguồn (trỏ Id không còn) thành null ở bản sao — đúng cách `LinkToOriginal` đã xử lý khi lưu.
- `ADR-f05c-nhan-ban-phase-003` — Nhân bản là `POST /api/admin/students/{studentId}/phases/clone` (body `{ sourcePhaseId, startDate }`, trả `201 PhaseDetailDto` + Location `GET /api/admin/phases/{id}`), handler `ClonePhaseHandler` theo đúng thứ tự của `CreatePhaseHandler`: coach → học viên đích của coach (404 `student.not_found`, BR-f05c-nhan-ban-phase-005) → phase nguồn của coach qua `IPhaseRepository.GetAsync` (404 `phase.not_found`, NFR-f05c-nhan-ban-phase-003) → học viên đích Ended (409 `phase.student_ended`, BR-f05c-nhan-ban-phase-006) → chương trình đích (tạo ngầm nếu chưa có — BR-f05c-nhan-ban-phase-009) → `source.CloneTo` → `PhaseOverlap.FindAsync` (409 `phase.overlaps`, BR-f05c-nhan-ban-phase-012, 013, OQ-05) → `SaveChanges`.
  - **Lý do:** Học viên đích là tập hợp nhận phase mới nên route nằm cạnh `POST …/phases` và dùng lại nguyên khối kiểm tra học viên/chương trình/chồng ngày; một request = một học viên đích (BR-f05c-nhan-ban-phase-007, 008).
  - **Trade-off:** Hai handler tạo phase lặp vài dòng đầu (coach, học viên, chương trình); chấp nhận thay vì trừu tượng hoá sớm cho 2 nơi dùng.
- `ADR-f05c-nhan-ban-phase-004` — Tìm phase nguồn là `GET /api/admin/phases?q=` (`SearchPhasesHandler`): 2 truy vấn chỉ-đọc — `IPhaseRepository.ListByCoachAsync(coachId)` (chỉ cột dòng `Phases`, không nạp con, `AsNoTracking`) và `IStudentRepository.ListAsync(coachId, "")` hiện có — rồi ghép theo `StudentId` và lọc **trong bộ nhớ**: `SearchText.Normalize(q)` rỗng → mọi phase; khác rỗng → giữ phase có `SearchText.Normalize(phase.Name)` hoặc `SearchText.Normalize(student.FullName)` chứa từ khoá (BR-f05c-nhan-ban-phase-001…003, OQ-03). Không lọc trạng thái phase hay trạng thái coaching.
  - **Lý do:** `Student.SearchKey` gồm cả email nên LIKE trên nó khớp sai ngoài tên (trái BR-f05c-nhan-ban-phase-003), còn collation `Vietnamese_CI_AI`/`Latin1_General_CI_AI` không gộp "đ" với "d" (ADR-f02-ho-so-hoc-vien-003); dữ liệu mỗi coach bị chặn ở mức NFR-f05c-nhan-ban-phase-002 (≈ 2.000 phase + 200 học viên) nên lọc trong bộ nhớ vẫn < 500 ms mà không cần schema mới.
  - **Trade-off:** Chi phí tăng tuyến tính theo số phase của coach; khi vượt mức NFR (nhiều coach/nhiều năm) thì thêm cột `Phases.SearchKey` + `Students.NameKey` và đẩy lọc xuống SQL như F02–F04 — không đổi hợp đồng API.
- `ADR-f05c-nhan-ban-phase-005` — Kết quả tìm là danh sách phẳng `PhaseSearchItemDto(PhaseId, PhaseName, Status, StartDate, EndDate, Weeks, StudentId, StudentName)`, sắp theo `StartDate` giảm dần, rồi tên học viên, tên phase, `PhaseId`; không phân trang.
  - **Lý do:** Phase gần nhất thường là phase coach muốn dùng lại; từ khoá trống phải liệt kê mọi phase (OQ-03) nên phân trang không giảm được gì đáng kể ở mức ≈ 2.000 dòng (~300 KB JSON).
  - **Trade-off:** Payload trọn danh sách ở lần mở đầu tiên; web chỉ hiện 50 dòng đầu + câu "Gõ từ khoá để thu hẹp kết quả" khi nhiều hơn (UI bên dưới), không cần API phân trang.
- `ADR-f05c-nhan-ban-phase-006` — Đọc nguồn "đã lưu gần nhất" và ghi trọn vẹn: handler đọc nguồn bằng `GetAsync` (split query), rồi đọc lại `Version` của dòng nguồn (`IPhaseRepository.GetVersionAsync(id, coachId)`); khác `Version` đã nạp → nạp lại một lần, vẫn khác → 409 `phase.version_conflict`. Phase mới + chương trình (nếu mới) + mọi dòng con được thêm vào cùng `DbContext` và ghi bằng **một** `SaveChangesAsync` (một transaction). FK 547 lúc ghi (bài/thực phẩm vừa bị xoá cùng lúc phase nguồn bị xoá) → map như `SavePhaseHandler` (`plan.food_unavailable` / `plan.exercise_unavailable`), tách thành helper dùng chung `PhaseWriteErrors.FromReferenceConstraint`.
  - **Lý do:** Mỗi lần lưu nguồn luôn tăng rowversion (`GetForUpdateAsync` ép ghi dòng `Phases`), nên version không đổi trước/sau 5 truy vấn tách = không có lần lưu nào chen giữa → bản chụp nhất quán (BR-f05c-nhan-ban-phase-026, OQ-08); một `SaveChanges` cho NFR-f05c-nhan-ban-phase-004.
  - **Trade-off:** Thêm 1 truy vấn nhỏ (và hiếm khi 5 truy vấn nạp lại); chấp nhận thay vì đặt `SNAPSHOT` isolation cần bật tuỳ chọn ở database.
- `ADR-f05c-nhan-ban-phase-007` — Không đổi gì ở quy tắc "đang dùng": bản sao giữ `ExerciseId`/`FoodId` gốc ở `SessionExercises`, `PhaseMealItems`, `PhaseOriginalMealItems`, nên `PhaseExerciseUsage`/`PhaseFoodUsage` (EXISTS mọi phase) và FK NO ACTION tự chặn xoá (BR-f05c-nhan-ban-phase-029, 030).
  - **Lý do:** Đã kiểm `PhaseRepository.UsesExerciseAsync`/`UsesFoodAsync` không lọc trạng thái hay phase; chỉ cần test hồi quy với bản sao.
  - **Trade-off:** Không có.
- `ADR-f05c-nhan-ban-phase-008` — Không có changeset Liquibase (không có `v0.9.0`).
  - **Lý do:** Bản sao chỉ thêm dòng vào bảng sẵn có; tìm kiếm lọc trong bộ nhớ (ADR-004); không lưu nguồn gốc bản sao (spec §5).
  - **Trade-off:** Muốn đẩy tìm kiếm xuống SQL sau này thì mới thêm cột khoá tìm kiếm + backfill.
- `ADR-f05c-nhan-ban-phase-009` — UI nhân bản là component con `phase-clone.component.ts` (*suy ra*, OQ-09) mở ngay trên màn Giáo án của học viên đích như card "Phase mới"; tìm gọi API với debounce 300 ms, chọn một kết quả, nhập ngày, bấm "Nhân bản" → điều hướng `/hoc-vien/:id/giao-an/:newId`.
  - **Lý do:** Prototype không có màn nhân bản; đặt cùng chỗ và cùng kiểu với "Tạo phase mới" để không thêm route, và học viên đích đã rõ từ màn đang xem (BR-f05c-nhan-ban-phase-007).
  - **Trade-off:** Không mở được nhân bản từ hồ sơ học viên nguồn ("dùng phase này cho học viên khác"); ngoài OQ-09 đã chốt.

### Component Design
- **Domain** `Coaching.Domain/Plans/`: sửa `Phase.cs` (+ `CloneTo`, ADR-001/002), `PhaseSession.cs` (+ `CopyOf`), `SessionExercise` (+ `CopyOf`, cùng file `PhaseSession.cs`), `Meal.cs`, `MealItem.cs` (+ `CopyOf(source, Func<Guid, Guid?> remap)`), `OriginalMeal.cs`, `OriginalMealItem.cs` (+ `CopyOf` từ bản gốc), `PhaseSupplement.cs` (+ `CopyOf`); `IPhaseRepository` + `ListByCoachAsync(coachId)`, `GetVersionAsync(id, coachId)`.
- **Application** `Coaching.Application/Plans/`: mới `Commands/ClonePhase.cs` (`ClonePhaseCommand(Guid? SourcePhaseId, DateOnly? StartDate)` + `ClonePhaseHandler`, ADR-003/006), `Queries/SearchPhases.cs` (`SearchPhasesHandler`, ADR-004/005), `PhaseWriteErrors.cs` (map FK 547 dùng chung, ADR-006); sửa `PhaseDtos.cs` (+ `PhaseSearchItemDto`), `Commands/SavePhase.cs` (dùng `PhaseWriteErrors`), `DependencyInjection.cs` (đăng ký 2 handler).
- **Infrastructure**: sửa `Repositories/PhaseRepository.cs` (`ListByCoachAsync`: `AsNoTracking`, lọc `CoachId`; `GetVersionAsync`: `Select(p => p.Version)`). Không thêm configuration — mọi bảng/cột đã có.
- **Api**: sửa `Controllers/Admin/PhasesController.cs` — `GET ~/api/admin/phases` (`[FromQuery] string? q`) và `POST ~/api/admin/students/{studentId:guid}/phases/clone`; AdminOnly như controller hiện có (NFR-f05c-nhan-ban-phase-003).
- **Web admin** `frontend/projects/admin/src/app/plans/`: mới `phase-clone.component.ts` (+ spec); sửa `phase-list.component.ts` (nút + nhúng panel), `plans.api.ts` (`searchPhases`, `clonePhase`), `plan.models.ts` (`PhaseSearchItem`, `ClonePhaseBody`).

### API Contracts
| Method + route | Body / query | Thành công | Lỗi |
|---|---|---|---|
| `GET /api/admin/phases?q=` | `q` tuỳ chọn; trống/thiếu = mọi phase của coach | `200 PhaseSearchItemDto[]` (sắp theo ADR-005) | 401/403 (học viên) |
| `POST /api/admin/students/{studentId}/phases/clone` | `{ sourcePhaseId, startDate: "yyyy-MM-dd" }` | `201 PhaseDetailDto` (phase Nháp mới, shape như GET phase của F05b), Location `/api/admin/phases/{id}` | bảng dưới |
| `GET/PUT/DELETE /api/admin/phases/{id}` | không đổi | — | — |

```
// PhaseSearchItemDto
{ phaseId, phaseName, status: "Draft"|"Scheduled"|"Running"|"Ended",   // = PhaseStatus hiện có; F06 thêm Paused
  startDate, endDate, weeks, studentId, studentName }

// ClonePhase body
{ sourcePhaseId: string | null, startDate: string | null }
```

Lỗi của `POST …/phases/clone` (thứ tự kiểm theo ADR-003; câu chữ server trả, web hiện ở dòng lỗi của panel như form "Phase mới"):

| HTTP | Mã | Câu chữ | BR / NFR |
|---|---|---|---|
| 404 | `student.not_found` | "Không tìm thấy hồ sơ học viên." (học viên đích không có hoặc của coach khác) | 005, NFR-003 |
| 404 | `phase.not_found` | "Không tìm thấy phase." (nguồn null, không có, hoặc của coach khác) | NFR-003 |
| 409 | `phase.student_ended` | "Học viên đã kết thúc coaching." | 006 |
| 400 | `phase.start_required` | "Chọn ngày bắt đầu phase." | 010 (OQ-04: ngày quá khứ vẫn được) |
| 409 | `phase.overlaps` | "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})." | 012, 013 (OQ-05) |
| 409 | `phase.version_conflict` | "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." (nguồn đổi trong lúc đọc, 2 lần liền) | 026 (OQ-08) |
| 400 | `plan.exercise_unavailable` / `plan.food_unavailable` | như F05a/F05b (FK 547 khi bài/thực phẩm bị xoá đúng lúc ghi) | NFR-004 |

Mọi mã đều đã có (`PhaseErrors`, `StudentErrors`); F05c không thêm mã mới. **Lý do:** cùng mã với tạo/lưu phase nên web dùng lại `problemTitle` và câu chữ đã duyệt.

### Data Model / Database Changes
N/A — không có changeset (ADR-008). Bản sao ghi vào `Programs`, `Phases`, `PhaseSessions`, `SessionExercises`, `PhaseMeals`, `PhaseMealItems`, `PhaseOriginalMeals`, `PhaseOriginalMealItems`, `PhaseSupplements` sẵn có; FK NO ACTION tới `Exercises`/`Foods` giữ nguyên.

### Data Flow
```mermaid
sequenceDiagram
  participant W as phase-clone (web)
  participant C as PhasesController
  participant H as ClonePhaseHandler
  participant R as PhaseRepository
  participant D as SQL Server
  W->>C: GET /api/admin/phases?q=nguyen
  C->>R: ListByCoachAsync + StudentRepository.ListAsync
  R->>D: 2 SELECT (dòng Phases, Students của coach)
  C-->>W: PhaseSearchItemDto[] (lọc SearchText trong bộ nhớ)
  W->>C: POST /students/{id}/phases/clone {sourcePhaseId, startDate}
  C->>H: HandleAsync
  H->>R: students.GetAsync → phases.GetAsync(source) (5 split query) → GetVersionAsync
  H->>H: kiểm Ended → chương trình đích → source.CloneTo(...) → PhaseOverlap
  H->>D: SaveChanges (1 transaction: Program? + Phase + mọi dòng con)
  C-->>W: 201 PhaseDetailDto
  W->>W: navigate /hoc-vien/:id/giao-an/:newId
```
- Phase nguồn bị xoá giữa lúc đọc và kiểm version (`GetVersionAsync` trả null) → 404 `phase.not_found`.
- Nguồn đã nạp được theo dõi (tracked) nhưng không đổi nên `SaveChanges` không ghi dòng nào của nguồn.

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html` — **không có** màn nhân bản (chỉ có mục rail "Giáo án và template" ở `AdSoanGiaoAn`). Toàn bộ phần dưới là *suy ra* (OQ-09, PO chốt 2026-12-03), dựng từ pattern và token đang dùng ở `phase-list.component.ts` (card "Phase mới", danh sách phase) và CLAUDE.md; 880 px; kiểm 390/1280 px.
- **Lối vào** (màn Giáo án `/hoc-vien/:id/giao-an`): nút "Nhân bản phase cũ" kiểu `.secondary` (44px, radius 999, viền `--field`, 15px/600) đứng sau "Tạo phase mới" trong `.head`; ẩn khi học viên đích đã kết thúc coaching (`readOnly`, cùng điều kiện với "Tạo phase mới" — BR-f05c-nhan-ban-phase-006) và khi đang mở một trong hai panel. Bấm → đóng card "Phase mới" nếu đang mở, mở panel nhân bản.
- **Panel `phase-clone`** — card như "Phase mới" (nền `--surface`, viền `--line`, radius 12, padding 20, gap 16), `aria-labelledby` H2 "Nhân bản phase cũ" (Barlow 800, 28px); câu dẫn 14px `--ink2`: "Chọn một phase đã soạn của bất kỳ học viên nào. Bản nhân bản là phase nháp mới của {tên học viên đích}, giữ đủ buổi tập, thực đơn và chỉ tiêu."
  1. **Tìm**: label "Tìm theo tên phase hoặc tên học viên" (14px/600) + `input type=search` `.ctl` (44px, radius 12), placeholder "Vd: PPL, Nguyễn Văn An". Mở panel thì gọi ngay với `q` trống (OQ-03); gõ → debounce 300 ms, bỏ phản hồi cũ (`switchMap`).
  2. **Kết quả**: `<ul role="listbox" aria-label="Phase nguồn">`, mỗi dòng là `<li role="option" [attr.aria-selected]>` dạng `.phase` thu gọn (radius 12, viền `--line`, padding 12px 14px, gap 12, hover nền `--rowHover`, chọn: viền `--primary` + nền `--soft`): tên phase 15px/600; dòng phụ 13px `--muted` "{tên học viên} · {dd/MM–dd/MM} · {n} tuần" (`formatDateRange`, số Barlow tabular); `dbx-status-badge [dense]` theo `PHASE_STATUS_LABEL/TONE` hiện có. Danh sách cuộn trong khung `max-height: 360px`. Hiện tối đa 50 dòng đầu; nhiều hơn thì dòng 13px `--muted` "Có {n} phase. Gõ từ khoá để thu hẹp kết quả." (ADR-005). Trống: "Không tìm thấy phase nào." (14px `--muted`). Lỗi tải: `.msg` "Không tải được danh sách phase." + nút "Tải lại".
  3. **Ngày bắt đầu**: label "Ngày bắt đầu" + `input type=date` `.ctl`, mặc định trống (BR-f05c-nhan-ban-phase-010: coach nhập; ngày quá khứ được — OQ-04). Dưới ô, khi đã chọn nguồn và có ngày: chữ 13px `--muted` "Phase nháp mới: {dd/MM–dd/MM} · {n} tuần" (dùng `phaseEndDate` hiện có trong `plan.models.ts`, cùng công thức `PhaseCalendar.EndDate`).
  4. **Hành động** `.actions`: "Nhân bản" `.primary` (tắt khi chưa chọn nguồn hoặc đang gửi) + "Huỷ" `.secondary`. Lỗi server (`phase.start_required`, `phase.overlaps`, `phase.student_ended`, …) hiện nguyên văn bằng `problemTitle` ở `.msg role=alert` trên hàng nút; thành công → `router.navigate(['/hoc-vien', id, 'giao-an', created.id])` (mở trình soạn phase nháp vừa tạo — OQ-09).
- < 880px: panel full width, các bước xếp dọc như trên; dòng kết quả `flex-wrap` để badge xuống dòng. Không có trạng thái "có thay đổi chưa lưu" (panel không giữ dữ liệu cần bảo vệ).

---

## 4. Các phương án đã cân nhắc
- **Phương án đề xuất** — `Phase.CloneTo` chép sâu ở Domain + `POST …/students/{id}/phases/clone` + tìm trong bộ nhớ trên 2 truy vấn chỉ-đọc — vì sao thắng: dùng lại nguyên kiểm tra học viên/chương trình/chồng ngày của F05a, không đổi schema, bất biến bản chụp test được ở Domain.
- **Đã loại — sao chép bằng SQL `INSERT … SELECT` (stored procedure/raw SQL)** — loại vì: logic nghiệp vụ (lineage, Id mới, trạng thái Nháp) rời khỏi Domain, phải viết lại ánh xạ Id gốc bằng SQL; NFR-001 đã đạt với EF (≈ 370 dòng, insert theo batch).
- **Đã loại — gửi trọn nội dung nguồn qua `CreatePhase` + `SavePhase` từ web** — loại vì: `ReplaceSessions`/`ReplaceMenu` chụp lại từ thư viện cho dòng mới nên bài/thực phẩm đang ẩn bị từ chối (trái BR-f05c-nhan-ban-phase-019, 021) và hai request không nguyên tử (NFR-004).
- **Đã loại — tìm bằng `COLLATE Vietnamese_CI_AI` hoặc LIKE trên `Students.SearchKey`** — loại vì: collation không gộp "đ"/"d" (ADR-f02-ho-so-hoc-vien-003), còn `SearchKey` chứa email nên khớp ngoài tên học viên (BR-f05c-nhan-ban-phase-003).
- **Đã loại — thêm cột `Phases.SearchKey` + `Students.NameKey` ngay bây giờ** — loại vì: cần changeset + backfill + giữ đồng bộ khi đổi tên học viên, trong khi mức NFR-002 đã đạt bằng lọc trong bộ nhớ; để dành khi dữ liệu vượt mức (ADR-004).

---

## 5. Implementation Map
| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | M `Coaching.Domain/Plans/{PhaseSession,Meal,MealItem,OriginalMeal,OriginalMealItem,PhaseSupplement}.cs` + tests | Factory `CopyOf` từng dòng con (Id mới, giữ bản chụp/liều/lượng/thứ tự, remap lineage) | BR-016–024; ADR-001, 002 |
| 2 | M `Coaching.Domain/Plans/Phase.cs` + `PhaseCloneTests.cs` | `CloneTo`: Nháp, ngày mới, tên/số tuần/số buổi/mục tiêu/ghi chú, chỉ tiêu, check-in, gọi `CopyOf`; độc lập hai chiều | BR-009–011, 014–028; ADR-001, 002 |
| 3 | M `IPhaseRepository.cs`, `Infrastructure/Persistence/Repositories/PhaseRepository.cs` | `ListByCoachAsync`, `GetVersionAsync` | ADR-004, 006; NFR-002 |
| 4 | C `Coaching.Application/Plans/PhaseWriteErrors.cs`; M `Commands/SavePhase.cs` | Map FK 547 dùng chung (refactor không đổi hành vi) | ADR-006 |
| 5 | C `Coaching.Application/Plans/Commands/ClonePhase.cs`; M `DependencyInjection.cs` | Handler nhân bản: học viên, nguồn, Ended, chương trình, version, overlap, save | BR-005–013, 026; ADR-003, 006; NFR-001, 003, 004 |
| 6 | C `Coaching.Application/Plans/Queries/SearchPhases.cs`; M `PhaseDtos.cs`, `DependencyInjection.cs` | Tìm + sắp + DTO | BR-001–003; ADR-004, 005; NFR-002 |
| 7 | M `Coaching.Api/Controllers/Admin/PhasesController.cs` | 2 endpoint | ADR-003, 004; NFR-003 |
| 8 | C `backend/tests/Coaching.Api.IntegrationTests/Plans/{PhaseCloneApiTests,PhaseSearchApiTests}.cs` | Phân quyền, nguyên tử, đua, hồi quy đang dùng | NFR-001…004; BR-029, 030 |
| 9 | M `frontend/projects/admin/src/app/plans/{plan.models,plans.api}.ts` + spec | Model + 2 lời gọi API | ADR-003, 004 |
| 10 | C `plans/phase-clone.component.ts` + spec; M `phase-list.component.ts` (+ spec) | Panel nhân bản, nút lối vào | BR-001–010 (UI); ADR-009 |
| 11 | C `backend/tests/Coaching.Acceptance/Steps/{PhaseCloneSteps,PhaseSearchSteps}.cs`; C `frontend/e2e/steps/phase-clone.steps.ts` | Acceptance `@api` / `@web` | mọi BR |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10 → 11.

---

## 6. Test Strategy
### Acceptance / E2E
Scenario `@BR-f05c-nhan-ban-phase-*` trong `features/giao-an/soan/nhan-ban-phase.feature` (48 scenario): `@api` Reqnroll (`GET /phases?q=`, `POST …/phases/clone`, `GET/PUT/DELETE` phase, `DELETE` bài/thực phẩm); 2 `@web` CucumberJS + Playwright (BR-003 tìm "nguyen" không dấu, BR-005 luồng nhân bản trên màn Giáo án tới trình soạn phase mới); 5 `@manual` (BR-001/009 phase đã kết thúc, BR-012 phase đã lên lịch — chờ F06; BR-026 thay đổi chưa lưu ở nơi khác).
### Unit / Integration
| Kiểm | Ở đâu |
|---|---|
| `CloneTo`: Id mới ở mọi dòng; Nháp dù nguồn mọi trạng thái; ngày mới, thiếu ngày → `phase.start_required`, ngày quá khứ được; tên/số tuần/số buổi/mục tiêu (kể cả null)/ghi chú giữ nguyên (BR-009–011, 014, 015) | Domain `PhaseCloneTests` |
| Buổi + thứ + bài (bài lặp hai lần), bản chụp bài/thực phẩm khác thư viện hiện tại, thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, check-in rỗng (BR-016–025) — so từng trường nguồn ↔ bản sao | Domain `PhaseCloneTests` |
| Lineage remap: bản sao có `OriginalMealId/OriginalItemId` trỏ dòng gốc **của bản sao**; `MenuComparison` trên bản sao cho cùng cờ như nguồn (ví dụ cá trắng + "Bữa sáng" bỏ hạnh nhân); lineage hỏng ở nguồn → null (BR-022, 023) | Domain test |
| Độc lập: sửa/thay buổi, thực đơn của bản sao không đổi đối tượng nguồn và ngược lại (BR-027, 028) | Domain test + integration (PUT bản sao rồi GET nguồn) |
| Tìm: hoa/thường, không dấu, "đ" → "d", khớp tên học viên không khớp email, tên buổi không khớp, `q` trống = tất cả, thứ tự ADR-005 (BR-001–003) | Application test `SearchPhasesHandler` (fake repo) + integration |
| Phân quyền (NFR-003, OQ-10): học viên gọi 2 endpoint → 403; phase nguồn của coach khác → 404 `phase.not_found`; học viên đích của coach khác → 404 `student.not_found`; tìm không trả phase của coach khác | Integration (dựng coach thứ hai bằng dữ liệu test) |
| Nguyên tử (NFR-004): ép lỗi khi `SaveChanges` (FK 547 giả lập bằng xoá bài trong transaction song song) → không còn dòng `Phases`/`Programs` mới; overlap 409 không tạo gì | Integration |
| Version (BR-026, ADR-006): repo giả trả `Version` khác lần đầu → nạp lại; khác 2 lần → 409 `phase.version_conflict`; `GetVersionAsync` null → 404 | Application test `ClonePhaseHandler` |
| Đang dùng (BR-029, 030): xoá nguồn rồi DELETE bài/thực phẩm còn trong bản sao (thực đơn hoặc chỉ trong gốc) → 409; xoá cả hai phase → 204 | Integration hồi quy |
| NFR-001 / NFR-002 | Manual: nguồn 52 tuần × 7 buổi × 12 bài + 8 × 15 món + gốc cùng cỡ + 20 thực phẩm bổ sung, đo p95 POST clone; 200 học viên × 10 phase, đo p95 `GET /phases?q=` trống và có từ khoá |
| UI: debounce, chọn dòng, nút tắt khi chưa chọn, hiện lỗi server, điều hướng sau 201, ẩn nút khi học viên Ended | `phase-clone.component.spec.ts`, `phase-list.component.spec.ts` |
### Automated verification
```bash
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
cd frontend && npm run test:ci && npx ng build admin && npm run e2e
```
### Manual verification
So panel nhân bản với token/pattern màn Giáo án ở 390/1280 px (không có prototype để so pixel); đo p95 NFR-001/002; 5 scenario `@manual` (3 scenario cần F06 chạy lại khi F06 xong).

---

## 7. Risks & Mitigations
| Risk | Khả năng | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Thêm trường vào phase/dòng con sau này mà quên chép | Trung bình | Cao | Domain test so trọn từng trường public nguồn ↔ bản sao; ghi chú `// clone: CopyOf` ở mỗi entity con |
| Lineage bản sao trỏ dòng gốc của nguồn → mất cờ khác gốc ở lần lưu đầu | Thấp | Trung bình | Remap bắt buộc ở `CloneTo` (ADR-002) + test "lưu bản sao không đổi gì → cờ giữ nguyên" |
| Lọc trong bộ nhớ chậm khi số phase vượt mức NFR | Thấp (MVP 1 coach) | Thấp | Đo p95 ở mức NFR-002; lối nâng cấp `SearchKey` ở ADR-004 không đổi API |
| F06 thêm `PlanVersion`/`Paused` làm `CloneTo` chép sai phiên bản | Trung bình | Trung bình | Spec §5 chuyển cho F06; F06 phải cập nhật `CloneTo` + test |

---

## 8. Cross-Cutting Concerns
### Security
AdminOnly cho cả 2 endpoint; nguồn đọc qua `GetAsync(id, coachId)`, học viên đích qua `students.GetAsync(id, coachId)`, tìm lọc `CoachId` ở cả 2 truy vấn (NFR-f05c-nhan-ban-phase-003). Không có dữ liệu mới trong `/api/client`.
### Performance
Clone: 1 truy vấn học viên + 5 split query nguồn + 1 version + 1 overlap + 1 chương trình + 1 `SaveChanges` (≈ 370 INSERT theo batch của EF) — NFR-f05c-nhan-ban-phase-001. Tìm: 2 SELECT chỉ cột cần thiết theo index `CoachId` + lọc O(n) trong bộ nhớ — NFR-f05c-nhan-ban-phase-002.
### Monitoring & Observability
N/A — log mặc định.
### Backward Compatibility
Chỉ thêm endpoint; `PUT/GET/DELETE` phase và DTO hiện có không đổi. `SavePhaseHandler` chỉ đổi chỗ đặt hàm map FK (cùng mã lỗi).
### Migration & Rollout
N/A — không có changeset; deploy API + web admin như thường.

---

## 9. Open Questions
Không có câu hỏi kỹ thuật mở. Câu hỏi nghiệp vụ OQ-01…OQ-10 đã được PO chốt 2026-12-03 (spec §6); design không thêm OQ mới.
