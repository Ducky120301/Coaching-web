---
doc-id: 2026-12-07-f08-dashboard-tien-do
status: ready
---

# Technical Design: F08 — Dashboard việc cần xử lý và hồ sơ tiến độ (admin)

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-07 |
| Spec | `docs/agentic-workflow/specs/2026-12-07-f08-dashboard-tien-do.md` |
| BDD | `features/theo-doi/dashboard/viec-can-xu-ly.feature`, `features/theo-doi/tien-do/tien-do-phase.feature` (`@BR-f08-dashboard-tien-do-*`) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
F08 đọc dữ liệu học viên ghi (nhật ký buổi, set, check-in, review, dời buổi), nhưng hiện chưa có bảng nào chứa dữ liệu này. Lịch buổi dự kiến của một ngày phụ thuộc phiên bản giáo án của ngày đó, và nội dung phiên bản lưu dạng JSON (`PhaseVersions.Content`), nên SQL thuần không suy ra được. Dashboard phải tải dưới 1 giây với 1000 học viên.

### Goals
- Có bảng tối thiểu cho dữ liệu học viên. F12, F09 và F11 sẽ thêm cột và API ghi trên chính các bảng này.
- Một nguồn tính duy nhất cho lịch dự kiến, buổi hoàn thành, trung bình và volume (NFR-f08-dashboard-tien-do-004).
- Hai API admin mới: dashboard (nhóm việc, tìm, lọc, đếm) và tiến độ của một phase (tuần, so sánh, hoạt động gần đây).
- Màn Dashboard theo prototype `Admin-Dashboard`; hồ sơ có tab theo `AdHoSo`.

### Non-Goals
- API cho học viên ghi nhật ký, check-in, review hoặc dời buổi (F12, F09, F11).
- Lưu sẵn số liệu thống kê. Mọi chỉ số tính khi đọc.
- Biểu đồ (thuộc HV07).

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `/dashboard` đang là danh sách học viên tạm (`frontend/projects/admin/src/app/students/student-list.component.ts`), gọi `ListStudentsHandler` (`backend/src/Coaching.Application/Students/Queries/ListStudents.cs`). Tìm theo `Student.SearchKey` đã bỏ dấu (`SearchText.Normalize`).
- `Phase` có `StartDate`, `Weeks`, `EndDate` (`PhaseCalendar.EndDate`), `EndedOn` và `VersionOn(day)` (`backend/src/Coaching.Domain/Plans/Phase.cs:707`). Các bảng `PhaseSessions` (mỗi buổi có `Weekday`) và `Phases.CheckInMetrics` chỉ giữ nội dung đang áp dụng hôm nay (ADR-f06b-phien-ban-giao-an-002).
- `Student` có `AccountStatus`, `CoachingStatus`, `CredentialsSentAt` và `StatusHistory` (`CoachingStatusChange.At`). Lịch sử phase nằm trong `AuditLogs`, đọc qua `PhaseHistoryReader`.
- Acceptance tests dựng trạng thái trực tiếp vào DB qua `backend/tests/Coaching.Acceptance/Support/PhaseStateSeeder.cs`.

### Kiến trúc tổng quan
N/A — gói trong một backend và một app admin, không có integration ngoài.

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f08-dashboard-tien-do-001`
  - **Quyết định**: Thêm bounded context `Tracking` trong Domain với 4 entity tối thiểu: `SessionLog` (có các `SetLog`), `CheckIn`, `WeeklyReview`, `SessionMove`. Chỉ có các cột F08 đọc; chưa có command ghi.
  - **Lý do**: Rule F08 cần dữ liệu thật để test trên SQL Server. Chốt bảng ngay giúp F12, F09 và F11 chỉ cần thêm cột và hành vi.
  - **Trade-off chấp nhận**: F12/F09 có thể phải thêm migration đổi cột. Trên staging, nhóm thiếu log sẽ đầy cho tới khi có web học viên (PO đã chấp nhận).

- `ADR-f08-dashboard-tien-do-002`
  - **Quyết định**: Nhật ký buổi gắn với **ngày tập thực tế** (`SessionLog.Date`, mỗi phase mỗi ngày tối đa một nhật ký). Việc dời buổi là một `SessionMove(PhaseId, FromDate, ToDate)`. Buổi dự kiến khớp với nhật ký theo ngày, không theo Id buổi.
  - **Lý do**: Mỗi ngày có tối đa một buổi (BR-f05a-phase-buoi-tap-014) và Id buổi có thể đổi giữa các phiên bản. Khớp theo ngày thì đơn giản và không phụ thuộc phiên bản.
  - **Trade-off chấp nhận**: F11 phải chặn dời vào ngày đã có buổi (F11 BR-82 đã yêu cầu điều này).

- `ADR-f08-dashboard-tien-do-003`
  - **Quyết định**: `PlannedSchedule` (Domain, hàm thuần) là nguồn duy nhất trả về các ngày có buổi dự kiến và các chỉ số check-in hằng ngày được theo dõi của một phase trong một khoảng ngày. Nó đọc `Phase.VersionOn(day)` cho từng ngày rồi áp `SessionMove`. Dashboard và tiến độ đều dùng hàm này.
  - **Lý do**: Lịch theo phiên bản từng ngày (BR-f08-dashboard-tien-do-019) chỉ suy ra được trong bộ nhớ. Một nguồn tính chung đáp ứng NFR-f08-dashboard-tien-do-004.
  - **Trade-off chấp nhận**: Cần nạp aggregate `Phase` kèm các phiên bản. Với tiến độ thì không sao (một học viên); với dashboard thì giới hạn lại theo ADR-f08-dashboard-tien-do-004.

- `ADR-f08-dashboard-tien-do-004`
  - **Quyết định**: Dashboard nạp dữ liệu bằng khoảng 7 truy vấn cố định cho toàn bộ học viên của coach (`DashboardSnapshotReader`), rồi xếp nhóm bằng hàm thuần `CoachTaskRules` (Domain). Lịch hai ngày qua lấy từ `PhaseSessions.Weekday` và `Phases.CheckInMetrics`. Riêng các phase có phiên bản hiệu lực trong (hôm kia, hôm nay] thì nạp aggregate và dùng `PlannedSchedule`.
  - **Lý do**: Không truy vấn riêng từng học viên, vẫn tính đúng phiên bản. Hàm thuần test được bằng unit test (PO chốt cách hiểu NFR-f08-dashboard-tien-do-001 ngày 07/12).
  - **Trade-off chấp nhận**: Tìm, lọc và đếm làm trong bộ nhớ trên tối đa 1000 dòng, không phân trang. Khi số học viên tăng nhiều thì cần xem lại.

- `ADR-f08-dashboard-tien-do-005`
  - **Quyết định**: Tiến độ của phase tính khi đọc (`GetPhaseProgressHandler` gọi `PhaseProgressCalculator` trong Domain): tuần đã bắt đầu, buổi dự kiến và hoàn thành, trung bình check-in, volume theo bài, và so sánh với phase liền trước.
  - **Lý do**: Dữ liệu của một học viên nhỏ, và học viên được sửa dữ liệu cũ (F12 BR-81), nên lưu sẵn sẽ phải tính lại liên tục.
  - **Trade-off chấp nhận**: Mỗi lần mở tiến độ là một lần tính lại. Với khoảng 100 ngày dữ liệu thì không đáng kể.

- `ADR-f08-dashboard-tien-do-006`
  - **Quyết định**: Nhãn việc và câu "Phase và tuần" do backend trả sẵn dạng mã kèm tham số (`TaskKind` + số); frontend ghép câu tiếng Việt theo prototype.
  - **Lý do**: Giữ câu chữ ở FE như các màn khác, còn logic quyết định việc nằm ở BE.
  - **Trade-off chấp nhận**: Thêm một bảng ánh xạ mã → câu ở FE.

### Component Design

| Component | File Path | Trách nhiệm | Lý do đặt ở đây | Dependencies |
|-----------|-----------|-------------|-----------------|--------------|
| Tracking entities | `backend/src/Coaching.Domain/Tracking/{SessionLog,SetLog,CheckIn,WeeklyReview,SessionMove}.cs` + enum `SessionLogStatus`, `WeeklyReviewStatus` | Dữ liệu học viên tối thiểu | Domain, dùng chung F08/F12/F09 | — |
| `PlannedSchedule` | `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` | Ngày có buổi dự kiến và chỉ số hằng ngày theo dõi, theo phiên bản từng ngày và có áp dời buổi; ngày quá hạn vẫn thuộc phase khi chưa kết thúc | Hàm thuần nghiệp vụ | `Phase`, `SessionMove` |
| `ProgressMath` | `backend/src/Coaching.Domain/Tracking/ProgressMath.cs` | Trung bình trên ngày có giá trị, volume, % thay đổi | Một cách tính duy nhất | — |
| `CoachTaskRules` | `backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs` | Từ snapshot một học viên → danh sách việc theo thứ tự ưu tiên và vị trí phase | Rule nghiệp vụ, test thuần | `PhaseCalendar` |
| `PhaseProgressCalculator` | `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs` | Tuần, chỉ tiêu và thực tế, so sánh phase | Rule nghiệp vụ | `PlannedSchedule`, `ProgressMath` |
| `IDashboardSnapshotReader` + `DashboardSnapshotReader` | `backend/src/Coaching.Application/Tracking/IDashboardSnapshotReader.cs`, `backend/src/Coaching.Infrastructure/Tracking/DashboardSnapshotReader.cs` | ~7 truy vấn cố định → `DashboardSnapshot` | Port ở Application, EF ở Infrastructure | `AppDbContext`, `IPhaseRepository` |
| `ITrackingRepository` + impl | `backend/src/Coaching.Application/Tracking/ITrackingRepository.cs`, `backend/src/Coaching.Infrastructure/Tracking/TrackingRepository.cs` | Đọc nhật ký, set, check-in, review, dời buổi của một học viên trong khoảng ngày | Theo pattern repository | `AppDbContext` |
| `GetDashboardHandler` | `backend/src/Coaching.Application/Tracking/Queries/GetDashboard.cs` | Chuẩn hoá tìm/lọc, gọi rules, đếm nhóm sau lọc | CQRS nhẹ | reader, `CurrentCoach`, `IClock` |
| `GetPhaseProgressHandler` | `backend/src/Coaching.Application/Tracking/Queries/GetPhaseProgress.cs` | Nạp phase, phase liền trước, dữ liệu tracking → calculator | CQRS nhẹ | `IPhaseRepository`, `ITrackingRepository` |
| `ListStudentActivitiesHandler` | `backend/src/Coaching.Application/Tracking/Queries/ListStudentActivities.cs` | Gộp hoạt động học viên, coach, hệ thống (BR-f08-dashboard-tien-do-028) | CQRS nhẹ | `ITrackingRepository`, `IPhaseHistoryReader`, `IStudentRepository` |
| `DashboardController` | `backend/src/Coaching.Api/Controllers/Admin/DashboardController.cs` | `GET /api/admin/dashboard` | Nhóm route admin | handler |
| `StudentsController` (sửa) | `backend/src/Coaching.Api/Controllers/Admin/StudentsController.cs` | `GET …/students/{id}/phases/{phaseId}/progress`, `GET …/students/{id}/activities` | Route theo học viên | handlers |
| Dashboard UI | `frontend/projects/admin/src/app/dashboard/dashboard.component.ts` (+ `.html`, `.scss`), `dashboard.api.ts`, `dashboard.models.ts` | Trang đích theo `Admin-Dashboard` | Feature folder mới | `@coaching/shared` |
| Tiến độ trên hồ sơ | `frontend/projects/admin/src/app/students/student-profile.component.*` (thêm tab), `phase-progress.component.ts`, `phase-compare.component.ts`, `student-activities.component.ts` | Tab Tổng quan / So sánh phase / Tài khoản | Đặt trong feature students | `students.api.ts` |

### API Contracts

```
GET /api/admin/dashboard?q=&status=all|active|pending|paused|ended&phase=all|running|scheduled|draft&group=all|review|missing|ending|overdue|noNext|pending
200 {
  today: "2026-12-07",
  groups: [{ key: "all"|"review"|"overdue"|"missing"|"ending"|"noNext"|"pending", count: number }],  // đếm sau q/status/phase (BR-f08-dashboard-tien-do-014, BR-f08-dashboard-tien-do-015)
  rows: [{
    studentId, fullName, email, coachingStatus, accountStatus,
    phase: { id, name, status, startDate, endDate, week, weeks } | null,
    position: { kind: "week"|"lastWeek"|"startsOn"|"overdue"|"paused"|"none", week?, weeks?, from?, to?, date?, days? },
    tasks: [{ kind: "review"|"overdue"|"missingCheckIn"|"missingLog"|"ending"|"noNext"|"noPhase"|"pending",
              weeks?: number[], days?: number, sessions?: number,
              nextPhase?: { name, status } }],        // theo thứ tự ưu tiên (BR-f08-dashboard-tien-do-010)
    lastActivity: { kind: "review"|"checkIn"|"log"|"credentialsSent", week?, at } | null
  }]
}

GET /api/admin/students/{id}/phases/{phaseId}/progress
200 {
  phase: { id, name, status, startDate, endDate, endedOn },
  weeks: [{ number, from, to, partial: boolean, daysPassed,
            sessions: { planned, completed },
            metrics: [{ code: "weight"|"steps"|"sleep"|"trainingAdherence"|"dietAdherence"|"waist",
                        target: ActivityTargetDto | string | null, average: number|null, days: number }],
            volume: [{ exerciseId, name, kg }] }],
  previous: { id, name, weeks, averages: [...], sessions: { planned, completed }, volumePerWeek: [...] } | null,
  comparison: [{ code, previous, current, change: number|null, unit: "kg"|"steps"|"hours"|"%"|null }]
}

GET /api/admin/students/{id}/activities?take=20
200 [{ at, kind, actor: "student"|"coach"|"system", text params… }]   // mới nhất trước, thứ tự cố định theo (At desc, Kind, Id)
```
Lỗi: 404 `student.not_found` / `phase.not_found` (học viên hoặc phase không thuộc coach), 403 với học viên (`AdminOnly`).
Lý do trả mã thay vì câu: xem ADR-f08-dashboard-tien-do-006. Không phân trang: xem ADR-f08-dashboard-tien-do-004.

### Data Model / Database Changes

Liquibase `database/changelog/v0.11.0/` (xml + `scripts/*.sql` + `rollback/*.sql`), theo mẫu v0.10.0:

```sql
CREATE TABLE SessionLogs (Id uniqueidentifier PK, StudentId FK Students, PhaseId FK Phases, [Date] date NOT NULL,
  SessionName nvarchar(100) NOT NULL, Status nvarchar(20) NOT NULL /* Draft|Completed|Skipped */,
  CreatedAt datetimeoffset NOT NULL, UpdatedAt datetimeoffset NOT NULL);
CREATE UNIQUE INDEX UX_SessionLogs_Phase_Date ON SessionLogs(PhaseId, [Date]);
CREATE INDEX IX_SessionLogs_Student_Date ON SessionLogs(StudentId, [Date]) INCLUDE (Status, UpdatedAt);

CREATE TABLE SetLogs (Id uniqueidentifier PK, SessionLogId FK SessionLogs ON DELETE CASCADE, Position int NOT NULL,
  ExerciseId uniqueidentifier NOT NULL /* FK Exercises NO ACTION */, ExerciseName nvarchar(100) NOT NULL,
  Kg decimal(6,2) NULL, Reps int NULL);

CREATE TABLE CheckIns (Id uniqueidentifier PK, StudentId FK Students, [Date] date NOT NULL,
  WeightKg decimal(5,2) NULL, Steps int NULL, SleepHours decimal(4,2) NULL,
  TrainingAdherence tinyint NULL, DietAdherence tinyint NULL, WaistCm decimal(5,2) NULL,
  CreatedAt datetimeoffset NOT NULL, UpdatedAt datetimeoffset NOT NULL);
CREATE UNIQUE INDEX UX_CheckIns_Student_Date ON CheckIns(StudentId, [Date]);

CREATE TABLE WeeklyReviews (Id uniqueidentifier PK, StudentId FK Students, PhaseId FK Phases, WeekNumber int NOT NULL,
  Status nvarchar(20) NOT NULL /* Submitted|Viewed|Responded|NeedsMoreInfo */,
  SubmittedAt datetimeoffset NOT NULL, RespondedAt datetimeoffset NULL);
CREATE INDEX IX_WeeklyReviews_Student_Status ON WeeklyReviews(StudentId, Status);

CREATE TABLE SessionMoves (Id uniqueidentifier PK, PhaseId FK Phases ON DELETE CASCADE, FromDate date NOT NULL, ToDate date NOT NULL);
CREATE UNIQUE INDEX UX_SessionMoves_Phase_From ON SessionMoves(PhaseId, FromDate);
```
- Unique (PhaseId, Date) và (StudentId, Date): Lý do: mỗi ngày tối đa một buổi (ADR-f08-dashboard-tien-do-002) và một check-in mỗi ngày (F12 BR-75). Ràng buộc đặt ở DB để F12 không ghi trùng được.
- Không có cột `Late` hay các bản nộp của review: Lý do: F08 chỉ đọc trạng thái hiện tại và thời điểm nộp; F09 sẽ thêm.

### Data Flow
- **Dashboard**: `GetDashboardHandler` → `DashboardSnapshotReader` chạy các truy vấn cố định:
  1. học viên của coach;
  2. phase chưa xoá (Id, StudentId, Name, Status, StartDate, Weeks, EndedOn, CheckInMetrics) và weekday của `PhaseSessions` thuộc các phase đang chạy;
  3. phase đang chạy có phiên bản hiệu lực trong (hôm kia, hôm nay] → nạp aggregate;
  4. check-in hôm qua và hôm kia;
  5. nhật ký và dời buổi trong cửa sổ;
  6. review `Submitted`;
  7. hoạt động mới nhất mỗi học viên (`MAX` theo bảng) cùng ngày bắt đầu tạm dừng gần nhất.

  Sau đó `CoachTaskRules.Evaluate(snapshot, today)` chạy cho từng học viên trong bộ nhớ; tìm, lọc, đếm, rồi trả kết quả.
- **Tiến độ**: `GetPhaseProgressHandler` → `IPhaseRepository.GetAsync` (phase đang xem và phase liền trước: phase `Ended` có `EndedOn` lớn nhất nhỏ hơn `StartDate` của phase đang xem) → `ITrackingRepository` (nhật ký, set, check-in, dời buổi trong khoảng của hai phase) → `PhaseProgressCalculator`. "Hôm nay" lấy từ `IClock` (giờ Việt Nam).

### Thiết kế giao diện (UI)

**Design link**: (chưa có Figma) — nguồn chuẩn là prototype `docs/duobexiuuu-coaching-design.html`, các key `Admin-Dashboard` và `AdHoSo`.

**Design system & platform**: web admin desktop-first, design tokens và `StatusBadgeComponent` từ `@coaching/shared`. Không dùng thư viện chart.

**Màn hình**:
- **Dashboard** `/dashboard` (`Admin-Dashboard`): coach thấy dòng ngày, H1 "Việc cần xử lý", ô "Tìm học viên", bộ lọc Trạng thái và Phase, các chip nhóm việc có số đếm, và bảng Học viên / Trạng thái / Phase và tuần / Việc cần xử lý / Hoạt động gần nhất / Thao tác. Thao tác đi theo việc đầu tiên: Mở review (chưa có màn, tạm vào hồ sơ), Soạn phase / Tổng kết phase (vào giáo án), Xem hồ sơ, Gửi lại thông tin. Câu khi nhóm trống theo prototype. Nút "Tạo hồ sơ học viên" giữ nguyên.
- **Hồ sơ** `/hoc-vien/:id` (`AdHoSo`): thêm dãy tab "Tổng quan / So sánh phase / Tài khoản".
  - Tab **Tổng quan**: bố cục hiện tại, thêm khối "Chỉ tiêu và thực tế {phase}" (mặc định là phase đang chạy, nếu không có thì phase gần nhất; chọn phase khác từ danh sách phase) và khối "Hoạt động gần đây".
  - Tab **So sánh phase**: bảng "So sánh {phase trước} và {phase}".
  - Tab **Tài khoản**: khối tài khoản hiện có.
  - Tên phase hiển thị nguyên văn như coach đặt, đồng nhất với web học viên — PO chốt 2026-12-15 (áp cho mọi chỗ ghép tên phase vào câu: tiêu đề "Chỉ tiêu và thực tế {phase}", cột "TB {phase trước}", "So sánh {phase trước} và {phase}", việc quá hạn trên Dashboard).
  - Kiểm ở hai khổ 390px và ≥ 1280px.

---

## 4. Các phương án đã cân nhắc

- **Phương án đề xuất**: bảng tracking tối thiểu, nạp bằng truy vấn cố định, rule thuần trong Domain. Vì sao thắng: tính đúng lịch theo phiên bản từng ngày, test được bằng unit test, chỉ thêm 5 bảng.
- **Đã loại — Bảng lịch buổi dự kiến theo ngày (materialized)**: sinh dòng cho mỗi ngày có buổi khi phát hành, áp dụng phiên bản hoặc dời buổi, để SQL tự tính nhóm việc. Loại vì phải đồng bộ ở 5 luồng ghi (phát hành, phiên bản, dời buổi, kết thúc, quá hạn) và dễ lệch.
- **Đã loại — Chỉ interface, chưa tạo bảng**: loại vì rule F08 không test được trên DB thật (PO chọn tạo bảng ngày 07/12).

---

## 5. Implementation Map

| Create/Modify | File Path | Thay đổi gì | BR/ADR |
|---------------|-----------|-------------|--------|
| Create | `database/changelog/v0.11.0/changelog.xml`, `0001-tracking.xml`, `scripts/0001-tracking.sql`, `rollback/0001-tracking.sql`; Modify `database/changelog/db.changelog-master.xml` | 5 bảng + index | `@ADR-f08-dashboard-tien-do-001`, `@ADR-f08-dashboard-tien-do-002` |
| Create | `backend/src/Coaching.Domain/Tracking/*.cs` (entities, enums) | Entity tối thiểu | `@ADR-f08-dashboard-tien-do-001` |
| Create | `backend/src/Coaching.Infrastructure/Persistence/Configurations/{SessionLog,SetLog,CheckIn,WeeklyReview,SessionMove}Configuration.cs`; Modify `AppDbContext.cs` | EF mapping | — |
| Create | `backend/src/Coaching.Domain/Tracking/PlannedSchedule.cs` | Lịch theo phiên bản, dời buổi, ngày quá hạn | BR-019, BR-029, `@ADR-f08-dashboard-tien-do-003` |
| Create | `backend/src/Coaching.Domain/Tracking/ProgressMath.cs` | Trung bình, volume, % thay đổi | BR-020, 021, 022, 027 |
| Create | `backend/src/Coaching.Domain/Tracking/CoachTaskRules.cs` | Nhóm việc, thứ tự, vị trí phase | BR-001…010, 017, `@ADR-f08-dashboard-tien-do-004` |
| Create | `backend/src/Coaching.Domain/Tracking/PhaseProgressCalculator.cs` | Tuần, chỉ tiêu và thực tế, so sánh | BR-018…027, 029, `@ADR-f08-dashboard-tien-do-005` |
| Create | `backend/src/Coaching.Application/Tracking/{IDashboardSnapshotReader,ITrackingRepository,TrackingDtos}.cs`, `Queries/{GetDashboard,GetPhaseProgress,ListStudentActivities}.cs` | Use case | BR-011…016, 028 |
| Create | `backend/src/Coaching.Infrastructure/Tracking/{DashboardSnapshotReader,TrackingRepository}.cs`; Modify `Infrastructure/DependencyInjection.cs`, `Application/DependencyInjection.cs` | Truy vấn cố định | NFR-001 |
| Create | `backend/src/Coaching.Api/Controllers/Admin/DashboardController.cs`; Modify `StudentsController.cs` | Endpoint | NFR-002 |
| Create | `backend/tests/Coaching.Acceptance/Support/TrackingSeeder.cs`, `Steps/DashboardSteps.cs`, `Steps/PhaseProgressSteps.cs`, `Support/DashboardApi.cs` | Seed tracking vào DB + bước Gherkin | mọi BR |
| Create | `frontend/projects/admin/src/app/dashboard/*`; Modify `app.routes.ts`; Delete `students/student-list.component.*` | Màn dashboard | `@ADR-f08-dashboard-tien-do-006` |
| Modify | `frontend/projects/admin/src/app/students/student-profile.component.*`, `students.api.ts`, `student.models.ts`; Create `phase-progress.component.ts`, `phase-compare.component.ts`, `student-activities.component.ts` | Tab tiến độ | BR-023…028 |

**Build order thô**: Liquibase + entity + EF → Domain thuần (`PlannedSchedule`, `ProgressMath`, `CoachTaskRules`, `PhaseProgressCalculator`, kèm unit test) → reader/repository + handler + endpoint (integration) → acceptance steps → FE dashboard → FE tab hồ sơ.

---

## 6. Test Strategy

### Acceptance / E2E
Đã chốt trong `features/theo-doi/dashboard/viec-can-xu-ly.feature` và `features/theo-doi/tien-do/tien-do-phase.feature` (`@BR-f08-dashboard-tien-do-*`, `@NFR-f08-dashboard-tien-do-*`). Bước Given dựng dữ liệu tracking qua `TrackingSeeder` (ghi thẳng DB, giống `PhaseStateSeeder`); "hôm nay" dùng FakeClock sẵn có của acceptance host.

### Unit / Integration
- Domain unit: `PlannedSchedule` (phiên bản đổi giữa tuần, dời buổi, ngày quá hạn, phase đã kết thúc); `ProgressMath` (0 là giá trị hợp lệ, "—", %, bên cũ bằng 0); `CoachTaskRules` (mọi nhóm, ranh giới 0/7/8 ngày, thứ tự ưu tiên, tạm dừng, đã kết thúc); `PhaseProgressCalculator` (tuần dở, tuần 5 khi quá hạn, phase liền trước). NFR-f08-dashboard-tien-do-004: dashboard và tiến độ cùng gọi `PlannedSchedule` và `ProgressMath`, có một unit test khẳng định điều này.
- Integration (Testcontainers): `DashboardSnapshotReader` chạy đúng số truy vấn cố định với 50 học viên (đếm lệnh qua EF interceptor, không tăng theo số học viên); học viên gọi `/api/admin/dashboard` và `/progress` → 403; coach khác → 404 hoặc không thấy học viên (multi-coach seed, chuyển từ NFR-002); unique index chặn check-in trùng ngày.
- FE (vitest): dashboard (chip và số đếm, bộ lọc, câu việc theo mã, thao tác, trạng thái rỗng, tìm "xyz" không có ai); tab hồ sơ (tab, chọn phase, "—", "Chưa có hoạt động").

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests`
- `dotnet test backend/tests/Coaching.Application.Tests`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests`
- `dotnet test backend/tests/Coaching.Acceptance --filter "Category!=web&Category!=manual"`
- Chạy từng bộ một (máy ít RAM).
- `cd frontend && npx ng test admin --watch=false && npx tsc -p projects/admin/tsconfig.app.json --noEmit`
- `bash "D:/project/kv-engineering/kv-engineering/hooks/trace-coverage" 2026-12-07-f08-dashboard-tien-do`

### Manual verification
- NFR-f08-dashboard-tien-do-001 (`@manual`): seed 1000 học viên trên compose local, đo `GET /api/admin/dashboard` < 1 giây (p95 của 20 lần gọi).
- So giao diện với prototype ở 390px và ≥ 1280px.
- Trên staging: dashboard hiện đúng các nhóm phase; nhóm thiếu log đầy là chấp nhận được.

---

## 7. Risks & Mitigations

| Risk | Impact | Likelihood | Mitigation |
|------|--------|------------|------------|
| F12/F09 cần cấu trúc bảng khác | Medium | Medium | Bảng chỉ chứa cột tối thiểu, đặt tên theo nghiệp vụ; F12/F09 thêm cột bằng migration mới |
| Nạp aggregate khi có phiên bản mới trong 2 ngày làm chậm | Low | Low | Chỉ những phase có phiên bản hiệu lực trong cửa sổ; integration test đếm truy vấn |
| Lệch giờ Việt Nam ở mốc nửa đêm | Medium | Low | Mọi "hôm nay" lấy từ `IClock.Today`; scenario NFR-003 kiểm 00:30 |
| Hồ sơ thêm tab làm vỡ bố cục vừa thiết kế lại | Low | Medium | Tab Tổng quan giữ nguyên bố cục, chỉ thêm khối; so 390/1280 |

---

## 8. Cross-Cutting Concerns

### Security
- Endpoint mới đặt dưới `/api/admin` (policy `AdminOnly`). Mọi truy vấn lọc theo `CoachId` của coach đang đăng nhập (NFR-f08-dashboard-tien-do-002). Không trả ghi chú nội bộ.

### Performance
- Dashboard: số truy vấn cố định, có index trên `(StudentId, Date)`, `(PhaseId, Date)`, `(StudentId, Status)`. Mục tiêu < 1 giây với 1000 học viên.
- Tiến độ: một học viên, hai phase.

### Monitoring & Observability
- Log `Information` thời gian tạo dashboard và số học viên (`DashboardSnapshotReader`), để so với NFR-001 trên staging.

### Backward Compatibility
- `GET /api/admin/students` giữ nguyên; trang `/dashboard` đổi component. Không có client ngoài.

### Migration & Rollout
- Liquibase v0.11.0 chạy tay trên `coaching-sql` (staging đặt `STAGING_DB_MIGRATE=false`) trước khi deploy, giống v0.10.0.

---

## 9. Open Questions

- [x] Dữ liệu học viên: tạo bảng tối thiểu — PO 07/12.
- [x] Cách hiểu NFR-001 — PO 07/12 (spec đã sửa câu chữ).
- [x] Bố cục hồ sơ: tab theo prototype — PO 07/12.
