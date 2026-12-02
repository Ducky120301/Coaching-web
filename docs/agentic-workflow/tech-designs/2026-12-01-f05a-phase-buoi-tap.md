---
doc-id: 2026-12-01-f05a-phase-buoi-tap
status: ready
---

# Technical Design: F05a — Phase và buổi tập

## Meta

| Field | Value |
|-------|-------|
| Author | Hoangduc1203BK (soạn cùng Claude) |
| Date | 2026-12-01 |
| Spec | `docs/agentic-workflow/specs/2026-12-01-f05a-phase-buoi-tap.md` |
| BDD | `@BR-f05a-phase-buoi-tap-*` trong `features/giao-an/soan/phase-buoi-tap.feature` |
| JIRA | N/A — local-only |

---

## 1. Tổng quan

### Vấn đề
Chưa có chương trình/phase. Coach cần soạn phase nháp cho học viên: thông tin phase, lịch tuần mẫu, buổi, bài lấy từ thư viện F03 kèm liều. F05b (thực đơn, chỉ tiêu) và F05c (nhân bản) sẽ mở rộng cùng aggregate; F06 thêm phát hành/trạng thái.

### Goals
- Aggregate `Program` + `Phase` (buổi, bài) với API `/api/admin/students/{id}/phases`, `/api/admin/phases/{id}` cho BR-f05a-phase-buoi-tap-001…034.
- 3 màn admin: Giáo án (danh sách phase), Soạn phase (tab Tổng quan, Lịch và buổi tập), Thêm buổi; khối "Đang xem học viên" trên rail.
- `IExerciseUsage` thật: bài đang có trong phase không xoá được (BR-f05a-phase-buoi-tap-033).

### Non-Goals
Theo spec §5 (thực đơn/chỉ tiêu, nhân bản, phát hành, phiên bản, audit, autosave, soạn từng tuần).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- F02 `Student` (`Coaching.Domain/Students`, `CoachingStatus { Active, Paused, Ended }`), `CurrentCoach`, `AdminControllerBase` (AdminOnly), `ResultExtensions.ToProblem` (+ `Error.Extensions`), rowversion `version` base64 → 409 qua `ConcurrencyConflictException`; `UniqueConstraintException` khi SQL 2601/2627 (`AppDbContext.cs:79`).
- F03 `Exercise` (tên, nhóm cơ, dụng cụ, video, `ExerciseDose`), `IExerciseUsage` + `NoExerciseUsage` đăng ký ở `Coaching.Application/DependencyInjection.cs:61` (ADR-f03-thu-vien-bai-tap-004: F05 đăng ký lại).
- Liquibase mới nhất `database/changelog/v0.6.0/`. FE admin: shell `frontend/projects/admin/src/app/shell/admin-shell.component.ts`, hồ sơ học viên `/hoc-vien/:id`.

### Kiến trúc tổng quan
N/A — gói trong API + web admin hiện có; nối vào thư viện bài tập cùng process qua `IExerciseUsage`.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f05a-phase-buoi-tap-001` — Hai aggregate: `Program` (Id, CoachId, StudentId — unique StudentId) chỉ là gốc nhóm phase, tạo ngầm khi coach tạo phase đầu tiên; `Phase` (Id, ProgramId, CoachId, StudentId, Name, StartDate `DateOnly`, Weeks, SessionsPerWeek, Goal?, ScheduleNote?, Status `Draft`, Version rowversion) sở hữu `PhaseSession` (Id, Position, Name, Type?, MuscleGroups?, DurationMinutes?, Note?, Weekday?) và `SessionExercise` (Id, Position, ExerciseId + bản chụp, liều, Note?).
  - **Lý do:** Phase là đơn vị soạn/lưu/khoá lạc quan (BR-f05a-phase-buoi-tap-029); tách khỏi Program để lưu một phase không tải cả chương trình (BR-f05a-phase-buoi-tap-001, 002).
  - **Trade-off:** Quy tắc chồng ngày giữa các phase (BR-f05a-phase-buoi-tap-008) là bất biến liên aggregate, kiểm ở handler.
- `ADR-f05a-phase-buoi-tap-002` — Lịch tuần mẫu lưu bằng `PhaseSession.Weekday` (0 = Thứ Hai … 6 = Chủ nhật, null = chưa xếp), unique `(PhaseId, Weekday)` khi Weekday khác null; tuần/ngày kết thúc tính bằng `PhaseCalendar` (Domain, `DateOnly`).
  - **Lý do:** Một cột cho cả BR-f05a-phase-buoi-tap-014 (thứ ≤ 1 buổi, index) và 015 (buổi ≤ 1 thứ, cột đơn); không cần bảng lịch riêng (BR-f05a-phase-buoi-tap-013).
  - **Trade-off:** Muốn hai buổi một ngày sau này phải đổi mô hình (đang Out of Scope).
- `ADR-f05a-phase-buoi-tap-003` — Lưu nháp = `PUT /api/admin/phases/{id}` gửi trọn tài liệu phase (thông tin + buổi + bài) kèm `version`; Domain `Phase.Replace(...)` dựng lại buổi/bài theo Id client gửi (dòng có Id giữ bản chụp, dòng mới không Id thì tạo).
  - **Lý do:** Khớp "Lưu nháp" một lần của prototype và PRD §6; một điểm kiểm phiên bản (BR-f05a-phase-buoi-tap-029).
  - **Trade-off:** Payload lớn hơn sửa từng phần (≤ 7 buổi × ~12 bài, chấp nhận).
- `ADR-f05a-phase-buoi-tap-004` — Liều trong giáo án là bộ giá trị cố định ở Domain (`PlanDose`): Sets 1–6; Reps mã `5-6, 6-8, 8-10, 8-12, 10-12, 12-15, 15-20, 20-30, AMRAP` (hiển thị dấu "–"); RIR mã `0,1,2,3,4,0-1,1-2,2-3`; nghỉ `45,60,90,120,150,180,240`. Chỉ lưu RIR; RPE suy ra = 10 − RIR. API nhận `rir` hoặc `rpe` (đổi ra RIR), có cả hai mà lệch → 400.
  - **Lý do:** BR-f05a-phase-buoi-tap-023–027 là danh sách đóng; lưu một chỉ số thì không thể lưu cặp mâu thuẫn.
  - **Trade-off:** Thêm giá trị mới phải sửa code (đúng ý PO "theo prototype").
- `ADR-f05a-phase-buoi-tap-005` — Bài mới (dòng không Id) do server tạo bản chụp từ thư viện (tên, nhóm cơ, dụng cụ, link video — `ExerciseSnapshot`), từ chối nếu bài ẩn/không thuộc coach; liều để trống thì server áp `PlanDose.FromLibrary(exercise.Dose)` (lấy từng giá trị hợp lệ, còn lại 3 / 8–10 / 1–2 / 120). FE xem trước bản chụp + liều qua `GET /api/admin/phase-exercise-defaults/{exerciseId}` dùng cùng hàm.
  - **Lý do:** Bản chụp và liều mặc định là quy tắc nghiệp vụ (BR-f05a-phase-buoi-tap-020, 032, 034) nên do server quyết, không tin client.
  - **Trade-off:** FE gọi thêm một request khi thêm bài.
- `ADR-f05a-phase-buoi-tap-006` — `SessionExercises.ExerciseId` có FK → `Exercises` (NO ACTION). `PhaseExerciseUsage : IExerciseUsage` truy vấn có dòng nào trỏ tới bài; `DeleteExerciseHandler` giữ check + bắt lỗi FK (SQL 547, map thành `ReferenceConstraintException`) → 409 `exercise.in_use`. Đăng ký thay `NoExerciseUsage`.
  - **Lý do:** FK làm "kiểm đang dùng + xoá" nguyên tử ở DB (ghi chú F03), check trước cho câu báo đẹp (BR-f05a-phase-buoi-tap-033).
  - **Trade-off:** F05c nhân bản phải giữ ExerciseId gốc (luôn tồn tại vì bài đang dùng không xoá được).
- `ADR-f05a-phase-buoi-tap-007` — Quy tắc trạng thái: tạo/sửa/xoá phase từ chối khi `Student.CoachingStatus == Ended` (409 `phase.student_ended`); chồng ngày chỉ so với phase `Status ∈ {Scheduled, Running}` của cùng Program (enum `PhaseStatus` có sẵn 4 giá trị, F05 chỉ tạo `Draft`).
  - **Lý do:** BR-f05a-phase-buoi-tap-031, 008, 009; enum đủ giá trị để F06 chỉ thêm chuyển trạng thái.
  - **Trade-off:** Nhánh chồng ngày chỉ kiểm được bằng integration test đặt trạng thái trực tiếp cho tới F06.

### Component Design
- **Domain** `Coaching.Domain/Plans/`: `Program`, `Phase`, `PhaseSession`, `SessionExercise`, `ExerciseSnapshot`, `PlanDose` (+ `PlanReps`, `PlanRir` value sets), `PhaseCalendar`, `PhaseStatus`, `SessionType`, `IProgramRepository`, `IPhaseRepository`.
- **Application** `Coaching.Application/Plans/`: `Commands/{CreatePhase, SavePhase, DeletePhase}`, `Queries/{ListPhases, GetPhase, GetPhaseExerciseDefaults}`, `PhaseDtos`, `PhaseErrors`, `PhaseExerciseUsage` (implements `IExerciseUsage`).
- **Infrastructure**: `Configurations/{Program,Phase,PhaseSession,SessionExercise}Configuration.cs`, `Repositories/{Program,Phase}Repository.cs`; `AppDbContext` map SQL 547 → `ReferenceConstraintException`; DI đăng ký `PhaseExerciseUsage`.
- **Api**: `Controllers/Admin/PhasesController.cs` (AdminOnly — NFR-f05a-phase-buoi-tap-002).

### API Contracts
| Method + route | Body / query | Thành công | Lỗi |
|---|---|---|---|
| `GET /api/admin/students/{studentId}/phases` | — | `200 [{ id, name, startDate, endDate, weeks, status }]` theo ngày bắt đầu | 404 `student.not_found` |
| `POST /api/admin/students/{studentId}/phases` | `{ name, startDate, weeks, sessionsPerWeek, goal?, scheduleNote? }` | `201 PhaseDetailDto` | 400 `phase.name_required`, `phase.name_too_long`, `phase.start_required`, `phase.weeks_out_of_range`, `phase.sessions_per_week_out_of_range`, `phase.goal_too_long`, `phase.note_too_long`; 409 `phase.overlaps` "Trùng ngày với phase {tên} ({từ}–{đến})."; 409 `phase.student_ended` "Học viên đã kết thúc coaching." |
| `GET /api/admin/phases/{id}` | — | `200 PhaseDetailDto` (thông tin + `endDate` + `weekRanges[{number,start,end}]` + sessions[{id, position, name, type, muscleGroups, durationMinutes, note, weekday, exercises[{id, position, exerciseId, name, muscleGroup, equipment, videoUrl, sets, reps, rir, rpe, restSeconds, note}]}] + `version`) | 404 `phase.not_found` |
| `PUT /api/admin/phases/{id}` | như POST + `sessions[...]` (bài: `id?`, `exerciseId`, `sets?`, `reps?`, `rir?` \| `rpe?`, `restSeconds?`, `note?`) + `version` | `200 PhaseDetailDto` | như POST; 400 `session.name_required`, `session.name_too_long`, `session.type_invalid`, `session.weekday_taken`, `session.duplicate` "Mỗi buổi chỉ xếp vào một thứ.", `session.weekday_invalid`, `session.duration_invalid`, `session.muscle_groups_too_long`, `session.note_too_long`, `plan.sets_invalid`, `plan.reps_invalid`, `plan.rir_invalid`, `plan.rpe_mismatch`, `plan.rest_invalid`, `plan.note_too_long`, `plan.exercise_unavailable` (ẩn/không thuộc coach); 409 `phase.version_conflict` "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." |
| `DELETE /api/admin/phases/{id}` | — | `204` | 409 `phase.not_draft`; 409 `phase.student_ended`; 404 |
| `GET /api/admin/phase-exercise-defaults/{exerciseId}` | — | `200 { exerciseId, name, muscleGroup, equipment, videoUrl, sets, reps, rir, rpe, restSeconds }` | 404 `exercise.not_found` (kể cả bài ẩn) |

### Data Model / Database Changes
Liquibase `database/changelog/v0.7.0/`:
- `v0.7.0-0001`: `Programs(Id PK, CoachId FK, StudentId FK unique, CreatedAt)`; `Phases(Id PK, ProgramId FK, CoachId, StudentId, Name nvarchar(100), StartDate date, Weeks int CHECK 1–52, SessionsPerWeek int CHECK 1–7, Goal nvarchar(200) NULL, ScheduleNote nvarchar(2000) NULL, Status nvarchar(20), Version rowversion)` + index `(ProgramId, StartDate)`; `PhaseSessions(Id PK, PhaseId FK cascade, Position, Name nvarchar(100), Type nvarchar(20) NULL, MuscleGroups nvarchar(200) NULL, DurationMinutes int NULL, Note nvarchar(2000) NULL, Weekday tinyint NULL CHECK 0–6)` + unique filtered `(PhaseId, Weekday) WHERE Weekday IS NOT NULL`; `SessionExercises(Id PK, SessionId FK cascade, Position, ExerciseId FK → Exercises NO ACTION, Name nvarchar(100), MuscleGroup nvarchar(100), Equipment nvarchar(100), VideoUrl nvarchar(2048) NULL, Sets tinyint, Reps nvarchar(10), Rir nvarchar(5), RestSeconds smallint, Note nvarchar(500) NULL)` + index `(ExerciseId)`.
- Tag `v0.7.0`; rollback xoá 4 bảng (thứ tự ngược).

### Thiết kế giao diện (UI)
- **Design link**: `docs/duobexiuuu-coaching-design.html`, page `AdSoanGiaoAn` (tab "Tổng quan phase", "Lịch và buổi tập") và `AdThemBuoi`. Token/font theo CLAUDE.md; 880 px; kiểm 390/1280 px. Phần *suy ra* PO duyệt 2026-12-01.
- **Khối "Đang xem học viên" trên rail** (theo prototype): khi ở route `/hoc-vien/:id/**`, rail hiện avatar + "Đang xem học viên" + tên học viên, mục con "Hồ sơ" (`/hoc-vien/:id`) và "Giáo án" (`/hoc-vien/:id/giao-an`); các mục Review tuần / Phát hành / Tổng kết thêm ở F06+. Hồ sơ học viên có thêm nút "Giáo án".
- **Màn hình**:
  - **Giáo án** — `/hoc-vien/:id/giao-an` (*suy ra*): H1 "Giáo án", danh sách phase (tên, khoảng ngày dd/MM–dd/MM, số tuần, nhãn "Nháp"), nút chính "Tạo phase mới" (mở form nhỏ: tên, ngày bắt đầu, số tuần, số buổi/tuần → tạo rồi vào Soạn phase), xoá nháp (hỏi xác nhận). Học viên đã kết thúc: chỉ xem, có dòng báo.
  - **Soạn phase** — `/hoc-vien/:id/giao-an/:phaseId` theo `AdSoanGiaoAn`: H1 "Soạn {tên phase}", nhãn "Nháp", nút "Lưu nháp" (nút "Xem trước và phát hành" để F06), tablist "Phần giáo án" với "Tổng quan phase" (Thiết lập phase: tên, ngày bắt đầu, thời lượng hiển thị khoảng ngày, mục tiêu, số tuần, số buổi mỗi tuần, ghi chú lịch tuần) và "Lịch và buổi tập" (Xếp buổi vào ngày: 7 ô thứ, mỗi ô chọn buổi hoặc OFF — chọn buổi đã ở ô khác thì ô cũ thành OFF; tab chip "Buổi n: CODE"; kiểu buổi + nhóm cơ; bảng bài Bài tập / Sets / Reps / RIR / RPE / Nghỉ / Ghi chú / Thao tác ↑ ↓ ✕; "+ Thêm bài"; câu "Chọn RIR thì RPE tự nhảy theo (RIR + RPE = 10), và ngược lại."). Tab "Dinh dưỡng", "Check-in và chỉ tiêu" ẩn cho tới F05b. Rời trang khi còn thay đổi → hỏi xác nhận (NFR-f05a-phase-buoi-tap-003); 409 phiên bản → câu lỗi + "Tải lại".
  - **Thêm buổi** — `/hoc-vien/:id/giao-an/:phaseId/them-buoi` theo `AdThemBuoi`: Tên buổi, Thời lượng dự kiến (Khoảng 45/60/75 phút), Ngày trong tuần, Nhóm cơ chính, Bài tập trong buổi (Chọn từ thư viện; rỗng "Buổi trống. Chọn bài từ thư viện để bắt đầu."), Ghi chú cho học viên, "Thêm buổi vào lịch" / "Huỷ", sau khi thêm "Đã thêm buổi {tên} vào {thứ}." + "Lịch tuần sau khi thêm" + "Quay lại soạn giáo án". Thêm buổi = lưu phase với buổi mới (cùng `PUT`).

---

## 4. Các phương án đã cân nhắc
- **Phase nằm trong aggregate Program** — loại: lưu một phase phải tải/khoá cả chương trình; F06 đổi trạng thái từng phase.
- **API sửa từng buổi/bài** — loại: prototype và PRD lưu nháp một lần; nhiều endpoint làm khoá lạc quan rời rạc.
- **Tham chiếu sống tới thư viện (không bản chụp)** — loại: trái BR-f05a-phase-buoi-tap-032 và CLAUDE.md.
- **Chỉ check IExerciseUsage, không FK** — loại: còn khe đua giữa check và xoá; FK rẻ.

---

## 5. Implementation Map
| # | File (C/M) | Nội dung | BR / ADR |
|---|---|---|---|
| 1 | C `database/changelog/v0.7.0/**`; M master | 4 bảng | ADR-001, 002, 006 |
| 2 | C `Coaching.Domain/Plans/**` + tests | Program/Phase, calendar, buổi, liều, bản chụp | BR-001–007, 009–028, 034; ADR-001–004 |
| 3 | C `Coaching.Infrastructure/Persistence/Configurations/{Program,Phase,PhaseSession,SessionExercise}Configuration.cs`, `Repositories/{Program,Phase}Repository.cs`; M `AppDbContext` (547), DI | Persist | ADR-001, 006 |
| 4 | C `Coaching.Application/Plans/**`, `Coaching.Api/Controllers/Admin/PhasesController.cs` | Use case + API | BR-008, 029–034; ADR-003, 005, 007 |
| 5 | C `Coaching.Application/Plans/PhaseExerciseUsage.cs`; M `DependencyInjection.cs`, `DeleteExercise.cs` | Bài đang dùng | BR-033; ADR-006 |
| 6 | C `frontend/projects/admin/src/app/plans/**`; M `app.routes.ts`, `admin-shell.component.ts`, `students/student-profile.component.*` | 3 màn + khối rail | — |
| 7 | C `frontend/e2e/steps/plan-editor.steps.ts`; M `CLAUDE.md` (route) | `@web` | — |

Thứ tự: 1 → 2 → 3 → 4 → 5 → 6 → 7.

---

## 6. Test Strategy
### Acceptance / E2E
Scenario `@BR-f05a-phase-buoi-tap-*`: `@api` Reqnroll; 2 `@web` (BR-015 chuyển buổi, BR-026 RIR↔RPE) CucumberJS + Playwright; 2 `@manual` (BR-008, chờ F06).
### Unit / Integration
| Kiểm | Ở đâu |
|---|---|
| Ví dụ LOẠI: tên buổi 101, kiểu "CARDIO"/không kiểu, Sets 7, Reps 10–15, RIR 5, RIR 2 + RPE 9, nghỉ 100, ghi chú 501 | Domain test + integration 400 |
| BR-008 chồng ngày | Integration: đặt `Status = Scheduled` trực tiếp DB → 409 `phase.overlaps` |
| BR-033 + FK | Integration: bài trong phase → DELETE 409; xoá phase → DELETE 204; đua (FK 547) → 409 |
| NFR-002 | Integration: học viên 403; coach khác 404 |
| NFR-001 | Manual: phase 52 tuần × 7 buổi × 12 bài, đo p95 GET/PUT |
### Automated verification
```bash
cd backend && dotnet test Coaching.slnx --filter "Category!=web&Category!=manual"
cd frontend && npm run test:ci && npx ng build admin && npm run e2e
```
### Manual verification
So 3 màn với `AdSoanGiaoAn`/`AdThemBuoi` ở 390/1280 px; đo p95 NFR-001; hỏi xác nhận khi rời trang chưa lưu.

---

## 7. Risks & Mitigations
| Risk | Khả năng | Ảnh hưởng | Giảm thiểu |
|---|---|---|---|
| Form Soạn phase lớn, khó giữ trạng thái chưa lưu | Trung bình | Trung bình | Một model phase trong component + cờ "dirty"; lưu trọn tài liệu |
| F05b/F05c đổi aggregate Phase | Cao | Thấp | Phase là gốc chung; F05b thêm `Meal`/`Supplement`/targets vào cùng aggregate |

---

## 8. Cross-Cutting Concerns
### Security
AdminOnly; mọi truy vấn lọc `CoachId`; Student/Exercise phải thuộc coach.
### Performance
GET phase 1 truy vấn có include buổi + bài (≤ 7 × ~12 dòng); PUT replace trong 1 transaction.
### Monitoring & Observability
N/A — log mặc định.
### Backward Compatibility
`DeleteExercise` (F03) nay có thể trả 409 `exercise.in_use` thật — đúng hợp đồng F03.
### Migration & Rollout
Liquibase v0.7.0 khi merge `main`; không seed dữ liệu.

---

## 9. Open Questions
N/A — điều hướng rail, trang Giáo án, trang Thêm buổi PO chọn 2026-12-01.
