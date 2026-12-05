---
doc-id: 2026-12-05-f06b-phien-ban-giao-an
status: ready
---

# Technical Design: F06b — Phiên bản giáo án

## Meta
- Spec: `docs/agentic-workflow/specs/2026-12-05-f06b-phien-ban-giao-an.md` (ready) · Living doc: `features/giao-an/phat-hanh/phien-ban-giao-an.feature`
- Nền: F06a (`docs/agentic-workflow/tech-designs/2026-12-04-f06a-phat-hanh-vong-doi.md`) — khoá chương trình, `PhaseActivation`, worker, `PhaseAudit`, lịch sử phase.
- PO chốt thêm khi thiết kế (05/12): UI phiên bản đặt trên màn Soạn; lý do tối đa 500 ký tự.

## 1. Tổng quan

### Vấn đề
Phase Đang chạy hiện chỉ đọc (F06a). F06b cho sửa qua phiên bản có ngày hiệu lực, giữ nguyên nội dung các ngày đã qua, và cung cấp cách tra "nội dung ngày D" cho F11/F12.

### Goals
- Tạo / sửa / huỷ phiên bản chờ; Bản 1 tự sinh khi phase chạy; áp dụng bản chờ đúng 00:00 giờ VN của ngày hiệu lực.
- Tra phiên bản và nội dung áp dụng cho một ngày bất kỳ của phase (một nguồn duy nhất — NFR-f06b-phien-ban-giao-an-001).
- Tóm tắt thay đổi tự sinh; lịch sử phase ghi mọi thao tác phiên bản.

### Non-Goals
Màn học viên (F11), nhật ký (F12), gia hạn/tạm dừng (F10), so sánh hai bản bất kỳ — theo spec §5.

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `Phase` (Domain) giữ nội dung quan hệ: `Sessions`→`SessionExercises`, `Meals`→`MealItems`, `OriginalMeals`, `Supplements`, `Targets`, `CheckInMetrics`, cùng `Name/Goal/ScheduleNote`. Bảy mutator nội dung gọi `EnsureEditable()` (chặn Running/Ended).
- `SavePhaseHandler` dựng snapshot bài tập/thực phẩm từ thư viện rồi gọi các mutator; `PhaseActivation` + `PhaseActivationWorker` (15 phút) + tính lại khi đọc (`ListPhases`/`GetPhase`) chuyển Scheduled→Running dưới khoá dòng `Programs`.
- Lịch sử phase đọc từ `AuditLogs` qua `PhaseHistoryReader`.

### Kiến trúc tổng quan (high-level / system context)
N/A — gói trong 1 backend + web admin hiện có; không thêm service hay integration ngoài. Hợp đồng mới (`/versions`, `/content?date=`) chỉ web admin dùng ở F06b; F11/F12 dùng lại sau.

## 3. Giải pháp đề xuất

Ý chính: **bảng nội dung của `Phase` luôn là nội dung của phiên bản đang áp dụng hôm nay**; mỗi phiên bản lưu **bản chụp JSON trọn nội dung** (`PhaseContent`). Áp dụng một phiên bản = chép bản chụp vào bảng nội dung của phase. Nhờ vậy mọi luồng đọc hiện có (danh sách, chi tiết, publish-check, nhân bản, F11 "hôm nay") đọc đúng bản hôm nay mà không đổi truy vấn.

### Quyết định kiến trúc
- `ADR-f06b-phien-ban-giao-an-001` — Phiên bản lưu bản chụp JSON trọn nội dung (`PhaseVersions.Content`), không nhân bảng quan hệ theo phiên bản.
  - Lý do: nội dung phase trải trên 7 bảng; bản chụp một cột giữ bản cũ bất biến (BR-f06b-phien-ban-giao-an-018) với một bảng mới, không phải thêm `VersionId` vào mọi bảng và mọi truy vấn F05/F06a.
  - Trade-off: không truy vấn SQL trực tiếp vào bên trong bản chụp; cấu trúc JSON phải tương thích ngược khi `Phase` có thêm trường (đọc thiếu trường = giá trị mặc định).
- `ADR-f06b-phien-ban-giao-an-002` — Bảng nội dung của `Phase` = nội dung bản đang áp dụng hôm nay; bản chờ chỉ nằm trong `PhaseVersions` tới khi được áp dụng.
  - Lý do: giữ nguyên mọi luồng đọc hiện có và BR-f06b-phien-ban-giao-an-023 (tên phase hôm nay theo bản áp dụng) mà không thêm điều kiện ngày vào từng truy vấn.
  - Trade-off: cần một bước "áp dụng" lúc tới ngày (ADR-003); giữa 00:00 và lần áp dụng kế tiếp, bảng nội dung có thể chậm — được che bằng tính lại khi đọc.
- `ADR-f06b-phien-ban-giao-an-003` — Áp dụng bản chờ dùng lại cơ chế F06a: trong `PhaseActivation` (worker 15 phút + tính lại khi đọc `ListPhases`/`GetPhase` + trước mọi lệnh ghi trên phase), dưới khoá dòng `Programs`, gọi `Phase.ApplyDueVersion(today)`; hiệu lực = hôm nay thì áp dụng ngay trong lệnh tạo/sửa.
  - Lý do: một cơ chế thời gian duy nhất cho cả chuyển trạng thái lẫn phiên bản, đã có test idempotent và khoá.
  - Trade-off: mỗi lần đọc một phase có bản chờ quá hạn mở transaction + khoá (giống F06a khi phase quá hẹn).
- `ADR-f06b-phien-ban-giao-an-004` — `PhaseVersion` là entity con của aggregate `Phase`; mọi bất biến (một bản chờ, không trùng ngày, ngày hiệu lực trong khoảng, chỉ Running) nằm trong `Phase`; DB có thêm hai filtered unique index làm lưới an toàn.
  - Lý do: bất biến phụ thuộc trạng thái phase và ngày kết thúc dự kiến — cùng aggregate thì kiểm trong một chỗ, rowversion của `Phase` chặn ghi đồng thời (NFR-f06b-phien-ban-giao-an-002).
  - Trade-off: `GetForUpdateAsync` nạp thêm các phiên bản (vài bản × vài chục KB) — chấp nhận ở quy mô một coach.
- `ADR-f06b-phien-ban-giao-an-005` — Dựng nội dung phiên bản bằng cách áp lệnh lưu lên **bản làm việc tạm trong bộ nhớ** (`Phase.CreateWorkingCopy()`), dùng lại trọn logic của "Lưu phase" (snapshot thư viện, kiểm buổi/bài/thực đơn/chỉ tiêu), rồi `CaptureContent()`.
  - Lý do: không viết lại kiểm tra nội dung cho phiên bản; mọi quy tắc F05 tự áp cho phiên bản.
  - Trade-off: cần prefactor tách phần "áp nội dung" khỏi `SavePhaseHandler` thành `PhaseContentWriter`.
- `ADR-f06b-phien-ban-giao-an-006` — Tóm tắt thay đổi tính bằng `PhaseContentDiff` (Domain, hàm thuần) giữa bản chụp bản liền trước và bản mới, lưu sẵn vào `PhaseVersions.Changes` (JSON mảng chuỗi) lúc tạo/sửa.
  - Lý do: tóm tắt cố định theo lúc tạo, đọc danh sách không phải so lại; cùng hàm dùng cho BR-f06b-phien-ban-giao-an-026 (diff rỗng → từ chối).
  - Trade-off: đổi cách diễn đạt tóm tắt về sau không cập nhật các bản cũ.
- `ADR-f06b-phien-ban-giao-an-007` — UI: màn Soạn của phase Đang chạy có hai chế độ: xem (bản đang áp dụng, như F06a) và soạn phiên bản (các tab hiện có mở sửa, trừ ngày bắt đầu/số tuần) với khung "Lưu phiên bản" (ngày hiệu lực + lý do); khối "Phiên bản giáo án" ở tab Tổng quan, kiểu danh sách của prototype `AdPhatHanh`.
  - Lý do: PO chốt đặt trên màn Soạn; dùng lại toàn bộ editor thay vì dựng màn soạn thứ hai.
  - Trade-off: `phase-editor` thêm trạng thái chế độ — file vốn đã lớn.

### Component Design
**Domain (`backend/src/Coaching.Domain/Plans/`)**
- `PhaseContent` (mới): record bất biến — `Name, Goal, ScheduleNote, SessionsPerWeek, Sessions[] (Weekday, Name, Type, MuscleGroups, DurationMinutes, Note, Exercises[] (ExerciseSnapshot + liều)), Meals[], OriginalMeals[], Supplements[], Targets, CheckInMetrics`. Không gồm `StartDate`, `Weeks` (BR-f06b-phien-ban-giao-an-003). `Equals` theo giá trị để so diff rỗng.
- `PhaseVersion` (mới, entity con): `Id, PhaseId, Number, EffectiveDate, Reason, Changes, Content, Status {Pending, Applied, Cancelled, NotApplied}, CreatedByUserId?, CreatedAt, UpdatedAt?`.
- `PhaseContentDiff.Describe(PhaseContent before, PhaseContent after) → IReadOnlyList<string>` (mới): dòng dạng "Machine shoulder press: 3 → 4 set", "Thêm bài Face pull vào Push", "Bỏ bài …", "Thực đơn ngày tập: thêm Ức gà 150 g", "Chỉ tiêu bước: 8.000 → 10.000", "Đổi tên phase", "Đổi mục tiêu", "Đổi ghi chú lịch tuần", "Check-in: thêm vòng bụng".
- `Phase` (sửa):
  - `IReadOnlyList<PhaseVersion> Versions`; `PhaseContent CaptureContent()`; `internal void ApplyContent(PhaseContent)` (ghi thẳng collection, không qua `EnsureEditable`).
  - `Phase CreateWorkingCopy()` — bản tạm Draft cùng nội dung, không thuộc DbContext.
  - `PhaseVersion CreateVersion(PhaseContent content, DateOnly effective, string reason, DateOnly today, Guid actorUserId, DateTimeOffset now)` — kiểm: Running (BR-…-004), lý do (BR-…-006, ≤ 500), ngày (BR-…-008/009/010), trùng ngày (BR-…-011), một bản chờ (BR-…-012), khác bản liền trước (BR-…-026); effective == today → áp dụng ngay.
  - `UpdatePendingVersion(Guid versionId, PhaseContent content, DateOnly effective, string reason, DateOnly today, DateTimeOffset now)`, `CancelPendingVersion(Guid versionId, DateOnly today, DateTimeOffset now)` — chỉ bản Pending có ngày > hôm nay (BR-…-013/014/015).
  - `PhaseVersion? ApplyDueVersion(DateOnly today)` — bản Pending có ngày ≤ hôm nay → Applied + `ApplyContent`.
  - Bản 1: trong `Publish` (khi ra Running) và `Activate` gọi `StartVersioning(actorUserId?, now)` → Bản 1 Applied, ngày = `StartDate` mới, lý do "Phát hành ban đầu", Changes ["Phát hành ban đầu"] (BR-…-021/022).
  - `End`: bản Pending còn lại → NotApplied (BR-…-016); trước đó `ApplyDueVersion(today)` để bản đã tới hạn không bị bỏ.
  - `PhaseVersion? VersionOn(DateOnly day)` — bản Applied/Pending (chưa huỷ, chưa NotApplied) có ngày muộn nhất ≤ day; `null` nếu day < `StartDate` hoặc phase chưa có phiên bản (BR-…-017). Phase Ended: chỉ xét bản Applied.
  - `PhaseContent LatestContent()` — bản mới nhất chưa Cancelled (kể cả Pending, NotApplied) hoặc `CaptureContent()` nếu chưa có phiên bản (BR-…-025).
- Lỗi mới (`PhaseStateCodes`): `phase.version_not_running`, `phase.version_reason_required`, `phase.version_reason_too_long`, `phase.version_effective_past`, `phase.version_effective_after_end`, `phase.version_effective_overdue_today_only`, `phase.version_date_taken`, `phase.version_pending_exists`, `phase.version_no_change`, `phase.version_locked`, `phase.version_dates_fixed` (body đổi ngày bắt đầu/số tuần), `phase.version_not_found`.

**Application (`backend/src/Coaching.Application/Plans/`)**
- `PhaseContentWriter` (mới, prefactor từ `SavePhase.cs`): `Task<Result> ApplyAsync(Phase target, SavePhaseCommand cmd, Guid coachId, CancellationToken)` — dựng snapshot thư viện + gọi mutator. `SavePhaseHandler` gọi lại nó (hành vi F05/F06a không đổi).
- `Commands/CreatePhaseVersion.cs`, `Commands/UpdatePhaseVersion.cs`, `Commands/CancelPhaseVersion.cs` (mới): trong `ExecuteInTransactionAsync` → `LockProgramAsync` → nạp phase (kèm versions) + kiểm rowversion → kiểm học viên chưa Ended (BR-…-005) → `ActivateDue` + `ApplyDueVersion` → working copy + `PhaseContentWriter` → `CaptureContent` → mutator phiên bản → audit → save.
- `Queries/ListPhaseVersions.cs`, `Queries/GetPhaseVersion.cs`, `Queries/GetPhaseContentOn.cs` (mới). `GetPhaseContentOn(phaseId, date)` dựng `PhaseDetailDto` từ `VersionOn(date).Content` (Draft/Scheduled: nội dung hiện tại).
- `PhaseActivation` (sửa): sau `ActivateDue`, với mọi phase Running của chương trình gọi `ApplyDueVersion(today)`; ghi audit Hệ thống `phase.version_applied`.
- `PhaseAudit` (sửa): `VersionCreated = "phase.version_created"`, `VersionUpdated`, `VersionCancelled`, `VersionApplied`; Details `{"number","effectiveDate","reason"}`.
- `ClonePhase.cs` (sửa): nội dung nguồn = `source.LatestContent()`.
- `GetPhase`/`PhaseDetailDto` (sửa): thêm `currentVersion { number, effectiveDate } | null`, `pendingVersion { id, number, effectiveDate, reason } | null`.

**Infrastructure**
- `Persistence/Configurations/PhaseVersionConfiguration.cs` (mới): bảng `PhaseVersions`; `Content`, `Changes` dùng `ValueConverter` System.Text.Json (`JsonSerializerOptions` riêng, bỏ qua trường lạ, thiếu trường = mặc định).
- `PhaseConfiguration` (sửa): `HasMany(p => p.Versions)`; `PhaseRepository.GetForUpdateAsync`/`ListInProgramForUpdateAsync` include `Versions`; thêm `ListProgramsWithDueVersionsAsync(DateOnly today)` cho worker.
- `Plans/PhaseActivationWorker.cs` (sửa): gom cả chương trình có bản chờ tới hạn.
- `Audit/PhaseHistoryReader.cs` (sửa): nhãn tiếng Việt cho 4 action phiên bản.

**Api** — `Controllers/Admin/PhasesController.cs` (sửa): các endpoint dưới đây, policy `AdminOnly`, lọc theo coach của token.

### API Contracts
| Method | Route | Body | Kết quả |
|---|---|---|---|
| GET | `/api/admin/phases/{id}/versions` | — | `200 PhaseVersionDto[]` mới → cũ: `{ id, number, effectiveDate, reason, changes[], status: "pending"|"applied"|"superseded"|"cancelled"|"notApplied", createdBy, createdAt }` (`superseded` = Applied nhưng không còn áp dụng hôm nay) |
| GET | `/api/admin/phases/{id}/versions/{versionId}` | — | `200 PhaseVersionDetailDto` (= `PhaseDetailDto` dựng từ bản chụp + meta phiên bản) — editor nạp bản chờ |
| POST | `/api/admin/phases/{id}/versions` | `{ version, effectiveDate, reason, content: SavePhaseCommand }` | `201 PhaseDetailDto` |
| PUT | `/api/admin/phases/{id}/versions/{versionId}` | như POST | `200 PhaseDetailDto` |
| POST | `/api/admin/phases/{id}/versions/{versionId}/cancel` | `{ version }` | `200 PhaseDetailDto` |
| GET | `/api/admin/phases/{id}/content?date=yyyy-MM-dd` | — | `200 PhaseContentOnDto { date, versionNumber | null, phase: PhaseDetailDto | null }` |

Lỗi: 400 cho các mã kiểm nội dung/ngày/lý do; 404 `phase.not_found` / `phase.version_not_found` (gồm phase của coach khác — NFR-f06b-phien-ban-giao-an-003); 409 `phase.version_not_running`, `phase.student_ended`, `phase.version_pending_exists`, `phase.version_date_taken`, `phase.version_locked`, `phase.version_conflict` (rowversion). `PUT /phases/{id}` (lưu trực tiếp) với phase Running giữ 409 `phase.not_editable` như F06a.

### Data Model / Database Changes
Liquibase `database/changelog/v0.10.0/` (`changelog.xml`, `0001-phase-versions.xml`, `scripts/0001-phase-versions.sql`, `rollback/0001-phase-versions.rollback.sql`) + include trong `db.changelog-master.xml`:
```sql
CREATE TABLE PhaseVersions (
  Id uniqueidentifier NOT NULL PRIMARY KEY,
  PhaseId uniqueidentifier NOT NULL REFERENCES Phases(Id) ON DELETE CASCADE,
  Number int NOT NULL,
  EffectiveDate date NOT NULL,
  Reason nvarchar(500) NOT NULL,
  Changes nvarchar(max) NOT NULL,      -- JSON mảng chuỗi
  Content nvarchar(max) NOT NULL,      -- JSON PhaseContent
  Status nvarchar(20) NOT NULL,        -- Pending | Applied | Cancelled | NotApplied
  CreatedByUserId uniqueidentifier NULL,  -- NULL = Hệ thống (Bản 1 khi tự chạy)
  CreatedAt datetimeoffset NOT NULL,
  UpdatedAt datetimeoffset NULL,
  CONSTRAINT UX_PhaseVersions_PhaseId_Number UNIQUE (PhaseId, Number));
CREATE UNIQUE INDEX UX_PhaseVersions_PhaseId_EffectiveDate ON PhaseVersions(PhaseId, EffectiveDate) WHERE Status IN ('Pending','Applied');
CREATE UNIQUE INDEX UX_PhaseVersions_PhaseId_Pending ON PhaseVersions(PhaseId) WHERE Status = 'Pending';
CREATE INDEX IX_PhaseVersions_Status_EffectiveDate ON PhaseVersions(Status, EffectiveDate) INCLUDE (PhaseId);
```
- Lý do: hai filtered unique index là lưới an toàn cho BR-f06b-phien-ban-giao-an-011/012 khi ghi đồng thời; index Status/EffectiveDate cho worker tìm bản chờ tới hạn.
- Phase Running đã có trước v0.10.0 (chỉ dữ liệu QA trên staging): changeset không sinh Bản 1 cho dữ liệu cũ — PO chốt không chuyển đổi dữ liệu (spec F06a OQ-11). Phase Running không có phiên bản → lần tạo phiên bản đầu tiên sinh Bản 1 từ nội dung hiện tại (hiệu lực = ngày bắt đầu) rồi mới tạo Bản 2.
- Sau khi merge: chạy Liquibase vào DB local phục vụ staging (CI đang tắt migrate staging).

### Data Flow
Tạo phiên bản (`POST /versions`):
1. Mở transaction, khoá dòng `Programs`, nạp phase + versions, so rowversion.
2. `ActivateDue` + `ApplyDueVersion(today)` (ADR-003).
3. Học viên Ended → 409. Body đổi `startDate`/`weeks` → 400 `phase.version_dates_fixed`.
4. `working = phase.CreateWorkingCopy()`; `PhaseContentWriter.ApplyAsync(working, body.content)` → lỗi nội dung → 400 (cùng mã F05).
5. `phase.CreateVersion(working.CaptureContent(), effectiveDate, reason, today, coach, now)` (diff + bất biến; hiệu lực hôm nay → `ApplyContent`).
6. Audit `phase.version_created` (+ `phase.version_applied` nếu áp dụng ngay) → save → 201.

Áp dụng tới hạn: worker 15 phút / `GetPhase` / `ListPhases` → `PhaseActivation.RunAsync` → `ApplyDueVersion` → audit Hệ thống.

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html`, page `AdPhatHanh` — khối "Phiên bản giáo án phase … đang chạy" (danh sách). Luồng tạo/sửa phiên bản trên màn Soạn là *(suy ra)*, dựng từ pattern màn Soạn (`AdSoanGiaoAn`) và F06a; không có Figma.

**Màn Soạn — phase Đang chạy** (`phase-editor`, route hiện có `/hoc-vien/:id/giao-an/:phaseId`):
- *Chế độ xem* (mặc định): như F06a (mọi `fieldset.edit-area` tắt). Câu `.msg role=status` đổi thành "Phase đang chạy, đang áp dụng Bản {n} từ {dd/MM}. Chỉnh giáo án bằng phiên bản mới có ngày hiệu lực." Nút trong `.head-actions`:
  - không có bản chờ: "Tạo phiên bản mới" (`.primary`);
  - có bản chờ: dòng `.msg` "Bản {n} chờ hiệu lực từ {dd/MM}." + nút "Sửa bản chờ" (`.primary`) và "Huỷ bản chờ" (`.secondary`, `window.confirm("Huỷ Bản {n}? Phiên bản này sẽ không được áp dụng.")`).
- *Chế độ soạn phiên bản*: nạp nội dung xuất phát — bản chờ (khi sửa) hoặc bản đang áp dụng (khi tạo); mở sửa mọi tab; ở tab Tổng quan, "Ngày bắt đầu" và "Số tuần" vẫn tắt. Khung "Lưu phiên bản" đặt trên đầu nội dung, card `background:var(--surface); border:1px solid var(--line); border-radius:12px; padding:16px 18px; gap:10px`:
  - "Ngày hiệu lực" `input[type=date]` (mặc định ngày mai, hoặc hôm nay nếu ngày mai vượt `max`; `min` = hôm nay; `max` = ngày kết thúc dự kiến, phase quá hạn thì `min = max =` hôm nay), cỡ control như input màn Soạn;
  - "Lý do" `textarea` 3 dòng `maxlength=500` (kiểu input màn Soạn);
  - nút "Lưu phiên bản" (`.primary`) + "Huỷ" (`.secondary`, về chế độ xem; còn thay đổi thì hỏi qua `unsavedChangesGuard` hiện có).
  - Lỗi server: `div[role=alert]` như màn Soạn (kèm danh sách buổi lỗi). Thành công: về chế độ xem + `.msg.ok` "Đã lưu Bản {n}, hiệu lực từ {dd/MM}." (hiệu lực hôm nay: "Đã lưu Bản {n}, đang áp dụng từ hôm nay.").
- **Khối "Phiên bản giáo án"** (component mới `phase-versions.component`, ở tab Tổng quan, mọi phase đã từng chạy): tiêu đề Barlow 700 24px như card F06a; câu dẫn 13px `var(--muted)` "Chỉnh phần chưa diễn ra bằng phiên bản mới có ngày hiệu lực. Các buổi đã ghi giữ chỉ tiêu cũ." (prototype); mỗi dòng theo câu prototype: "**Bản {n}**, hiệu lực {dd/MM}. {changes nối bằng '; '}. Lý do: {reason}. {người tạo hoặc 'Hệ thống'} sửa {dd/MM HH:mm}." + chip trạng thái (`StatusBadgeComponent`): Đang áp dụng `ok` · Chờ hiệu lực `warn` · Đã thay `ended` · Đã huỷ `paused` · Chưa áp dụng `paused`. Bản 1: "Bản 1, hiệu lực {dd/MM}. Phát hành ban đầu, {dd/MM}." đúng prototype.
- **Màn Giáo án** (`phase-list`): không đổi (tên phase đã theo bản áp dụng).
- < 880px: khung "Lưu phiên bản" và danh sách full width, các nút `flex-wrap`.

## 4. Các phương án đã cân nhắc
- **Đề xuất** — bản chụp JSON + bảng nội dung = bản hôm nay + áp dụng qua cơ chế F06a (vì: một bảng mới, không đổi luồng đọc cũ, dùng lại khoá/worker đã kiểm).
- **Đã loại — nhân bảng quan hệ theo phiên bản** (thêm `VersionId` vào Sessions/SessionExercises/Meals/…): đổi 7 bảng, mọi truy vấn F05/F06a/nhân bản phải lọc theo phiên bản; lợi ích truy vấn SQL trong bản cũ chưa có người dùng.
- **Đã loại — lưu diff thay vì bản chụp**: dựng nội dung ngày D phải phát lại chuỗi diff, dễ sai khi cấu trúc nội dung đổi; bản chụp đơn giản và bất biến.
- **Đã loại — bảng nội dung = bản mới nhất (kể cả bản chờ)**: mọi luồng "hôm nay" (danh sách, F11) phải chuyển sang đọc bản chụp theo ngày.

## 5. Implementation Map
| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | M `backend/src/Coaching.Application/Plans/Commands/SavePhase.cs`; C `…/Plans/PhaseContentWriter.cs` | Prefactor: tách áp nội dung (không đổi hành vi) | ADR-005 |
| 2 | C `database/changelog/v0.10.0/**`; M `db.changelog-master.xml` | Bảng `PhaseVersions` + index | ADR-001, ADR-004 |
| 3 | C `backend/src/Coaching.Domain/Plans/{PhaseContent,PhaseVersion,PhaseVersionStatus,PhaseContentDiff}.cs`; M `Phase.cs`, `PhaseStateCodes` | Bản chụp, phiên bản, bất biến, Bản 1, áp dụng, `VersionOn`, `LatestContent` | BR-001…026, ADR-002, ADR-004, ADR-006 |
| 4 | C `…/Infrastructure/Persistence/Configurations/PhaseVersionConfiguration.cs`; M `PhaseConfiguration.cs`, `PhaseRepository.cs` | Map + include + truy vấn worker | ADR-001 |
| 5 | C `…/Application/Plans/Commands/{CreatePhaseVersion,UpdatePhaseVersion,CancelPhaseVersion}.cs`; M `PhaseAudit.cs`, `PhaseErrors.cs`, `DependencyInjection.cs`, `Api/Controllers/Admin/PhasesController.cs` | Lệnh phiên bản + lịch sử | BR-001…016, 019, 020, 026, NFR-002, NFR-003 |
| 6 | M `PhaseActivation.cs`, `Infrastructure/Plans/PhaseActivationWorker.cs`, `Audit/PhaseHistoryReader.cs` | Áp dụng tới hạn + nhãn lịch sử | BR-016, 017, ADR-003 |
| 7 | C `…/Queries/{ListPhaseVersions,GetPhaseVersion,GetPhaseContentOn}.cs`; M `GetPhase.cs`, `PhaseDtos.cs`, `ClonePhase.cs` | Đọc phiên bản, nội dung theo ngày, nhân bản | BR-017, 018, 021…025, NFR-001 |
| 8 | M `frontend/projects/admin/src/app/plans/{plan.models.ts,plans.api.ts,phase-editor.component.*}`; C `phase-versions.component.ts` | UI chế độ phiên bản + danh sách | ADR-007 |

Thứ tự: 1 → 2/3 → 4 → 5 → 6 → 7 → 8.

## 6. Test Strategy

### Acceptance / E2E
Theo `features/giao-an/phat-hanh/phien-ban-giao-an.feature` (`@api`, Reqnroll) — bước mới trong `backend/tests/Coaching.Acceptance/Steps/PhaseVersionSteps.cs`, dùng lại bước F06a (phase đang chạy, kết thúc, phát hành, nhân bản, đồng hồ).

### Unit / Integration
- Domain: `PhaseVersionTests` (mỗi bất biến BR-001…026), `PhaseContentDiffTests`, `PhaseContentTests` (chụp → áp lại → bằng nhau), `VersionOnTests`.
- Application: handler phiên bản với fake (khoá, học viên Ended, rowversion).
- Integration (Testcontainers SQL): API phiên bản, filtered unique index khi ghi đồng thời (NFR-002), JSON round-trip qua EF, worker áp dụng bản tới hạn, nhân bản lấy bản mới nhất, phân quyền coach khác/học viên (NFR-003), Bản 1 khi publish/activate/end.
- Frontend (vitest): editor chế độ xem/soạn phiên bản, khung lưu (min/max ngày), `phase-versions` dòng theo câu prototype.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests`, `…Application.Tests`, `…Api.IntegrationTests`, `…Acceptance --filter "Category!=web&Category!=manual"` (chạy lần lượt — máy ít RAM).
- `cd frontend && npm run test:ci && npx ng build admin`.
- `"D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-05-f06b-phien-ban-giao-an`.

### Manual verification
- Staging (Chrome): tạo Bản 2 hiệu lực mai, sửa, huỷ; tạo bản hiệu lực hôm nay → tên/nội dung đổi ngay; danh sách phiên bản đúng câu prototype; 390px không cuộn ngang.
- NFR-f06b-phien-ban-giao-an-004: đo p95 bốn endpoint phiên bản với phase 4 tuần × 7 buổi × 10 bài (log thời gian request trên staging hoặc integration test có đồng hồ).

## 7. Risks & Mitigations
| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| Cấu trúc `Phase` đổi về sau làm bản chụp cũ đọc lỗi | TB | Serializer bỏ qua trường lạ, trường thiếu = mặc định; test round-trip bản chụp mẫu được commit làm fixture |
| `ApplyContent` lệch với `CaptureContent` (mất bài/món khi áp) | Cao | Test chụp → áp → chụp lại bằng nhau cho phase đầy đủ mọi loại nội dung |
| Diff bỏ sót loại thay đổi → BR-026 từ chối nhầm | TB | Diff rỗng dựa trên `PhaseContent.Equals` (so cả cây), tóm tắt chỉ để hiển thị; thiếu câu tóm tắt cho loại thay đổi lạ thì thêm dòng chung "Đổi nội dung khác" |
| Prefactor `SavePhaseHandler` làm hỏng F05/F06a | TB | Task riêng, chạy toàn bộ test F05/F06a trước khi thêm phiên bản |

## 8. Cross-Cutting Concerns
### Security
Mọi endpoint lọc theo coach của token (phase coach khác → 404); `/api/client` không đổi.
### Performance
Danh sách phase không nạp `Content`; chi tiết phase nạp phiên bản chỉ khi cần (`GetForUpdateAsync`, `ListPhaseVersions` projection không lấy `Content`).
### Monitoring & Observability
Log Information khi worker áp dụng bản (phaseId, number) như log chuyển trạng thái F06a.
### Backward Compatibility
`PhaseDetailDto` chỉ thêm trường; `PUT /phases/{id}` giữ hành vi F06a.
### Migration & Rollout
v0.10.0 thêm bảng, không đổi bảng cũ; rollback = drop bảng. DB local phục vụ staging phải chạy Liquibase tay sau merge.

## 9. Open Questions
| # | Câu hỏi | Blocking | Owner | Kết quả |
|---|---|---|---|---|
| OQ-T1 | Đặt UI phiên bản ở đâu? | ✅ | PO | PO chốt 05/12: trên màn Soạn (ADR-007). |
| OQ-T2 | Lý do tối đa bao nhiêu ký tự? | ✅ | PO | PO chốt 05/12: 500. |
| OQ-T3 | Phase Running có trước v0.10.0 chưa có Bản 1? | ❌ | Dev | Lần tạo phiên bản đầu sinh Bản 1 từ nội dung hiện tại (Data Model). |
