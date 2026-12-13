---
doc-id: 2026-12-13-f10-chuyen-phase
status: draft
---

# Technical Design: F10 — Tổng kết, gia hạn, tạm dừng và chuyển phase (admin)

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-13 |
| Spec | `docs/agentic-workflow/specs/2026-12-13-f10-chuyen-phase.md` |
| BDD | `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` (BR 001–030, NFR 001–003), `features/theo-doi/dashboard/viec-can-xu-ly.feature` (BR 031–032), tag `@chua-lam-f10` |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
Phase hiện chỉ có Nháp → Đã lên lịch → Đang chạy → Kết thúc; ngày kết thúc dự kiến suy ra từ `StartDate + 7 × Weeks − 1` ở nhiều chỗ. F10 thêm trạng thái Tạm dừng (ngày dừng không tính vào phase, lịch còn lại lùi theo), gia hạn, kết luận bắt buộc khi kết thúc, và lùi các phase đã lên lịch theo đề xuất coach xác nhận.

### Goals
- Một nguồn duy nhất tính lịch phase có tính khoảng tạm dừng: ngày kết thúc dự kiến, mốc tuần, buổi theo ngày (BR-f10-chuyen-phase-020, BR-f10-chuyen-phase-021, BR-f10-chuyen-phase-023).
- Các lệnh admin: kết thúc kèm kết luận, sửa kết luận, gia hạn, tạm dừng, tiếp tục; xem trước đề xuất lùi và lịch sau khi lùi.
- Màn AD07 `AdChuyenPhase` (tổng kết, kết quả so với chỉ tiêu, xử lý phase, lịch sử trạng thái).
- API học viên đọc kết luận phase của mình.

### Non-Goals
- Giao diện trang Tiến độ phía học viên (HV07).
- Sửa lịch hoặc bài khi tiếp tục (dùng phiên bản giáo án F06b).
- Chỉ tiêu cân nặng dạng số (vẫn là chữ của coach, không tự chấm).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `Phase` (`backend/src/Coaching.Domain/Plans/Phase.cs`): `EndDate => PhaseCalendar.EndDate(StartDate, Weeks)` (:59), `End(today)` chỉ từ Running (:571), `SessionOn(date)` theo thứ trong tuần (:915), `OverlapsWith` (:924). `PhaseStatus` lưu chuỗi, cột `Status` không có CHECK.
- Gọi thẳng `PhaseCalendar.EndDate(start, weeks)` ngoài aggregate: `PhaseOverlap.cs:54`, `PlannedSchedule.cs:62`, `DashboardSnapshot.cs:10`, `PhaseDtos.cs:141-143`.
- Lọc `Status == Running` ở khoảng 20 chỗ (PhaseSchedule, PhaseOverlap, PublishPhase, EndPhase, PhaseActivation, PhaseVersionGate, CoachTaskRules, PlannedSchedule, PhaseProgressCalculator, GetPhaseProgress, DashboardSnapshotReader, DashboardFilter, ListPhases, GetPhaseContentOn, GetPublishCheck, PhaseRepository).
- Kết thúc: `EndPhaseHandler` (`backend/src/Coaching.Application/Plans/Commands/EndPhase.cs`) khoá chương trình (`LockProgramAsync`, UPDLOCK trên `Programs`), kết thúc, lưu, rồi kích hoạt phase kế tiếp và lưu lần hai vì `UX_Phases_ProgramId_Running` kiểm theo từng câu lệnh.
- Lịch sử phase nằm trong `AuditLogs` (Action + Details JSON) qua `PhaseAudit` / `PhaseHistoryReader`; `GET /api/admin/phases/{id}/history` đã có nhưng chưa có màn nào dùng.
- F08 cố ý không có nhãn Đạt/Chưa đạt trên tab tiến độ; `PhaseProgressCalculator` cho trung bình theo tuần và cả phase.
- Phía học viên chỉ có `MeController` (`GET /api/client/me`).

### Kiến trúc tổng quan
N/A — gói trong một backend và hai app Angular của cùng repo, không có integration ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f10-chuyen-phase-001`
  - **Quyết định**: Thêm `PhaseStatus.Paused`. "Phase sống" = Running hoặc Paused (`PhaseStatusExtensions.IsLive()`); mọi chỗ đang dùng Running làm "chiếm chỗ" (tự chạy, phát hành, chồng ngày, kết thúc, khoá sửa nội dung) chuyển sang `IsLive()`. Index unique `UX_Phases_ProgramId_Running` đổi thành `UX_Phases_ProgramId_Live` lọc `Status IN ('Running','Paused')`.
  - **Lý do**: BR-f10-chuyen-phase-016/017 coi phase Tạm dừng như Đang chạy; một khái niệm "sống" tránh sót từng điều kiện.
  - **Trade-off chấp nhận**: Phải rà ~20 chỗ lọc Running; mỗi chỗ ghi rõ Running hay IsLive trong Implementation Map.

- `ADR-f10-chuyen-phase-002`
  - **Quyết định**: Lưu khoảng tạm dừng trong bảng con `PhasePauses (PhaseId, PausedOn, ResumedOn?)`, do aggregate `Phase` sở hữu. Lịch phase tính bởi value object mới `PhaseTimeline` (Domain/Plans) từ `StartDate`, `Weeks` và các khoảng dừng: ngày kết thúc dự kiến = `StartDate + 7×Weeks − 1 + tổng ngày dừng`; ngày `d` là ngày dừng nếu nằm trong một khoảng dừng; ngày tập thứ k = `d − số ngày dừng trước d`; tuần n và buổi trong ngày suy từ ngày tập. Khoảng đang mở tính tới hôm qua khi cần ngày kết thúc dự kiến tạm thời.
  - **Lý do**: Lùi lẻ ngày không biểu diễn được bằng `Weeks` nguyên; biết từng ngày dừng thì buổi không bị tính bỏ lỡ (BR-f10-chuyen-phase-023) và lịch còn lại lùi đúng (BR-f10-chuyen-phase-021).
  - **Trade-off chấp nhận**: Đọc dashboard phải nạp thêm khoảng dừng của phase sống; mọi chỗ gọi `PhaseCalendar.EndDate` trực tiếp phải đổi sang `PhaseTimeline`.

- `ADR-f10-chuyen-phase-003`
  - **Quyết định**: Đề xuất lùi do domain service `ScheduleShift.Plan(programPhases, livePhaseId, newEnd)` tính: lần lượt theo ngày bắt đầu, phase Đã lên lịch nào có ngày bắt đầu ≤ ngày kết thúc của phase đứng trước thì lùi tới ngày kế tiếp, giữ số tuần (dây chuyền). Có hai endpoint xem trước (`extend-preview`, `resume-preview`) trả đề xuất; lệnh gia hạn/tiếp tục gửi lại danh sách `shifts` coach đã xác nhận, server tính lại dưới khoá chương trình và từ chối `phase.shift_stale` nếu khác.
  - **Lý do**: Xác nhận là quyết định của coach (BR-f10-chuyen-phase-012, BR-f10-chuyen-phase-024); tính lại khi ghi đáp ứng NFR-f10-chuyen-phase-003 mà không cần lưu đề xuất.
  - **Trade-off chấp nhận**: Hai lượt gọi (xem trước rồi ghi); đề xuất cũ phải xem lại khi lịch đổi giữa chừng.

- `ADR-f10-chuyen-phase-004`
  - **Quyết định**: Kết luận và ghi chú phase sau lưu trên `Phases`: `Conclusion nvarchar(2000)`, `NextPhaseNote nvarchar(2000)`, `ConclusionUpdatedAt datetimeoffset`, `ConclusionUpdatedByUserId uniqueidentifier`. `Phase.End(today, conclusion, nextNote)` nhận kết luận; `Phase.ReviseConclusion(text, by, at)` chỉ cho phase Ended. `POST …/end` thêm `conclusion` (bắt buộc), `nextPhaseNote`.
  - **Lý do**: Quan hệ 1–1 với phase, kết thúc và kết luận lưu cùng một `SaveChanges` nên từ chối thì không lưu gì (BR-f10-chuyen-phase-003).
  - **Trade-off chấp nhận**: Không giữ lịch sử các bản kết luận, chỉ bản mới nhất và người/lúc sửa cuối (đúng BR-f10-chuyen-phase-006).

- `ADR-f10-chuyen-phase-005`
  - **Quyết định**: Lịch sử dùng tiếp `AuditLogs` với action mới `phase.paused`, `phase.resumed`, `phase.extended`, `phase.shifted`; Details JSON thêm `weeksAdded`, `previousEnd`, `newEnd`, `pausedDays`, `previousStart`, `newStart`. Mở rộng `PhaseAuditDetails`, `PhaseHistoryItemDto`, `PhaseHistoryReader`. Sửa kết luận không ghi audit.
  - **Lý do**: Lịch sử phase đã đọc từ đây (BR-f10-chuyen-phase-029, BR-f10-chuyen-phase-030); Details là JSON tự do nên không cần đổi schema.
  - **Trade-off chấp nhận**: Truy vấn theo giá trị trong Details khó; F10 chỉ đọc theo phase nên chấp nhận.

- `ADR-f10-chuyen-phase-006`
  - **Quyết định**: Đánh giá Đạt/Chưa đạt ở domain service mới `PhaseResultEvaluator` (Domain/Tracking), dựa trên kết quả `PhaseProgressCalculator`: đầu phase = trung bình tuần 1, cuối phase = trung bình tuần cuối có số liệu; bước và ngủ: trung bình cả phase thoả `ActivityTarget` (thêm `ActivityTarget.IsMetBy(decimal)`) → `Met`, không → `NotMet`; buổi: hoàn thành ≥ dự kiến → `Met`; cân nặng, vòng eo, tuân thủ → `NotEvaluated`; không có số liệu → `NoData`. Chỉ dùng trên màn tổng kết, không thêm vào tab tiến độ F08.
  - **Lý do**: PO chốt 13/12 (TB tuần đầu/cuối, chấm theo TB cả phase, cân nặng không tự chấm); dùng chung số liệu với F08 nên con số khớp (BR-f10-chuyen-phase-027). Tab tiến độ F08 vẫn không có nhãn đánh giá.
  - **Trade-off chấp nhận**: Cân nặng không có nhãn tự động; coach nhận định trong kết luận.

- `ADR-f10-chuyen-phase-007`
  - **Quyết định**: API học viên mới `GET /api/client/me/phase-conclusions` trên `ClientControllerBase`, lọc theo `StudentId` từ token, chỉ trả `phaseName, startDate, endedOn, conclusion` của phase Ended có kết luận; không có `NextPhaseNote`.
  - **Lý do**: BR-f10-chuyen-phase-004/005; DTO riêng bảo đảm ghi chú nội bộ không lọt sang học viên.
  - **Trade-off chấp nhận**: Chưa có màn dùng tới khi làm web học viên.

- `ADR-f10-chuyen-phase-008`
  - **Quyết định**: Bản giáo án chờ của phase có ngày hiệu lực từ ngày tạm dừng trở đi được `Phase.Resume` cộng thêm số ngày dừng; bản chờ không tự áp dụng trong lúc phase Tạm dừng (`ApplyDueVersion` chỉ chạy cho Running).
  - **Lý do**: BR-f10-chuyen-phase-022; giữ bản chờ đúng vị trí trong lịch tập.
  - **Trade-off chấp nhận**: Ngày hiệu lực bản chờ đổi mà không ghi dòng lịch sử riêng; dòng `phase.resumed` đã nêu số ngày dừng.

### Component Design
- **Domain/Plans**
  - `PhaseStatus.Paused`, `PhaseStatusExtensions.IsLive()`.
  - `PhasePause` (entity con: `PausedOn`, `ResumedOn?`), `PhaseTimeline` (value object: `EndDate`, `IsPausedOn(d)`, `TrainingDayOf(d)`, `WeekOf(d)`, `WeekRange(n)`).
  - `Phase`: `Pause(today)`, `Resume(today)` (trả số ngày dừng, lùi bản chờ), `Extend(weeks, today)` (1–52, tổng ≤ 52, ngày kết thúc mới ≥ hôm nay), `End(today, conclusion, nextNote)` (Running hoặc Paused; đóng khoảng dừng đang mở), `ReviseConclusion(...)`, `ShiftStart(newStart)` (chỉ Scheduled). `EndDate`, `SessionOn`, `OverlapsWith`, kiểm ngày hiệu lực phiên bản dùng `Timeline`.
  - `ScheduleShift.Plan(...)` → `IReadOnlyList<PlannedShift(PhaseId, PreviousStart, NewStart)>`.
  - `PhaseSchedule.NextToActivate`: không chạy khi có phase sống.
- **Domain/Tracking**: `PhaseSnapshot` thêm khoảng dừng → `EndDate` theo `PhaseTimeline`; `PlannedSchedule` bỏ ngày dừng và dịch buổi theo ngày tập; `CoachTaskRules`: Sắp hết/Quá hạn chỉ Running (đã đúng), `CurrentPhase` coi Paused là phase hiện tại, `PhasePosition.Paused` mới; `PhaseResultEvaluator`.
- **Application/Plans/Commands**: `EndPhase` (thêm kết luận, cho Paused), `ReviseConclusion`, `ExtendPhase`, `PausePhase`, `ResumePhase`; dùng chung helper `ShiftConfirmation.Verify(planned, confirmed)`.
- **Application/Plans/Queries**: `GetPhaseSummary` (AD07), `PreviewExtend`, `PreviewResume`.
- **Application/Client**: `ListMyPhaseConclusions`.
- **Infrastructure**: `PhasePauseConfiguration`, cột mới trong `PhaseConfiguration`, `PhaseRepository` nạp `Pauses`, `DashboardSnapshotReader` nạp khoảng dừng của phase sống.
- **Api**: action mới trong `PhasesController`; `Client/PhaseConclusionsController`.

### API Contracts
Tất cả admin route dưới `api/admin/phases/{id}`, phase của coach khác → 404 `phase.not_found`, học viên gọi → 403. `version` là rowversion như các lệnh F06.

| Method | Path | Body / Query | Trả về |
|---|---|---|---|
| POST | `/end` | `{version, conclusion, nextPhaseNote?, nextStart?, reason?}` | `EndPhaseResultDto` (như cũ) |
| PUT | `/conclusion` | `{conclusion}` | `PhaseConclusionDto {conclusion, updatedAt, updatedBy}` |
| GET | `/summary` | — | `PhaseSummaryDto {phase, endDate, weekOf, pausedSince?, results[], conclusion?, nextPhaseNote?, nextPhase?, history[]}` |
| GET | `/extend-preview` | `?weeks=` | `ShiftPreviewDto {newEndDate, shifts[{phaseId, name, previousStart, newStart}]}` |
| POST | `/extend` | `{version, weeks, reason?, shifts[{phaseId, newStart}]}` | `PhaseDetailDto` |
| POST | `/pause` | `{version, reason?}` | `PhaseDetailDto` |
| GET | `/resume-preview` | — | `ResumePreviewDto {resumeOn, pausedDays, newEndDate, remainingSessions[{date, name}], shifts[]}` |
| POST | `/resume` | `{version, scheduleConfirmed, reason?, shifts[]}` | `PhaseDetailDto` |
| GET | `api/client/me/phase-conclusions` | — | `[{phaseName, startDate, endedOn, conclusion}]` |

`results[]`: `{metric, target, start?, end?, verdict: Met|NotMet|NotEvaluated|NoData}`.

Mã lỗi mới (409 thêm vào `PhaseErrors.StateConflictCodes`):
- 409: `phase.pause_not_running`, `phase.resume_not_paused`, `phase.extend_not_running`, `phase.shift_confirmation_required` (extensions `shifts[]`), `phase.shift_stale` (extensions `shifts[]`), `phase.student_ended` (đã có).
- 400: `phase.conclusion_required`, `phase.conclusion_too_long`, `phase.next_note_too_long`, `phase.extend_weeks_invalid`, `phase.extend_over_max`, `phase.extend_end_past`, `phase.resume_schedule_unconfirmed`.
- `phase.end_not_running` giữ mã, message đổi thành "Chỉ kết thúc được phase đang chạy hoặc tạm dừng".

### Data Model / Database Changes
Liquibase `database/changelog/v0.12.0/` (xml + `scripts/0001-phase-pause-conclusion.sql` + rollback), thêm vào `db.changelog-master.xml`:
- `Phases`: thêm `Conclusion nvarchar(2000) NULL`, `NextPhaseNote nvarchar(2000) NULL`, `ConclusionUpdatedAt datetimeoffset NULL`, `ConclusionUpdatedByUserId uniqueidentifier NULL`.
- Bảng `PhasePauses (Id uniqueidentifier PK, PhaseId FK → Phases ON DELETE CASCADE, PausedOn date NOT NULL, ResumedOn date NULL, CK ResumedOn >= PausedOn)`, index `IX_PhasePauses_PhaseId`, unique lọc `UX_PhasePauses_PhaseId_Open (PhaseId) WHERE ResumedOn IS NULL`.
- Drop `UX_Phases_ProgramId_Running`, tạo `UX_Phases_ProgramId_Live (ProgramId) WHERE Status IN ('Running','Paused')`.
- Rollback: khôi phục index cũ (yêu cầu không còn phase Paused), drop bảng và cột.

### Data Flow
Gia hạn có chồng phase sau:

```mermaid
sequenceDiagram
  participant FE as Admin AD07
  participant API as PhasesController
  participant H as ExtendPhaseHandler
  participant D as Phase + ScheduleShift
  FE->>API: GET extend-preview?weeks=1
  API->>D: Plan(programPhases, newEnd)
  API-->>FE: newEndDate, shifts[]
  FE->>API: POST extend {weeks, shifts (đã xác nhận)}
  API->>H: lock Programs, load phases
  H->>D: Extend + Plan lại
  alt shifts khác đề xuất mới
    H-->>FE: 409 phase.shift_stale (shifts mới)
  else khớp
    H->>D: ShiftStart từng phase (từ xa tới gần), lưu, audit extended + shifted
    H-->>FE: 200 PhaseDetailDto
  end
```

Lùi phase làm từ phase xa nhất về gần để không chồng ở bước trung gian; tất cả trong một transaction.

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html`, page key `AdChuyenPhase` (bản trích `.kv/sdd/f10-prototype-AdChuyenPhase.txt`); không có Figma.
- **Hệ thống**: Angular admin, token `shared/styles/_tokens.scss`, rail tối, breakpoint 880px; so sánh ở 390px và ≥ 1280px.
- **Màn**:
  - **AD07 Tổng kết và chuyển phase** — route `/hoc-vien/:id/giao-an/:phaseId/tong-ket` (`PhaseSummaryComponent`): tiêu đề "Tổng kết phase …", dòng tên học viên + khoảng ngày + "Còn N ngày", badge trạng thái tuần; bảng "Kết quả so với chỉ tiêu"; ô "Kết luận phase" (ghi chú "Học viên thấy kết luận này trên trang Tiến độ."); ô "Lý do và mục tiêu phase tiếp theo"; thẻ "Phase kế tiếp" kèm đường dẫn mở giáo án; khối "Xử lý phase" chọn Kết thúc / Gia hạn / Tạm dừng (phase Tạm dừng: Kết thúc / Tiếp tục) với nút và thông báo theo prototype; "Lịch sử trạng thái". Phase Ended: chỉ hiện kết quả, kết luận (sửa được), lịch sử.
  - **Đề xuất lùi** (trong AD07): danh sách phase bị lùi (cũ → mới) và lịch đã lùi khi tiếp tục; coach xác nhận mới gửi lệnh.
  - **Danh sách giáo án** (`phase-list`): bỏ `phase-end-panel`; dòng phase sống có đường dẫn "Tổng kết và chuyển phase"; badge "Tạm dừng" (`--pausedBg`).
  - **Rail "Đang xem học viên"**: thêm mục "Tổng kết và chuyển phase" trỏ tới phase sống (ẩn khi không có), như prototype.

---

## 4. Các phương án đã cân nhắc
- **Lưu `PausedDays` tổng trên `Phases`**: đơn giản, nhưng không biết ngày nào bị dừng nên F08 đếm sai buổi bỏ lỡ và không dịch được buổi theo ngày. Loại.
- **Tự lùi phase sau, không cần xác nhận** (hoặc từ chối như PRD rule 67): trái quyết định PO 13/12. Loại.
- **Lưu đề xuất lùi phía server (bảng proposal)**: cho phép xác nhận theo id, nhưng thêm trạng thái tồn đọng; tính lại khi ghi đủ an toàn. Loại.
- **Bảng `PhaseConclusions` riêng có lịch sử bản**: spec chỉ cần bản mới nhất. Loại.

---

## 5. Implementation Map

| Thứ tự | File | Việc | BR / ADR |
|---|---|---|---|
| 1 | `database/changelog/v0.12.0/*`, `db.changelog-master.xml` | cột kết luận, `PhasePauses`, index phase sống | ADR-f10-chuyen-phase-001, ADR-f10-chuyen-phase-002, ADR-f10-chuyen-phase-004 |
| 1 | `Domain/Plans/PhaseStatus.cs`, `PhaseStatusExtensions.cs`, `PhasePause.cs`, `PhaseTimeline.cs`, `PhaseCalendar.cs` | trạng thái, lịch có khoảng dừng | BR 020, 021, ADR 001, 002 |
| 2 | `Domain/Plans/Phase.cs` | `End` mới, `Pause`, `Resume`, `Extend`, `ReviseConclusion`, `ShiftStart`; EndDate/SessionOn/kiểm phiên bản qua Timeline; `EnsureEditable` chặn Paused | BR 001–003, 006–011, 014, 015, 018–022, ADR 004, 008 |
| 2 | `Domain/Plans/ScheduleShift.cs`, `PhaseSchedule.cs` | đề xuất lùi dây chuyền; không tự chạy khi có phase sống | BR 013, 016, ADR 003 |
| 2 | `Infrastructure/Persistence/Configurations/PhaseConfiguration.cs`, `PhasePauseConfiguration.cs`, `Repositories/PhaseRepository.cs` | map, nạp Pauses, lọc IsLive | ADR 001, 002 |
| 3 | `Application/Plans/Commands/EndPhase.cs`, `ReviseConclusion.cs`, `PhaseErrors.cs`, `PhaseAudit.cs` | kết thúc kèm kết luận, sửa kết luận, mã lỗi | BR 001–007, 029 |
| 3 | `Application/Plans/Commands/ExtendPhase.cs`, `PausePhase.cs`, `ResumePhase.cs`, `ShiftConfirmation.cs`; `Queries/PreviewExtend.cs`, `PreviewResume.cs` | gia hạn, tạm dừng, tiếp tục, xem trước, xác nhận lùi; không đụng trạng thái coaching | BR 008–013, 014–015, 018–019, 024, 025, 026, 029, 030, NFR 001–003 |
| 3 | `PhaseOverlap.cs`, `PublishPhase.cs`, `PhaseActivation.cs`, `PhaseVersionGate.cs`, `GetPublishCheck.cs`, `ListPhases.cs`, `GetPhaseContentOn.cs` | Running → IsLive đúng chỗ | BR 016, 017 |
| 3 | `Infrastructure/Audit/PhaseHistoryReader.cs`, `PhaseDtos.cs` (`PhaseHistoryItemDto`) | action và chi tiết mới | BR 029, 030, ADR 005 |
| 4 | `Domain/Tracking/DashboardSnapshot.cs`, `PlannedSchedule.cs`, `CoachTaskRules.cs`, `PhaseProgressCalculator.cs`; `Infrastructure/Tracking/DashboardSnapshotReader.cs`; `Application/Tracking/Queries/GetPhaseProgress.cs` | ngày dừng, phase Tạm dừng trong dashboard/tiến độ | BR 023, 031, 032 |
| 4 | `Domain/Tracking/PhaseResultEvaluator.cs`, `Domain/Plans/ActivityTarget.cs`; `Application/Plans/Queries/GetPhaseSummary.cs` | kết quả so với chỉ tiêu, dữ liệu AD07 | BR 027, 028, ADR 006 |
| 4 | `Application/Client/Queries/ListMyPhaseConclusions.cs`, `Api/Controllers/Client/PhaseConclusionsController.cs` | kết luận cho học viên | BR 004, 005, ADR 007 |
| 4 | `Api/Controllers/Admin/PhasesController.cs` | route mới | — |
| 5 | `frontend/projects/admin/src/app/plans/phase-summary.component.*`, `plans.api.ts`, `plan.models.ts`, `app.routes.ts`, `phase-list.component.ts` (bỏ `phase-end-panel`), `shell/admin-shell.component.ts` | màn AD07, rail | UI |
| 5 | `backend/tests/Coaching.Acceptance/Steps/*`, `Support/PhaseStateSeeder.cs` | step `@chua-lam-f10`, gỡ tag | tất cả BR |

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá trong `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature` và 2 rule F10 trong `features/theo-doi/dashboard/viec-can-xu-ly.feature`; gỡ `@ignore @chua-lam-f10` khi step xong. Kịch bản F06a kết thúc phase dùng kết luận mặc định trong step. Một kịch bản e2e `@web` cho AD07 (tạm dừng rồi tiếp tục, kết thúc kèm kết luận).

### Unit / Integration
- Domain: `PhaseTimeline` (ngày kết thúc, tuần, ngày dừng nhiều khoảng, khoảng đang mở), `Phase.Pause/Resume/Extend/End/ReviseConclusion`, `ScheduleShift.Plan` (không chồng, chồng một phần, dây chuyền), `PhaseResultEvaluator`, `ActivityTarget.IsMetBy`; các ví dụ đã LOẠI ở to-bdd (kết luận chỉ khoảng trắng, 2001 ký tự, gia hạn 0/âm tuần).
- Integration (SQL Server Testcontainers): index phase sống, phân quyền admin/client, hai lệnh tiếp tục đồng thời, gia hạn đồng thời với phát hành, `shift_stale`.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests`
- `dotnet test backend/tests/Coaching.Application.Tests`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests`
- `dotnet test backend/tests/Coaching.Acceptance --filter "Category!=web&Category!=manual"`
- `cd frontend && npm run test:ci && npx ng build admin`
- `bash D:/project/kv-engineering/kv-engineering/hooks/trace-coverage 2026-12-13-f10-chuyen-phase`

### Manual verification
- So AD07 với prototype ở 390px và 1280px.
- Áp Liquibase v0.12.0 lên `coaching-sql` (staging) bằng tay, kiểm `DATABASECHANGELOG`.

---

## 7. Risks & Mitigations

| Rủi ro | Ảnh hưởng | Giảm thiểu |
|---|---|---|
| Sót một chỗ tính ngày kết thúc/tuần không qua `PhaseTimeline` | Lịch lệch giữa màn | Xoá `PhaseCalendar.EndDate` public, mọi chỗ gọi qua Timeline; unit test ví dụ BR 020–021 |
| Sót một chỗ lọc Running cần IsLive | Phase sau tự chạy khi phase trước tạm dừng | Danh sách trong Implementation Map; kịch bản BR 016–017; index `UX_Phases_ProgramId_Live` chặn ở DB |
| Kịch bản F06a kết thúc phase vỡ vì kết luận bắt buộc | CI đỏ | Step kết thúc của F06a gửi kết luận mặc định |
| Lùi dây chuyền chồng ở bước trung gian | Lỗi unique/overlap | Áp từ phase xa nhất; một transaction |

---

## 8. Cross-Cutting Concerns

### Security
Admin route qua `AdminControllerBase` và kiểm `CoachId`; route học viên lọc `StudentId` từ token, DTO không có `NextPhaseNote` (NFR-f10-chuyen-phase-001).

### Performance
Dashboard nạp thêm khoảng dừng của phase sống bằng một truy vấn theo danh sách phase; giữ target p95 < 500 ms.

### Monitoring & Observability
N/A — không có job hay integration mới; lỗi đi qua ProblemDetails như cũ.

### Backward Compatibility
`POST …/end` thêm `conclusion` bắt buộc: client cũ không gửi sẽ nhận 400; chỉ admin app dùng và được sửa cùng lúc. Phase cũ không có khoảng dừng → lịch giữ nguyên.

### Migration & Rollout
v0.12.0 chỉ thêm cột/bảng nullable và đổi index; CI kiểm changelog; staging áp bằng tay (STAGING_DB_MIGRATE=false). Rollback chỉ an toàn khi chưa có phase Tạm dừng.

---

## 9. Open Questions

| # | Câu hỏi | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Đầu/cuối phase và quy tắc Đạt/Chưa đạt (spec OQ-03) | PO | Chốt 13/12: TB tuần đầu/cuối; chấm theo TB cả phase; cân nặng/vòng eo/tuân thủ không tự chấm (ADR-f10-chuyen-phase-006) |
