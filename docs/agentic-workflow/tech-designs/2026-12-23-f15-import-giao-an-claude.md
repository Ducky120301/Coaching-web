---
doc-id: 2026-12-23-f15-import-giao-an-claude
status: ready
---

# Technical Design: F15 — Import giáo án từ file Claude

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (ủy quyền PO 23/12/2026) |
| Date | 2026-12-23 |
| Spec | `docs/agentic-workflow/specs/2026-12-23-f15-import-giao-an-claude.md` |
| BDD | `features/giao-an/soan/import-giao-an-claude.feature` (`@BR-f15-import-giao-an-claude-*`) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
File Claude không có schema chính thức, ghi tên/giá trị tự do ("A. Rack Pull", "4–6", "80-90 gram", "PULL 2"), còn phase của app chỉ nhận Id thư viện và các mức cố định. Cần một bước đọc + đối chiếu + để coach quyết từng chỗ, rồi tạo nhiều phase Nháp "tất cả hoặc không" mà mọi rule soạn phase (F05) vẫn áp.

### Goals
- Đọc file → bản xem trước (phase, ánh xạ thư viện, giá trị cần xác nhận) → coach quyết → tạo các phase Nháp trong 1 transaction.
- Server tự kiểm lại mọi thứ lúc tạo (BR-f15-import-giao-an-claude-029/030/031), không tin client.
- Tái dùng `Phase.CreateDraft` + `PhaseContentWriter` để không viết lại rule soạn phase.

### Non-Goals
- Lưu bản import dở dang trên server; alias/so khớp gần đúng; tạo mục thư viện; import nhiều học viên.

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- Tạo phase: `CreatePhaseHandler` (`backend/src/Coaching.Application/Plans/Commands/CreatePhase.cs:30`) → `Phase.CreateDraft`; lưu nội dung: `SavePhaseHandler` → `PhaseContentWriter.ApplyAsync` (`backend/src/Coaching.Application/Plans/PhaseContentWriter.cs:17`) — chụp snapshot thư viện qua `PlanExerciseLibrary` / `PlanFoodLibrary`, chỉ mục đang hiện của coach.
- Transaction: `IUnitOfWork.ExecuteInTransactionAsync` (dùng ở `SavePhase.cs:97`).
- Upload file: `POST /api/admin/students/import` (`backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs:117-155`) — `RequestSizeLimit`, `DisableFormValueModelBinding`, đọc stream trong bộ nhớ.
- Khoá tên thư viện: `LibraryNameKey.For` (`backend/src/Coaching.Domain/Common/LibraryNameKey.cs`) — bỏ dấu, chữ thường, gom khoảng trắng.
- Mức liều: `PlanDose` (`backend/src/Coaching.Domain/Plans/PlanDose.cs`), lượng: `FoodQuantity`, kiểu buổi: `SessionTypes`, nhóm bổ sung: `SupplementGroup`, chỉ tiêu: `TargetRule`.
- Web: `/hoc-vien/:id/giao-an` = `frontend/projects/admin/src/app/plans/phase-list.component.ts` (nút "Tạo phase mới", "Nhân bản phase cũ"); thẻ import F02: `frontend/projects/admin/src/app/students/import-card.component.ts`.

### Kiến trúc tổng quan (high-level / system context)
N/A — gói trong 1 backend (Application + Api) và 1 web admin; không có service/integration ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f15-import-giao-an-claude-001`
  - **Quyết định**: Hai bước không trạng thái: `preview` và `create` đều nhận lại **file + bản quyết định** (`decisions` JSON); `create` đọc lại file, áp quyết định, tính lại mọi vấn đề rồi mới tạo. Server không lưu bản import tạm.
  - **Lý do**: Một nguồn logic đọc/đối chiếu cho cả hai bước; server tự biết còn vấn đề nào chưa quyết (BR-f15-import-giao-an-claude-029) và kiểm lại thư viện lúc tạo (BR-f15-import-giao-an-claude-030) mà không tin nội dung client dựng.
  - **Trade-off chấp nhận**: Gửi lại file (≤ 5 MB) ở mỗi lần xem trước/tạo; chấp nhận vì file mẫu ~200 KB và coach dùng không thường xuyên.

- `ADR-f15-import-giao-an-claude-002`
  - **Quyết định**: Tạo phase bằng `Phase.CreateDraft` + `PhaseContentWriter.ApplyAsync` (thân `SavePhaseCommand` dựng từ file đã quyết) cho từng phase được chọn, tất cả trong **một** `ExecuteInTransactionAsync`, một `SaveChanges`.
  - **Lý do**: Mọi rule F05 (độ dài, thứ trùng, snapshot, liều mặc định) tự áp; "tất cả hoặc không" có sẵn nhờ transaction.
  - **Trade-off chấp nhận**: Lỗi nội dung từ domain chỉ báo lỗi đầu tiên — bù bằng ADR-007 kiểm gom trước.

- `ADR-f15-import-giao-an-claude-003`
  - **Quyết định**: Đọc file như văn bản UTF-8, lấy nội dung thẻ `<script type="application/json" id="plan">` đầu tiên bằng tìm chuỗi (không dùng thư viện HTML, không chạy gì), parse bằng `System.Text.Json` vào record `ClaudePlanFile`; trường lạ bỏ qua.
  - **Lý do**: Đáp ứng NFR-f15-import-giao-an-claude-001 với bề mặt nhỏ nhất; không thêm dependency.
  - **Trade-off chấp nhận**: Đổi template Claude (đổi id/cấu trúc) thì từ chối với "Không phải file giáo án Claude" — đúng phạm vi spec.

- `ADR-f15-import-giao-an-claude-004`
  - **Quyết định**: Mỗi vấn đề cần coach quyết có `id` ổn định theo đường dẫn (vd. `p1.s2.e3.reps`, `p1.m0.i1.qty`, `p0.s4.type`, `p0.target.steps`, `p0.sup.3.group`, `p0.s1.e2.note`); `decisions.confirmations[]` = `{ id, value }`. Ánh xạ tên theo khoá: `decisions.exercises[] = { key, exerciseId | null }`, `decisions.foods[] = { key, foodId | null }` (null = bỏ dòng).
  - **Lý do**: Server khớp được quyết định với vấn đề tính lại, phát hiện thiếu (BR-f15-import-giao-an-claude-029); ánh xạ theo khoá tự áp mọi chỗ cùng tên (BR-f15-import-giao-an-claude-014).
  - **Trade-off chấp nhận**: Id phụ thuộc vị trí trong file — file đổi giữa xem trước và tạo thì quyết định lệch; chấp nhận vì client gửi lại đúng file đã xem.

- `ADR-f15-import-giao-an-claude-005`
  - **Quyết định**: Khoá bài = `LibraryNameKey.For(tên bỏ tiền tố ^[A-Z]\d*\.\s*)` + `|` + `LibraryNameKey.For(option)`; khớp khi đúng **một** bài đang hiện của coach có cùng NameKey và dụng cụ cùng NameKey. Khoá thực phẩm = `LibraryNameKey.For(tên)`. Không khớp / nhiều kết quả / chỉ có bản ẩn → "chưa khớp".
  - **Lý do**: Dùng đúng khoá mà thư viện dùng cho unique, nhất quán "không phân biệt hoa thường và dấu" (BR-f15-import-giao-an-claude-012/013).
  - **Trade-off chấp nhận**: Sai một chữ là không khớp — coach chọn tay (đúng quyết định PO OQ-01).

- `ADR-f15-import-giao-an-claude-006`
  - **Quyết định**: Phase import chốt thực đơn gốc (`PinOriginalMenu = true`) và đặt chỉ số check-in mặc định (BR-f15-import-giao-an-claude-024).
  - **Lý do**: Thực đơn trong file là thực đơn coach chốt; có gốc thì luồng đổi món F05b chạy ngay như phase soạn tay đã chốt.
  - **Trade-off chấp nhận**: Coach muốn sửa gốc phải sửa trong editor như thường.

- `ADR-f15-import-giao-an-claude-007`
  - **Quyết định**: `ImportPhaseChecks` kiểm gom (không dừng ở lỗi đầu) các ràng buộc nội dung phase trước khi ghi: tên phase ≤ 100, tuần 1–52, buổi/tuần 1–7, mục tiêu ≤ 200, ghi chú lịch ≤ 2000, tên buổi ≤ 100, nhóm cơ ≤ 200, ghi chú bài ≤ 500, tên/liều bổ sung ≤ 100, mỗi thứ ≤ 1 buổi; dùng chính các hằng số giới hạn của domain. Domain vẫn là lưới an toàn (DomainException → 400).
  - **Lý do**: BR-f15-import-giao-an-claude-031 đòi báo đủ mọi vi phạm; xem trước cũng hiện được các vi phạm này sớm.
  - **Trade-off chấp nhận**: Lặp lại danh sách ràng buộc ở một chỗ; giữ nhất quán bằng cách tham chiếu hằng số domain (không gõ số).

- `ADR-f15-import-giao-an-claude-008`
  - **Quyết định**: Gợi ý giá trị (`ImportSuggestions`, hàm thuần): reps/nghỉ/sets → mức hợp lệ gần nhất (khoảng → so trung điểm; hoà → mức nhỏ hơn); RIR trống/lạ → RIR mặc định của bài thư viện; lượng khoảng → trung điểm rồi làm tròn theo đơn vị (gram: nguyên, nửa lên; khác: bội 0,5); đơn vị file khác đơn vị thư viện → không gợi ý số (coach nhập); mã buổi → bỏ hậu tố `\s+\d+$` nếu ra kiểu hợp lệ, không thì không kiểu; chỉ tiêu → khoảng/số đầu tiên đọc được, không thì để trống; ghi chú > 500 → cắt 500; đơn vị đồng nghĩa: gram/g, quả/piece, muỗng/spoon/scoop theo đơn vị thư viện, thìa/teaspoon.
  - **Lý do**: Gợi ý tất định, kiểm unit test được; coach vẫn xác nhận từng chỗ (OQ-02).
  - **Trade-off chấp nhận**: Bảng đồng nghĩa đơn vị khép kín — đơn vị lạ thành "khác đơn vị", coach nhập.

- `ADR-f15-import-giao-an-claude-009`
  - **Quyết định**: Màn import là trang riêng `/hoc-vien/:id/giao-an/import` (không modal), mở từ nút thứ ba "Import file Claude" ở danh sách phase; file giữ trong bộ nhớ trình duyệt suốt các lần xem trước/tạo.
  - **Lý do**: Bản xem trước dài (2 phase × ~40 bài × ~25 món), cần cuộn và URL riêng như các màn `/them-buoi`, `/phat-hanh`.
  - **Trade-off chấp nhận**: Tải lại trang mất file — coach chọn lại file (giống thẻ import F02).

### Component Design

| Component | File Path | Trách nhiệm | Lý do đặt ở đây | Dependencies |
|-----------|-----------|-------------|-----------------|--------------|
| `ClaudePlanFile` (+ record con) | `backend/src/Coaching.Application/Plans/Import/ClaudePlanFile.cs` | Hình dạng JSON trong file (phases, sessions, exercises, meals, suppGroups, targets, schedule) | DTO đầu vào của use case, Application | System.Text.Json |
| `ClaudePlanReader` | `backend/src/Coaching.Application/Plans/Import/ClaudePlanReader.cs` | Byte[] → `ClaudePlanFile` hoặc lỗi file (BR-f15-import-giao-an-claude-001/002/003/004) | Hàm thuần, test không cần DB | — |
| `ImportSuggestions` | `backend/src/Coaching.Application/Plans/Import/ImportSuggestions.cs` | Đọc/gợi ý liều, lượng, kiểu buổi, chỉ tiêu, nhóm bổ sung, gộp ghi chú (ADR-008) | Thuần, dùng hằng số domain | `PlanDose`, `FoodQuantity`, `SessionTypes`, `SupplementGroup` |
| `ImportLibraryIndex` | `backend/src/Coaching.Application/Plans/Import/ImportLibraryIndex.cs` | Nạp 1 lần bài + danh mục + thực phẩm **đang hiện** của coach, tra theo khoá (ADR-005) | Giữ NFR-f15-import-giao-an-claude-003 (3 truy vấn) | `IExerciseRepository`, `IExerciseCategoryRepository`, `IFoodRepository` |
| `PlanImportAnalyzer` | `backend/src/Coaching.Application/Plans/Import/PlanImportAnalyzer.cs` | File + decisions + thư viện → `PlanImportAnalysis` (phase đã dựng `SavePhaseCommand`, danh sách tên chưa khớp, vấn đề cần xác nhận kèm gợi ý, vi phạm ADR-007) | Lõi dùng chung cho preview và create (ADR-001) | các component trên, `ImportPhaseChecks` |
| `ImportPhaseChecks` | `backend/src/Coaching.Application/Plans/Import/ImportPhaseChecks.cs` | Kiểm gom ràng buộc nội dung (ADR-007) | Application | hằng số `Phase`, `PhaseSession`, `SessionExercise`, `Supplement` |
| `PreviewPlanImportHandler` | `backend/src/Coaching.Application/Plans/Import/PreviewPlanImport.cs` | Học viên của coach + không Ended (BR-f15-import-giao-an-claude-005) → analyzer → `PlanImportPreviewDto` | Use case | `CurrentCoach`, `IStudentRepository` |
| `CreatePlanImportHandler` | `backend/src/Coaching.Application/Plans/Import/CreatePlanImport.cs` | Analyzer lại; còn tên chưa khớp / vấn đề chưa xác nhận → 400 `planimport.unresolved`; bài/thực phẩm đã chọn không còn hiện → 400 `planimport.library_changed`; vi phạm → 400 `planimport.invalid_content`; rồi tạo trong 1 transaction (ADR-002), ngày nối tiếp (BR-f15-import-giao-an-claude-008/009) | Use case | `IProgramRepository`, `IPhaseRepository`, `PhaseContentWriter`, `IUnitOfWork` |
| `PlanImportErrors` | `backend/src/Coaching.Application/Plans/Import/PlanImportErrors.cs` | Mã lỗi `planimport.*` | Theo mẫu `ImportErrors` F02 | `Error` |
| `PhaseImportsController` | `backend/src/Coaching.Api/Controllers/Admin/PhaseImportsController.cs` | 2 endpoint multipart, giới hạn 5 MB như F02 | Tầng Api `/api/admin/*`, policy AdminOnly | handlers |
| DI | `backend/src/Coaching.Application/DependencyInjection.cs` | Đăng ký handler + analyzer | Theo mẫu hiện có | — |
| `PhaseImportComponent` | `frontend/projects/admin/src/app/plans/phase-import.component.{ts,html,scss}` | Trang import (mục UI) | Cùng feature `plans` | `PlansApi`, `ExercisesApi`, `FoodsApi` |
| `plans.api.ts` / `plan.models.ts` | `frontend/projects/admin/src/app/plans/` | `previewImport(studentId, file, decisions)`, `createImport(...)` + model DTO | Client API hiện có | `HttpClient` |
| `phase-list.component.ts` | `frontend/projects/admin/src/app/plans/phase-list.component.ts` | Nút "Import file Claude" (ẩn khi học viên Ended như 2 nút kia) | Điểm vào cạnh tạo/nhân bản | Router |
| Route | `frontend/projects/admin/src/app/app.routes.ts` | `hoc-vien/:id/giao-an/import` (đặt trước `:phaseId`) | Route tiếng Việt (ADR-f02-ho-so-hoc-vien-008) | — |

### API Contracts

```
POST /api/admin/students/{studentId}/phase-imports/preview      (AdminOnly)
  multipart/form-data: file (.html ≤ 5 MB), decisions (JSON, tuỳ chọn)
  200 PlanImportPreviewDto
  400 planimport.file_invalid ("Không phải file giáo án Claude") | planimport.file_too_large | planimport.phase_incomplete {phase, reason}
  404 student.not_found ; 409 phase.student_ended

POST /api/admin/students/{studentId}/phase-imports              (AdminOnly)
  multipart/form-data: file, decisions (JSON, bắt buộc)
  201 { phaseIds: Guid[] }
  400 (như preview) | planimport.no_phase_selected | planimport.start_required
      | planimport.unresolved { unmatched: [key], pending: [issueId] }
      | planimport.library_changed { items: [{ kind: exercise|food, name }] }
      | planimport.invalid_content { violations: [{ phase, field, code }] }
        // code = mã ràng buộc soạn phase (phase.*, session.*, meal.*, supplement.*, plan.note_too_long) hoặc
        // phase.dates_out_of_range (field startDate: ngày bắt đầu/kết thúc vượt giới hạn lịch, vd. bắt đầu 9999-12-20)
  404 student.not_found ; 409 phase.student_ended

decisions = {
  phases: number[]            // chỉ số phase được chọn; vắng = tất cả (BR-f15-import-giao-an-claude-006)
  startDate: "yyyy-MM-dd"?    // vắng ở preview = ngày trong file
  exercises: [{ key, exerciseId: Guid|null }]   // null = bỏ dòng
  foods:     [{ key, foodId: Guid|null }]
  confirmations: [{ id, value: string|null }]   // value null = để trống (chỉ tiêu, kiểu buổi)
}

PlanImportPreviewDto = {
  fileStartDate, suggestedStartDate,
  phases: [{ index, name, weeks, sessionsPerWeek, goal, scheduleNote, startDate, endDate, selected,
             sessions: [{ id, name, weekday|null, type|null, muscleGroups,
                          exercises: [{ id, fileName, equipment, exerciseId|null, libraryName|null, sets, reps, rir, restSeconds, note }] }],
             meals: [{ name, startTime, endTime, items: [{ id, fileName, fileQuantity, foodId|null, libraryName|null, unit|null, quantity|null }] }],
             supplements: [{ id, name, dose, group|null }],
             targets: { steps, water, salt } }],
  unmatched: [{ key, kind: exercise|food, fileName, equipment|null, reason: missing|hidden|ambiguous|equipment, usages }],
  issues:    [{ id, kind: sets|reps|rir|rest|quantity|type|target|group|note, fileValue, suggestion|null, options?: string[] }],
  violations:[{ phase, field, code }]
}
```
Lý do: multipart giống F02 (đã có giới hạn kích thước, không bind form); lỗi `planimport.*` dạng ProblemDetails kèm danh sách để web hiện đủ một lần.

### Data Model / Database Changes
N/A — không bảng/cột mới; phase import là phase Nháp thường (ADR-001 không lưu trạng thái tạm).

### Data Flow
```mermaid
sequenceDiagram
  participant C as Coach (web)
  participant A as PhaseImportsController
  participant P as PlanImportAnalyzer
  participant W as PhaseContentWriter
  C->>A: preview(file)
  A->>P: đọc file + thư viện
  P-->>C: phases, unmatched, issues, violations
  C->>A: preview(file, decisions có ánh xạ) — lượng đổi theo đơn vị mục vừa chọn
  P-->>C: issues cập nhật
  C->>A: create(file, decisions đủ)
  A->>P: phân tích lại (thư viện mới nhất)
  alt còn unmatched / pending / library_changed / violations
    A-->>C: 400 kèm danh sách đầy đủ
  else đủ
    A->>W: mỗi phase: CreateDraft + ApplyAsync (1 transaction)
    A-->>C: 201 phaseIds
  end
```

### Thiết kế giao diện (UI)
- **Design link**: (chưa có) — prototype `docs/duobexiuuu-coaching-design.html` không có màn import (như F02/F07); bố cục **suy ra**, dùng design tokens CLAUDE.md và các pattern đã có (thẻ import F02, form tạo phase ở `phase-list`, select bài/thực phẩm như `session-add` / thực đơn trong editor).
- **Platform**: web admin (desktop-first, Angular standalone + signals).
- **Màn hình** (suy ra):
  - **Danh sách phase** (`/hoc-vien/:id/giao-an`, đã có): thêm nút phụ "Import file Claude" cạnh "Nhân bản phase cũ".
  - **Import giáo án Claude** (`/hoc-vien/:id/giao-an/import`, mới):
    1. Chọn file `.html` → gọi preview; lỗi file hiện như thẻ F02.
    2. Khối "Phase trong file": mỗi phase một checkbox (mặc định chọn hết), tên · số tuần · buổi/tuần · ngày dự kiến; ô "Ngày bắt đầu phase đầu" (gợi ý ngày file), ngày phase sau tự tính lại.
    3. Khối "Chưa khớp thư viện" (nếu có): mỗi tên một dòng — tên trong file, dụng cụ, lý do, số chỗ dùng; ô chọn có tìm kiếm `app-library-picker` (bấm mở danh sách, ô tìm ở đầu danh sách — bỏ dấu, khớp mọi từ theo tên · dụng cụ · nhóm cơ; ↑/↓ + Enter; "Bỏ" luôn hiện; chỉ mục đang hiện). Đổi chọn → gọi preview lại.
    4. Khối "Cần xác nhận": nhóm theo phase/buổi/bữa; mỗi vấn đề: giá trị trong file, control theo loại (select mức reps/RIR/nghỉ/sets/kiểu buổi/nhóm bổ sung; ô số lượng kèm đơn vị; ô chỉ tiêu; textarea ghi chú) điền sẵn gợi ý + ô "Đã xác nhận".
    5. Khối "Vi phạm" (nếu có) — đỏ, chặn tạo.
    6. Thanh hành động: "Tạo N phase nháp" (vô hiệu khi còn chưa khớp / chưa xác nhận / vi phạm, kèm câu đếm còn lại); lỗi 400 lúc tạo hiện danh sách. Thành công → về `/hoc-vien/:id/giao-an`, toast "Đã tạo N phase nháp".

---

## 4. Phương án đã cân nhắc & loại

- **Lưu bản import tạm trên server (bảng PlanImports, create theo importId)**: loại — thêm bảng, dọn rác, khoá đồng thời; ADR-001 đạt cùng đảm bảo mà không có trạng thái.
- **Client tự dựng `SavePhaseCommand` rồi gọi Create/Save phase hiện có nhiều lần**: loại — không "tất cả hoặc không" (nhiều request), server không biết coach đã xác nhận chưa (BR-f15-import-giao-an-claude-029), dễ bị bỏ qua kiểm lại thư viện.
- **Dùng thư viện HTML parser (AngleSharp/HtmlAgilityPack)**: loại — chỉ cần một thẻ script; thêm dependency và bề mặt tấn công không đáng.

---

## 5. Rủi ro & Giảm thiểu

| Rủi ro | Ảnh hưởng | Giảm thiểu |
|--------|-----------|------------|
| Claude đổi cấu trúc template | Không import được | Báo "Không phải file giáo án Claude"; record `ClaudePlanFile` chịu trường thiếu/thừa; test với file mẫu thật (fixture rút gọn) |
| Gợi ý quy đổi sai ý coach | Liều/lượng sai | Không có quy đổi âm thầm — mọi giá trị không hợp lệ đều phải xác nhận (BR-f15-import-giao-an-claude-017/019/021/023) |
| File lớn, nhiều bài | Chậm | Thư viện nạp 1 lần (3 truy vấn), phân tích trong bộ nhớ; test hiệu năng với fixture 2 phase (NFR-f15-import-giao-an-claude-003) |
| Nội dung file chứa HTML/script độc | XSS ở màn xem trước | Không chạy nội dung; web hiển thị chuỗi qua binding Angular (escape mặc định), không `innerHTML` (NFR-f15-import-giao-an-claude-001) |

---

## 6. Implementation Map

| # | File | Việc | BR/ADR |
|---|------|------|--------|
| 1 | `Plans/Import/ClaudePlanFile.cs`, `ClaudePlanReader.cs` | Đọc file | BR-001…004, NFR-001, ADR-003 |
| 2 | `Plans/Import/ImportSuggestions.cs` | Gợi ý/đọc giá trị | BR-016…023, 025…028, ADR-008 |
| 3 | `Plans/Import/ImportLibraryIndex.cs` | Khớp thư viện | BR-012, 013, 015, ADR-005 |
| 4 | `Plans/Import/ImportPhaseChecks.cs` | Kiểm gom | BR-031, ADR-007 |
| 5 | `Plans/Import/PlanImportAnalyzer.cs` | Lõi phân tích + decisions | BR-006, 008…011, 014, 024, 029, ADR-004, 006 |
| 6 | `Plans/Import/PreviewPlanImport.cs`, `CreatePlanImport.cs`, `PlanImportErrors.cs`, DI | Use case | BR-005, 007, 030, ADR-001, 002 |
| 7 | `Api/Controllers/Admin/PhaseImportsController.cs` | Endpoint | NFR-002 |
| 8 | web `plans.api.ts`, `plan.models.ts`, `phase-import.component.*`, `phase-list.component.ts`, `app.routes.ts` | UI | ADR-009 |
| 9 | Acceptance steps `import-giao-an-claude.feature` (@api Reqnroll, @web CucumberJS) | gen-steps | — |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9.

---

## 7. Test Strategy

- **Acceptance**: `features/giao-an/soan/import-giao-an-claude.feature` (đã khoá) — @api qua `backend/tests/Coaching.Acceptance` (Reqnroll), 2 @web qua `frontend/e2e`.
- **Unit** (`backend/tests/Coaching.Application.Tests/Plans/Import/`): `ClaudePlanReader` (file hợp lệ/không có thẻ/JSON hỏng/không phase/lịch trỏ sai/thiếu lịch), `ImportSuggestions` (mỗi loại giá trị: hợp lệ, gợi ý, hoà, đơn vị khác), `ImportPhaseChecks` (gom nhiều vi phạm), `PlanImportAnalyzer` (khớp/chưa khớp/ẩn/nhiều dụng cụ, ánh xạ áp mọi chỗ, ngày nối tiếp, id vấn đề ổn định).
- **Integration** (`backend/tests/Coaching.Api.IntegrationTests/Plans/`): 2 endpoint với fixture HTML rút gọn — học viên coach khác 404, Ended 409, 5 MB, unresolved, library_changed (ẩn bài giữa preview và create), tạo 2 phase trong 1 transaction (lỗi phase 2 → không phase nào).
- **Web unit** (`phase-import.component.spec.ts`): nút tạo vô hiệu khi còn mục, ngày nối tiếp hiển thị, gửi decisions đúng.

**Automated verification**: `dotnet test backend/tests/Coaching.Application.Tests --filter "FullyQualifiedName~Plans.Import"`; `dotnet test backend/tests/Coaching.Api.IntegrationTests --filter "FullyQualifiedName~PlanImport"`; `cd frontend && npx ng test admin --watch=false`.
**Manual verification**: import file mẫu giáo án Claude (2 phase) cho một học viên QA trên staging; đối chiếu số buổi/bài/món với file.

---

## 8. Open Questions

| # | Question | Blocking? | Owner | Resolution |
|---|----------|-----------|-------|------------|
| OQ-01 | Có cần alias thư viện để giảm chọn tay lặp lại giữa các học viên? | ❌ | PO | Ngoài phạm vi F15 (spec mục 5); xem lại sau khi dùng thực tế |
