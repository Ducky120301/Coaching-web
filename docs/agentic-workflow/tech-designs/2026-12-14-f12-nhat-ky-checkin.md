---
doc-id: 2026-12-14-f12-nhat-ky-checkin
status: ready
---

# Technical Design: F12 — Nhật ký buổi tập và Check-in ngày (web học viên)

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-14 |
| Spec | `docs/agentic-workflow/specs/2026-12-14-f12-nhat-ky-checkin.md` |
| BDD | `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature` (BR 001–044, NFR 001–004), tag cả file `@ignore @chua-lam-f12` |
| Design | Prototype `docs/duobexiuuu-coaching-design.html`, page key `HvNhatKy`, `HvCheckIn` (bản trích `.kv/sdd/f12-prototype-HvNhatKy.txt`, `.kv/sdd/f12-prototype-HvCheckIn.txt`) và phần F11 để lại của `HvHomNay`, `HvLich` (`.kv/sdd/f11-prototype-HvHomNay.txt`, `-HvLich.txt`) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
Bảng `SessionLogs`, `SetLogs`, `CheckIns` (v0.11.0) chỉ có phần đọc cho tiến độ và dashboard của coach (F08); học viên chưa ghi được gì. Nhật ký thiếu RIR thực tế, ghi chú theo bài, khoá set ổn định để lưu từng set, và bản chụp chỉ tiêu (rule 41 của F06: phiên bản hiệu lực hôm nay áp dụng ngay nên `Phase.ContentOn(day)` không giữ được chỉ tiêu lúc tập). Check-in nhận tuân thủ 0, không có ghi chú.

### Goals
- API học viên: xem nhật ký một ngày (kèm lần trước, volume, tiến độ), lưu/xoá từng set, ghi RIR + ghi chú theo bài, đổi trạng thái buổi; xem và lưu check-in một ngày.
- Mọi quy tắc trong Domain (`SessionLog`, `CheckIn`, `TrainingLogPolicy`), handler chỉ nạp dữ liệu và gọi.
- Mở rộng DTO F11: việc còn thiếu, bước chân thực tế, trạng thái tập theo ngày.
- Hai màn client mới theo prototype (`/nhat-ky/:ngay`, `/check-in`) và phần F12 của Hôm nay, Lịch tập, rail.

### Non-Goals
- Offline/hàng chờ, đồng hồ nghỉ, bài ngoài giáo án, coach xem/sửa nhật ký chi tiết (F09 AD06), trang Tiến độ HV07, review tuần (F09).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `SessionLog` (`backend/src/Coaching.Domain/Tracking/SessionLog.cs`): `Record(...)` dựng cả buổi một lần, `SetLog(Position, ExerciseId, ExerciseName, Kg?, Reps?)`; unique `UX_SessionLogs_PhaseId_Date`. F08 đọc qua `ITrackingRepository.ListLogsAsync` (`backend/src/Coaching.Application/Tracking/ITrackingRepository.cs`), volume `ProgressMath.Volume` cộng mọi set ở mọi trạng thái, buổi hoàn thành = `Completed`.
- `CheckIn` (`Tracking/CheckIn.cs`): `Record`/`Correct`, `CheckInValues` 6 chỉ số; unique `UX_CheckIns_StudentId_Date`.
- F11: `StudentPlanReader` (`backend/src/Coaching.Application/Client/StudentPlanReader.cs`) nạp học viên theo token, phase thấy được, `StudentPhaseView` (phase trọn nội dung + `StudentSchedule` + moves + ngày có nhật ký). `StudentSchedule.SessionsOn(day)` cho buổi dự kiến của ngày (đã dời, nội dung theo ngày gốc, bỏ ngày dừng). `MoveMySessionHandler` (`Client/Commands/MoveMySession.cs`) khoá chương trình bằng `IPhaseRepository.LockProgramAsync` trong `IUnitOfWork.ExecuteInTransactionAsync`. `MyPlanController` (`backend/src/Coaching.Api/Controllers/Client/MyPlanController.cs`) trên `ClientControllerBase`.
- `PhaseContent.CheckInMetrics` (chỉ số coach yêu cầu, F05b) và `PhaseContent.Targets.Steps` (chỉ tiêu bước) theo phiên bản.
- Client Angular: F11 Task 9–11 dựng shell 4 mục, `plan/my-plan.api.ts`, `plan/plan-format.ts`, màn Hôm nay, Lịch tập (`frontend/projects/client/src/app/**`). F12 UI xây trên các file đó.

### Kiến trúc tổng quan (high-level / system context)
N/A — gói trong một backend và app client của cùng repo, không có integration ngoài. Bảng dữ liệu dùng chung với F08 (coach đọc) — ảnh hưởng ghi ở §8 Backward Compatibility.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f12-nhat-ky-checkin-001`
  - **Quyết định**: Khi nhật ký được tạo, `SessionLog.Start(...)` chụp chỉ tiêu buổi vào bảng mới `ExerciseLogs` — mỗi bài một dòng (Slot 1…n theo thứ tự buổi, ExerciseId, tên, video, số set, reps, RIR, nghỉ, ghi chú coach) — từ `StudentSession.Content` của ngày (nội dung theo phiên bản ngày gốc); thêm `SessionLogs.OriginDate`. Mọi đọc/ghi sau đó chỉ dùng bản chụp này.
  - **Lý do**: BR-f12-nhat-ky-checkin-007 và CLAUDE.md "giáo án lưu bản chụp"; lưu set không cần nạp phase (NFR-f12-nhat-ky-checkin-003).
  - **Trade-off chấp nhận**: Thêm ~5–10 dòng mỗi nhật ký; tên bài/chỉ tiêu nhân bản từ phiên bản.

- `ADR-f12-nhat-ky-checkin-002`
  - **Quyết định**: Set khoá theo (bài `Slot`, `SetNumber` 1…10); `SetLogs` thêm `ExerciseLogId`, `SetNumber`; API lưu set là `PUT` idempotent theo khoá đó (tạo hoặc thay), xoá là `DELETE`. Client lưu từng set ngay (auto-save), không gửi cả buổi.
  - **Lý do**: BR-f12-nhat-ky-checkin-011, NFR-f12-nhat-ky-checkin-004 — hai thiết bị gửi cùng set thì lần sau thay, set khác nhau không đè nhau.
  - **Trade-off chấp nhận**: Một request mỗi set; không có thao tác "lưu cả buổi".

- `ADR-f12-nhat-ky-checkin-003`
  - **Quyết định**: Như `MoveMySessionHandler`: đọc học viên, phase của ngày (`StudentPlanReader.LoadAsync` / `LoadDayAsync` — có thể tự chạy `PhaseActivation.CatchUpAsync` trong transaction riêng) **trước** transaction; sau đó lệnh ghi chạy trong `IUnitOfWork.ExecuteInTransactionAsync`. Trong transaction: `GetForUpdateAsync(studentId, date)`; chưa có nhật ký (tạo mới) → `IPhaseRepository.LockProgramAsync(programId)`, nạp lại phase + moves (dựng lại `StudentSchedule`), gọi lại `GetForUpdateAsync` (request khác có thể vừa tạo → chuyển sang đường sửa), kiểm `TrainingLogPolicy.CheckStart` rồi `SessionLog.Start`. `UPDLOCK` khi chưa có dòng không giữ khoá; an toàn nhờ khoá chương trình (UPDLOCK, HOLDLOCK) và unique `UX_SessionLogs_PhaseId_Date` làm lưới. Nhật ký đã có → `ISessionLogRepository.GetForUpdateAsync(studentId, date)` khoá dòng `SessionLogs` (`UPDLOCK, ROWLOCK`), nạp bài + set, sửa, lưu. `MoveMySessionHandler` (F11) đã đọc lại ngày có nhật ký SAU khoá chương trình (`StudentPlanReader.LoggedDaysAsync`), nên tạo nhật ký và dời buổi tuần tự trên cùng khoá.
  - **Lý do**: Tạo mới tuần tự với dời buổi (F11 BR-012/016) và tạm dừng/kết thúc phase; lưu set trên nhật ký có sẵn chỉ khoá một dòng nên nhanh (NFR-f12-nhat-ky-checkin-003, -004).
  - **Trade-off chấp nhận**: Hai đường ghi; set đầu tiên chậm hơn (nạp phase).

- `ADR-f12-nhat-ky-checkin-004`
  - **Quyết định**: API nhật ký theo ngày (`/api/client/me/session-logs/{date}`), không theo phaseId. Phase của ngày = phase có nội dung của học viên mà `StudentSchedule.SessionsOn(date)` có buổi; nhật ký đã có thì tìm theo `(StudentId, Date)`. Thêm `StudentPlanReader.LoadDayAsync(context, date)`.
  - **Lý do**: Route client `/nhat-ky/:ngay` dùng ngày, và phase không chồng ngày (F05a BR33) nên một ngày thuộc tối đa một phase.
  - **Trade-off chấp nhận**: Đọc danh sách phase của học viên để tìm phase của ngày (thường < 10 dòng).

- `ADR-f12-nhat-ky-checkin-005`
  - **Quyết định**: Quy tắc "tạo được / sửa được" nằm ở domain service `TrainingLogPolicy` (`Domain/Tracking`): `CheckStart(schedule, date, today, coachingStatus)` (coaching Đã kết thúc → phase Đang chạy → ngày ≤ hôm nay → đúng một buổi dự kiến) và `CheckEdit(coachingStatus)`, `CheckCheckIn(date, today, coachingStatus)`. Trạng thái buổi và set do `SessionLog` tự giữ invariant (`RecordSet`, `RemoveSet`, `SetRir`, `SetNote`, `Complete`, `Skip`, `Reopen`).
  - **Lý do**: BR-f12-nhat-ky-checkin-001…006 test được thuần Domain, không lặp ở handler.
  - **Trade-off chấp nhận**: Thêm một lớp static.

- `ADR-f12-nhat-ky-checkin-006`
  - **Quyết định**: Check-in lưu bằng `PUT /api/client/me/check-ins/{date}` thay toàn bộ giá trị (BR-f12-nhat-ky-checkin-029); `CheckIn.Record/Correct` kiểm giới hạn mới và thêm `Note`. Lưu trong `ExecuteInTransactionAsync` (tự `ChangeTracker.Clear()` khi lỗi); tạo trùng do hai request đồng thời → bắt lỗi unique `UX_CheckIns_StudentId_Date`, chạy lại lệnh một lần (lần hai đọc thấy bản đã có và `Correct`). Changeset đổi tuân thủ 0 cũ thành NULL rồi thêm `CK_CheckIns_Adherence`.
  - **Lý do**: Check-in ghi một lần mỗi lượt, không cần khoá; giữ được bất biến 1–10 ở cả DB.
  - **Trade-off chấp nhận**: Lần lưu sau đè toàn bộ (OQ-11 spec đã chấp nhận); dữ liệu 0 cũ (chỉ ở môi trường test) mất.

- `ADR-f12-nhat-ky-checkin-007`
  - **Quyết định**: Mở rộng DTO F11 (thêm trường, không đổi trường cũ): `MyTodayDto.Todos` (nhật ký hôm nay + check-in hôm nay), `MyTodayDto.Steps` (bước thực tế, còn lại, % theo chỉ tiêu tối thiểu), `MyStripDayDto.LogStatus`, `MySessionDto.LogStatus`. Trang Hôm nay vẫn gọi đúng một API.
  - **Lý do**: BR-f12-nhat-ky-checkin-040…043 và NFR-f11-hom-nay-lich-dinh-duong-004 (Hôm nay < 1 giây).
  - **Trade-off chấp nhận**: `GetMyToday` đọc thêm check-in hôm nay và nhật ký của tuần.

- `ADR-f12-nhat-ky-checkin-008`
  - **Quyết định**: DTO học viên riêng `MySessionLogDto`, `MyCheckInDto` trong `Application/Client/MyTrackingDtos.cs`; ghi chú coach của từng bài (`MyLogExerciseDto.CoachNote`, ghi chú giáo án cho học viên) và ghi chú do chính học viên viết (`MyLogExerciseDto.Note`, `MyCheckInDto.Note`) thêm vào danh sách miễn quét "Note" (`PlanNotesForStudent`) của `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs` như F11 ADR-007.
  - **Lý do**: NFR-f12-nhat-ky-checkin-002.
  - **Trade-off chấp nhận**: Thêm vài record DTO.

- `ADR-f12-nhat-ky-checkin-009`
  - **Quyết định**: Route client `/nhat-ky/:ngay` (`yyyy-MM-dd`) và `/check-in` (query `?ngay=yyyy-MM-dd`, mặc định hôm nay); rail thêm nút "Check-in hôm nay" dưới nav như prototype. Màn nhật ký lưu một set khi học viên đánh dấu "Xong" hoặc rời ô reps có giá trị; bỏ "Xong" của set đã lưu = xoá set.
  - **Lý do**: ADR-f01-p1-tai-khoan-hoc-vien-010 (route tiếng Việt); prototype có nút "Xong" mỗi set và chữ "Đã lưu lên máy chủ" (BR-f12-nhat-ky-checkin-011).
  - **Trade-off chấp nhận**: "Xong" gắn với trạng thái đã lưu của set, không có cờ "Xong" riêng trong dữ liệu.

### Component Design
- **Domain/Tracking**
  - `SessionLog`: thêm `OriginDate`, `_exercises` (`ExerciseLog`); `static Start(studentId, phaseId, date, origin, SessionContent content, DateTimeOffset at)`; `RecordSet(slot, setNumber, decimal? kg, int reps, at)`; `RemoveSet(slot, setNumber, at)`; `SetActualRir(slot, ActualRir?)`; `SetNote(slot, string?)`; `Complete(at)`; `Skip(at)`; `Reopen(at)`; `Progress` (bài có set / số bài); `Record(...)` của F08 giữ nguyên cho dữ liệu test.
  - `ExerciseLog` (entity, KHÔNG có navigation `Sets`): `Slot`, `ExerciseId`, `ExerciseName`, `VideoUrl`, `PlannedSets`, `PlannedReps`, `PlannedRir`, `RestSeconds`, `CoachNote`, `ActualRir?`, `Note?`. Set của một bài = `SessionLog.Sets` lọc theo `ExerciseLogId`.
  - `SetLog`: thêm `ExerciseLogId?`, `SetNumber?`; `Position` = `(Slot − 1) × 10 + SetNumber` để F08 vẫn sắp đúng. `SessionLog._sets` là nguồn duy nhất của set: thêm/sửa/xoá set luôn qua `_sets` (xoá = gỡ khỏi `_sets`, EF xoá orphan theo FK bắt buộc `SessionLogId`); sửa set đã có là cập nhật tại chỗ (không xoá rồi thêm — EF không biết `UX_SetLogs_ExerciseLogId_SetNumber`). EF: quan hệ `ExerciseLog → SetLog` qua FK `ExerciseLogId`, `DeleteBehavior.NoAction`, không navigation.
  - `ActualRir` enum `Zero=0, One, Two, Three, FourPlus=4`.
  - `TrainingLogPolicy` (static) + `TrainingLogCodes`.
  - `SessionLogHistory` (static): `Previous(exerciseId, IReadOnlyList<SessionLog> earlier)` → `(Date, Sets)?`; volume dùng `ProgressMath.Volume`.
  - `CheckIn`: `CheckInValues` thêm `Note`; giới hạn BR-f12-nhat-ky-checkin-030…035.
  - `ISessionLogRepository`: `GetForUpdateAsync(studentId, date)`, `GetAsync(studentId, date)`, `ListBeforeAsync(studentId, date, exerciseIds)`, `ListByDatesAsync(studentId, from, to)`, `Add`.
  - `ICheckInRepository`: `GetAsync(studentId, date)`, `ListAsync(studentId, from, to)`, `Add`.
- **Application/Client**
  - `StudentPlanReader.LoadDayAsync(context, date)` → `StudentDayView(Phase?, StudentSchedule?, StudentSession?)`. `StudentPhaseView` thêm `LogStatuses` (`IReadOnlyDictionary<DateOnly, SessionLogStatus>`) cạnh `LoggedDays` cho `LogStatus` của F11 DTO (ADR-007).
  - Queries: `GetMySessionLog` (`Queries/GetMySessionLog.cs`), `GetMyCheckIn` (`Queries/GetMyCheckIn.cs`).
  - Commands: `SaveMySet`, `DeleteMySet`, `SaveMyExerciseNote`, `SetMySessionStatus` (`Commands/*.cs`, chung `SessionLogWriter` cho hai đường khoá ADR-003), `SaveMyCheckIn`.
  - DTO `MyTrackingDtos.cs`; lỗi `MyTrackingErrors.cs`. `GetMyToday`, `GetMyWeek`, `MyPlanDtos.cs` mở rộng (ADR-007).
- **Infrastructure**: `SessionLogRepository`, `CheckInRepository` (`backend/src/Coaching.Infrastructure/Tracking/`), `ExerciseLogConfiguration` (C), `SessionLogConfiguration`, `SetLogConfiguration`, `CheckInConfiguration` (M), DI.
- **Api**: `Controllers/Client/MyTrackingController.cs` (C).
- **Database**: `database/changelog/v0.13.0/` (C) + include trong `db.changelog-master.xml`.
- **Frontend client**: `tracking/my-tracking.api.ts`, `tracking/my-tracking.models.ts`, `session-log/session-log-page.component.*`, `check-in/check-in-page.component.*`, `shell/client-shell.component.ts` (nút check-in), `home/client-home.component.*`, `schedule/schedule-page.component.*`, `plan/my-plan.models.ts`, `app.routes.ts`.

### API Contracts
Trên `ClientControllerBase` (StudentOnly; coach → 403). Không nhận `studentId`. `{date}` dạng `yyyy-MM-dd`. Ngày không có buổi, phase/nhật ký của học viên khác → 404.

| Method | Path | Body | Trả về |
|---|---|---|---|
| GET | `/api/client/me/session-logs/{date}` | — | `MySessionLogDto` |
| PUT | `/api/client/me/session-logs/{date}/exercises/{slot}/sets/{setNumber}` | `{kg?, reps}` | `MySessionLogSummaryDto` |
| DELETE | `/api/client/me/session-logs/{date}/exercises/{slot}/sets/{setNumber}` | — | `MySessionLogSummaryDto` |
| PUT | `/api/client/me/session-logs/{date}/exercises/{slot}` | `{actualRir?, note?}` | `MySessionLogSummaryDto` |
| PUT | `/api/client/me/session-logs/{date}/status` | `{status: "Draft"\|"Completed"\|"Skipped"}` | `MySessionLogSummaryDto` |
| GET | `/api/client/me/check-ins/{date}` | — | `MyCheckInDto` |
| PUT | `/api/client/me/check-ins/{date}` | `{weightKg?, steps?, sleepHours?, trainingAdherence?, dietAdherence?, waistCm?, note?}` | `MyCheckInDto` |

- `MySessionLogDto { date, origin, phaseId, phaseName, weekNumber?, sessionName, status ("NotStarted"|"Draft"|"Completed"|"Skipped"), progress { logged, total }, savedAt?, canEdit, blockedCode? (mã lỗi khi `canEdit = false`), exercises: [MyLogExerciseDto] }`. Chưa có nhật ký → `status = NotStarted`, bài lấy từ nội dung buổi theo ngày gốc (xem trước), `canEdit` theo `TrainingLogPolicy.CheckStart`.
- `MyLogExerciseDto { slot, exerciseId, name, videoUrl?, plannedSets, plannedReps, plannedRir, restSeconds, coachNote?, actualRir? ("0"|"1"|"2"|"3"|"4+"), note?, sets: [{ number, kg?, reps }], volume, previous: { date, sets: [{ kg?, reps }] }? }`.
- `MySessionLogSummaryDto { status, progress, savedAt, exerciseVolume? }` — trả sau mỗi lệnh để client cập nhật nhãn "Lưu dở, 3/5 bài" và "Đã lưu lên máy chủ lúc HH:mm".
- `MyCheckInDto { date, weekNumber?, values { weightKg?, steps?, sleepHours?, trainingAdherence?, dietAdherence?, waistCm? }, note?, savedAt?, metrics: ["Weight"…] (theo `ContentOn(date).CheckInMetrics`, không có phase → mặc định F05b), actualSession { name, status ("Completed"|"Draft"|"Skipped"|"NotLogged") }? (null = ngày nghỉ), recent: [{ date, weightKg?, steps?, sleepHours? }] (7 ngày tới `date`), canEdit, blockedCode? }`.
- `MyTodayDto` thêm `todos { log: { sessionName, date, logged, total, status }?, checkIn: bool }`, `steps { today, min?, remaining?, percent? }`; `MyStripDayDto`, `MySessionDto` thêm `logStatus?`.
- Lỗi (`MyTrackingErrors`): 409 `training_log.coaching_ended` ("Bạn đã kết thúc coaching, không ghi thêm được."), 409 `training_log.phase_not_running` ("Phase không đang chạy, không ghi được buổi mới."), 400 `training_log.future_day` ("Chưa tới ngày này."), 404 `training_log.no_session` ("Ngày này không có buổi tập."), 404 `training_log.exercise_not_found`, 409 `training_log.not_editable` (nhật ký F08 cũ không có bản chụp), 400 `set_log.kg_invalid`, 400 `set_log.reps_invalid`, 400 `set_log.reps_required`, 400 `set_log.too_many` ("Mỗi bài tối đa 10 set."), 400 `exercise_log.rir_invalid`, 400 `exercise_log.note_too_long` (500 ký tự), 409 `session_log.no_sets` ("Buổi chưa có set nào."), 400 `checkin.value_invalid` (kèm tên chỉ số), 400 `checkin.empty` ("Nhập ít nhất một chỉ số."), 400 `checkin.note_too_long` (1000 ký tự). **Bổ sung (exec-plan, PO uỷ quyền 14/12/2026):** 400 `session_log.status_invalid` ("Trạng thái buổi không hợp lệ.") khi `PUT …/status` nhận giá trị ngoài `Draft`/`Completed`/`Skipped`.

### Data Model / Database Changes
Changeset `database/changelog/v0.13.0/0001-training-log.xml` + `scripts/0001-training-log.sql` + `rollback/0001-training-log.rollback.sql`, `changelog.xml` có tag `v0.13.0`; master include `v0.13.0/changelog.xml`. Không `dotnet ef migrations`.

```sql
ALTER TABLE [SessionLogs] ADD [OriginDate] date NULL;
CREATE TABLE [ExerciseLogs] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_ExerciseLogs] PRIMARY KEY,
  [SessionLogId] uniqueidentifier NOT NULL CONSTRAINT [FK_ExerciseLogs_SessionLogs_SessionLogId] REFERENCES [SessionLogs]([Id]) ON DELETE CASCADE,
  [Slot] int NOT NULL, [ExerciseId] uniqueidentifier NOT NULL CONSTRAINT [FK_ExerciseLogs_Exercises_ExerciseId] REFERENCES [Exercises]([Id]),
  [ExerciseName] nvarchar(100) NOT NULL, [VideoUrl] nvarchar(2048) NULL,
  [PlannedSets] int NOT NULL, [PlannedReps] nvarchar(10) NOT NULL, [PlannedRir] nvarchar(10) NOT NULL, [RestSeconds] int NOT NULL,
  [CoachNote] nvarchar(500) NULL, [ActualRir] tinyint NULL, [Note] nvarchar(500) NULL,
  CONSTRAINT [CK_ExerciseLogs_ActualRir] CHECK ([ActualRir] IS NULL OR [ActualRir] BETWEEN 0 AND 4));
CREATE UNIQUE INDEX [UX_ExerciseLogs_SessionLogId_Slot] ON [ExerciseLogs]([SessionLogId],[Slot]);
ALTER TABLE [SetLogs] ADD [ExerciseLogId] uniqueidentifier NULL
  CONSTRAINT [FK_SetLogs_ExerciseLogs_ExerciseLogId] REFERENCES [ExerciseLogs]([Id]), -- NO ACTION: tránh multiple cascade paths; xoá theo SessionLogs
  [SetNumber] int NULL CONSTRAINT [CK_SetLogs_SetNumber] CHECK ([SetNumber] IS NULL OR [SetNumber] BETWEEN 1 AND 10);
CREATE UNIQUE INDEX [UX_SetLogs_ExerciseLogId_SetNumber] ON [SetLogs]([ExerciseLogId],[SetNumber]) WHERE [ExerciseLogId] IS NOT NULL;
CREATE INDEX [IX_SetLogs_ExerciseId] ON [SetLogs]([ExerciseId]) INCLUDE ([SessionLogId]); -- lần tập trước (BR-025)
ALTER TABLE [CheckIns] ADD [Note] nvarchar(1000) NULL;
UPDATE [CheckIns] SET [TrainingAdherence] = NULL WHERE [TrainingAdherence] = 0;
UPDATE [CheckIns] SET [DietAdherence] = NULL WHERE [DietAdherence] = 0;
ALTER TABLE [CheckIns] ADD CONSTRAINT [CK_CheckIns_Adherence] CHECK (([TrainingAdherence] IS NULL OR [TrainingAdherence] BETWEEN 1 AND 10) AND ([DietAdherence] IS NULL OR [DietAdherence] BETWEEN 1 AND 10));
```
Giới hạn kg ≤ 500, reps ≤ 100 chỉ kiểm ở Domain (CHECK ≥ 0 của v0.11.0 giữ nguyên) để không chặn dữ liệu F08 cũ. Nhật ký F08 cũ (chỉ môi trường test) có `OriginDate`, `ExerciseLogId`, `SetNumber` NULL: vẫn đọc được ở tiến độ coach; học viên mở nhật ký cũ thấy set theo tên bài nhưng không sửa được (`canEdit = false`, chưa có bản chụp).

### Data Flow
Lưu một set:
```mermaid
sequenceDiagram
  participant W as Web client
  participant C as MyTrackingController
  participant H as SaveMySetHandler
  participant D as SessionLog / TrainingLogPolicy
  participant DB as SQL Server
  W->>C: PUT /me/session-logs/{date}/exercises/{slot}/sets/{n} {kg, reps}
  C->>H: HandleAsync
  H->>DB: Student theo token
  H->>DB: (ngoài transaction) phase của ngày — StudentPlanReader.LoadDayAsync
  H->>DB: BEGIN TRAN; SessionLog (StudentId, Date) WITH (UPDLOCK, ROWLOCK)
  alt chưa có nhật ký
    H->>DB: LockProgram; nạp lại Phase, moves; đọc lại SessionLog
    H->>D: TrainingLogPolicy.CheckStart → SessionLog.Start (chụp chỉ tiêu)
  else đã có
    H->>D: TrainingLogPolicy.CheckEdit
  end
  H->>D: RecordSet(slot, n, kg, reps)
  H->>DB: SaveChanges; COMMIT
  H-->>W: 200 {status, progress, savedAt, exerciseVolume}
```

### Thiết kế giao diện (UI)
- **Design link**: prototype `docs/duobexiuuu-coaching-design.html` (không Figma); bản trích `.kv/sdd/f12-prototype-HvNhatKy.txt` (dòng 211–273 của prototype), `.kv/sdd/f12-prototype-HvCheckIn.txt` (dòng 274–316); phần F12 của Hôm nay/Lịch trong `.kv/sdd/f11-prototype-HvHomNay.txt`, `-HvLich.txt`.
- **Platform**: Angular client (mobile-first, breakpoint 880px). H1 rộng 54px (`S.h1` của cả hai page), hẹp 38px. Nút chính 50px theo prototype (`Hoàn thành buổi`, `Lưu check-in` font Barlow Condensed 700 20px); thanh hành động sticky đáy khi hẹp (`S.actions`).
- **Màn hình**
  - `HvNhatKy` → `/nhat-ky/:ngay`: hẹp có link quay lại "Lịch tập"; header tên buổi (h1), "{Thứ} dd/MM, tuần n", nhãn trạng thái ("Lưu dở, 3/5 bài" nền `--warnBg`; *(suy ra)* "Hoàn thành, 5/5 bài" nền `--okBg` chữ `--okInk`, "Bỏ buổi" nền `--pausedBg`, "Chưa ghi, 0/5 bài" nền `--soft`); lưới `minmax(260px,340px) minmax(0,1fr)` (rộng) — danh sách bài (`ol`, mỗi bài: dấu tick khi có set, tên, tóm tắt "26 kg × 9, 8, 8 (RIR 1)" hoặc chỉ tiêu "2 × 12–15, RIR 0–1", volume "650 kg"/"Đang ghi"); hẹp chỉ hiện bài đã có set như prototype, *(suy ra)* mỗi bài trong danh sách là nút chọn bài đang ghi và khối bài đang ghi có "Bài trước"/"Bài tiếp" khi hẹp; khối "Bài đang ghi": "Bài k/n", tên (Barlow 800 31px), "Video mẫu" khi có link, 4 ô Sets/Reps/RIR/Nghỉ, "Ghi chú coach: … Lần trước (dd/MM): 55 kg × 14, 55 kg × 13." (vế thiếu thì bỏ), bảng set (Set/kg/Reps/Xong, input 48px radius 14px, `inputmode` decimal/numeric, placeholder kg = kg lần trước, reps = chỉ tiêu) — số dòng = max(chỉ tiêu, set đã ghi), *(suy ra)* nút "Thêm set" (tối đa 10); "RIR thực tế của bài" radiogroup 0/1/2/3/4+; "Ghi chú" textarea (lưu khi rời ô); dòng `role="status"` "Đã lưu lên máy chủ lúc HH:mm. Mở máy khác vẫn thấy dữ liệu này."; lỗi lưu *(suy ra)* "Chưa lưu được: {message}" màu `--alert`; hành động "Lưu dở", "Hoàn thành buổi", "Bỏ buổi này" — *(suy ra)* bỏ buổi khi đã có set hỏi xác nhận inline "Bỏ buổi sẽ xoá các set đã ghi." với "Bỏ buổi"/"Giữ lại". `canEdit = false` → input `disabled`, ẩn hành động, dòng *(suy ra)* theo mã lỗi ("Phase đang tạm dừng, không ghi được buổi mới." / "Bạn đã kết thúc coaching.").
  - `HvCheckIn` → `/check-in?ngay=`: hẹp có link "Hôm nay"; h1 "Check-in hôm nay" (ngày khác hôm nay *(suy ra)* "Check-in dd/MM"); dòng "{Thứ} dd/MM, tuần n. Ngày nghỉ theo lịch." / "… Buổi {tên}."; form: Cân nặng (kg), Bước, Ngủ (giờ) (lưới 3 cột), ghi chú "Bước chân có thể cập nhật lại vào cuối ngày.", Tuân thủ tập (1–10), Tuân thủ ăn (1–10) (radiogroup 10 ô 44px radius 10px), *(suy ra)* Vòng eo (cm) khi `metrics` có Waist; khối nền `--soft` "Buổi tập hôm nay: ngày nghỉ (lấy từ lịch). Nếu bạn có tập bù, hãy ghi trong nhật ký buổi tập." / "Buổi tập hôm nay: Push, hoàn thành." / "Push (theo lịch, chưa ghi nhật ký)."; Ghi chú; thành công `role="status"` nền `--okBg` "Đã lưu check-in dd/MM lên máy chủ."; KHÔNG hiện câu "Chưa lưu. Nếu mất mạng…" (offline ngoài phạm vi); nút "Lưu check-in"; cột phải "7 ngày gần nhất" bảng Ngày/Cân/Bước/Ngủ, ô trống "chưa nhập", *(suy ra)* mỗi dòng là link `/check-in?ngay=…` để sửa ngày cũ (BR-f12-nhat-ky-checkin-039).
  - `HvHomNay` (phần F12): thẻ "Buổi hôm nay" là link `/nhat-ky/{hôm nay}` có "Bắt đầu ghi buổi tập" (Lưu dở *(suy ra)* "Ghi tiếp buổi tập"); cột phải đổi tiêu đề thành "Việc còn thiếu": thẻ "Nhật ký buổi {tên}" + "Chưa ghi 0/7 bài. Ghi sau khi tập xong." / *(suy ra)* "Lưu dở, 3/7 bài." (chấm `--warn`), thẻ "Check-in hôm nay" + "Cân nặng lúc vừa thức dậy, bước chân, giấc ngủ" (chấm `--primary`), *(suy ra)* không còn việc → "Đã xong việc hôm nay."; thẻ "Bước chân hôm nay" (số Barlow 36px, "bước, còn N", "Chỉ tiêu 8.000–10.000", thanh 8px `aria-label="Đạt N% chỉ tiêu tối thiểu"`); thẻ nước/muối F11 giữ nguyên; dải 7 ngày chấm `--ok` (Hoàn thành) / `--warn` (Lưu dở). **Bổ sung (exec-plan, PO uỷ quyền 14/12/2026):** buổi đã Hoàn thành/Bỏ buổi → nút thẻ "Xem nhật ký buổi" *(suy ra)*; mô tả thẻ giữ câu prototype "Ghi tạ và reps từng set ngay sau mỗi bài.".
  - `HvLich` (phần F12): nhãn ngày *(suy ra)* "Đã tập" (`--okBg`/`--okInk`), "Lưu dở" (`--warnBg`/`--warn`), "Bỏ buổi" (`--pausedBg`), còn lại như F11; chi tiết buổi có nút "Mở nhật ký buổi" (44px, nền primary) khi ngày ≤ hôm nay.
  - Shell: rail thêm link-nút "Check-in hôm nay" (44px, radius 999px, nền primary) giữa nav và khối người dùng, đúng prototype.
- **Bổ sung (exec-plan, PO uỷ quyền 14/12/2026):** ô kg nhận dấu phẩy thập phân; dấu chấm chỉ là phân cách nghìn khi đúng dạng 1.320 (nhóm 3 chữ số, không bắt đầu bằng 0), còn lại (22.5, 0.500 = 0,5) là dấu thập phân. Check-in ngày khác hôm nay: khối buổi tập dùng nhãn *(suy ra)* "Buổi tập ngày dd/MM:" thay cho "Buổi tập hôm nay:".

---

## 4. Các phương án đã cân nhắc

- **Gắn `PhaseVersionId` vào nhật ký thay vì chụp chỉ tiêu** — loại: phase chưa có phiên bản (null) khi coach tạo bản đầu hiệu lực hôm nay thì `ContentOn(ngày)` ra bản mới; và lưu set vẫn phải nạp nội dung phiên bản (JSON lớn) để biết bài.
- **Gửi cả buổi mỗi lần lưu (thay toàn bộ set)** — loại: hai thiết bị ghi hai bài khác nhau sẽ đè mất set của nhau (NFR-f12-nhat-ky-checkin-004).
- **Rowversion trên nhật ký, trả 409 khi xung đột** — loại: auto-save liên tục sinh nhiều 409 vô ích; spec chọn lần lưu sau thắng theo từng set.

---

## 5. Implementation Map

| # | File | Thay đổi | BR / ADR |
|---|---|---|---|
| 1 | `backend/src/Coaching.Domain/Tracking/SessionLog.cs`, `ExerciseLog.cs` (C), `ActualRir.cs` (C) | bản chụp, set theo khoá, trạng thái | BR 007–010, 012–024, 027 · ADR 001, 002 |
| 2 | `backend/src/Coaching.Domain/Tracking/TrainingLogPolicy.cs` (C), `SessionLogHistory.cs` (C) | tạo/sửa được, lần trước, volume | BR 001–006, 025, 026, 028 · ADR 005 |
| 3 | `backend/src/Coaching.Domain/Tracking/CheckIn.cs` | giới hạn, ít nhất một chỉ số, ghi chú | BR 029–035 |
| 4 | `database/changelog/v0.13.0/**` (C), `db.changelog-master.xml` | schema | ADR 001, 002, 006 |
| 5 | `backend/src/Coaching.Infrastructure/Persistence/Configurations/{SessionLog,SetLog,ExerciseLog,CheckIn}Configuration.cs`, `Tracking/SessionLogRepository.cs` (C), `Tracking/CheckInRepository.cs` (C), `DependencyInjection.cs`; `backend/src/Coaching.Domain/Tracking/ISessionLogRepository.cs`, `ICheckInRepository.cs` (C) | mapping + repo + khoá dòng | ADR 003 |
| 6 | `backend/src/Coaching.Application/Client/StudentPlanReader.cs` (`LoadDayAsync`), `MyTrackingDtos.cs`, `MyTrackingErrors.cs`, `Queries/GetMySessionLog.cs` (C) | xem nhật ký | ADR 004, 008 · NFR 001, 002 |
| 7 | `backend/src/Coaching.Application/Client/Commands/{SessionLogWriter,SaveMySet,DeleteMySet,SaveMyExerciseNote,SetMySessionStatus}.cs` (C) | lệnh nhật ký | BR 011, 038 · ADR 003 · NFR 003, 004 |
| 8 | `backend/src/Coaching.Application/Client/Queries/GetMyCheckIn.cs`, `Commands/SaveMyCheckIn.cs` (C) | check-in | BR 036, 037, 039, 044 · ADR 006 |
| 9 | `backend/src/Coaching.Application/Client/Queries/GetMyToday.cs`, `GetMyWeek.cs`, `MyPlanDtos.cs` | việc còn thiếu, bước, trạng thái ngày | BR 040–043 · ADR 007 |
| 10 | `backend/src/Coaching.Api/Controllers/Client/MyTrackingController.cs` (C) | 7 endpoint | NFR 001 |
| 11 | `frontend/projects/client/src/app/**` (Component Design) | 2 màn + Hôm nay, Lịch, shell | ADR 009 |

Thứ tự gợi ý: 1 → 2 → 3 → 4–5 → 6 → 7 → 8 → 9 (cần F11 Task 4–5 đã xong) → 10 song song 6–9 → 11 (cần F11 Task 9–10 đã xong).

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá trong `features/hoc-vien/nhat-ky/nhat-ky-checkin.feature`: `@api` qua Reqnroll (token học viên; BR-f12-nhat-ky-checkin-020, -038, -039 kiểm qua tiến độ phase phía coach), `@web` 3 kịch bản (ghi set rồi mở thiết bị khác, sửa check-in hôm nay, việc còn thiếu biến mất sau check-in), `@manual` NFR-f12-nhat-ky-checkin-003. Gỡ tag `@ignore @chua-lam-f12` theo từng task. Given "nhật ký … đang …" của F12 dựng qua API học viên (hoặc `SessionLog.Start` + `RecordSet`), KHÔNG qua `SessionLog.Record`/seeder F08 (nhật ký không có bản chụp sẽ không sửa được); với BR-f12-nhat-ky-checkin-004 tạo nhật ký khi phase còn Đang chạy rồi mới tạm dừng/kết thúc.

### Unit / Integration
- Domain: `SessionLogTests` (bản chụp, set, giới hạn, mọi chuyển trạng thái — tên `BR0xx_…`), `TrainingLogPolicyTests`, `SessionLogHistoryTests`, `CheckInTests` (giới hạn mới). Sửa `backend/tests/Coaching.Domain.Tests/Tracking/SingleSourceTests.cs:51` (`weights = [73.1m, 72.9m, 0m]` — cân 0 bị chặn): thay 0 bằng giá trị hợp lệ, giữ ý đồ "trung bình lấy từ ProgressMath"; các test F08 khác đã nằm trong giới hạn mới.
- Application: handler với repository giả — đường tạo vs đường sửa, `NotStarted` xem trước, lần trước, check-in buổi thực tế.
- Integration (`Coaching.Api.IntegrationTests/Client/`): cô lập học viên A/B (404), coach → 403, JSON không chứa chuỗi nội bộ, hai request tạo nhật ký song song → một nhật ký hai set, hai request cùng set → một dòng, check-in song song → một dòng, xoá một `SessionLogs` có bài và set (xác nhận không vướng multiple cascade paths), mapping v0.13.0 (đọc nhật ký F08 cũ vẫn chạy).
- Frontend Vitest: `session-log-page.component.spec.ts`, `check-in-page.component.spec.ts`, phần mới của home/schedule/shell.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Client|FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `cd frontend && npx ng test client --watch=false && npx ng build client`
- `cd frontend && npm run e2e` (compose, `AUTH_PERMIT_PER_MINUTE=1000`)

### Manual verification
- So ảnh `/nhat-ky/:ngay`, `/check-in`, Hôm nay với prototype ở 390px và 1280px.
- Lưu 50 set qua DevTools "Fast 4G": p95 < 300 ms (NFR-f12-nhat-ky-checkin-003).

---

## 7. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Nhật ký F08 cũ không có bản chụp | Thấp (chỉ dữ liệu test) | `canEdit = false`, F08 vẫn đọc set như cũ |
| Coach tạm dừng phase khi học viên đang ghi set đầu tiên | Thấp | Đường tạo khoá chương trình, kiểm lại trạng thái sau khoá |
| Đổi giới hạn `CheckIn` làm vỡ test F08 (`SingleSourceTests` dùng cân 0) | Trung bình | Task domain check-in sửa test đó trong cùng task, chạy lại Domain.Tests đầy đủ |
| Set đầu tiên vượt 300 ms (nạp phase) | Thấp | Một lần mỗi buổi; các set sau chỉ khoá một dòng |

---

## 8. Cross-Cutting Concerns

### Security
Học viên lấy từ `ICurrentUser.UserId`; nhật ký tìm theo `(student.Id, date)`, phase qua `StudentPlanReader` (lọc học viên + coach) — NFR-f12-nhat-ky-checkin-001. DTO riêng (ADR-008).

### Performance
Lưu set trên nhật ký có sẵn: 1 truy vấn học viên + 1 khoá/đọc nhật ký kèm bài, set (split query) + SaveChanges. Xem nhật ký: nhật ký + lần trước (`IX_SetLogs_ExerciseId`, một truy vấn cho mọi bài của buổi).

### Monitoring & Observability
Log Information khi đổi trạng thái buổi (date, status) — không log tên học viên, không log từng set.

### Backward Compatibility
F08: `SessionLog.Record` giữ nguyên, volume/buổi hoàn thành không đổi công thức; bỏ buổi xoá set nên volume của buổi bỏ = 0. F11: DTO chỉ thêm trường; tiêu đề cột phải trang Hôm nay đổi "Chỉ tiêu hôm nay" → "Việc còn thiếu", nhãn "Chưa tập" của lịch thành theo nhật ký. `CheckIn` không còn nhận tuân thủ 0, cân < 20 hay > 300.

### Migration & Rollout
v0.13.0 chạy qua Liquibase ở CI (staging) như các bản trước; rollback theo thứ tự: index/FK/CHECK trên `SetLogs` và cột `ExerciseLogId`, `SetNumber` → bảng `ExerciseLogs` → `SessionLogs.OriginDate` → `CK_CheckIns_Adherence`, `CheckIns.Note` (dữ liệu tuân thủ 0 đã đổi NULL không khôi phục).

---

## 9. Open Questions
| # | Question | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Route màn nhật ký và check-in? | PO | `/nhat-ky/:ngay`, `/check-in?ngay=` — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-02 | Khi nào một set được lưu trên web? | PO | Khi đánh dấu "Xong" hoặc rời ô reps có giá trị; bỏ "Xong" = xoá set — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-03 | Màn hẹp chuyển bài thế nào khi prototype chỉ hiện bài đã ghi? | PO | Nút "Bài trước"/"Bài tiếp" trong khối bài đang ghi *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-04 | Bỏ buổi khi đã có set có hỏi lại không? | PO | Có, xác nhận inline *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-05 | Sửa check-in ngày cũ vào từ đâu? | PO | Dòng của bảng "7 ngày gần nhất" là link `/check-in?ngay=` *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-06 | Nhật ký F08 cũ không có bản chụp xử lý sao? | Dev | Chỉ xem, không sửa — chốt theo đề xuất, user ủy quyền 2026-12-14 |
