---
doc-id: 2026-12-14-f11-hom-nay-lich-dinh-duong
status: ready
---

# Technical Design: F11 — Hôm nay, Lịch và giáo án, Dinh dưỡng, Thuật ngữ (web học viên)

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-14 |
| Spec | `docs/agentic-workflow/specs/2026-12-14-f11-hom-nay-lich-dinh-duong.md` |
| BDD | `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (BR 001–024, NFR 001–003), tag `@ignore @chua-lam-f11` |
| Design | Prototype `docs/duobexiuuu-coaching-design.html`, page key `HvHomNay`, `HvLich`, `HvDinhDuong`, `HvThuatNgu` (bản trích `.kv/sdd/f11-prototype-*.txt`, dữ liệu mẫu `.kv/sdd/f11-prototype-CLIENT-data.txt`) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
Web học viên mới có đăng nhập và trang `/hom-nay` trống. Học viên chưa xem được giáo án đã phát hành, chưa dời được buổi; bảng `SessionMoves` (F08) đã được tiến độ và dashboard đọc nhưng chưa có lệnh nào ghi.

### Goals
- Bốn API học viên: hôm nay, lịch một tuần, dinh dưỡng, dời buổi — lọc theo học viên trong token, DTO riêng không có ghi chú nội bộ.
- Lệnh dời buổi với mọi kiểm tra trong Domain, tuần tự hoá bằng khoá chương trình đã có.
- Tạm dừng phase huỷ các lần dời từ ngày dừng (BR-f11-hom-nay-lich-dinh-duong-021).
- Bốn màn client theo prototype: Hôm nay, Lịch tập, Dinh dưỡng, Thuật ngữ; shell có 4 mục điều hướng.

### Non-Goals
- Nhật ký buổi, check-in, "Việc còn thiếu", trang Tiến độ HV07 (F12), review tuần (F09).
- Tự huỷ lần dời khi coach phát hành phiên bản mới.
- Đổi schema (không cần — xem ADR-f11-hom-nay-lich-dinh-duong-003).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `Phase` (`backend/src/Coaching.Domain/Plans/Phase.cs`): `VersionOn(day)` (:889) là nguồn duy nhất phiên bản áp dụng cho một ngày (Applied, hoặc Pending khi phase chưa kết thúc); `CaptureContent()` (:768) chụp nội dung hiện tại; `TimelineOn(today)` (:83), `PausedSince` (:124), `EndDate` (:86). `Phase.SessionOn(date)` (:1100) dùng nội dung hiện tại, KHÔNG theo phiên bản — F11 không dùng.
- `PlannedSchedule` (`backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs`): buổi dự kiến theo phiên bản từng ngày, áp `SessionMove`, bỏ ngày dừng; `Sessions(from, to)` trả `PlannedSession(Date, Name)` không cho biết ngày gốc.
- `SessionMove` (`Tracking/SessionMove.cs`): chỉ có `Create`; bảng `SessionMoves` (v0.11.0) có `UX_SessionMoves_PhaseId_FromDate`, `CK_SessionMoves_Dates`. `ITrackingRepository` (`backend/src/Coaching.Application/Tracking/ITrackingRepository.cs`) chỉ đọc (`AsNoTracking`).
- `SessionLog` gắn `(PhaseId, Date)`; F11 chỉ đọc ngày có nhật ký.
- Phía học viên: `ClientControllerBase` (`backend/src/Coaching.Api/Controllers/Client/ClientControllerBase.cs`, policy `StudentOnly`), `PhaseConclusionsController` + `ListMyPhaseConclusionsHandler` (`backend/src/Coaching.Application/Client/Queries/ListMyPhaseConclusions.cs`) là mẫu: lấy học viên bằng `IStudentRepository.GetByUserIdAsync(ICurrentUser.UserId)`, đọc phase bằng `IPhaseRepository.ListByStudentAsync(student.Id, student.CoachId)`.
- Phase Đã lên lịch tới hạn và bản chờ tới hạn được áp khi đọc bằng `PhaseActivation.CatchUpAsync` (`backend/src/Coaching.Application/Plans/PhaseActivation.cs`).
- Lệnh vòng đời phase khoá chương trình bằng `IPhaseRepository.LockProgramAsync` trong `IUnitOfWork.ExecuteInTransactionAsync` (`LivePhaseLoader`, `backend/src/Coaching.Application/Plans/LivePhaseLoader.cs`). `PausePhaseHandler` ở `backend/src/Coaching.Application/Plans/Commands/PausePhase.cs`.
- Client Angular (`frontend/projects/client`): routes `/login`, `/kich-hoat`, `/quen-mat-khau`, `/dat-lai-mat-khau`, `/hom-nay` (placeholder `ClientHomeComponent`); `ClientShellComponent` chỉ có mục "Hôm nay". Helper định dạng liều/chỉ tiêu/macro nằm trong `projects/admin/src/app/plans` (`dose.ts`, `target-text.ts`, `nutrition-math.ts`).

### Kiến trúc tổng quan (high-level / system context)
N/A — gói trong một backend và app client của cùng repo, không có integration ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f11-hom-nay-lich-dinh-duong-001`
  - **Quyết định**: Nội dung một ngày lấy bằng method mới `Phase.ContentOn(day)` = `VersionOn(day)?.Content ?? CaptureContent()`. Buổi của một ngày lấy từ `PlannedSchedule.Placements(from, to)` mới, trả `SessionPlacement(Date, Origin, Name)` (Origin = ngày gốc trước khi dời); nội dung buổi = buổi trong `ContentOn(Origin)` có `Weekday` = thứ của ngày "theo lịch gốc" của `Origin` (`TimelineOn(today).ScheduleDateOf(Origin)`). `Sessions()` giữ nguyên chữ ký, dựng từ `Placements`.
  - **Lý do**: Một nguồn cho cả trang học viên, tiến độ coach và kiểm dời buổi (BR-f11-hom-nay-lich-dinh-duong-005, BR-f11-hom-nay-lich-dinh-duong-006, BR-f11-hom-nay-lich-dinh-duong-019); `PlannedSession` giữ nguyên nên test F08 không đổi.
  - **Trade-off chấp nhận**: `ContentOn` của phase chưa có phiên bản chụp nội dung hiện tại mỗi lần gọi; mỗi request gọi tối đa ~10 lần trên dữ liệu đã nạp nên chấp nhận.

- `ADR-f11-hom-nay-lich-dinh-duong-002`
  - **Quyết định**: Domain service `StudentPhases` (`Domain/Plans`) chọn phase cho học viên từ danh sách phase của học viên: `Current` = phase sống (Running/Paused), không có thì Scheduled có ngày hẹn sớm nhất, không có thì Ended có `EndedOn` muộn nhất; `Upcoming` = Scheduled sớm nhất khác `Current`; `IsVisible(phase)` = mọi trạng thái trừ Draft; `HasContent(phase)` = Running, Paused, Ended. Mọi query học viên đi qua lớp này; phase Draft hay Scheduled gọi lịch/dinh dưỡng → 404 `phase.not_found`.
  - **Lý do**: BR-f11-hom-nay-lich-dinh-duong-001…004 là quy tắc nghiệp vụ, đặt một chỗ trong Domain để test được và không lặp ở ba handler.
  - **Trade-off chấp nhận**: Đọc mọi phase của học viên mỗi request (thường < 10 dòng, không nạp nội dung) — rẻ.

- `ADR-f11-hom-nay-lich-dinh-duong-003`
  - **Quyết định**: Dời buổi do domain service `SessionRescheduler.Plan(phase, moves, loggedDays, coachingStatus, today, from, to)` (`Domain/Tracking`) kiểm theo thứ tự: coaching Ended → phase Running → `from` có đúng một buổi dự kiến (Placements) → ngày đó chưa có nhật ký → `to` ≥ hôm nay → `to` ≤ `EndDate` → cùng tuần (`TimelineOn(today).WeekOf`) → `to` không có buổi dự kiến và không có nhật ký; trả `SessionMoveChange`: `Create(origin, to)`, `Retarget(move, to)` (đã có lần dời → `SessionMove.Retarget`), `Cancel(move)` (`to` = ngày gốc). Không đổi schema: lần dời vẫn một dòng mỗi ngày gốc.
  - **Lý do**: Giữ invariant "một ngày gốc một dòng" mà PlannedSchedule cần (dời lần 2 tạo dòng mới sẽ làm mất buổi — đã thấy ở discovery); toàn bộ BR dời buổi test được thuần Domain.
  - **Trade-off chấp nhận**: Không lưu người dời và thời điểm (Out of Scope của spec).

- `ADR-f11-hom-nay-lich-dinh-duong-004`
  - **Quyết định**: Lệnh `POST /api/client/me/phases/{phaseId}/session-moves` chạy trong `IUnitOfWork.ExecuteInTransactionAsync`, khoá chương trình bằng `IPhaseRepository.LockProgramAsync` trước khi nạp phase, moves (tracked, qua repository mới `ISessionMoveRepository` ở `Domain/Tracking`) và ngày có nhật ký.
  - **Lý do**: NFR-f11-hom-nay-lich-dinh-duong-003 — hai lần dời đồng thời, hoặc dời song song với coach tạm dừng/kết thúc phase, chạy tuần tự trên cùng khoá vòng đời đã có; không cần index mới.
  - **Trade-off chấp nhận**: Dời buổi chờ khoá khi coach đang thao tác vòng đời cùng chương trình (hiếm, vài chục ms).

- `ADR-f11-hom-nay-lich-dinh-duong-005`
  - **Quyết định**: Server tính sẵn danh sách ngày dời hợp lệ của từng buổi trong DTO lịch tuần (`moveTargets`), bằng chính `SessionRescheduler` (thử từng ngày của tuần). Web chỉ hiển thị "Giữ nguyên" + các ngày đó; lệnh dời vẫn kiểm lại.
  - **Lý do**: Không nhân đôi quy tắc dời ở Angular (CLAUDE.md: không nhân đôi logic nghiệp vụ); prototype chỉ liệt kê ngày được dời.
  - **Trade-off chấp nhận**: Tính 7 lần × số buổi tuần mỗi lần mở lịch — vài trăm phép so sánh trong bộ nhớ.

- `ADR-f11-hom-nay-lich-dinh-duong-006`
  - **Quyết định**: `PausePhaseHandler` gọi `ISessionMoveRepository.RemoveFromAsync(phaseId, pausedOn)` trong cùng transaction, xoá các dòng có `FromDate ≥ pausedOn` hoặc `ToDate ≥ pausedOn`.
  - **Lý do**: BR-f11-hom-nay-lich-dinh-duong-021; tạm dừng làm lùi "ngày theo lịch gốc" nên lần dời cũ sẽ trỏ sai buổi.
  - **Trade-off chấp nhận**: Học viên phải dời lại sau khi coach tiếp tục phase.

- `ADR-f11-hom-nay-lich-dinh-duong-007`
  - **Quyết định**: DTO học viên mới trong `Application/Client` (`MyTodayDto`, `MyWeekDto`, `MyNutritionDto`, `MySessionDto`…), không dùng lại DTO admin (`PhaseDetailDto`). Không có trường: `Student.InternalNote`, `Phase.NextPhaseNote`, `OriginalMeals`, `PhaseVersion.Reason/CreatedByUserId/Changes`, số bản, phiên bản Cancelled/NotApplied.
  - **Lý do**: NFR-f11-hom-nay-lich-dinh-duong-002 — DTO riêng loại trường nội bộ ngay ở kiểu dữ liệu, test chỉ cần kiểm JSON không chứa chuỗi nội bộ.
  - **Trade-off chấp nhận**: Thêm vài record DTO trùng một phần với phía admin.
  - **Bổ sung (exec-plan, PO uỷ quyền 14/12/2026)**: ghi chú giáo án dành cho học viên (`MyPhaseDto.ScheduleNote`, `MySessionDto.Note`, `MyExerciseDto.Note`) được miễn quét "Note" của ADR-f02-ho-so-hoc-vien-007 (danh sách miễn trừ trong `ClientDtoTests`).

- `ADR-f11-hom-nay-lich-dinh-duong-008`
  - **Quyết định**: Thuật ngữ là dữ liệu tĩnh trong app client (`projects/client/src/app/glossary/glossary.data.ts`), chép nguyên văn `window.__CLIENT__.glossary` của prototype; không có API.
  - **Lý do**: BR-f11-hom-nay-lich-dinh-duong-024 (nội dung chung cố định, xem được khi chưa có phase); PRD ghi "nội dung tĩnh, seed từ prototype".
  - **Trade-off chấp nhận**: Đổi thuật ngữ cần deploy lại web client.

- `ADR-f11-hom-nay-lich-dinh-duong-009`
  - **Quyết định**: Route client tiếng Việt `/hom-nay`, `/lich-tap` (query `?tuan=<n>`), `/dinh-duong`, `/thuat-ngu`; shell có 4 mục theo thứ tự prototype (bỏ "Tiến độ" và nút "Check-in hôm nay" tới F12). Helper định dạng phía client (`projects/client/src/app/plan/plan-format.ts`): ngày `dd/MM`, số `vi-VN`, chỉ tiêu, liều — viết riêng cho client, không import từ `projects/admin`.
  - **Lý do**: ADR-f01-p1-tai-khoan-hoc-vien-010 (route tiếng Việt); app không được import chéo app khác, và F12 mới biết helper nào thật sự dùng chung để dời vào `shared`.
  - **Trade-off chấp nhận**: Định dạng chỉ tiêu/liều có hai bản (admin, client) cho tới khi gom vào `shared`.

### Component Design
- **Domain/Plans**
  - `Phase.ContentOn(DateOnly day)` → `PhaseContent` (ADR-001).
  - `StudentPhases` (static): `Current(IReadOnlyList<Phase>)`, `Upcoming(IReadOnlyList<Phase>, Phase? current)`, `IsVisible(Phase)`, `HasContent(Phase)` (ADR-002).
  - `PhaseContent.SessionAt(int weekday)` → `SessionContent?`.
- **Domain/Tracking**
  - `SessionPlacement(DateOnly Date, DateOnly Origin, string Name)`; `PlannedSchedule.Placements(from, to)`; `Sessions` dựng từ đó.
  - `SessionMove.Retarget(DateOnly to)` (ngày mới khác ngày gốc).
  - `SessionRescheduler` (static) + `SessionMoveChange` (abstract record: `Create`, `Retarget`, `Cancel`) + `RescheduleCodes` (mã lỗi).
  - `ISessionMoveRepository`: `ListForUpdateAsync(phaseId)`, `Add`, `Remove`, `RemoveFromAsync(phaseId, day)`.
- **Application/Client**
  - `StudentPlanReader` (internal): nạp học viên theo token, danh sách phase, chọn phase (StudentPhases), `CatchUpAsync`, nạp trọn phase có nội dung, moves và ngày có nhật ký; cung cấp `DayView`(ngày, buổi + nội dung, tạm dừng?) cho các query.
  - Queries: `GetMyToday`, `GetMyWeek`, `GetMyNutrition`. Command: `MoveMySession`.
  - DTO: `MyPlanDtos.cs`. Lỗi: `MyPlanErrors.cs`.
- **Application/Plans/Commands/PausePhase.cs**: gọi `ISessionMoveRepository.RemoveFromAsync` (ADR-006).
- **Infrastructure**: `SessionMoveRepository` (`backend/src/Coaching.Infrastructure/Tracking/SessionMoveRepository.cs`), đăng ký DI.
- **Api**: `Controllers/Client/MyPlanController.cs` (4 action).
- **Frontend client**: `plan/my-plan.api.ts`, `plan/my-plan.models.ts`, `plan/plan-format.ts`, `home/client-home.component.*` (viết lại), `schedule/schedule-page.component.*`, `nutrition/nutrition-page.component.*`, `glossary/glossary-page.component.*` + `glossary.data.ts`, `shell/client-shell.component.ts` (4 mục), `app.routes.ts`; icon `calendar`, `book` thêm vào `shared/src/lib/ui/icons.ts`.

### API Contracts
Tất cả trên `ClientControllerBase` (StudentOnly; coach gọi → 403). Không nhận `studentId`; phase của học viên khác, phase Draft, phase Scheduled (với lịch/dinh dưỡng/dời) → 404 `phase.not_found`. Ngày dạng `yyyy-MM-dd`.

| Method | Path | Body / Query | Trả về |
|---|---|---|---|
| GET | `/api/client/me/today` | — | `MyTodayDto` |
| GET | `/api/client/me/phases/{phaseId}/weeks/{week}` | `week` 1…số tuần (ngoài khoảng → 400 `plan.week_invalid`) | `MyWeekDto` |
| GET | `/api/client/me/nutrition` | — | `MyNutritionDto` (không có phase có nội dung → `phase = null`) |
| POST | `/api/client/me/phases/{phaseId}/session-moves` | `{from, to}` | 204 |

- `MyTodayDto { today, greetingName, phase: MyPhaseDto?, upcoming: MyUpcomingDto?, week: MyWeekStripDto?, session: MySessionDto?, targets: MyTargetsDto?, menu: { kcal, protein }?, nextSession: { name, date }? }`
  - `MyPhaseDto { id, name, status, startDate, endDate (dự kiến), weeks, sessionsPerWeek, goal, scheduleNote, pausedSince?, endedOn?, weekNumber? }` — `weekNumber` null khi hôm nay ngoài phase hoặc quá ngày kết thúc dự kiến.
  - **Bổ sung (exec-plan, PO uỷ quyền 14/12/2026)**: `MyPhaseDto.WeekStarts` — ngày bắt đầu từng tuần theo `PhaseTimeline` (đã lùi theo ngày tạm dừng) để chip tuần ở Lịch hiển thị đúng.
  - `MyUpcomingDto { name, startDate, waitsForCurrent }` — `waitsForCurrent` = ngày hẹn ≤ hôm nay và đang có phase sống (BR-f11-hom-nay-lich-dinh-duong-002).
  - `MyWeekStripDto { number, start, end, days: [{ date, sessionName?, isToday, isPaused }] }`.
  - `MyTargetsDto { steps, sleep, water, salt: { kind, from, to? }? }` theo `ContentOn(today)`.
- `MyWeekDto { phase: MyPhaseDto, number, start, end, days: [MyDayDto] }`; `MyDayDto { date, isToday, isPaused, sessions: [MySessionDto] }` (nhiều buổi chỉ khi coach đổi lịch sau khi dời — Out of Scope ghi "hiện cả hai").
  - `MySessionDto { name, date, origin, type, muscleGroups, durationMinutes, note, exercises: [{ name, muscleGroup, equipment, videoUrl, sets, reps, rir, rpe, restSeconds, note }], canMove, moveTargets: [date] }`.
- `MyNutritionDto { phase: { id, name, status }?, effectiveFrom, water?, salt?, totals: { kcal, carb, fat, protein }?, meals: [{ name, startTime?, endTime?, totals, items: [{ name, quantity, unit, countsMacro }] }], supplements: [{ name, dose, group, schedule, timing }] }` — `totals` null khi thực đơn trống (BR-f11-hom-nay-lich-dinh-duong-022); phase Ended lấy `ContentOn(EndedOn)`, còn lại `ContentOn(today)`.
- Lỗi dời (`MyPlanErrors`, Kind): 409 `session_move.coaching_ended`, 409 `session_move.phase_not_running`, 404 `session_move.no_session`, 409 `session_move.logged`, 400 `session_move.past_day`, 400 `session_move.after_end`, 400 `session_move.other_week` (message "Chỉ dời trong cùng tuần. Muốn dời sang tuần khác, hãy liên hệ coach."), 409 `session_move.day_taken` ("Ngày đó đã có buổi tập."), 409 `session_move.day_logged` ("Ngày đó đã có nhật ký."), 400 `session_move.same_day` (from = to).

### Data Model / Database Changes
N/A — dùng bảng `SessionMoves` (v0.11.0) như cũ; dời lần 2 sửa `ToDate`, dời về ngày gốc xoá dòng.

### Data Flow
Dời buổi:
```mermaid
sequenceDiagram
  participant W as Web client
  participant C as MyPlanController
  participant H as MoveMySessionHandler
  participant D as SessionRescheduler
  participant DB as SQL Server
  W->>C: POST /me/phases/{id}/session-moves {from,to}
  C->>H: HandleAsync
  H->>DB: Student theo token; ProgramId của phase (StudentId khớp)
  H->>DB: BEGIN TRAN; LockProgram (UPDLOCK)
  H->>DB: Phase (trọn nội dung), SessionMoves (tracked), ngày có SessionLogs
  H->>D: Plan(...)
  D-->>H: Create / Retarget / Cancel hoặc DomainException
  H->>DB: Add / sửa / Remove SessionMove; COMMIT
  H-->>W: 204 (lỗi → ProblemDetails)
```

### Thiết kế giao diện (UI)
- **Design link**: prototype `docs/duobexiuuu-coaching-design.html` (không Figma); bản trích `.kv/sdd/f11-prototype-HvHomNay.txt`, `-HvLich.txt`, `-HvDinhDuong.txt`, `-HvThuatNgu.txt`.
- **Platform**: Angular client (mobile-first, breakpoint 880px, rail ≥ 880px / tab bar < 880px). Shell: rail và tab bar có 4 mục `Hôm nay`, `Lịch tập`, `Dinh dưỡng`, `Thuật ngữ` (tab bar `repeat(5, …)` của prototype giữ 5 cột: 4 mục + menu người dùng như hiện tại). H1 rộng: Hôm nay 54px; Lịch, Dinh dưỡng, Thuật ngữ theo `S.h1` của từng page; hẹp 38px.
- **Màn hình**
  - `HvHomNay` → `/hom-nay`: lời chào "Chào {tên}, hôm nay tập {buổi}" / "hôm nay nghỉ"; dòng phase "Phase …, tuần n/N (dd/MM–dd/MM)"; dải 7 ngày "Lịch tuần n" + "Xem giáo án" (→ `/lich-tap`); thẻ "Buổi hôm nay, k bài" (tên, ghi chú buổi hoặc "Mở đầu bằng …" từ 3 bài đầu) — **không** có nút "Bắt đầu ghi buổi tập" (F12); "Lời dặn của coach cho {phase}" (ghi chú lịch tuần) + "Xem lịch cả phase"; cột phải tiêu đề "Chỉ tiêu hôm nay" *(suy ra — prototype "Việc còn thiếu" để F12)* với thẻ bước/nước/muối dạng "Chỉ tiêu 8.000–10.000" (không có số thực tế, không có thanh tiến độ); "Thực đơn mỗi ngày" (→ `/dinh-duong`); "Buổi kế tiếp". Trạng thái *(suy ra)*: chưa có phase "Coach đang chuẩn bị giáo án cho bạn."; phase Đã lên lịch "{Phase} bắt đầu dd/MM." hoặc "{Phase} bắt đầu khi phase hiện tại kết thúc."; Tạm dừng "{Phase} đang tạm dừng từ dd/MM."; Đã kết thúc "{Phase} đã kết thúc ngày dd/MM."; quá ngày kết thúc dự kiến: dòng phase ghi "đã qua ngày kết thúc dự kiến dd/MM".
  - `HvLich` → `/lich-tap?tuan=n`: tiêu đề "Lịch và giáo án", dòng "{Phase}, dd/MM–dd/MM. k buổi mỗi tuần. Mục tiêu: …"; chip tuần "Tuần n (dd/MM)" + ", hiện tại"; danh sách ngày (thứ, ngày, tên buổi/"Nghỉ", "k bài, nhóm cơ", nhãn `Hôm nay`/`Chưa tập`/`Nghỉ`, thêm `Tạm dừng` cho ngày dừng *(suy ra, nền `--pausedBg`)*); chi tiết: "{Thứ} dd/MM, tuần n", tên buổi, "Nhóm cơ. Dụng cụ: …", từng bài (tên, "Video mẫu" khi có link, liều "3 sets × 8–10 reps · RIR 1–2 · nghỉ 2 phút", ghi chú), khối "Dời buổi sang" (select "Giữ nguyên" + "{Thứ} dd/MM (đang nghỉ)" từ `moveTargets`, đổi lựa chọn → gọi lệnh dời, tải lại tuần; lỗi hiện message ProblemDetails dưới select, `role="alert"` *(suy ra)*); không có `moveTargets` và `canMove = false` → ẩn khối dời; ngày nghỉ: "Ngày nghỉ. Đi bộ đủ {chỉ tiêu bước} bước, uống {nước} lít nước, ăn theo thực đơn như ngày tập." (vế thiếu chỉ tiêu thì bỏ). Không có nút "Mở nhật ký buổi" (F12).
  - `HvDinhDuong` → `/dinh-duong`: tiêu đề, dòng "Áp dụng từ dd/MM trong {phase}, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: {nước} lít nước, {muối} g muối."; không có tab loại ngày (prototype `tabs: []`); khối "Mục tiêu mỗi ngày" kcal + Protein/Carb/Fat; "Thực đơn theo bữa" (món + lượng; ghi chú "Khoảng N kcal, protein N g" hoặc "Không tính vào macro trong ngày"); "Thực phẩm bổ sung" theo nhóm (Sản phẩm, Liều, Dùng lúc; chip "{nhóm}, {ngày tập|mỗi ngày}"). Trống *(suy ra)*: "Coach chưa thêm thực đơn cho phase này.", "Phase này không có thực phẩm bổ sung.", chưa có phase "Coach đang chuẩn bị giáo án cho bạn."
  - `HvThuatNgu` → `/thuat-ngu`: tiêu đề, mô tả, chip nhóm ("Tất cả" + từng nhóm), lưới nhóm thuật ngữ theo `S.grid` (cột) — dữ liệu tĩnh ADR-008.

---

## 4. Các phương án đã cân nhắc

- **Lưu lần dời nối tiếp (mỗi lần dời một dòng mới)** — loại: `PlannedSchedule` đọc tên buổi theo `FromDate`, dòng thứ hai có `FromDate` là ngày nghỉ gốc nên buổi biến mất; sửa `ToDate` của dòng sẵn có đơn giản hơn.
- **Unique index `(PhaseId, ToDate)` thay cho khoá chương trình** — loại: không chặn được tranh chấp "dời về ngày gốc" song song với "dời buổi khác vào ngày gốc"; khoá chương trình đã có và cũng tuần tự hoá với tạm dừng.
- **Web tự tính ngày dời hợp lệ** — loại: nhân đôi 8 quy tắc dời ở Angular.

---

## 5. Implementation Map

| # | File | Thay đổi | BR / ADR |
|---|---|---|---|
| 1 | `backend/src/Coaching.Domain/Plans/Phase.cs`, `PhaseContent.cs` | `ContentOn`, `SessionAt` | BR-005, BR-007, ADR-001 |
| 2 | `backend/src/Coaching.Domain/Plans/StudentPhases.cs` (C) | chọn phase | BR-001…004, ADR-002 |
| 3 | `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` | `SessionPlacement`, `Placements` | BR-006, BR-008, BR-009, BR-010, BR-019 |
| 4 | `backend/src/Coaching.Domain/Tracking/SessionMove.cs`, `SessionRescheduler.cs` (C), `ISessionMoveRepository.cs` (C) | `Retarget`, kiểm dời | BR-011…018, BR-020, ADR-003 |
| 5 | `backend/src/Coaching.Infrastructure/Tracking/SessionMoveRepository.cs` (C), `DependencyInjection.cs` | repo ghi | ADR-004 |
| 6 | `backend/src/Coaching.Application/Client/StudentPlanReader.cs`, `MyPlanDtos.cs`, `MyPlanErrors.cs`, `Queries/GetMyToday.cs`, `Queries/GetMyWeek.cs`, `Queries/GetMyNutrition.cs`, `Commands/MoveMySession.cs` (C), `DependencyInjection.cs` | query + lệnh | BR-022, BR-023, ADR-004, ADR-005, ADR-007, NFR-001…003 |
| 7 | `backend/src/Coaching.Application/Plans/Commands/PausePhase.cs` | huỷ lần dời | BR-021, ADR-006 |
| 8 | `backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs` (C) | 4 endpoint | NFR-001 |
| 9 | `frontend/projects/client/src/app/**` (xem Component Design), `frontend/projects/shared/src/lib/ui/icons.ts` | 4 màn + shell | BR-024, ADR-008, ADR-009 |

Thứ tự gợi ý: 1–3 → 4–5 → 6 (today/week/nutrition) → 6 (move) + 7 → 8 song song 6 → 9.

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá trong `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature` (`@api` qua Reqnroll gọi `/api/client/me/*` bằng token học viên; BR-019 kiểm qua tiến độ phase phía admin; `@web` cho thuật ngữ). Gỡ `@ignore @chua-lam-f11` theo từng task. Thêm một kịch bản `@web` e2e cho Hôm nay + dời buổi trên Lịch ở task UI.

### Unit / Integration
- Domain: `StudentPhasesTests`, `PhaseContentOnTests`, `PlannedSchedulePlacementTests`, `SessionReschedulerTests` (mỗi BR dời một nhóm test, tên `BR0xx_…`).
- Application: handler today/week/nutrition với repository giả (chọn phase, ngày tạm dừng, quá hạn, kết thúc).
- Integration (`Coaching.Api.IntegrationTests/Client/`): học viên A không đọc/dời được phase của B (404), coach gọi → 403, JSON không chứa chuỗi nội bộ, dời đồng thời (2 request song song → một 204 một 409), tạm dừng xoá lần dời.
- Frontend Vitest: component từng màn (render theo DTO mẫu, trạng thái rỗng, gọi dời buổi), `plan-format.spec.ts`.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `cd frontend && npx ng test client --watch=false && npx ng build client`
- `cd frontend && npm run e2e` (compose, `AUTH_PERMIT_PER_MINUTE=1000`)

### Manual verification
- So ảnh 4 màn với prototype ở 390px và 1280px (`docs/duobexiuuu-coaching-design.html`).
- Trang Hôm nay trên điện thoại thật qua 4G (DevTools "Fast 4G") < 1s (NFR-f11-hom-nay-lich-dinh-duong-004).

---

## 7. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Coach phát hành phiên bản xếp buổi vào ngày đã có buổi dời tới → ngày có 2 buổi | Thấp | DTO ngày là danh sách buổi; web hiện cả hai; Out of Scope ghi rõ |
| Phase có phiên bản cũ thiếu trường (bản chụp trước F05b) | Thấp | `PhaseContent` đã mặc định danh sách rỗng / `ActivityTargets.Empty` |
| `ScheduleDateOf` dùng `TimelineOn(today)` khác giữa các lần đọc khi phase vừa tiếp tục | Thấp | Mọi tính toán trong một request dùng cùng `today` từ `IClock` |

---

## 8. Cross-Cutting Concerns

### Security
Mọi handler lấy học viên từ `ICurrentUser.UserId`; phase đọc qua `ListByStudentAsync(student.Id, student.CoachId)` rồi `GetAsync(id, student.CoachId)` và kiểm `phase.StudentId == student.Id` (NFR-f11-hom-nay-lich-dinh-duong-001). DTO riêng (ADR-007).

### Performance
Hôm nay: 1 truy vấn học viên + 1 danh sách phase + 1 phase trọn nội dung (split query) + moves + ngày nhật ký — ~6 round-trip, < 100 ms trên dữ liệu MVP. Web: lazy route mỗi màn; Hôm nay gọi đúng một API.

### Monitoring & Observability
Log Information khi dời buổi (phaseId, from, to, loại thay đổi) — không log tên học viên.

### Backward Compatibility
API mới; `PlannedSchedule.Sessions` giữ chữ ký; `PausePhase` thêm bước xoá lần dời (F10 không đổi hợp đồng).

### Migration & Rollout
N/A — không đổi schema; dữ liệu `SessionMoves` cũ (chỉ có ở môi trường test) vẫn hợp lệ.

---

## 9. Open Questions
| # | Question | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Tiêu đề cột phải trang Hôm nay khi chưa có "Việc còn thiếu"? | PO | "Chỉ tiêu hôm nay" *(suy ra)* — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-02 | Tab bar giữ 5 cột khi chỉ có 4 mục + menu người dùng? | PO | Giữ 5 cột (4 mục + menu người dùng như shell hiện tại) — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
