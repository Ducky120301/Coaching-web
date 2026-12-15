---
doc-id: 2026-12-15-f14-chinh-hanh-vi-nho
status: ready
---

# Technical Design: F14 — Chỉnh hành vi nhỏ sau chạy thử

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-15 |
| Spec | `docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md` |
| BDD | Rule `@BR-f14-chinh-hanh-vi-nho-*` thêm vào `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`, `features/hoc-vien/giao-an/hom-nay-lich-dinh-duong.feature`, `features/theo-doi/review/xu-ly-review-tuan.feature`, `features/theo-doi/dashboard/viec-can-xu-ly.feature`, `features/theo-doi/tien-do/tien-do-phase.feature`, `features/giao-an/phat-hanh/tong-ket-chuyen-phase.feature`; mọi scenario mới gắn `@ignore @chua-lam-f14` |
| Design | Prototype `docs/duobexiuuu-coaching-design.html` — page `HvNhatKy`, `HvHomNay`, `HvLich`, `HvDinhDuong`, `Admin-Review`, `Admin-Dashboard`, `AdHoSo` (bản trích `.kv/sdd/f11-prototype-*.txt`, `.kv/sdd/f08-prototype-*.txt`, `.kv/sdd/f09-prototype-Admin-Review.txt`) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
12 lệch hành vi nhỏ sau chạy thử (spec §1), rải ở nhật ký, lịch, dời buổi, dinh dưỡng (web học viên), review, dashboard, tiến độ phase (web admin) và hai API xem trước của F10.

### Goals
- Mỗi BR của spec có đúng một chỗ thực thi, test tên `BR0xx_…`/`ADR0xx_…`.
- Không đổi schema, không thêm endpoint; chỉ thêm trường DTO và mã lỗi.

### Non-Goals
- Index DB, e2e F01 chập chờn, dời buổi trong tuần quá hạn, thời điểm theo nhóm thực phẩm (spec §5).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- Lịch học viên: `Coaching.Domain/Tracking/StudentSchedule.cs` (dựng trên `PlannedSchedule` + `PhaseTimeline`), API `Application/Client/Queries/GetMyWeek.cs` (400 `plan.week_invalid` ngoài 1…`Timeline.Weeks`), DTO `Application/Client/MyPlanDtos.cs` (`MyPhaseDto.WeekStarts` = `Timeline.WeekRanges()`), web `frontend/projects/client/src/app/schedule/*`.
- Nhật ký: `Coaching.Domain/Tracking/TrainingLogPolicy.cs`, `Application/Client/MyTrackingErrors.cs`, `Application/Client/Queries/GetMySessionLog.cs` (`BlockedCode` = mã của `DomainException`), web `session-log/*`.
- Dời buổi: `Application/Client/Commands/MoveMySession.cs`, `Application/Client/MyPlanErrors.cs`, `Domain/Tracking/SessionRescheduler.cs`.
- Tiến độ phase: `Domain/Tracking/PhaseProgressCalculator.cs` (`Summarize`), người dùng `Summary.Averages`: `Compare`, `PhaseResultEvaluator` (tổng kết F10), API tiến độ admin, F13 chỉ dùng `Weeks`.
- Xem trước F10: `Application/Plans/Queries/PreviewExtend.cs`, `PreviewResume.cs`; lệnh dùng `LivePhaseLoader.RejectEndedCoaching`.
- Admin web: `dashboard/*` + `dashboard-groups.store.ts`, `shell/admin-shell.component.ts`, `students/progress-format.ts`, `students/phase-progress.component.ts`, `reviews/review-page.component.*`.

### Kiến trúc tổng quan (high-level / system context)
N/A — mỗi mục gói trong một component sẵn có (Domain → Application → Api → web); không có integration mới, không đổi hợp đồng tiêu thụ bởi bên thứ ba (API chỉ do hai app Angular cùng repo gọi, chỉ thêm trường).

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f14-chinh-hanh-vi-nho-001`
  - **Quyết định**: Thêm `TrainingLogCodes.PhaseEnded = "training_log.phase_ended"`. `TrainingLogPolicy.CheckStart`: sau kiểm coaching, `phase.Status == Ended` → `DomainException(PhaseEnded, "Phase đã kết thúc, không ghi được buổi mới.")`; trạng thái khác `Running` giữ `PhaseNotRunning`. `MyTrackingErrors` map `PhaseEnded` → 409. Web `session-log-page.component.ts` thêm vào `BLOCKED`: `'training_log.phase_ended': 'Phase đã kết thúc, không ghi được buổi mới.'`.
  - **Lý do**: `BlockedCode` của GET nhật ký và lỗi của lệnh ghi đều lấy mã từ cùng policy, nên một chỗ sửa phủ cả hai (BR-f14-chinh-hanh-vi-nho-002).
  - **Trade-off chấp nhận**: Client cũ chưa biết mã mới sẽ không có câu (không xảy ra — deploy cùng web).

- `ADR-f14-chinh-hanh-vi-nho-002`
  - **Quyết định**: `MyPlanErrors.ScheduleChanged = new("session_move.schedule_changed", "Lịch vừa thay đổi, tải lại để xem mới nhất.", ErrorKind.Conflict)`; `MoveMySession` nhánh `ConcurrencyConflictException` trả lỗi này thay `PhaseErrors.Conflict`. Câu `SessionMoveCodes.DayTaken` ở `SessionRescheduler` và `MyPlanErrors.MoveConflict` đổi thành "Ngày này đã có buổi." (mã giữ `session_move.day_taken`).
  - **Lý do**: Lỗi phía học viên đã có bảng riêng (`MyPlanErrors`); `PhaseErrors.Conflict` của coach giữ nguyên (BR-f14-chinh-hanh-vi-nho-003, BR-f14-chinh-hanh-vi-nho-007). Web hiện `error.title` nên không sửa web.
  - **Trade-off chấp nhận**: Mã mới cho học viên khác mã coach — test cũ kiểm `phase.conflict` ở lệnh dời phải đổi.

- `ADR-f14-chinh-hanh-vi-nho-003`
  - **Quyết định**: `StudentSchedule.VisibleWeeks` (int) = max(`Timeline.Weeks`, `Timeline.WeekOf(anchor)`), với anchor: Running → max(`Today`, `Next()?.Date ?? Today`); Paused → `PausedSince − 1` (nếu ≥ ngày bắt đầu, ngược lại không có anchor); Ended → `EndedOn`. `PhaseTimeline.WeekOf` đã trả số tuần > N cho ngày quá hạn; ngày rơi vào khoảng dừng → bỏ anchor. `GetMyWeek` kiểm `1 ≤ week ≤ schedule.VisibleWeeks` (giữ `MyPlanErrors.WeekInvalid`), dựng ngày bằng `schedule.ExpectedSessionsOn(day)` thay `SessionsOn(day)`. `MyPlanViews.Phase(...)` đặt `WeekStarts` = `Enumerable.Range(1, schedule.VisibleWeeks).Select(n => schedule.Week(n).Start)`; `Weeks` giữ N.
  - **Lý do**: Một hàm Domain quyết định "tuần nào xem được" cho cả Hôm nay và Lịch, kiểm được ở Domain test (BR-f14-chinh-hanh-vi-nho-004); `ExpectedSessionsOn` đã chiếu lịch tuần sau `LastDay` cho phase sống nên tuần quá hạn có đủ buổi (BR-f14-chinh-hanh-vi-nho-006), cùng nguồn với dải 7 ngày và buổi kế tiếp. `SessionRescheduler.TargetsFor` vẫn chặn đích sau ngày kết thúc dự kiến → buổi tuần quá hạn `canMove = false` (BR-f11-015 giữ).
  - **Trade-off chấp nhận**: `Next()` được gọi thêm mỗi lần dựng `MyPhaseDto` (tối đa 7 ngày chiếu — rẻ). `WeekStarts.length` có thể > `Weeks`; web phải đếm chip theo `weekStarts`.

- `ADR-f14-chinh-hanh-vi-nho-004`
  - **Quyết định**: Web Lịch (`schedule.models.ts`, `schedule-page.component.ts`): chip tuần = `weekStarts.length`; tuần hiện tại = tuần có `weekStarts[n-1] ≤ today` lớn nhất khi `today` ≤ ngày cuối của tuần đó (hàm `currentWeekOf(p, today)`), dùng cho cả nhãn ", hiện tại" khi `weekNumber` null; `initialWeek(p, requested, today)`: `?tuan` hợp lệ trong 1…`weekStarts.length` → tuần đó; Ended → tuần chứa `endedOn` (giữ code hiện có, mở rộng tới `weekStarts.length`); Running quá hạn → `currentWeekOf`; còn lại `weekNumber ?? weekStarts.length`. Tải tuần: signal `requested` (số tuần đang chọn) đặt trước khi gọi API; `catchError` đặt `week` của tuần đó là rỗng (`weekFailed` = n, không hiện ngày của tuần cũ) và báo `LOAD_ERROR`; chip đang chọn theo `requested`, không theo `week()`. `switchMap` giữ để huỷ phản hồi cũ.
  - **Lý do**: Server đã quyết khoảng tuần (ADR-f14-chinh-hanh-vi-nho-003); web chỉ chọn mặc định và trình bày (BR-f14-chinh-hanh-vi-nho-005, BR-f14-chinh-hanh-vi-nho-008, BR-f14-chinh-hanh-vi-nho-009). Phase lấy từ `todayData().phase` khi `week()` lỗi để chip vẫn còn.
  - **Trade-off chấp nhận**: Logic "tuần hiện tại" ở web lặp một phần `PhaseTimeline.WeekOf` (chỉ so chuỗi ngày ISO trên `weekStarts` của server, không tự tính lùi tạm dừng).

- `ADR-f14-chinh-hanh-vi-nho-005`
  - **Quyết định**: `MyDayDto` thêm `MyTargetsDto? Targets` = `MyPlanViews.Targets(schedule.ContentOn(day).Targets)` cho ngày không tạm dừng (ngày tạm dừng → null). Web `restText` lấy `selectedDay().targets` thay `todayData().targets`.
  - **Lý do**: BR-f14-chinh-hanh-vi-nho-010 cần phiên bản của chính ngày; `ContentOn(day)` đã là nguồn BR-f11-005. Gửi theo ngày (7–10 bản ghi nhỏ) rẻ hơn thêm endpoint.
  - **Trade-off chấp nhận**: JSON tuần to hơn vài trăm byte.

- `ADR-f14-chinh-hanh-vi-nho-006`
  - **Quyết định**: `session-log-page.component.ts`: trong `run()` nhánh `next`, sau `ok?.()`, gọi `resendUnsavedNotes(skipSlot)`: với mỗi slot trong `unsavedNote` (trừ slot vừa lưu thành công bằng chính lệnh ghi chú) mà bài còn trong nhật ký → `saveExercise(e, this.currentRir(e), this.currentNote(e))`. Lệnh gửi lại đi qua `run()` như mọi lệnh; hỏng → `unsavedNote` giữ slot, không gửi lại ngay (chỉ chạy sau một lần thành công). `saveExercise` thêm tham số `skipResend` để gửi lại không kích hoạt vòng gửi lại lồng nhau trong cùng lượt.
  - **Lý do**: Mọi lệnh ghi đi qua `run()` → một điểm chèn (BR-f14-chinh-hanh-vi-nho-001). `currentRir` = `pendingRir` (đã trả về giá trị cũ khi lỗi) ?? RIR máy chủ → không ghi đè RIR mới bằng RIR cũ.
  - **Trade-off chấp nhận**: Thêm một request cho mỗi bài có ghi chú chưa lưu sau lần ghi thành công.

- `ADR-f14-chinh-hanh-vi-nho-007`
  - **Quyết định**: `PhaseProgressCalculator.Calculate` giữ danh sách `(WeekProgress, PlanContent content, DateOnly countedTo)` của từng tuần; `Summarize` nhận danh sách đó: chỉ số = hợp `TrackedMetrics.Of(content.Metrics)` của mọi tuần, theo thứ tự `TrackedMetrics.Of` chuẩn; với mỗi chỉ số, giá trị = check-in có ngày trong `[week.From, countedTo]` của các tuần theo dõi chỉ số đó → `ProgressMath.Average`; chỉ tiêu = `TargetOf(content.Targets, metric)` của tuần cuối theo dõi. `DaysPassed`, `Sessions`, `VolumePerWeek` không đổi. `PhaseResultEvaluator`, `Compare` dùng kết quả mới không sửa code.
  - **Lý do**: Bộ chỉ số tuần đã theo phiên bản ngày cuối được tính (BR-f08-023, quyết định PO 07/12); tính phase trên cùng các tuần đó giữ trung bình phase khớp bảng tuần (BR-f14-chinh-hanh-vi-nho-019, BR-f14-chinh-hanh-vi-nho-020, BR-f14-chinh-hanh-vi-nho-021).
  - **Trade-off chấp nhận**: Tổng kết F10 (Đạt/Chưa đạt) giờ đánh giá cả chỉ số đã bỏ giữa phase, với chỉ tiêu của tuần cuối theo dõi (spec OQ-04).

- `ADR-f14-chinh-hanh-vi-nho-008`
  - **Quyết định**: `PreviewExtendHandler` và `PreviewResumeHandler` inject `IStudentRepository`; sau khi nạp phase (404 trước), nạp học viên `students.GetAsync(phase.StudentId, coach.Id, ct)` (không thấy → `PhaseErrors.NotFound`) rồi `LivePhaseLoader.RejectEndedCoaching(student)` → 409 `phase.student_ended`. Thứ tự extend: coach → số tuần (400) → phase (404) → coaching (409) → `NewEnd`.
  - **Lý do**: Dùng lại đúng hàm của lệnh nên xem trước và lệnh không lệch (BR-f14-chinh-hanh-vi-nho-023).
  - **Trade-off chấp nhận**: Thêm một truy vấn học viên mỗi lần xem trước.

- `ADR-f14-chinh-hanh-vi-nho-009`
  - **Quyết định**: `DashboardGroupsStore` thêm `ensureLoaded()`: nếu `groups()` null và chưa có lần tải đang chạy → `DashboardApi.get({ q: '', status: 'all', phase: 'all', group: 'all' })`, thành công → `groups.set(d.groups)` (trừ khi dashboard đã ghi số trong lúc chờ), lỗi → `groups()` giữ null (nhóm không kèm số; không cần cờ lỗi riêng — không ai đọc). `AdminShell` gọi `ensureLoaded()` khi khởi tạo nếu URL không bắt đầu bằng `/dashboard` (dashboard tự đặt `groups` như hiện có — NFR-f14-chinh-hanh-vi-nho-003). Rail luôn render 7 nhóm của `GROUPS` (nhãn cố định theo thứ tự prototype), số đếm lấy từ `groups()` khi có. Dashboard thêm nhánh đang tải: `data()` null và `!failed()` → `<p class="empty" aria-busy="true">Đang tải việc cần xử lý…</p>` *(suy ra)*.
  - **Lý do**: Store đã là nguồn số đếm của rail; một lần tải dùng chung, không thêm endpoint đếm riêng (BR-f14-chinh-hanh-vi-nho-013, BR-f14-chinh-hanh-vi-nho-015).
  - **Trade-off chấp nhận**: Mở trang khác dashboard tốn một lần tính dashboard đầy đủ (p95 hiện < 500 ms).

- `ADR-f14-chinh-hanh-vi-nho-010`
  - **Quyết định**: `progress-format.ts` thêm `ONE_FIXED = new Intl.NumberFormat('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 1 })`; `metricValue` (trừ `steps`) và `perWeek` dùng `ONE_FIXED`; `changeText` giữ `ONE`. `phase-progress.component.ts` tiêu đề lấy tên từ `phases().find(p => p.id === selectedId())?.name ?? progress().phase.name`.
  - **Lý do**: Prototype AdHoSo "8,0", "7,0 giờ", "4,8" (BR-f14-chinh-hanh-vi-nho-018); tiêu đề theo lựa chọn của coach, không theo dữ liệu đã tải (BR-f14-chinh-hanh-vi-nho-017). Màn tổng kết/so sánh dùng chung `metricValue` nên đổi cùng lúc.
  - **Trade-off chấp nhận**: Thay đổi giữa phase vẫn bỏ ",0" (spec OQ-07).

- `ADR-f14-chinh-hanh-vi-nho-011`
  - **Quyết định**: `reviews/review-page.component.*`: computed `commentedText` = tên các bài trong `r.exercises` (thứ tự tuần) có `exerciseComments()[id].trim()` khác rỗng → `"Đã nhận xét: " + names.join(', ')`, rỗng → không render; đặt ngay dưới select bài (13px `--muted`, *(suy ra)*). Hai nút "Mở được"/"Chưa cấp quyền" chuyển vào cùng dòng flex với link (`display:flex; flex-wrap:wrap; align-items:center; gap:8px`), vẫn chỉ ở bản mới nhất.
  - **Lý do**: Đúng tech-design F09 §UI "(suy ra) … danh sách 'Đã nhận xét: {bài}…' dưới select", "bên cạnh mỗi link hai nút nhỏ 36px" (BR-f14-chinh-hanh-vi-nho-012); chỉ đổi web.
  - **Trade-off chấp nhận**: Hẹp 390px nút có thể xuống dòng dưới link (flex-wrap).

### Component Design
Mỗi ADR ở trên là một thay đổi cục bộ; không thêm module. Các mục chỉ web không cần ADR riêng:
- BR-f14-chinh-hanh-vi-nho-022: `home/client-home.component.ts` `sessionText` thêm `LOG_HINT` chỉ khi `session.logStatus` không phải `Completed`/`Skipped`.
- BR-f14-chinh-hanh-vi-nho-011: `nutrition/nutrition.models.ts` `supplementGroups` → `days: \`${GROUP_TITLE[g.group]}, ${SCHEDULE_TEXT[...]}\``.
- BR-f14-chinh-hanh-vi-nho-014, BR-f14-chinh-hanh-vi-nho-016: đã có (`dashboard.component.ts` `emptyText`, link tên) — chỉ thêm test + annotation.

### API Contracts
- `GET /api/client/me/phases/{phaseId}/weeks/{week}`: `week` hợp lệ 1…`phase.weekStarts.length` (trước: 1…`phase.weeks`); `days[].targets: { steps, sleep, water, salt } | null` mới.
- `MyPhaseDto.weekStarts` (mọi API client trả phase) có thể dài hơn `weeks`.
- `POST /api/client/me/phases/{phaseId}/session-moves`: 409 `session_move.schedule_changed` "Lịch vừa thay đổi, tải lại để xem mới nhất." (thay `phase.conflict`); 409 `session_move.day_taken` câu "Ngày này đã có buổi.".
- Ghi nhật ký (`PUT/DELETE /api/client/me/session-logs/{date}/...`): 409 `training_log.phase_ended` mới; `blockedCode` có thể là `training_log.phase_ended`.
- `GET /api/admin/phases/{id}/extend-preview?weeks=`, `GET /api/admin/phases/{id}/resume-preview`: thêm 409 `phase.student_ended` "Học viên đã kết thúc coaching.".

### Data Model / Database Changes
N/A — không đổi schema (NFR-f14-chinh-hanh-vi-nho-001); không Liquibase changeset.

### Data Flow
N/A — luồng giữ nguyên, chỉ đổi kết quả tính trong handler/Domain sẵn có.

### Thiết kế giao diện (UI)
- Design link: prototype `docs/duobexiuuu-coaching-design.html` (không có Figma). Chỉ đổi màn sẵn có:
  - `HvNhatKy` `/nhat-ky/:ngay` — câu chặn mới; gửi lại ghi chú (không đổi giao diện).
  - `HvHomNay` `/hom-nay` — câu `.desc` bỏ LOG_HINT khi Hoàn thành/Bỏ buổi.
  - `HvLich` `/lich-tap?tuan=n` — chip tuần quá hạn cùng kiểu chip hiện có ("Tuần 5 (28/12), hiện tại"); tải lỗi: vùng ngày thay bằng dòng lỗi hiện có (`.error`), không render danh sách ngày; câu ngày nghỉ theo ngày.
  - `HvDinhDuong` `/dinh-duong` — chip nhóm "{tên nhóm}, {ngày}" (prototype dùng "{g.when}, {g.days}"; lệch được chấp nhận — spec OQ-03).
  - `Admin-Review` `/hoc-vien/:id/review/:phaseId/:tuan` — dòng "Đã nhận xét: …" dưới select bài; nút đánh dấu cạnh link.
  - `Admin-Dashboard` `/dashboard` — dòng "Đang tải việc cần xử lý…" cùng style `.empty`; rail luôn có subnav 7 nhóm.
  - `AdHoSo` `/hoc-vien/:id` — tiêu đề tiến độ theo phase chọn; số "8,0".
- So ảnh 390px và 1280px với prototype cho các màn trên (manual).

---

## 4. Các phương án đã cân nhắc
- **Cắt buổi kế tiếp ở ngày kết thúc dự kiến (giữ lịch 1…N)** — bỏ: báo "không có buổi" trong khi phase vẫn có buổi theo lịch tuần (BR-f11-008).
- **Endpoint riêng đếm nhóm việc cho rail** — bỏ: thêm API + truy vấn trùng logic dashboard; một lần tải dùng chung đủ (ADR-f14-chinh-hanh-vi-nho-009).
- **Trung bình phase theo ngày theo dõi (phiên bản từng ngày)** — bỏ: lệch với bảng tuần vốn theo phiên bản ngày cuối tuần (spec OQ-04).

---

## 5. Implementation Map

| # | File | Thay đổi | BR / ADR |
|---|------|----------|----------|
| 1 | `backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs`, `Application/Client/MyTrackingErrors.cs`, web `session-log-page.component.ts` (BLOCKED) | M | BR 002 · ADR 001 |
| 2 | `Domain/Tracking/SessionRescheduler.cs`, `Application/Client/MyPlanErrors.cs`, `Commands/MoveMySession.cs` | M | BR 003, 007 · ADR 002 |
| 3 | `Domain/Tracking/StudentSchedule.cs` (+ `StudentScheduleTests`) | M | BR 004 · ADR 003 |
| 4 | `Application/Client/Queries/GetMyWeek.cs`, `MyPlanDtos.cs` (WeekStarts, ExpectedSessionsOn) | M | BR 006 |
| 5 | `MyPlanDtos.cs` (`MyDayDto.Targets`), web `my-plan.models.ts` | M | BR 010 · ADR 005 |
| 6 | web `schedule/schedule.models.ts`, `schedule-page.component.*` | M | BR 005, 008, 009 · ADR 004 |
| 7 | web `session-log/session-log-page.component.ts` | M | BR 001 · ADR 006 |
| 8 | web `home/client-home.component.ts`, `nutrition/nutrition.models.ts` | M | BR 011, 022 |
| 9 | `Domain/Tracking/PhaseProgressCalculator.cs` (+ tests) | M | BR 019, 020, 021 · ADR 007 |
| 10 | `Application/Plans/Queries/PreviewExtend.cs`, `PreviewResume.cs` | M | BR 023 · ADR 008 |
| 11 | admin `dashboard/*`, `shell/admin-shell.component.ts` | M | BR 013, 014, 015, 016 · ADR 009 |
| 12 | admin `students/progress-format.ts`, `phase-progress.component.ts` | M | BR 017, 018 · ADR 010 |
| 13 | admin `reviews/review-page.component.*` | M | BR 012 · ADR 011 |
| 14 | `frontend/e2e/steps/*`, `backend/tests/Coaching.Acceptance/Steps/*` | M | (bước Gherkin) |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7 → 8 → 9 → 10 → 11 → 12 → 13 → 14 (6 cần 4, 5).

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá ở các Rule `@BR-f14-chinh-hanh-vi-nho-*` (danh sách file ở Meta). Scenario `@api` chạy bằng Reqnroll khi task tương ứng gỡ `@ignore @chua-lam-f14`; `@web` gỡ ở task cuối; `@manual` giữ `@manual`, gỡ `@ignore @chua-lam-f14` khi code xong.

### Unit / Integration
- Domain: `TrainingLogPolicyTests` (BR002 Ended/Paused/coaching Ended), `SessionReschedulerTests` (câu day_taken), `StudentScheduleTests` (`VisibleWeeks`: chưa quá hạn = N; quá hạn tuần 5; buổi kế tiếp tuần 5; Paused; Ended sau dự kiến; tạm dừng đã đóng lùi mốc), `PhaseProgressCalculatorTests` (chỉ số bỏ tuần 3; bỏ giữa tuần; bỏ rồi thêm lại; chưa từng theo dõi; chỉ tiêu tuần cuối).
- Application/Integration: `GetMyWeek` tuần 5 quá hạn 200, tuần 7 400, ngày sau hôm nay có buổi, `days[].targets`; `MoveMySession` ConcurrencyConflict → `session_move.schedule_changed`; `PreviewExtend/PreviewResume` coaching Ended → 409, Paused → 200; `ClientDtoTests` tự quét `MyDayDto` mới.
- FE (Vitest): `schedule.models.spec.ts` (`initialWeek`, `currentWeekOf`), `schedule-page.component.spec.ts` (lỗi tải tuần mới, chip theo weekStarts, restText theo ngày), `session-log-page.component.spec.ts` (gửi lại sau set/xoá/RIR/trạng thái; lỗi tiếp; không đè RIR), `client-home.component.spec.ts`, `nutrition` spec, admin `dashboard.component.spec.ts`, `admin-shell.component.spec.ts`, `dashboard-groups.store.spec.ts`, `progress-format.spec.ts`, `phase-progress.component.spec.ts`, `review-page.component.spec.ts`.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj --filter "FullyQualifiedName~TrainingLogPolicy|FullyQualifiedName~SessionRescheduler|FullyQualifiedName~StudentSchedule|FullyQualifiedName~PhaseProgressCalculator"`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~MyPlan|FullyQualifiedName~MyTracking|FullyQualifiedName~Preview|FullyQualifiedName~ClientDtoTests"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `cd frontend && npx ng test client --watch=false && npx ng test admin --watch=false && npx ng build client && npx ng build admin`
- `cd frontend && npx cucumber-js --config e2e/cucumber.mjs --dry-run` (e2e thật chạy trên CI)
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-15-f14-chinh-hanh-vi-nho`

### Manual verification
- Scenario `@manual` của F14 (mất mạng khi lưu ghi chú, tải tuần lỗi, dashboard mạng chậm, đổi phase khi tải lỗi, xung đột đồng thời khi dời).
- So ảnh 390px/1280px các màn ở §3 UI.

---

## 7. Risks & Mitigations

| Rủi ro | Mức | Giảm thiểu |
|---|---|---|
| `GetMyWeek` đổi sang `ExpectedSessionsOn` làm lộ buổi sau ngày kết thúc thực tế của phase Ended | Trung bình | `ExpectedSessions` chỉ chiếu thêm cho phase sống; test Ended tuần 5 chỉ có buổi ≤ `EndedOn` |
| `TargetsFor` ném ngoại lệ cho buổi sau `LastDay` | Trung bình | Test GetMyWeek tuần quá hạn: buổi có `canMove=false`, không 500 |
| Đổi `Summarize` làm lệch số tổng kết F10 và so sánh phase | Trung bình | Chạy lại acceptance `Theo_Doi.Tien_Do`, `Giao_An.*tong-ket*`; phase không đổi bộ chỉ số cho kết quả như cũ (test hồi quy) |
| Gửi lại ghi chú tạo vòng lặp request | Thấp | Chỉ gửi lại sau một lần thành công, không lồng (`skipResend`); test đếm request |
| Rail gọi dashboard hai lần khi mở thẳng `/dashboard` | Thấp | Shell bỏ `ensureLoaded` khi URL bắt đầu `/dashboard`; test spec shell |

---

## 8. Cross-Cutting Concerns

### Security
Không đổi phân quyền; lịch tuần quá hạn vẫn qua `StudentPlanReader` (học viên theo token — NFR-f14-chinh-hanh-vi-nho-002). `MyDayDto.Targets` chỉ chứa chỉ tiêu, không ghi chú nội bộ.

### Performance
`Next()` thêm mỗi lần dựng phase DTO (≤ 7 ngày chiếu); preview thêm 1 truy vấn học viên; rail thêm 1 lần tải dashboard khi vào khu vực coach qua trang khác. Giữ p95 < 500 ms (NFR-f14-chinh-hanh-vi-nho-003).

### Monitoring & Observability
N/A — không log mới.

### Backward Compatibility
Chỉ thêm trường JSON và mã lỗi; web deploy cùng API. Mã `phase.conflict` không còn ở lệnh dời của học viên.

### Migration & Rollout
N/A — không schema, không cờ (NFR-f14-chinh-hanh-vi-nho-001).

---

## 9. Open Questions

| # | Question | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Câu đang tải dashboard (prototype không có)? | PO | "Đang tải việc cần xử lý…" style `.empty` *(suy ra)* — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-02 | Vị trí, kiểu chữ dòng "Đã nhận xét"? | PO | Ngay dưới select bài, 13px `--muted` *(suy ra)* — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-03 | Rail khi tải số đếm lỗi? | PO | Hiện 7 nhóm không kèm số, không báo lỗi riêng — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
