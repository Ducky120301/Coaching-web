---
doc-id: 2026-12-04-f06a-phat-hanh-vong-doi
status: ready
---

# Technical Design: F06a — Phát hành phase và vòng đời phase

## Meta

| Field | Value |
|-------|-------|
| Author | Hoangduc1203BK (soạn cùng Claude) |
| Date | 2026-12-04 |
| Spec | `docs/agentic-workflow/specs/2026-12-04-f06a-phat-hanh-vong-doi.md` |
| BDD | `@BR-f06a-phat-hanh-vong-doi-*` trong `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature` (61 scenario, `@api`) |
| JIRA | N/A — local-only |

> PO chốt OQ-01…OQ-11 (spec §6) và OQ-T1…OQ-T4 (§9) ngày 04/12/2026. Bốn câu khác đề xuất ban đầu: OQ-04 (cho phát hành phase đã qua ngày kết thúc dự kiến), OQ-05 (phát hành ngày bắt đầu ≤ hôm nay khi còn phase Đang chạy → từ chối), OQ-07 (lý do kết thúc tuỳ chọn), OQ-08 (bắt đầu hôm nay mà chồng phase sau nữa → tự giữ ngày hẹn và báo coach). Chỗ nào phụ thuộc OQ thì ghi mã OQ tại chỗ.

---

## 1. Tổng quan

### Vấn đề
Sau F05a/F05b/F05c mọi phase đều là Nháp: `PhaseStatus` đã có đủ `Draft/Scheduled/Running/Ended` (ADR-f05a-phase-buoi-tap-007) nhưng không có đường nào chuyển trạng thái, và `SavePhaseHandler` không kiểm trạng thái phase nên một khi có phase Đang chạy, nó sửa thẳng được cả nội dung lẫn ngày. F06a thêm vòng đời: kiểm tra trước khi phát hành, phát hành ngay / lên lịch, tự chuyển Đã lên lịch → Đang chạy theo ngày Việt Nam, kết thúc phase (kèm chọn ngày cho phase kế tiếp), thu hồi lịch, khoá sửa phase đã chạy, lịch sử đổi trạng thái.

### Goals
- Chuyển trạng thái là method nghiệp vụ của aggregate `Phase` (`Publish`, `Activate`, `End`, `Unschedule`, `EnsureEditable`) — BR-f06a-phat-hanh-vong-doi-001, 012…016, 019…022, 028, 032, 033.
- Bất biến liên aggregate "tối đa 1 phase Đang chạy / chương trình" và "không chồng ngày" giữ được cả khi hai thao tác đồng thời (NFR-f06a-phat-hanh-vong-doi-002) nhờ khoá cấp chương trình + filtered unique index.
- Tự chuyển Đã lên lịch → Đang chạy idempotent, chạy từ worker nền, khi đọc và sau mỗi lệnh đổi trạng thái (BR-015…018, NFR-001, NFR-004).
- 5 endpoint mới dưới `/api/admin/phases/{id}` (kiểm tra, phát hành, kết thúc, thu hồi, lịch sử) + `PUT` hiện có mở cho phase Đã lên lịch.
- Màn mới "Xem trước và phát hành" (`AdPhatHanh`) và thay đổi ở màn Soạn / Giáo án.

### Non-Goals
Theo spec §5: phiên bản giáo án (F06b — đến lúc đó phase Đang chạy chỉ đọc), Tạm dừng/Tiếp tục, tổng kết phase, màn xem lịch sử (F10 — F06a chỉ có API lịch sử), phía học viên (P4), email/thông báo, dòng "Thay đổi so với phase trước" của prototype.

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng (đã đọc code)
- `Coaching.Domain/Plans/Phase.cs`: aggregate có `Status` (private set, chỉ `CreateDraft` gán `Draft`), `StartDate`, `Weeks`, `SessionsPerWeek`, `EndDate => PhaseCalendar.EndDate(StartDate, Weeks)`, `Sessions` (mỗi `PhaseSession` có `Weekday` 0–6 hoặc null = chưa xếp thứ, `Exercises` với `SessionExercise.Snapshot : ExerciseSnapshot(Name, MuscleGroup, Equipment, VideoUrl)`), `Meals`, `CheckInMetrics` (cờ `CheckInMetric`, `None` = không chỉ số nào), `Version` (rowversion), `OverlapsWith`, `SessionOn`. **Không** có method nào kiểm trạng thái trước khi sửa (`UpdateInfo`, `ReplaceSessions`, `ReplaceMenu`… gọi được ở mọi trạng thái).
- `Coaching.Domain/Plans/Program.cs`: aggregate chỉ có `CoachId`, `StudentId` (unique theo học viên), không trạng thái, không rowversion.
- `Coaching.Application/Plans/Commands/SavePhase.cs`: `GetForUpdateAsync(id, coachId, version)` (ép ghi dòng `Phases` để rowversion luôn tăng — ADR-f05a-phase-buoi-tap-003) → học viên Ended → 409 `phase.student_ended` → `UpdateInfo` + thay buổi/thực đơn/… → `PhaseOverlap.FindAsync` (409 `phase.overlaps`, chỉ so phase `Scheduled`/`Running` cùng chương trình qua `IPhaseRepository.ListPublishedInProgramAsync`) → `SaveChangesAsync` (`ConcurrencyConflictException` → 409 `phase.version_conflict`, `ReferenceConstraintException` → `PhaseWriteErrors`).
- `DeletePhase.cs`: chỉ `Draft` xoá được (409 `phase.not_draft`, "Chỉ xoá được phase Nháp.") — đã thoả BR-f06a-phat-hanh-vong-doi-029, không đổi.
- `PhaseErrors.cs`: `phase.not_found`, `phase.student_ended`, `phase.overlaps(name, from, to)`, `phase.version_required`, `phase.version_conflict`, `phase.not_draft`…; `Error` có `Extensions` (map ra ProblemDetails trong `Coaching.Api/Common/ResultExtensions.cs`).
- `Coaching.Api/Common/GlobalExceptionHandler.cs`: **mọi** `DomainException` → 400 (không có đường ra 409). Vì vậy lỗi "sai trạng thái" (409) phải trả từ handler, không ném từ Domain rồi để lọt ra ngoài (xem ADR-001).
- `AppDbContext` (`IUnitOfWork`): `SaveChangesAsync` dịch SQL 2601/2627 → `UniqueConstraintException`, rowversion → `ConcurrencyConflictException`; `ExecuteInTransactionAsync` chạy trong execution strategy (retry thì `ChangeTracker.Clear()`), commit khi `Result` thành công, rollback khi lỗi.
- `IAuditLog.Record(action, entityType, entityId, details)` (`Application/Abstractions/IAuditLog.cs`) → `Infrastructure/Audit/AuditLog.cs` thêm `AuditLogEntry` (bảng `AuditLogs`, cột `ActorUserId`/`ActorEmail` cho phép null, index `(EntityType, EntityId)`) vào unit of work hiện tại; actor lấy từ `ICurrentUser` (`Api/Auth/CurrentUser.cs`, đọc `HttpContext`). Chỉ `ChangeCoachingStatus` đang dùng; **chưa có chỗ nào đọc** `AuditLogs`.
- `IClock` (`Application/Abstractions/IClock.cs`) → `VietnamClock(TimeProvider)`: `Today` = ngày UTC+7. Test thay `TimeProvider` bằng `FakeTimeProvider` (`tests/Coaching.Acceptance/Support/AcceptanceContext.cs`, bắt đầu 01/11/2026, chỉ tiến không lùi — `StudentApi.MoveClockToAsync`).
- `Infrastructure/Emailing/EmailQueueWorker.cs`: khuôn `BackgroundService` + `IServiceScopeFactory`, đăng ký `AddHostedService` trong `Infrastructure/DependencyInjection.cs`. Chưa có job chạy theo giờ.
- Schema do Liquibase quản lý (`database/changelog/`, mới nhất `v0.8.0`; `Phases` tạo ở `v0.7.0/scripts/0001-phases.sql` với `Status nvarchar(20)`, index `(ProgramId, StartDate)`, `(StudentId, StartDate)`). Test dựng DB bằng Liquibase (`tests/Coaching.TestSupport/DatabaseFixture.cs`).
- Web admin `frontend/projects/admin/src/app/plans/`: `phase-list.component.ts` (màn Giáo án, badge `PHASE_STATUS_LABEL/TONE`, nút "Xoá phase" chỉ cho Draft, `readOnly` = học viên Ended), `phase-editor.component.{ts,html}` (`readOnly` chỉ theo coaching Ended, nút "Lưu nháp", `.draft-badge` hiện trạng thái), `plans.api.ts`, `plan.models.ts`; routes ở `frontend/projects/admin/src/app/app.routes.ts`.

### Kiến trúc tổng quan
Không thêm service hay integration ngoài. Thay đổi gói trong API hiện có (thêm một `BackgroundService` trong cùng process) + web admin + một changeset Liquibase.

```mermaid
flowchart LR
  W[web admin<br/>phase-publish / phase-editor / phase-list] -->|/api/admin/phases/...| C[PhasesController]
  C --> H[Publish / End / Unschedule / Save / Check handlers]
  C --> Q[GetPhase / ListPhases<br/>activation-on-read]
  H --> A[PhaseActivation.ActivateDueAsync]
  Q --> A
  J[PhaseActivationWorker<br/>PeriodicTimer 15'] --> A
  H & A --> L[(Programs UPDLOCK<br/>Phases + UX_Phases_ProgramId_Running<br/>AuditLogs)]
```

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f06a-phat-hanh-vong-doi-001` — Vòng đời là method nghiệp vụ của aggregate `Phase`; mỗi method kiểm trạng thái nguồn và ném `DomainException` mã `phase.*` khi sai:
  - `PhaseTransition Publish(DateOnly today, bool programHasRunning, bool startToday)` — chỉ từ `Draft` (`phase.publish_not_draft`, BR-001); `startToday && StartDate > today` → `StartDate = today` (lựa chọn "Phát hành ngay" của UI, ADR-013); còn điều kiện chặn (ADR-002) → `phase.not_publishable`; `StartDate <= today && programHasRunning` → `phase.publish_running_exists` (BR-013, OQ-05 — handler kiểm trước để trả 409 `phase.running_exists` có tên phase đang chạy); `StartDate <= today` → `Running` (BR-012, kể cả `EndDate < today` — BR-006, OQ-04); `StartDate > today` → `Scheduled` (BR-014).
  - `PhaseTransition Activate(DateOnly today, DateOnly newStart)` — chỉ từ `Scheduled` có `StartDate <= today`; `newStart` chỉ được là `today` hoặc `StartDate` (BR-025, `phase.next_start_invalid`) → `Running` (BR-015, 024). Việc chọn `newStart` khi chồng ngày (BR-026) nằm ở handler kết thúc (ADR-010), không ở Domain.
  - `PhaseTransition End(DateOnly today)` — chỉ từ `Running` (`phase.end_not_running`, BR-019, 022) → `Ended`, `EndedOn = today` (cột mới, BR-020). Không có method nào chuyển ra khỏi `Ended` (BR-022), không có gì tự gọi `End` (BR-021).
  - `PhaseTransition Unschedule()` — chỉ từ `Scheduled` (`phase.unschedule_not_scheduled`) → `Draft`, giữ nội dung và `StartDate` (BR-028, OQ-09).
  - `EnsureEditable()` — `Running`/`Ended` → `phase.not_editable` (BR-032, 033, OQ-11); gọi ở đầu `UpdateInfo`, `ReplaceSessions`, `ReplaceMenu`, `PinOriginalMenu`, `ReplaceSupplements`, `SetTargets`, `SetCheckInMetrics`. `CloneTo` không đổi (đọc nguồn, phase mới là Nháp — BR-033 ví dụ nhân bản).
  - `PhaseTransition` = `record(PhaseStatus From, PhaseStatus To, DateOnly StartDate, DateOnly? EndedOn)` để handler ghi audit (ADR-007).
  
  Vì `GlobalExceptionHandler` biến mọi `DomainException` thành 400, handler gọi các method chuyển trạng thái qua helper `PhaseLifecycle.Try(Func<PhaseTransition>)` (Application): bắt `DomainException` có mã thuộc `PhaseErrors.StateConflictCodes` (`phase.publish_not_draft`, `phase.end_not_running`, `phase.unschedule_not_scheduled`, `phase.not_editable`) và trả `Error(code, message, ErrorKind.Conflict)` → 409; mã khác để lọt ra 400 như mọi lỗi Domain.
  - **Lý do:** Invariant trạng thái nằm trong aggregate (CLAUDE.md, không anemic) và test được không cần DB; đặt `EnsureEditable` trong từng mutator thì không đường gọi nào (kể cả F06b sau này) sửa lén được phase đã chạy.
  - **Trade-off:** Mã lỗi trạng thái phải khai ở hai nơi (Domain ném, Application liệt kê để map 409); khoá bằng Application test "mỗi mã trong `StateConflictCodes` ra 409".

- `ADR-f06a-phat-hanh-vong-doi-002` — Điều kiện **chặn** phát hành là method Domain `IReadOnlyList<PublishBlocker> Phase.PublishBlockers()` trả **mọi** vi phạm, mỗi dòng `PublishBlocker(string Code, string Message, IReadOnlyList<string> Sessions)`: `no_sessions` — không buổi nào có `Weekday` (BR-003); `session_without_exercises` — nêu **mọi** buổi đã xếp thứ mà không có bài (BR-004); `session_unscheduled` — nêu mọi buổi `Weekday == null` (BR-005, OQ-01). `EndDate < today` **không** chặn (BR-006, OQ-04 — `PublishBlockers` không nhận `today`). Dùng chung cho kiểm tra trước phát hành, phát hành (BR-003…005) và lưu phase Đã lên lịch (`PhaseBlockers.ForScheduledSave` = 3 mã đầu, BR-031). **Cảnh báo** (không chặn, BR-008…011) là query Application `PublishReadiness` vì cần thư viện bài tập (ADR-006).
  - **Lý do:** Phát hành và lưu phase Đã lên lịch phải dùng đúng một định nghĩa "đủ buổi để phát hành"; trả danh sách thay vì lỗi đầu tiên để nêu được cả Pull và Legs (BR-004).
  - **Trade-off:** Một `DomainException` không mang được danh sách, nên handler gọi `PublishBlockers` trước rồi trả `Error` 400 `phase.not_publishable` với `Extensions["issues"]`; `Publish` vẫn tự kiểm lại (phòng thủ, trùng một lần duyệt buổi — rẻ).

- `ADR-f06a-phat-hanh-vong-doi-003` — Bất biến liên aggregate (tối đa 1 `Running`/chương trình; phase `Scheduled`/`Running` không chồng ngày) kiểm ở handler, **trong một transaction có khoá cấp chương trình**: mọi lệnh đổi trạng thái (phát hành, kết thúc, thu hồi, lưu phase Đã lên lịch, tự chuyển) chạy trong `IUnitOfWork.ExecuteInTransactionAsync`, bước đầu sau khi biết `ProgramId` là `IPhaseRepository.LockProgramAsync(programId)` = `SELECT [Id] FROM [Programs] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = @id`; sau khoá mới đọc các phase khác của chương trình (`ListInProgramForUpdateAsync`, tracked). Lưới an toàn ở DB: filtered unique index `UX_Phases_ProgramId_Running ON Phases(ProgramId) WHERE Status = 'Running'`; vi phạm (`UniqueConstraintException`) → 409 `phase.conflict`. Rowversion của phase đang thao tác vẫn so với `version` client gửi (`GetForUpdateAsync`) → 409 `phase.version_conflict` như hiện tại.
  - **Lý do:** Rowversion từng phase không chặn được hai phase **khác nhau** cùng lên Running hay cùng lên lịch chồng ngày (NFR-002); khoá dòng `Programs` tuần tự hoá mọi thao tác vòng đời của một chương trình mà không cần cột mới, còn unique index bảo đảm bất biến kể cả khi có đường ghi quên khoá.
  - **Trade-off:** Thao tác vòng đời của cùng một chương trình chạy nối tiếp (vô hại — một coach, vài thao tác/ngày); chồng ngày không có lưới ở DB (không biểu diễn được bằng index) nên chỉ dựa vào khoá — mọi đường ghi `Scheduled`/`Running` bắt buộc đi qua khoá (Domain test + review checklist).

- `ADR-f06a-phat-hanh-vong-doi-004` — Quy tắc chọn phase tự chạy là domain service thuần `PhaseSchedule.NextToActivate(IReadOnlyList<Phase> programPhases, DateOnly today) : Phase?` (Domain): null nếu có phase `Running`; ngược lại phase `Scheduled` có `StartDate <= today` sớm nhất (rồi theo `Id`) (BR-015, 016, 017). Application service `PhaseActivation` có hai lối vào: (a) `ActivateDue(programPhases, today, coachingStatus)` — trong transaction và khoá **đang có** của handler gọi nó, áp lên phase đã nạp (thấy cả thay đổi chưa lưu, ví dụ phase vừa `End`); (b) `RunAsync(programId, ct)` — tự mở transaction + khoá + nạp + `ActivateDue` + `SaveChanges`; idempotent (lần hai không còn phase đến hạn → không ghi gì). Không chạy khi học viên coaching `Ended` (BR-018, OQ-06); `Paused` vẫn chạy. "Hôm nay" luôn là `IClock.Today` (giờ Việt Nam, NFR-004).
  - **Lý do:** Một hàm chọn duy nhất cho worker, đọc, phát hành, kết thúc và lưu nên kết quả không phụ thuộc đường nào chạy trước; khoá + "không còn phase đến hạn" làm lần chạy lặp/đồng thời không chuyển lần hai và không ghi lịch sử lần hai (NFR-001).
  - **Trade-off:** Hai lối vào phải cùng gọi `NextToActivate`; Application test cho cả hai.

- `ADR-f06a-phat-hanh-vong-doi-005` — `RunAsync` được gọi từ ba nơi: (1) `PhaseActivationWorker` (`BackgroundService`, Infrastructure) — chạy một lần lúc khởi động rồi mỗi 15 phút bằng `PeriodicTimer(interval, TimeProvider)`; mỗi vòng lấy `IPhaseRepository.ListProgramsWithDueScheduledAsync(today)` (`SELECT DISTINCT ProgramId … WHERE Status='Scheduled' AND StartDate <= @today`, không lọc coach — chạy dưới danh nghĩa Hệ thống) rồi gọi `RunAsync` từng chương trình trong scope riêng, lỗi một chương trình chỉ log Warning; cấu hình `PhaseActivation:Enabled` (mặc định `true`, test đặt `false`) và `PhaseActivation:IntervalMinutes` (15). (2) **Khi đọc**: `ListPhasesHandler` — danh sách có phase `Scheduled` với `StartDate <= today` thì `RunAsync` rồi đọc lại; `GetPhaseHandler` — phase đang xem `Scheduled` và `StartDate <= today` thì `RunAsync` rồi nạp lại. (3) Trong transaction của phát hành và lưu phase Đã lên lịch (lối vào (a)). Kết thúc **không** đi qua `ActivateDue`: handler tự chọn phase kế tiếp bằng `PhaseSchedule.NextToActivate` rồi gọi `Phase.Activate` với ngày bắt đầu coach chọn, lịch sử ghi dưới danh nghĩa coach (ADR-f06a-phat-hanh-vong-doi-010); phase vừa `End` được lưu trước khi kích hoạt phase kế tiếp.
  - **Lý do:** Render/VPS có thể ngủ hay khởi động lại qua 00:00, nên worker chỉ là "tới sớm"; tính lại khi đọc bảo đảm coach luôn thấy trạng thái đúng quy tắc (BR-015 ví dụ 07:00, NFR-001) mà không phải giờ máy chủ.
  - **Trade-off:** GET có thể ghi DB (một lần cho mỗi phase đến hạn, sau đó điều kiện nhanh luôn false); đường đọc khác (dashboard P3, phía học viên P4) phải gọi cùng `RunAsync` hoặc chấp nhận trễ tới 15 phút — ghi ở §7.

- `ADR-f06a-phat-hanh-vong-doi-006` — Cảnh báo thiếu video xét theo thư viện hiện tại (OQ-02 đề xuất a): `PublishReadiness` nạp `IExerciseRepository.ListByIdsAsync(coachId, exerciseIds)` (một truy vấn, gồm cả bài đang ẩn — "còn trong thư viện"); bài còn → dùng `Exercise.VideoUrl`, không còn → dùng `Snapshot.VideoUrl`; một cảnh báo cho mỗi `ExerciseId` (BR-008, bài lặp ở 3 buổi → 1 cảnh báo). Khi phát hành, handler gọi `Phase.FillMissingVideos(Func<Guid, string?> libraryVideo)` (Domain, chỉ gọi được ở `Draft` trước `Publish`): bản chụp nào `VideoUrl == null` mà thư viện có thì chép sang (`SessionExercise.FillVideo(url)` internal) — không đổi trường nào khác của bản chụp.
  - **Lý do:** Coach bấm "Thêm video" sửa thư viện; nếu chỉ xét bản chụp thì cảnh báo không bao giờ hết và học viên không nhận video (spec OQ-02).
  - **Trade-off:** Đây là lần duy nhất bản chụp lấy lại dữ liệu từ thư viện sau khi thêm bài; giới hạn ở đúng trường `VideoUrl` đang rỗng để không phá nguyên tắc bản chụp (CLAUDE.md).

- `ADR-f06a-phat-hanh-vong-doi-007` — Lịch sử dùng `IAuditLog` sẵn có, `EntityType = "Phase"`, `EntityId = phase.Id`, `Action` ∈ `phase.published` (Draft→Scheduled|Running), `phase.activated` (Scheduled→Running), `phase.ended` (Running→Ended), `phase.unscheduled` (Scheduled→Draft), `phase.scheduled_edited` (lưu phase Scheduled, BR-035); `Details` = JSON `{"from","to","startDate","endedOn"}` (`System.Text.Json`, ngày `yyyy-MM-dd`, `scheduled_edited` có `from = to = "Scheduled"`). Thêm vào `IAuditLog` đúng một method `RecordSystem(action, entityType, entityId, details)` ghi `ActorUserId = null`, `ActorEmail = null`; quy ước **actor null = "Hệ thống"**. `phase.activated` do (a) worker/đọc/sau phát hành/sau lưu ghi bằng `RecordSystem`; do kết thúc phase trước (BR-024) ghi bằng `Record` (coach — coach đã chọn ngày bắt đầu). Đọc: port mới `IPhaseHistoryReader.ListAsync(phaseId)` (Application) → `Infrastructure/Audit/PhaseHistoryReader.cs` (`AuditLogs` theo index `(EntityType, EntityId)`, left join `Coaches` theo `UserId` để lấy `DisplayName`), endpoint `GET /api/admin/phases/{id}/history`.
  - **Lý do:** Bảng và cách ghi cùng unit of work đã có (BR-034 "không đổi gì thì không có dòng" tự thoả vì rollback); job không có `HttpContext` nên cần đường ghi actor rõ ràng thay vì để null "vô tình".
  - **Trade-off:** "Hệ thống" suy từ null nên mọi chỗ ghi audit sau này phải luôn có user (đúng với mọi request đã xác thực hiện nay); chưa có UI lịch sử (F10).

- `ADR-f06a-phat-hanh-vong-doi-008` — Lưu phase (`PUT /api/admin/phases/{id}`, `SavePhaseHandler`) theo trạng thái: `Draft` như cũ (không khoá, không audit — BR-035 ví dụ 2); `Scheduled` → chạy trong transaction + `LockProgramAsync`, sau khi áp thay đổi thì kiểm `PhaseBlockers.ForScheduledSave` (400 `phase.not_publishable` + `issues`, BR-031) và `PhaseOverlap` (409 `phase.overlaps`, BR-007 khi đổi ngày), ghi `phase.scheduled_edited` (BR-035), rồi `PhaseActivation.ActivateDue` (đổi ngày bắt đầu về hôm nay khi chương trình không có phase chạy → Running, BR-015 ví dụ 4) trước `SaveChanges`; `Running`/`Ended` → 409 `phase.not_editable` (từ `EnsureEditable` qua `PhaseLifecycle`, BR-032, 033).
  - **Lý do:** OQ-10 đề xuất (a) — học viên chưa thấy phase Đã lên lịch nên sửa trực tiếp được, miễn kết quả vẫn đủ điều kiện như lúc phát hành và không chồng ngày.
  - **Trade-off:** Lưu Draft và Scheduled đi hai nhánh trong một handler; nhánh Scheduled thêm 1 truy vấn khoá + 1 truy vấn phase cùng chương trình (vẫn trong NFR-006).

- `ADR-f06a-phat-hanh-vong-doi-009` — Học viên coaching `Ended`: phát hành → 409 `phase.student_ended` (BR-002, cùng mã F05a); thu hồi và lưu → 409 `phase.student_ended` (giữ nguyên quy tắc F05a "không sửa phase nào"); phase Đã lên lịch không tự chạy (BR-018, ADR-004); **kết thúc phase Đang chạy vẫn được** (dọn dẹp — quyết định kỹ thuật, spec không nói, xem OQ-T1) nhưng không kích hoạt phase kế tiếp. `PendingActivation` và `Paused` không ảnh hưởng (BR-002 ví dụ).
  - **Lý do:** Kết thúc coaching không tự kết thúc phase (phase không tự kết thúc — BR-021), nên phải còn một đường để coach đóng phase đang chạy của học viên đã nghỉ.
  - **Trade-off:** Một ngoại lệ so với "học viên Ended thì không đụng phase"; nếu PO không đồng ý thì chỉ bỏ một nhánh ở `EndPhaseHandler`.

- `ADR-f06a-phat-hanh-vong-doi-010` — Kết thúc phase là **một** transaction (NFR-003): kiểm `nextStart` ∈ {`"today"`, `"scheduled"`, null = `"today"`} trước mọi thứ (khác → 400 `phase.next_start_invalid`, BR-025 ví dụ 09/12) → khoá chương trình → `phase.End(today)` → `next = PhaseSchedule.NextToActivate(phasesĐãNạp, today)` (phase vừa End không còn Running trong bộ nhớ) → nếu có `next` và học viên không Ended: chọn `start` = `next.StartDate` khi `nextStart == "scheduled"`; khi `"today"` (hoặc null) thì thử khoảng `[today, today + 7×Weeks − 1]` với các phase `Scheduled` còn lại, **bỏ qua phase vừa kết thúc và chính `next`** (`PhaseOverlap.Find` trên danh sách đã nạp, tham số `exceptIds`) — không chồng → `start = today`; chồng → `start = next.StartDate` và ghi nhận `keptScheduledStart = true` + tên phase bị chồng (BR-026, OQ-08: không từ chối) → `next.Activate(today, start)` (BR-024, 025) → audit `phase.ended` (details có `reason` nếu có) + `phase.activated` (actor = coach, OQ-T3) → `SaveChanges`. Phase `Scheduled` có `StartDate > today` không bị đụng (BR-027). Body có `reason?` tuỳ chọn: trim, rỗng → null, > 500 ký tự → 400 `phase.end_reason_too_long` (BR-023, OQ-07).
  - **Lý do:** `ListPublishedInProgramAsync` đọc DB (AsNoTracking) nên vẫn thấy phase đang kết thúc là Running với khoảng ngày dự kiến cũ — không loại trừ nó thì kết thúc sớm rồi cho phase kế bắt đầu hôm nay sẽ bị báo chồng ngày sai.
  - **Trade-off:** Chồng ngày của bước này so trên danh sách đã nạp (tracked, sau khoá) thay vì truy vấn riêng như `PhaseOverlap.FindAsync`; thêm một overload nhận danh sách.

- `ADR-f06a-phat-hanh-vong-doi-011` — API (cùng `PhasesController`, AdminOnly): `GET /api/admin/phases/{id}/publish-check` (lỗi chặn + cảnh báo + mục đạt + xem trước), `POST /api/admin/phases/{id}/publish` `{ version, startToday? }`, `POST /api/admin/phases/{id}/end` `{ version, nextStart?, reason? }` (trả `200 EndPhaseResultDto`), `POST /api/admin/phases/{id}/unschedule` `{ version }`, `GET /api/admin/phases/{id}/history`; `publish`/`unschedule` trả `200 PhaseDetailDto` mới (có `version` mới). `PhaseListItemDto` và `PhaseDetailDto` thêm `endedOn` (nullable). Lệnh dùng `version` bắt buộc như `PUT` (thiếu → 400 `phase.version_required`, cũ → 409 `phase.version_conflict`).
  - **Lý do:** Mỗi chuyển trạng thái là một use case có tên nghiệp vụ (CQRS nhẹ, một handler + validator) thay vì `PATCH status`; trả `PhaseDetailDto` để màn soạn/phát hành cập nhật version mà không cần GET lại.
  - **Trade-off:** Năm route mới; `publish-check` chỉ đọc (không gọi `RunAsync`) nên "chương trình đang có phase chạy" trong xem trước có thể trễ so với lúc bấm phát hành — `publish` luôn tính lại sau khoá.

- `ADR-f06a-phat-hanh-vong-doi-012` — Changeset Liquibase `v0.9.0` (theo khuôn `v0.8.0`: `changelog.xml` + `0001-phase-lifecycle.xml` + `scripts/0001-phase-lifecycle.sql` + `rollback/0001-phase-lifecycle.rollback.sql` + changeset tag `v0.9.0`, include vào `db.changelog-master.xml`): `ALTER TABLE Phases ADD EndedOn date NULL`; `CREATE UNIQUE INDEX UX_Phases_ProgramId_Running ON Phases(ProgramId) WHERE Status = 'Running'`; `CREATE INDEX IX_Phases_Status_StartDate ON Phases(Status, StartDate) INCLUDE (ProgramId)` cho truy vấn của worker; `CHECK CK_Phases_EndedOn ((Status = 'Ended' AND EndedOn IS NOT NULL) OR (Status <> 'Ended' AND EndedOn IS NULL))`. EF: `PhaseConfiguration` map `EndedOn` (không khai index — schema do Liquibase).
  - **Lý do:** Ngày kết thúc thực tế khác ngày kết thúc dự kiến (BR-020) nên phải lưu; index lọc là lưới cho NFR-002; mọi phase hiện có là Draft nên không cần script dữ liệu.
  - **Trade-off:** F10 thêm `Paused` phải đổi filter index thành `Status IN ('Running','Paused')` (một changeset nhỏ, ghi ở §7).

- `ADR-f06a-phat-hanh-vong-doi-013` — UI admin: route mới `/hoc-vien/:id/giao-an/:phaseId/phat-hanh` (component mới `phase-publish.component`, bám prototype `AdPhatHanh`), nút "Xem trước và phát hành" trên màn Soạn khi phase Nháp; màn Soạn mở sửa cho phase Đã lên lịch (+ "Thu hồi về nháp"), chỉ đọc cho Đang chạy/Kết thúc; màn Giáo án thêm "Kết thúc phase" với panel xác nhận inline. Chi tiết ở mục UI.
  - **Lý do:** Prototype có màn riêng mở từ màn Soạn; route đặt tiếng Việt dưới `/hoc-vien/:id/giao-an/:phaseId/…` theo ADR-f02-ho-so-hoc-vien-008 thay cho gợi ý `/students/:id/phases/:phaseId/publish` trong CLAUDE.md.
  - **Trade-off:** Không có lối mở màn phát hành từ màn Giáo án (chỉ từ màn Soạn, như prototype).

### Component Design
- **Domain** `backend/src/Coaching.Domain/Plans/`:
  - sửa `Phase.cs` — `EndedOn : DateOnly?`; `Publish`, `Activate`, `End`, `Unschedule`, `EnsureEditable` (gọi trong mọi mutator), `PublishBlockers()`, `FillMissingVideos(...)` (ADR-001, 002, 006).
  - tạo mới `PhaseTransition.cs` (record), `PublishBlocker.cs` (record + hằng mã), `PhaseSchedule.cs` (domain service `NextToActivate`, ADR-004).
  - sửa `SessionExercise.cs` — `internal void FillVideo(string url)` (chỉ khi `Snapshot.VideoUrl` null).
  - sửa `IPhaseRepository.cs` — `LockProgramAsync(programId)`, `ListInProgramForUpdateAsync(programId)` (tracked, chỉ dòng Phases), `ListProgramsWithDueScheduledAsync(today)`; sửa `IProgramRepository.cs` — `GetAsync(programId)` (không lọc coach, chỉ cho Hệ thống).
- **Application** `backend/src/Coaching.Application/`:
  - sửa `Abstractions/IAuditLog.cs` — `RecordSystem(...)` (ADR-007).
  - tạo mới `Plans/PhaseLifecycle.cs` (map mã trạng thái → 409, ADR-001), `Plans/PhaseAudit.cs` (ghi `phase.*` + JSON details), `Plans/PhaseActivation.cs` (ADR-004/005), `Plans/IPhaseHistoryReader.cs` (port), `Plans/PublishReadiness.cs` (cảnh báo + mục đạt + xem trước, ADR-006).
  - tạo mới `Plans/Commands/PublishPhase.cs`, `EndPhase.cs`, `UnschedulePhase.cs` (command + handler mỗi file, theo khuôn `ClonePhase.cs`; kiểm đầu vào nằm trong handler như các lệnh phase hiện có); `Plans/Queries/GetPublishCheck.cs`, `GetPhaseHistory.cs`.
  - sửa `Plans/Commands/SavePhase.cs` (nhánh Scheduled/Running/Ended, ADR-008), `Plans/Queries/ListPhases.cs` + `GetPhase.cs` (activation-on-read, ADR-005), `Plans/PhaseOverlap.cs` (overload danh sách + `exceptIds`, ADR-010), `Plans/PhaseErrors.cs` (mã mới — bảng API), `Plans/PhaseDtos.cs` (`EndedOn`, `PublishCheckDto`, `PhaseHistoryItemDto`), `DependencyInjection.cs` (đăng ký handler + `PhaseActivation`).
- **Infrastructure** `backend/src/Coaching.Infrastructure/`:
  - sửa `Audit/AuditLog.cs` (`RecordSystem`); tạo mới `Audit/PhaseHistoryReader.cs`.
  - sửa `Persistence/Repositories/PhaseRepository.cs` (3 method mới; `LockProgramAsync` dùng `db.Database.ExecuteSqlInterpolatedAsync` — yêu cầu đang có transaction, ném `InvalidOperationException` nếu không), `Persistence/Repositories/ProgramRepository.cs` (`GetAsync`), `Persistence/Configurations/PhaseConfiguration.cs` (`EndedOn`).
  - tạo mới `Plans/PhaseActivationWorker.cs` + `Plans/PhaseActivationOptions.cs`; sửa `DependencyInjection.cs` (`AddHostedService<PhaseActivationWorker>`, options, `IPhaseHistoryReader`).
- **Api** sửa `backend/src/Coaching.Api/Controllers/Admin/PhasesController.cs` — 5 action mới (ADR-011); `appsettings.json` thêm khối `PhaseActivation`.
- **Database** tạo mới `database/changelog/v0.9.0/…`; sửa `database/changelog/db.changelog-master.xml` (ADR-012).
- **Web admin** `frontend/projects/admin/src/app/`:
  - tạo mới `plans/phase-publish.component.{ts,html,scss,spec.ts}` (màn AdPhatHanh), `plans/phase-end-panel.component.{ts,spec.ts}` (*suy ra* — panel kết thúc inline).
  - sửa `plans/plans.api.ts` (`publishCheck`, `publishPhase`, `endPhase`, `unschedulePhase`), `plans/plan.models.ts` (`PublishCheck`, `PublishBody`, `EndPhaseBody`, `endedOn`, `vietnamTodayIso()`, `PHASE_LOCK_NOTICE`), `plans/phase-editor.component.{ts,html,scss}` (nút phát hành, thu hồi, chỉ đọc theo trạng thái), `plans/phase-list.component.ts` (hành động Kết thúc, ngày kết thúc thực tế), `app.routes.ts` (route `phat-hanh`).

### API Contracts
| Method + route | Body / query | Thành công | BR / NFR |
|---|---|---|---|
| `GET /api/admin/phases/{id}/publish-check` | — | `200 PublishCheckDto` | 001–011, NFR-005, 006 |
| `POST /api/admin/phases/{id}/publish` | `{ version, startToday?: bool }` (mặc định `false`) | `200 PhaseDetailDto` (`status` = `Scheduled` hoặc `Running`) | 001–007, 012–014, 034 |
| `POST /api/admin/phases/{id}/end` | `{ version, nextStart?: "today" \| "scheduled", reason?: string }` (null = `"today"`; `reason` ≤ 500 ký tự) | `200 EndPhaseResultDto` | 019–027, 034, NFR-003 |
| `POST /api/admin/phases/{id}/unschedule` | `{ version }` | `200 PhaseDetailDto` (`status = Draft`) | 028, 034 |
| `GET /api/admin/phases/{id}/history` | — | `200 PhaseHistoryItemDto[]` (cũ → mới) | 034, 035 |
| `PUT /api/admin/phases/{id}` | không đổi | Draft như cũ; Scheduled kiểm thêm (ADR-008); Running/Ended → 409 | 030–033, 035 |
| `GET /api/admin/students/{studentId}/phases`, `GET /api/admin/phases/{id}` | không đổi | thêm `endedOn`; tính lại tự chuyển khi đọc (ADR-005) | 015–018, NFR-001 |
| `DELETE /api/admin/phases/{id}` | không đổi | 409 `phase.not_draft` cho Scheduled/Running/Ended | 029 |

```
// PublishCheckDto — "items" theo thứ tự hiển thị; level: "ok" | "warn" | "block"
{ phaseId, phaseName, status, version,
  today: "yyyy-MM-dd",                    // IClock.Today (giờ VN) — UI dùng để chọn lựa chọn "Khi nào phát hành"
  startDate, endDate, weeks, sessionsPerWeek,
  programHasRunning: bool, runningPhaseName: string | null,
  canPublish: bool,                       // = không có item "block"
  items: [ { level, code, text, sessions: string[], exerciseId: string | null } ],
  preview: { date: "yyyy-MM-dd",          // = max(startDate, today) — ngày học viên mở app đầu tiên
             session: { name, exerciseCount, durationMinutes: number | null } | null,
             goal: string | null } }

// codes của items:
//  block: "publish_not_draft" (001) | "student_ended" (002) | "no_sessions" (003) | "session_without_exercises" (004)
//         | "session_unscheduled" (005) | "overlaps" (007)
//         | "running_exists" (013 — startDate <= today và chương trình có phase Đang chạy: "Phase {runningPhaseName} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.")
//  warn:  "exercise_without_video" (008, exerciseId = bài; một item/bài) | "sessions_mismatch" (009, "Lịch mới xếp 4/5 buổi mỗi tuần")
//         | "menu_empty" (010) | "checkin_none" (011)
//  ok:    "schedule_ok" ("Lịch đủ {n} buổi mỗi tuần, {w} tuần") | "menu_ok" ("Thực đơn {k} bữa") | "checkin_ok" ("Chỉ tiêu check-in: bước, ngủ, cân nặng")

// PhaseHistoryItemDto
{ occurredAt: "yyyy-MM-ddTHH:mm:ss+07:00", action: "phase.published" | "phase.activated" | "phase.ended" | "phase.unscheduled" | "phase.scheduled_edited",
  from: PhaseStatus | null, to: PhaseStatus | null, startDate: "yyyy-MM-dd" | null, endedOn: "yyyy-MM-dd" | null,
  bySystem: bool, actorName: string,     // actorName = Coach.DisplayName, hoặc "Hệ thống" khi bySystem
  reason: string | null }                 // chỉ phase.ended (BR-023)

// EndPhaseResultDto
{ phase: PhaseDetailDto,                  // phase vừa kết thúc (version mới)
  next: { phaseId, phaseName, startDate: "yyyy-MM-dd",
          keptScheduledStart: bool,       // true = chọn/mặc định hôm nay nhưng chồng phase sau nữa → giữ ngày hẹn (BR-026)
          overlapsPhaseName: string | null } | null }
```

Lỗi (thứ tự kiểm từ trên xuống; câu chữ server trả, web hiện bằng `problemTitle`):

| HTTP | Mã | Câu chữ | Lệnh | BR / NFR |
|---|---|---|---|---|
| 401/403 | — | — (học viên gọi `/api/admin/*`) | mọi | NFR-005 |
| 400 | `phase.version_required` | (có sẵn) | publish, end, unschedule | — |
| 400 | `phase.next_start_invalid` | "Ngày bắt đầu phase kế tiếp chỉ có thể là hôm nay hoặc ngày đã hẹn." | end | 025 |
| 400 | `phase.end_reason_too_long` | "Lý do kết thúc tối đa 500 ký tự." | end | 023 |
| 404 | `phase.not_found` | (có sẵn) — phase không có hoặc của coach khác | mọi | NFR-005 |
| 409 | `phase.publish_not_draft` | "Chỉ phát hành được phase Nháp." | publish | 001 |
| 409 | `phase.end_not_running` | "Chỉ kết thúc được phase đang chạy." | end | 019, 022 |
| 409 | `phase.unschedule_not_scheduled` | "Chỉ thu hồi được phase đã lên lịch." | unschedule | 028 |
| 409 | `phase.not_editable` | "Phase đang chạy chỉ xem được, chưa sửa được." / "Phase đã kết thúc, không sửa được." | PUT | 032, 033 |
| 409 | `phase.student_ended` | (có sẵn) | publish, unschedule, PUT (end: không — ADR-009) | 002 |
| 400 | `phase.not_publishable` | "Phase chưa đủ điều kiện phát hành." + `issues: [{ code, text, sessions[] }]`, ví dụ `{ "code": "session_without_exercises", "text": "Buổi Pull, Legs chưa có bài.", "sessions": ["Pull","Legs"] }` | publish, PUT (Scheduled) | 003–005, 031 |
| 409 | `phase.overlaps` | (có sẵn) "Trùng ngày với phase {tên} ({dd/MM}–{dd/MM})." | publish, PUT (Scheduled) | 007 |
| 409 | `phase.running_exists` | "Phase {tên} đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay." | publish (sau `overlaps`) | 013 |
| 409 | `phase.version_conflict` | (có sẵn) | publish, end, unschedule, PUT | — |
| 409 | `phase.conflict` | "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại." (vi phạm `UX_Phases_ProgramId_Running`) | publish, end, PUT, tự chuyển | NFR-002 |

`phase.overlaps` của bước phát hành giữ đúng câu chữ F05a (feature: "chồng ngày phase "Phase 2" từ "10/11/2026" đến "07/12/2026"" — step so `code` và tên/khoảng ngày trong `title`).

### Data Model / Database Changes
`database/changelog/v0.9.0/scripts/0001-phase-lifecycle.sql` (tạo mới):
```sql
-- v0.9.0-0001: vòng đời phase (F06a)
-- @BR-f06a-phat-hanh-vong-doi-020: ngày kết thúc thực tế (giờ VN), chỉ có khi Ended
ALTER TABLE [Phases] ADD [EndedOn] date NULL;
GO
ALTER TABLE [Phases] ADD CONSTRAINT [CK_Phases_EndedOn]
    CHECK (([Status] = 'Ended' AND [EndedOn] IS NOT NULL) OR ([Status] <> 'Ended' AND [EndedOn] IS NULL));
GO
-- @ADR-f06a-phat-hanh-vong-doi-003 NFR-f06a-phat-hanh-vong-doi-002: tối đa một phase Đang chạy mỗi chương trình
CREATE UNIQUE INDEX [UX_Phases_ProgramId_Running] ON [Phases] ([ProgramId]) WHERE [Status] = 'Running';
GO
-- @ADR-f06a-phat-hanh-vong-doi-005: worker tìm chương trình có phase Đã lên lịch đến hạn
CREATE INDEX [IX_Phases_Status_StartDate] ON [Phases] ([Status], [StartDate]) INCLUDE ([ProgramId]);
GO
```
`rollback/0001-phase-lifecycle.rollback.sql`: `DROP INDEX IF EXISTS [IX_Phases_Status_StartDate]`, `[UX_Phases_ProgramId_Running]` ON `[Phases]`; `ALTER TABLE [Phases] DROP CONSTRAINT IF EXISTS [CK_Phases_EndedOn]`; `DROP COLUMN IF EXISTS [EndedOn]`. `changelog.xml` của v0.9.0 include `0001-phase-lifecycle.xml` rồi changeset `v0.9.0-tag` (`tagDatabase v0.9.0`); master include `v0.9.0/changelog.xml`. Không cần script dữ liệu (mọi phase hiện có là Draft — F05 chưa có đường chuyển trạng thái). `AuditLogs` không đổi schema.

### Data Flow
Phát hành (cũng là khuôn của kết thúc/thu hồi/lưu Scheduled):
```mermaid
sequenceDiagram
  participant W as phase-publish (web)
  participant C as PhasesController
  participant H as PublishPhaseHandler
  participant R as PhaseRepository
  participant D as SQL Server
  W->>C: GET /phases/{id}/publish-check
  C-->>W: PublishCheckDto (items, preview, today)
  W->>C: POST /phases/{id}/publish {version, startToday}
  C->>H: HandleAsync
  H->>D: BEGIN TRAN (ExecuteInTransactionAsync)
  H->>R: GetForUpdateAsync(id, coach, version) → học viên (Ended? 409)
  H->>R: LockProgramAsync(programId) — UPDLOCK,HOLDLOCK trên Programs
  H->>R: ListInProgramForUpdateAsync(programId) (tracked, sau khoá)
  H->>H: PhaseLifecycle.Try(Draft?) → PublishBlockers → overlap (bỏ qua chính nó) → FillMissingVideos → Publish(today, hasRunning, startToday)
  H->>H: PhaseAudit phase.published → PhaseActivation.ActivateDue (không đổi gì khi vừa publish Running)
  H->>D: SaveChanges (rowversion check, UX_Phases_ProgramId_Running) → COMMIT
  C-->>W: 200 PhaseDetailDto
```
- Kết thúc: `End` → `NextToActivate` → `Activate(today, newStart)` → overlap với các Scheduled còn lại, bỏ phase vừa kết thúc (ADR-010) → 2 dòng audit → `SaveChanges` (một transaction, NFR-003).
- Tự chuyển (worker/đọc): `RunAsync(programId)` = BEGIN → khoá → nạp phase chương trình + học viên (`IProgramRepository.GetAsync` → `IStudentRepository.GetAsync(studentId, program.CoachId)`) → `NextToActivate` null → rollback, không ghi gì; có → `Activate(today, phase.StartDate)` + `RecordSystem phase.activated` → COMMIT. Lần chạy thứ hai/đồng thời chờ khoá rồi thấy không còn phase đến hạn (NFR-001).
- Đọc danh sách: `ListByStudentAsync` → có dòng `Scheduled` với `StartDate <= today` → `RunAsync` → đọc lại (tối đa 1 lần).
- Mọi bước nạp dữ liệu nằm **trong** delegate của `ExecuteInTransactionAsync`: execution strategy có thể chạy lại delegate sau `ChangeTracker.Clear()`, nên nạp bên ngoài sẽ mất entity đang theo dõi.
- `UniqueConstraintException` trong `SaveChanges` của bất kỳ đường nào ở trên → rollback → 409 `phase.conflict` (handler) / log Warning (worker).

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html`, page key `AdPhatHanh` (màn "Xem trước và phát hành"). Màn Soạn (`AdSoanGiaoAn`) và màn Giáo án không có trạng thái Đã lên lịch/Đang chạy/Kết thúc trong prototype — phần đó ghi *(suy ra)*, dựng từ pattern và token đang dùng ở `phase-editor` / `phase-list`. Breakpoint 880px; kiểm ở 390px và ≥ 1280px.

**1. Màn "Xem trước và phát hành"** — `phase-publish.component`, route `/hoc-vien/:id/giao-an/:phaseId/phat-hanh` (title "Phát hành phase — Khu vực coach"). Mở bằng nút "Xem trước và phát hành" trên màn Soạn. Dữ liệu: `GET …/publish-check` lúc mở (và lại sau mỗi lần phát hành lỗi). Copy đúng inline style của prototype:
- *PO chốt 05/12*: ngày bắt đầu sau hôm nay mà coach chọn "Phát hành ngay" → khung điện thoại đổi theo lựa chọn: dùng `previewToday` của `publish-check` (ngày = hôm nay, buổi theo thứ của hôm nay trong lịch tuần mẫu; chỉ có khi `startDate > today`), tiêu đề "{tên phase} bắt đầu hôm nay". Lựa chọn khác dùng `preview`. Nhãn thẻ buổi: ngày xem trước = hôm nay → "Buổi hôm nay"; khác hôm nay → "Buổi ngày đầu" (*PO chốt 05/12*).
- `:host` = main admin: `padding: 28px clamp(16px, 3vw, 44px) 48px; display:flex; flex-direction:column; gap:22px`.
- Breadcrumb `nav[aria-label="Đường dẫn"]` 14px `var(--muted)`, gap 8px: "{tên học viên}" (→ `/hoc-vien/:id`) / "Soạn {tên phase}" (→ màn Soạn) / "Phát hành" (`var(--ink)`).
- H1 "Xem trước và phát hành {tên phase}": Barlow Condensed 800, **43px**, `line-height:1.05`, margin 0 (< 880px: 38px theo CLAUDE.md).
- Thân: `display:flex; flex-wrap:wrap; gap:24px; align-items:flex-start`.
- **Cột xem trước** `section[aria-label="Xem trước như học viên"]` `flex: 0 0 360px; max-width:100%; gap:10px`: H2 "Học viên sẽ thấy trên điện thoại" 15px/600. Khung điện thoại: `border: 8px solid var(--ink); border-radius:36px; overflow:hidden; background:var(--bg); padding:18px 16px; gap:12px`, gồm:
  - dòng ngày 12px `var(--muted)`: "{Thứ …}, {dd/MM}" của `preview.date`;
  - tiêu đề Barlow 800 26px `line-height:1.15`, `margin:-8px 0 0`: `preview.date == today` → "{tên phase} bắt đầu hôm nay"; ngược lại "{tên phase} bắt đầu {dd/MM}" *(suy ra cho trường hợp tương lai)*; *PO ủy quyền 2026-12-15*: ngày bắt đầu đã qua (`startDate < today`, BR-012) → "{tên phase} đã bắt đầu {dd/MM ngày bắt đầu}, đang tuần {n}/{số tuần}" (n theo tuần thứ n = 7 ngày từ `startDate + 7(n-1)`); đã qua cả ngày kết thúc dự kiến (BR-006) → "{tên phase} đã bắt đầu {dd/MM}, đã qua ngày kết thúc dự kiến {dd/MM}". Không ghi "bắt đầu hôm nay" khi phase giữ ngày bắt đầu cũ;
  - thẻ buổi (`background:var(--primary); color:var(--onPrimary); border-radius:12px; padding:14px; gap:6px`): "Buổi hôm nay" 12px/600, tên buổi Barlow 800 29px `line-height:1`, "{n} bài, khoảng {phút} phút" 13px (thiếu thời lượng → "{n} bài"). `preview.session == null` → thẻ thay bằng "Ngày nghỉ" *(suy ra)* cùng khung;
  - thẻ mục tiêu (`background:var(--surface); border:1px solid var(--line); border-radius:14px; padding:12px; gap:4px`): "Mục tiêu {tên phase}" 12px `var(--muted)`, nội dung 13px `line-height:1.5`; `goal == null` → ẩn thẻ;
  - **bỏ** thẻ "Thay đổi so với phase 2" (spec §5).
- **Cột phải** `flex: 999 1 420px; min-width:0; gap:16px`:
  - **"Kiểm tra trước khi phát hành"** — `section[aria-labelledby]` card `background:var(--surface); border:1px solid var(--line); border-radius:12px; padding:16px 18px; gap:10px`; H2 Barlow 700 24px. `ul` 14px gap 8px, mỗi `li` `display:flex; gap:10px; align-items:center` theo `items`: `ok` → svg check 16×16 stroke 2.5 màu `var(--ok)`; `warn` → chấm tròn 16px `background:var(--warn)`; `block` → chấm tròn 16px `background:var(--alert)` *(suy ra — prototype không có dòng chặn)* + chữ. `exercise_without_video` kèm link "Thêm video" → `/thu-vien/bai-tap/{exerciseId}/sua`. Icon `aria-hidden`, mỗi dòng có chữ đủ nghĩa.
  - **"Khi nào phát hành"** — `fieldset` cùng kiểu card, `legend` Barlow 700 24px `padding:0 6px`. Mỗi lựa chọn là `label` `display:flex; gap:12px; align-items:flex-start; padding:12px 14px; border-radius:14px; font-size:15px`, chọn: `background:var(--soft); border:1.5px solid var(--primary)`, không chọn: `border:1px solid var(--line)`; `input[type=radio]` 18×18 `accent-color:var(--primary); margin:2px 0 0`; tiêu đề 600, mô tả 13px `var(--ink2)`. Lựa chọn theo `startDate` so với `today` (của server):
    - `startDate > today`: "Phát hành ngay" — "Học viên thấy {tên phase} từ hôm nay; ngày bắt đầu đổi thành {dd/MM/yyyy hôm nay}." *(suy ra — câu prototype "thấy … ngay khi phase 2 kết thúc" không còn đúng vì OQ-05)* → `startToday: true`, **ẩn khi `programHasRunning`** (OQ-T4); "Đặt ngày bắt đầu {dd/MM/yyyy}" — "Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày {dd/MM}." (mặc định chọn, như prototype `mode: 'hen'`) → `startToday: false`; "Giữ ở dạng nháp" — "Chưa phát hành, học viên chưa thấy."
    - `startDate <= today`: "Phát hành ngay" (mặc định, không đổi ngày) và "Giữ ở dạng nháp". Khi `programHasRunning` thì cũng ẩn "Phát hành ngay" (OQ-T4) — chỉ còn "Giữ ở dạng nháp", và server trả item `block` `running_exists` để coach biết lý do.
  - Nút chính đổi theo lựa chọn: "Phát hành ngay" / "Lên lịch phát hành" / "Lưu nháp" — `height:50px; padding:0 26px; border-radius:999px; border:0; background:var(--primary); color:var(--onPrimary)`, Barlow 700 20px; tắt khi `canPublish == false` (trừ "Lưu nháp") hoặc đang gửi. "Giữ ở dạng nháp" + "Lưu nháp" không gọi API (phase đã lưu ở màn Soạn) — chỉ hiện thông báo. Nút phụ "Quay lại soạn" (link, `height:50px; padding:0 22px; border-radius:999px; border:1px solid var(--field); color:var(--ink); font-weight:600`) → màn Soạn. Hàng nút `display:flex; flex-wrap:wrap; gap:10px`.
  - Thông báo xong `p[role=status]` `padding:12px 14px; border-radius:14px; background:var(--okBg); color:var(--okInk); font-size:14px`, theo **trạng thái server trả**: `Running` → "Đã phát hành {tên phase}."; `Scheduled` → "Đã lên lịch {tên phase}, bắt đầu {dd/MM/yyyy}."; nháp → "Đã lưu nháp {tên phase}.". Sau phát hành thành công, ẩn "Khi nào phát hành" và nút chính, nút phụ đổi thành "Về giáo án" *(suy ra)* (phase không còn là nháp).
  - Lỗi: `.msg role=alert` (cùng kiểu màn Soạn) hiện `problemTitle`; `phase.not_publishable` kèm danh sách `issues[].text`; `phase.version_conflict` kèm nút "Tải lại".
  - **Bỏ** khối "Phiên bản giáo án phase 2 đang chạy" (F06b).
- Mở màn khi phase không còn Nháp (vd. gõ URL) → chỉ hiện thông báo trạng thái + "Về giáo án" *(suy ra)*.

**2. Màn Soạn** — `phase-editor` *(suy ra trừ nút đầu)*:
- `Draft`: thêm nút "Xem trước và phát hành" (`.primary` 44px) cạnh "Lưu nháp" trong `.head-actions`. Có thay đổi chưa lưu → bấm thì hỏi qua `unsavedChangesGuard` hiện có (điều hướng sang route `phat-hanh`).
- `Scheduled`: sửa và "Lưu" như nháp (nút đổi chữ thành "Lưu thay đổi"); thêm nút "Thu hồi về nháp" (`.secondary`) → `window.confirm("Thu hồi {tên} về nháp? Học viên sẽ không nhận phase này cho tới khi phát hành lại.")` → `POST …/unschedule` → nạp lại. Dòng `.msg role=status` "Phase đã lên lịch, bắt đầu {dd/MM/yyyy}. Thay đổi được lưu ngay, phase vẫn đã lên lịch.". Lỗi `phase.not_publishable` hiện danh sách buổi như màn phát hành.
- `Running` / `Ended`: `readOnly` = học viên Ended **hoặc** `status ∈ {Running, Ended}`; mọi `fieldset.edit-area` tắt, ẩn "Lưu nháp"; `.msg role=status`: "Phase đang chạy chỉ xem được. Sửa giáo án đang chạy sẽ có ở bản cập nhật sau." / "Phase đã kết thúc ngày {dd/MM/yyyy}. Chỉ xem được." `.draft-badge` hiện nhãn trạng thái như hiện tại.

**3. Màn Giáo án** — `phase-list` *(suy ra)*:
- Dòng phase `Ended`: meta "{dd/MM–dd/MM} · {n} tuần · kết thúc {dd/MM}" (`endedOn`).
- Dòng phase `Running` (học viên chưa Ended hoặc Ended — ADR-009): nút "Kết thúc phase" kiểu `.secondary` 40px → mở `phase-end-panel` ngay dưới dòng (card `background:var(--surface); border:1px solid var(--line); border-radius:12px; padding:16px 18px; gap:10px`, `aria-labelledby` H3 "Kết thúc {tên phase}?" 15px/600). Không dùng `window.confirm` vì cần chọn ngày.
  - Câu 14px `var(--ink2)`: "Ngày kết thúc thực tế là hôm nay {dd/MM}. Phase đã kết thúc không mở lại được."
  - Nếu danh sách có phase `Scheduled` với `startDate <= vietnamTodayIso()` (phase sớm nhất) và học viên chưa Ended: thêm "Phase kế tiếp {tên} đã tới ngày hẹn {dd/MM}." và hai radio kiểu `label` của AdPhatHanh: "Bắt đầu hôm nay {dd/MM}" (mặc định) — "Tuần 1 tính từ hôm nay." → `nextStart: "today"`; "Giữ ngày đã hẹn {dd/MM}" — "Học viên vào thẳng tuần {n}." (n tính bằng `PhaseCalendar` phía client; *PO chốt 05/12*: n = 1 → "Học viên vẫn ở tuần 1, đã qua {số ngày} ngày.") → `"scheduled"`. Ngày hẹn = hôm nay → không hiện lựa chọn.
  - Ô "Lý do kết thúc (không bắt buộc)" — `textarea` kiểu input của màn Soạn (`border:1px solid var(--field); border-radius:10px; padding:11px 12px; font-size:14px`), `maxlength=500`, 3 dòng (BR-023, OQ-07).
  - Nút "Kết thúc phase" (`.primary`) + "Huỷ" (`.secondary`); lỗi server hiện `role=alert` trong panel; thành công → nạp lại danh sách + `.msg.ok` "Đã kết thúc {tên phase}." + theo `next`: " {tên kế tiếp} đang chạy." hoặc, khi `keptScheduledStart`, " {tên kế tiếp} đang chạy từ ngày hẹn {dd/MM} vì bắt đầu hôm nay sẽ trùng ngày với {overlapsPhaseName}." (BR-026).
- Dòng `Scheduled`: không có nút xoá (xoá chỉ cho Nháp — hiện có).
- `PHASE_STATUS_LABEL/TONE` giữ nguyên (Nháp `paused`, Đã lên lịch `warn`, Đang chạy `ok`, Kết thúc `ended`).
- < 880px: panel full width, radio xếp dọc; các nút `flex-wrap`.

---

## 4. Các phương án đã cân nhắc
- **Phương án đề xuất** — method vòng đời trong `Phase` + handler giữ bất biến liên aggregate dưới khoá dòng `Programs` + filtered unique index + một hàm chọn `NextToActivate` dùng chung cho worker, đọc và lệnh — vì sao thắng: invariant ở Domain test được, đồng thời an toàn nhờ khoá và lưới DB, tự chuyển đúng dù worker không chạy đúng 00:00, chỉ một changeset nhỏ.
- **Đã loại — đưa trạng thái "phase đang chạy" lên aggregate `Program`** (`Program.RunningPhaseId` + rowversion, `Program.Publish/End`) — loại vì: phải nạp/khoá `Program` ở mọi đường F05 sẵn có và tách nửa vòng đời sang aggregate khác; khoá `UPDLOCK` trên dòng `Programs` cho cùng mức tuần tự hoá mà không đổi mô hình F05a (ADR-f05a-phase-buoi-tap-001).
- **Đã loại — chỉ dựa vào filtered unique index, không khoá** — loại vì: index không biểu diễn được "không chồng ngày" (BR-007, 026), và hai phát hành đồng thời chồng ngày (cùng Scheduled) vẫn lọt.
- **Đã loại — `SERIALIZABLE` isolation cho cả transaction** — loại vì: khoá range trên `Phases` theo index không chủ đích, dễ deadlock giữa đọc danh sách và ghi; khoá một dòng `Programs` rõ ràng và rẻ hơn.
- **Đã loại — job chạy đúng 00:00 (cron/Quartz/Hangfire) là cơ chế duy nhất** — loại vì: Render/VPS có thể ngủ hoặc khởi động lại qua mốc giờ (spec NFR-001 ví dụ 07:00), thêm thư viện lịch; `PeriodicTimer` + tính lại khi đọc đủ và không thêm phụ thuộc.
- **Đã loại — trạng thái suy ra khi đọc, không lưu** (Running = Scheduled ∧ StartDate ≤ today ∧ …) — loại vì: lịch sử "Hệ thống, 29/10 00:00" (BR-034), unique index và các query P3/P4 cần trạng thái lưu thật; quy tắc "chỉ phase sớm nhất" (BR-017) làm suy ra phụ thuộc toàn chương trình ở mọi truy vấn.
- **Đã loại — bảng `PhaseStatusHistory` riêng** — loại vì: `AuditLogs` đã có đủ cột (actor, thời điểm, entity, details), ghi cùng unit of work và đã là nơi CLAUDE.md yêu cầu audit "đổi trạng thái phase".
- **Đã loại — `PATCH /phases/{id}/status {to}`** — loại vì: mỗi chuyển có tham số và lỗi riêng (`startToday`, `nextStart`), một endpoint chung đẩy logic chọn nhánh vào controller.

---

## 5. Implementation Map
Đường dẫn gốc: `backend/src/` (BE), `backend/tests/` (test BE), `frontend/projects/admin/src/app/` (FE). C = tạo mới, M = sửa.

| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | C `database/changelog/v0.9.0/{changelog.xml, 0001-phase-lifecycle.xml, scripts/0001-phase-lifecycle.sql, rollback/0001-phase-lifecycle.rollback.sql}`; M `database/changelog/db.changelog-master.xml` | `EndedOn`, `CK_Phases_EndedOn`, `UX_Phases_ProgramId_Running`, `IX_Phases_Status_StartDate`, tag v0.9.0 | BR-020; ADR-003, 012; NFR-002 |
| 2 | M `Coaching.Domain/Plans/Phase.cs`, `SessionExercise.cs`; C `PhaseTransition.cs`, `PublishBlocker.cs`; tests C `Coaching.Domain.Tests/Plans/PhaseLifecycleTests.cs`, `PhasePublishBlockerTests.cs`, M `PhaseTests.cs` | `Publish/Activate/End/Unschedule/EnsureEditable`, `EndedOn`, `PublishBlockers`, `FillMissingVideos` | BR-001, 003–006, 012–015, 019–022, 025, 028, 031–033; ADR-001, 002, 006 |
| 3 | C `Coaching.Domain/Plans/PhaseSchedule.cs` + `Coaching.Domain.Tests/Plans/PhaseScheduleTests.cs` | `NextToActivate` | BR-015–017, 024; ADR-004 |
| 4 | M `Coaching.Domain/Plans/IPhaseRepository.cs`, `IProgramRepository.cs`; M `Coaching.Infrastructure/Persistence/Repositories/{PhaseRepository,ProgramRepository}.cs`, `Persistence/Configurations/PhaseConfiguration.cs` | `LockProgramAsync`, `ListInProgramForUpdateAsync`, `ListProgramsWithDueScheduledAsync`, `ProgramRepository.GetAsync`, map `EndedOn` | ADR-003, 005, 012 |
| 5 | M `Coaching.Application/Abstractions/IAuditLog.cs`, `Coaching.Infrastructure/Audit/AuditLog.cs`; C `Coaching.Application/Plans/{PhaseAudit,IPhaseHistoryReader}.cs`, `Coaching.Infrastructure/Audit/PhaseHistoryReader.cs`; M `Coaching.Infrastructure/DependencyInjection.cs` | `RecordSystem`, JSON details, đọc lịch sử + tên coach | BR-034, 035; ADR-007 |
| 6 | C `Coaching.Application/Plans/{PhaseLifecycle,PhaseActivation}.cs`; M `PhaseErrors.cs`, `PhaseOverlap.cs`; tests C `Coaching.Application.Tests/Plans/PhaseActivationTests.cs`, M `PlanFakes.cs` | map 409, `ActivateDue`/`RunAsync`, mã lỗi mới, overlap trên danh sách + `exceptIds` | BR-015–018, 026; ADR-001, 004, 010; NFR-001, 004 |
| 7 | C `Coaching.Application/Plans/PublishReadiness.cs`, `Queries/GetPublishCheck.cs`; M `PhaseDtos.cs` (`PublishCheckDto`, `EndedOn`) | Kiểm tra trước phát hành: chặn + cảnh báo + đạt + xem trước | BR-001–011; ADR-002, 006 |
| 8 | C `Coaching.Application/Plans/Commands/PublishPhase.cs` + `Coaching.Application.Tests/Plans/PublishPhaseHandlerTests.cs` | Phát hành | BR-001–007, 012–014, 034; ADR-001–004, 006, 009 |
| 9 | C `Coaching.Application/Plans/Commands/EndPhase.cs` + `EndPhaseHandlerTests.cs` | Kết thúc + phase kế tiếp | BR-019–027, 034; ADR-009, 010; NFR-003 |
| 10 | C `Coaching.Application/Plans/Commands/UnschedulePhase.cs` + tests | Thu hồi | BR-028, 034; ADR-001 |
| 11 | M `Coaching.Application/Plans/Commands/SavePhase.cs` + `Coaching.Application.Tests/Plans/SavePhaseLifecycleTests.cs` | Nhánh Scheduled (khoá, chặn, overlap, audit, activation) / Running-Ended 409 | BR-030–033, 035, 015; ADR-008 |
| 12 | M `Coaching.Application/Plans/Queries/{ListPhases,GetPhase}.cs`; C `Queries/GetPhaseHistory.cs`; M `Coaching.Application/DependencyInjection.cs` | Activation-on-read, lịch sử, đăng ký DI | BR-015, 034; ADR-005, 007 |
| 13 | C `Coaching.Infrastructure/Plans/{PhaseActivationWorker,PhaseActivationOptions}.cs`; M `Coaching.Infrastructure/DependencyInjection.cs`, `Coaching.Api/appsettings.json` | Worker 15 phút + chạy lúc khởi động | BR-015; ADR-005; NFR-001, 004 |
| 14 | M `Coaching.Api/Controllers/Admin/PhasesController.cs` | 5 action mới | ADR-011; NFR-005 |
| 15 | C `Coaching.Api.IntegrationTests/Plans/{PhaseLifecycleApiTests,PhaseLifecycleConcurrencyTests,PhaseLifecycleRequests,PhaseActivationWorkerTests}.cs`; M `PhaseSchemaTests.cs`, `PhaseDeleteTests.cs` | Phân quyền, 409, nguyên tử, đồng thời, schema, worker | NFR-001–006; BR-029 |
| 16 | C `Coaching.Acceptance/Steps/{PhasePublishSteps,PhaseLifecycleSteps,PhaseHistorySteps}.cs`, `Coaching.Acceptance/Support/{PhaseLifecycleApi,PhaseStateSeeder}.cs` | Step cho 61 scenario `@api` | mọi BR |
| 17 | M `plans/plan.models.ts`, `plans/plans.api.ts` (+ spec) | Model + 4 lời gọi API, `vietnamTodayIso` | ADR-011 |
| 18 | C `plans/phase-publish.component.{ts,html,scss,spec.ts}`; M `app.routes.ts` | Màn AdPhatHanh | BR-001–014 (UI); ADR-013 |
| 19 | M `plans/phase-editor.component.{ts,html,scss,spec.ts}` | Nút phát hành, thu hồi, chỉ đọc theo trạng thái | BR-028, 030–033 (UI); ADR-013 |
| 20 | C `plans/phase-end-panel.component.{ts,spec.ts}`; M `plans/phase-list.component.{ts,spec.ts}` | Kết thúc + chọn ngày phase kế tiếp | BR-019–027 (UI); ADR-013 |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10 → 11 → 12 → 13 → 14 → 15 → 16 → 17 → 18 → 19 → 20 (FE 17–20 có thể song song với 15–16 khi hợp đồng API ở bước 14 đã cố định).

---

## 6. Test Strategy
### Acceptance / E2E
- 61 scenario `@api` trong `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature`, chạy bằng Reqnroll (`Coaching.Acceptance`, file `.feature` đã link sẵn qua `ReqnrollFeatureFiles`). Step mới ở `Steps/PhasePublishSteps.cs` (kiểm tra, phát hành, cảnh báo), `Steps/PhaseLifecycleSteps.cs` (tự chuyển, kết thúc, thu hồi, lưu, xoá, đồng thời, phân quyền), `Steps/PhaseHistorySteps.cs` (lịch sử); dùng lại step sẵn có (`coach … đã đăng nhập`, học viên/coaching, phase nháp, buổi/bài, nhân bản).
- **Đồng hồ:** `FakeTimeProvider` của `AcceptanceContext` bắt đầu 01/11/2026 và chỉ tiến (`StudentApi.MoveClockToAsync`). Background "hôm nay là "04/12/2026" theo giờ Việt Nam" đặt **04/12/2026 00:00 +07:00** (step mới, khác step `hôm nay là "…"` 09:00 của import — regex neo `$` nên không nhập nhằng) để các step sau "04/12/2026 08:00", "15:20" chỉ tiến. "thời điểm hiện tại là "dd/MM/yyyy HH:mm" theo giờ Việt Nam" = `MoveClockToAsync` rồi coach `GET /students/{id}/phases` (đúng đường activation-on-read mà coach đi khi mở màn — BR-015…018); các scenario Outline 23:59/00:00 kiểm đúng biên ngày VN (NFR-004).
- **Dựng trạng thái quá khứ:** trạng thái đi được bằng API ở "hôm nay" thì Given dùng API (phát hành → Running/Scheduled, kết thúc → Ended). Trạng thái không đi được vì luật (vd. phase 2 Đang chạy đã quá ngày dự kiến 30/11 khi đã có phase trước đó; phase Đã lên lịch quá hẹn trong khi còn phase chạy) dùng `Support/PhaseStateSeeder.cs`: tạo phase nháp qua API rồi `UPDATE Phases SET Status/StartDate/EndedOn` bằng `AppDbContext` từ `ctx.Host.Services` (như `SeedingSteps`), không ghi `AuditLogs` — để scenario lịch sử "đúng một dòng" chỉ thấy dòng do hành động trong `When`.
- "cơ chế tự chuyển trạng thái chạy hai lần liên tiếp": gọi `PhaseActivationWorker.RunOnceAsync` (một vòng quét — method public cho test) hai lần qua scope của host; acceptance đặt `PhaseActivation:Enabled=false` trong `AcceptanceContext.Settings` để worker nền không chạy lẫn với step.
- "coach phát hành đồng thời …": hai `POST …/publish` bằng `Task.WhenAll`; kết quả mong đợi một 200 và một 409 (`phase.overlaps`/`phase.conflict`), chương trình ≤ 1 Running.
- `@web`: feature F06a không có scenario `@web` và design **không thêm**; UI kiểm bằng component spec + so trực quan (Manual). Nếu cần e2e sau này thì to-bdd thêm một scenario `@web` "phát hành phase nháp từ màn soạn" (step ở `frontend/e2e/steps/phase-publish.steps.ts`, tạo mới khi đó).

### Unit / Integration
| Kiểm | Ở đâu |
|---|---|
| Mọi chuyển hợp lệ/không hợp lệ: Draft→Scheduled/Running theo `today`/`programHasRunning`/`startToday`; Scheduled→Running (đúng hạn, chưa hạn, `newStart` khác hôm nay/ngày hẹn); Running→Ended (`EndedOn`), Scheduled→Draft (giữ nội dung, ngày); Ended→bất kỳ bị từ chối; `EnsureEditable` ở từng mutator với Running/Ended, Scheduled sửa được (BR-001, 012–015, 019–022, 025, 028, 030, 032, 033) | Domain `PhaseLifecycleTests` |
| `PublishBlockers`: không buổi xếp thứ; nêu cả Pull và Legs; buổi chưa xếp thứ "Cardio"; `EndDate` < hôm nay không chặn (BR-006); nhiều lỗi cùng lúc (BR-003–005, 031) | Domain `PhasePublishBlockerTests` |
| `FillMissingVideos`: chỉ điền bản chụp rỗng, không đổi tên/nhóm cơ/dụng cụ, bài có video giữ nguyên (ADR-006) | Domain |
| `NextToActivate`: có Running → null; nhiều phase đến hạn → sớm nhất; chưa hạn → null (BR-015–017) | Domain `PhaseScheduleTests` |
| `PhaseLifecycle.Try`: mỗi mã trong `StateConflictCodes` → `ErrorKind.Conflict`; mã khác vẫn ném (ADR-001) | Application |
| `PublishReadiness`: một cảnh báo/bài (bài lặp 3 buổi), thư viện đã thêm video → hết cảnh báo, bài đã xoá khỏi thư viện → xét bản chụp; "4/5 buổi"; thực đơn trống; không chỉ số check-in (BR-008–011) | Application `PublishReadinessTests` (fake `IExerciseRepository`) |
| `PhaseActivation`: học viên Ended không chạy, Paused chạy; idempotent (gọi 2 lần → 1 chuyển, 1 audit `RecordSystem`) (BR-018, NFR-001) | Application `PhaseActivationTests` |
| `EndPhaseHandler`: `nextStart` sai → 400 trước khi đổi gì; mặc định hôm nay; giữ ngày hẹn; chọn hôm nay mà chồng phase sau nữa → giữ ngày hẹn + `keptScheduledStart`; lý do lưu vào audit, > 500 → 400; phase hẹn sau hôm nay không đụng; học viên Ended → kết thúc được, không kích hoạt (BR-024–027, ADR-009) | Application `EndPhaseHandlerTests` + integration |
| Phân quyền (NFR-005): học viên gọi 5 endpoint mới → 403; phase của coach khác → 404 `phase.not_found` | Integration `PhaseLifecycleApiTests` (coach thứ hai dựng như `PhaseCloneApiTests`) |
| Nguyên tử (NFR-003): kết thúc gặp `phase.version_conflict` lúc `SaveChanges` (sau khi phase kế đã kích hoạt trong bộ nhớ; `phase.conflict` phủ ở Application test) → phase cũ vẫn Running, phase kế vẫn Scheduled, 0 dòng `AuditLogs` mới; phát hành bị chặn → 0 dòng audit (BR-034 ví dụ 4) | Integration |
| Đồng thời (NFR-002): 2 và 5 `publish` song song cùng chương trình → ≤ 1 Running, không cặp Scheduled/Running chồng ngày; `end` song song `RunAsync`; `UPDATE` tay tạo Running thứ hai → SQL 2601 (index tồn tại) | Integration `PhaseLifecycleConcurrencyTests` |
| Worker: `Enabled=true` + `FakeTimeProvider` → vòng khởi động kích hoạt phase đến hạn; `Advance(15')` qua 00:00 VN → kích hoạt; lỗi một chương trình không dừng vòng | Integration `PhaseActivationWorkerTests` |
| Schema: `EndedOn`, `CK_Phases_EndedOn`, `UX_Phases_ProgramId_Running`, `IX_Phases_Status_StartDate` có sau Liquibase; rollback v0.9.0 chạy được | Integration `PhaseSchemaTests` |
| Xoá phase Scheduled/Running/Ended → 409 `phase.not_draft` (BR-029) | Integration `PhaseDeleteTests` |
| UI: lựa chọn "Khi nào phát hành" theo `startDate`/`today`; nút chính đổi chữ; tắt khi có `block`; thông báo theo trạng thái server; link "Thêm video"; editor chỉ đọc theo trạng thái, nút thu hồi; ẩn "Phát hành ngay" khi còn phase chạy; panel kết thúc hiện/ẩn lựa chọn ngày, gửi `nextStart` + `reason`, thông báo giữ ngày hẹn | `phase-publish.component.spec.ts`, `phase-editor.component.spec.ts`, `phase-end-panel.component.spec.ts`, `phase-list.component.spec.ts`, `plans.api.spec.ts` |

### Automated verification
```bash
dotnet test backend/Coaching.slnx --filter "Category!=web&Category!=manual"
cd frontend && npm ci && npm run test:ci && npx ng build admin
cd frontend && npm run e2e   # hồi quy @web hiện có (F06a không thêm @web)
```

### Manual verification
- So màn "Xem trước và phát hành" với `AdPhatHanh` ở 390px và 1280px (khung điện thoại, card kiểm tra, fieldset "Khi nào phát hành", nút 50px) — bỏ khối phiên bản và dòng "Thay đổi so với phase 2"; so màn Soạn/Giáo án ở các trạng thái mới với token hiện có.
- NFR-006: phase cỡ tối đa F05a/F05b (52 tuần × 7 buổi × 12 bài + thực đơn đầy đủ), đo p95 `publish-check`, `publish`, `end`, `unschedule` < 500 ms.
- Compose local với `PhaseActivation:IntervalMinutes=1`: chèn tay (SQL) một phase `Scheduled` hẹn hôm nay trong chương trình không có phase chạy, không mở web → trong ≤ 1 phút phase thành Đang chạy và `GET …/history` có dòng "Hệ thống".

---

## 7. Risks & Mitigations
| Risk | Khả năng | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Một đường ghi `Scheduled`/`Running` sau này (F06b, F10, P3 chuyển phase) quên `LockProgramAsync` → chồng ngày lọt (index không bắt được) | Trung bình | Cao | Mọi chuyển trạng thái chỉ qua method `Phase` + handler dùng `PhaseActivation`/khoá; `LockProgramAsync` ném nếu không có transaction; ghi vào review checklist và ADR của F06b/F10 |
| Đường đọc mới (dashboard P3, phía học viên P4) không gọi activation → thấy Đã lên lịch tới 15 phút sau 00:00 | Trung bình | Trung bình | ADR-005: P3/P4 gọi `PhaseActivation.RunAsync` cho chương trình đang đọc, hoặc chấp nhận trễ ≤ interval; ghi vào Dependencies của spec P3/P4 |
| Render free ngủ → worker không chạy nhiều giờ | Cao (staging) | Thấp | Activation-on-read + chạy một lần lúc khởi động (ADR-005) |
| Khoá `UPDLOCK` trên `Programs` gây chờ khi worker quét đúng lúc coach thao tác | Thấp | Thấp | Transaction ngắn (≈ 5 truy vấn); worker xử lý từng chương trình trong transaction riêng |
| F10 thêm `Paused` mà quên đổi filter index | Trung bình | Cao | ADR-012 ghi rõ; F10 phải có changeset `Status IN ('Running','Paused')` + test schema |
| `GET` ghi DB (activation-on-read) va chạm rowversion với màn Soạn đang mở phase Đã lên lịch vừa tự chạy → coach lưu nhận 409 `version_conflict` rồi thấy chỉ đọc | Thấp | Thấp | Đúng nghiệp vụ (phase đã chạy thì không sửa); thông báo "Tải lại" hiện có |
| `FillMissingVideos` bị hiểu là "lấy lại bản chụp từ thư viện" và mở rộng sang trường khác | Thấp | Trung bình | Domain test khoá chỉ `VideoUrl` rỗng (ADR-006) |
| Quy ước actor null = "Hệ thống" bị phá nếu có thao tác không đăng nhập ghi audit | Thấp | Thấp | Chỉ `RecordSystem` được ghi actor null; `Record` assert `UserId != null` trong `AuditLog` (Debug.Assert + test) |

---

## 8. Cross-Cutting Concerns
### Security
Năm endpoint mới thuộc `PhasesController` (`AdminControllerBase`, policy AdminOnly) → học viên nhận 403 (NFR-005). Mọi lệnh nạp phase bằng `GetAsync`/`GetForUpdateAsync(id, coachId)` nên phase của coach khác = 404 `phase.not_found`; lịch sử chỉ trả sau khi phase qua kiểm coach. Truy vấn không lọc coach (`ListProgramsWithDueScheduledAsync`, `ProgramRepository.GetAsync`) chỉ dùng trong worker/`RunAsync`, không lộ ra endpoint. Không có dữ liệu mới trong `/api/client`. Lịch sử chỉ có tên hiển thị coach, không email.
### Performance
`publish-check`: 1 nạp phase (5 split query hiện có) + 1 thư viện bài (`ListByIdsAsync`) + 1 phase cùng chương trình + 1 học viên. `publish`/`end`/`unschedule`: như trên + 1 khoá + 1 `SaveChanges` vài dòng (chỉ dòng `Phases` + `AuditLogs`; `FillMissingVideos` cập nhật tối đa số bài thiếu video). Activation-on-read: điều kiện nhanh trên dữ liệu đã đọc, chỉ tốn thêm khi thật sự có phase đến hạn. Worker: 1 truy vấn theo `IX_Phases_Status_StartDate` mỗi 15 phút. Đạt NFR-006 (p95 < 500 ms) — đo ở Manual.
### Monitoring & Observability
Worker log Information "Đã kích hoạt {count} phase" mỗi vòng có thay đổi, Warning kèm `ProgramId` khi một chương trình lỗi (không log nội dung phase). Lịch sử đổi trạng thái nằm trong `AuditLogs` (đọc bằng `GET …/history`).
### Backward Compatibility
`PhaseListItemDto`/`PhaseDetailDto` chỉ thêm `endedOn`. `PUT` phase: Draft không đổi hành vi; Scheduled/Running/Ended trước đây không tồn tại nên không có client nào phụ thuộc. `IAuditLog` thêm method (một cài đặt duy nhất). `PhaseOverlap.FindAsync` giữ chữ ký cũ, thêm overload.
### Migration & Rollout
Liquibase `v0.9.0` chạy trước khi deploy API (CI: test → GHCR → Liquibase update staging → deploy hook Render như hiện có). Không có dữ liệu cần chuyển (mọi phase đang là Draft). Rollback: `liquibase rollback v0.8.0` + deploy API bản trước — chỉ an toàn khi chưa có phase nào rời Draft (sau đó API cũ không hiểu `EndedOn` nhưng vẫn đọc được `Status`). Worker bật mặc định; tắt khẩn cấp bằng `PhaseActivation__Enabled=false` (activation-on-read vẫn giữ đúng trạng thái khi coach đọc).

---

## 9. Open Questions
Câu hỏi nghiệp vụ OQ-01…OQ-11 nằm ở spec §6 (PO đã chốt 04/12). Câu hỏi mới phát sinh khi thiết kế:

| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-T1 | Học viên đã kết thúc coaching còn phase Đang chạy: coach có kết thúc được phase đó không? Spec không nói; F05a cấm mọi thay đổi phase của học viên Ended. Design cho phép kết thúc (không kích hoạt phase kế tiếp) để phase không treo Đang chạy mãi (ADR-009). Thu hồi và lưu vẫn bị chặn. | Business | ❌ | PO | PO chốt 04/12: cho phép. |
| OQ-T2 | Sửa phase Đã lên lịch sang ngày bắt đầu khiến ngày kết thúc dự kiến trước hôm nay: chặn như BR-006 khi phát hành không? BR-031 chỉ liệt kê điều kiện về buổi; design chỉ kiểm đúng BR-031 + chồng ngày, nên phase này vẫn lưu được và sẽ tự chạy ngay (coach tự kết thúc). | Business | ❌ | PO | PO chốt 04/12: không chặn. |
| OQ-T3 | Khi coach kết thúc phase và phase kế tiếp chạy cùng lúc (BR-024), dòng lịch sử "Đã lên lịch → Đang chạy" ghi người thực hiện là coach hay Hệ thống? Design ghi coach (coach đã chọn ngày bắt đầu); các lần tự chuyển khác ghi Hệ thống (ADR-007). | Business | ❌ | PO | PO chốt 04/12: ghi coach. |
| OQ-T4 | "Phát hành ngay" khi ngày bắt đầu trong tương lai: design đổi ngày bắt đầu thành hôm nay rồi phát hành (ADR-013). Nếu chương trình còn phase Đang chạy thì gần như luôn bị từ chối vì chồng ngày với phase đó — prototype mô tả "thấy phase 3 ngay khi phase 2 kết thúc". Có cần lựa chọn này không, hay khi còn phase chạy chỉ hiện "Đặt ngày bắt đầu" + "Giữ nháp"? | Business | ❌ | PO | PO chốt 04/12: ẩn "Phát hành ngay" khi chương trình còn phase Đang chạy. |
