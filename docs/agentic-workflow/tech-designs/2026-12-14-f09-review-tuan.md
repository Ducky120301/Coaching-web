---
doc-id: 2026-12-14-f09-review-tuan
status: ready
---

# Technical Design: F09 — Review tuần (học viên nộp, coach xử lý)

## Meta

| Field | Value |
|-------|-------|
| Author | Claude (cho PO Hoangduc1203BK) |
| Date | 2026-12-14 |
| Spec | `docs/agentic-workflow/specs/2026-12-14-f09-review-tuan.md` |
| BDD | `features/hoc-vien/review/nop-review-tuan.feature` (BR 001–027, 038, NFR 001, 002, 006), `features/theo-doi/review/xu-ly-review-tuan.feature` (BR 028–037, 039–060, NFR 003, 004); tag cả file `@ignore @chua-lam-f09` |
| Design | Prototype `docs/duobexiuuu-coaching-design.html`, page key `HvReview`, `Admin-Review`, `HvTienDo` — bản trích `.kv/sdd/f09-prototype-HvReview.txt` (dòng 317–369), `.kv/sdd/f09-prototype-Admin-Review.txt` (dòng 579–649), `.kv/sdd/f09-prototype-HvTienDo.txt` (dòng 462–511) |
| JIRA | — |

---

## 1. Tổng quan

### Vấn đề
`WeeklyReview` (F08, v0.11.0) chỉ có trạng thái hiện tại và thời điểm nộp gần nhất; chưa có nội dung, các bản nộp, bản chụp số liệu, hạn, phản hồi, chưa có API ghi nào. Số liệu tuần phải chụp đúng lúc nộp (BR-f09-review-tuan-035) nhưng tiến độ F08 tính lại mỗi lần đọc. Tuần phase bị lùi theo ngày tạm dừng (F10) nên hạn không gắn thứ trong tuần.

### Goals
- API học viên: danh sách review + phản hồi, xem một review (số liệu sống hoặc bản chụp), lưu nháp, nộp/nộp lại.
- API coach: danh sách review của học viên, xem một bản (kèm gợi ý bổ sung), đánh dấu đã xem, phản hồi, yêu cầu bổ sung, đánh dấu link, đặt/bỏ hạn riêng.
- Bản chụp tính bằng chính máy tính tiến độ F08 để số khớp màn tiến độ.
- 3 màn: AD06 (`Admin-Review`), HV05 (`HvReview`), phần "Review các tuần" + "Phản hồi của coach" của HV07 (`HvTienDo`); thêm hạn riêng ở hồ sơ học viên; dashboard F08 dẫn thẳng vào review.

### Non-Goals
- Thẻ phase, biểu đồ, "Thay đổi giáo án" của HV07; email/thông báo; upload file; sửa phản hồi đã gửi.

---

## 2. Bối cảnh & Kiến trúc tổng quan

### Hiện trạng
- `backend/src/Coaching.Domain/Tracking/WeeklyReview.cs`: `Submit/MarkViewed/Respond/RequestMoreInfo/Resubmit`, `Resubmit` chỉ từ `NeedsMoreInfo`; bảng `WeeklyReviews` (`database/changelog/v0.11.0/scripts/0001-tracking.sql:61`), index `IX_WeeklyReviews_StudentId_Status`, không unique theo tuần.
- F08 đọc review ở `DashboardSnapshotReader.cs:93` (chỉ `WeekNumber`, mất `PhaseId`), `CoachTaskRules.cs:32` (`Distinct` tuần), `ListStudentActivities.cs:35` (một hoạt động nộp + một hoạt động coach mỗi review).
- Tiến độ: `PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today)` → `WeekProgress` (buổi, trung bình + số ngày, volume theo bài, chỉ tiêu theo `ContentOn(ngày cuối được tính)`); `PhaseProgressLoader` nạp dữ liệu; `PlannedSchedule.DailyMetricsOn(day)`.
- Lịch: `PhaseTimeline.WeekRange(n)` (mốc tuần lùi theo tạm dừng), `Phase.TimelineOn(today)`, `Phase.EndedOn`; F11 `StudentSchedule.SessionsOn(day)` (buổi dời, nội dung theo ngày gốc), `StudentPlanReader` (học viên theo token, phase thấy được).
- F12 (chưa code, spec/plan ready): `SessionLog` có `ExerciseLog` + `Progress`, `ISessionLogRepository`, `ICheckInRepository`, Liquibase v0.13.0.
- F10: `GET /api/client/me/phase-conclusions` (kết luận phase cho học viên).
- Admin FE: `shell/admin-shell.component.ts` khối "Đang xem học viên" (Hồ sơ, Giáo án), `dashboard/dashboard.models.ts` `rowAction` "Mở review" → `/hoc-vien/:id`. Client FE: shell F11 4 mục.

### Kiến trúc tổng quan (high-level / system context)
Một backend, hai nhóm route; dữ liệu dùng chung với F08 (dashboard, hoạt động) và F12 (nhật ký, check-in là nguồn số liệu).

```mermaid
flowchart LR
  HV[Web học viên<br/>/tien-do, /review/:phaseId/:tuan] -->|/api/client/me/reviews| API
  AD[Web coach<br/>/hoc-vien/:id/review/...] -->|/api/admin/students/:id/reviews| API
  API --> APP[Application/Reviews<br/>ReviewWriter, queries]
  APP --> DOM[Domain/Tracking<br/>WeeklyReview, ReviewWeeks, WeekReportCalculator, MoreInfoSuggestions]
  DOM --> F08[PhaseProgressCalculator F08]
  APP --> DB[(WeeklyReviews, WeeklyReviewSubmissions,<br/>WeeklyReviewResponses, WeeklyReviewDrafts,<br/>SessionLogs, CheckIns, Phases, Students)]
  DASH[Dashboard / Hoạt động F08] --> DB
```

---

## 3. Giải pháp đề xuất

### Quyết định kiến trúc

- `ADR-f09-review-tuan-001`
  - **Quyết định**: Mở rộng aggregate `WeeklyReview` với entity con `ReviewSubmission` (bản: `Number`, `SubmittedAt`, `Stress`, `Note`, `PhotoUrl` + `PhotoMark`, `Videos` [exerciseId, tên, url, mark], `Snapshot`) và `ReviewResponse` (hành động coach: `Kind` Responded | MoreInfo, `SubmissionNumber`, `At`, `ByUserId`, `WeekComment`, `ExerciseComments`, `InternalNote`, `Items`). Gốc thêm `DeadlineAt`, `IsLate`, `LatestNumber`; giữ cột `SubmittedAt` (= bản mới nhất) và `RespondedAt` (= hành động coach gần nhất) để F08 đọc như cũ. Enum trạng thái giữ nguyên (không có Draft). Unique `(StudentId, PhaseId, WeekNumber)`.
  - **Lý do**: Mọi bất biến (bản bất biến, chuyển trạng thái, Trễ theo bản 1, đánh dấu chỉ bản mới nhất) nằm trong một aggregate; F08 không phải đổi truy vấn dashboard.
  - **Trade-off chấp nhận**: Nạp review kéo theo mọi bản (≤ vài bản/tuần, chấp nhận).

- `ADR-f09-review-tuan-002`
  - **Quyết định**: Nháp là aggregate riêng `ReviewDraft` (bảng `WeeklyReviewDrafts`, unique `(StudentId, PhaseId, WeekNumber)`), lưu `Stress?`, `Note`, `PhotoUrl`, `Videos`, `UpdatedAt`; xoá trong cùng transaction khi nộp bản mới.
  - **Lý do**: Nháp không phải bản nộp và không được lọt vào truy vấn F08 (`SubmittedAt`, "Review chờ xem", hoạt động) — BR-f09-review-tuan-019, BR-f09-review-tuan-059.
  - **Trade-off chấp nhận**: Thêm một bảng và một repository.

- `ADR-f09-review-tuan-003`
  - **Quyết định**: Domain service `ReviewWeeks` (`Domain/Tracking/ReviewWeeks.cs`): `Of(Phase phase, DateOnly today)` → các `ReviewWeek(Number, Start, LastDay, PausedDays)` của tuần 1…`Weeks` với phase Running/Paused/Ended, tính trên `phase.TimelineOn(today.AddDays(1))` (khoảng dừng đang mở được tính cả hôm nay là ngày dừng, khớp `StudentSchedule.IsPausedOn`) → `LastDay = min(WeekRange(n).End, EndedOn)`, bỏ tuần có `Start > EndedOn`. Value object `ReviewDeadline(OffsetDays 0–6, TimeOnly HourMinute)` trên `Student`; `ReviewDeadline.DeadlineFor(lastDay)` → `DateTimeOffset` giờ VN `lastDay + offset` lúc `HH:mm:59` (mặc định 0 ngày, 23:59). `ReviewPolicy.CheckWrite(coachingStatus, week, today)` (coaching Đã kết thúc → `review.coaching_ended`; `today < LastDay` → `review.week_not_ended`). Trễ: `ReviewDeadline.IsLate(at, deadlineAt)` cắt `at` (giờ VN) về giây rồi so `> deadlineAt` — nộp 23:59:59.999 vẫn đúng hạn.
  - **Lý do**: Dùng lại `PhaseTimeline` (nguồn duy nhất của lịch phase, F10) nên tuần có tạm dừng đang mở tự chưa tới ngày cuối; các BR tuần/hạn test được thuần Domain.
  - **Trade-off chấp nhận**: Ngày cuối của tuần có khoảng dừng đang mở dịch theo từng ngày cho tới khi tiếp tục (đúng nghiệp vụ, không cần lưu).

- `ADR-f09-review-tuan-004`
  - **Quyết định**: `WeekReportCalculator.Calculate(phase, moves, logs, checkIns, ReviewWeek week, int? previousStress)` (`Domain/Tracking`) gọi `PhaseProgressCalculator.Calculate(..., today: week.LastDay + 1)` rồi lấy `Weeks[n−1]` và `Weeks[n−2]` (trọn tuần — BR-f09-review-tuan-032; kiểm `Weeks[n−1].From == week.Start` và `Weeks[n−1].From + DaysPassed − 1 == week.LastDay`, sai → `InvalidOperationException` — `WeekProgress.To` không cắt theo ngày kết thúc phase nên không so `To`); mẫu số ngày `dayCount` = số ngày tập của tuần (`week.LastDay − week.Start + 1 −` số ngày dừng trong [Start, LastDay]; = 7 khi tuần trọn, = 3 khi phase kết thúc 03/12 trong tuần 01–07/12), thêm dòng theo ngày (buổi dự kiến từ `StudentSchedule`, nhật ký + `Progress` F12, check-in) và bài (set của nhật ký có ngày muộn nhất trong mỗi tuần + volume). Kết quả `WeekReport` (record bất biến, `SchemaVersion = 1`) lưu JSON trong `WeeklyReviewSubmissions.Snapshot`; tuần chưa nộp dùng cùng hàm để xem trước (BR-f09-review-tuan-038).
  - **Lý do**: Một cách tính cho tiến độ phase và review (NFR-f08-dashboard-tien-do-004); JSON đủ để hiển thị lại không cần dữ liệu gốc (NFR-f09-review-tuan-003).
  - **Trade-off chấp nhận**: Bản chụp không truy vấn SQL được; đổi cấu trúc `WeekReport` sau này phải giữ đọc được `SchemaVersion` cũ.

- `ADR-f09-review-tuan-005`
  - **Quyết định**: Mọi lệnh ghi review (kể cả lưu nháp) chạy trong `IUnitOfWork.ExecuteInTransactionAsync`; `IWeeklyReviewRepository.GetForUpdateAsync(studentId, phaseId, week)` đọc với `UPDLOCK, HOLDLOCK` (khoá cả khoảng khoá khi chưa có dòng). Mọi lệnh mang số bản đã thấy (`basedOn` của học viên — 0 khi nộp lần đầu; `number` của coach); khác `LatestNumber` → 409 `review.stale`. Lưu nháp cũng khoá review của tuần trước khi kiểm trạng thái (chặn nháp lọt vào review vừa Đã phản hồi); hai lần lưu nháp đầu đồng thời vướng `UX_WeeklyReviewDrafts_…` → bắt lỗi unique, `ChangeTracker.Clear()`, chạy lại lệnh một lần (lần hai cập nhật nháp đã có). Unique index review là lưới cuối (bắt `DbUpdateException` unique → `review.stale`).
  - **Lý do**: NFR-f09-review-tuan-004 — hai lần nộp đầu đồng thời chỉ một thành công; coach không phản hồi lên bản đã cũ.
  - **Trade-off chấp nhận**: Học viên bấm nộp hai lần liên tiếp nhận 409 ở lần hai và phải tải lại.

- `ADR-f09-review-tuan-006`
  - **Quyết định**: "Đã xem" là lệnh riêng `POST …/reviews/{phaseId}/{week}/viewed {number}` do AD06 gọi khi mở bản mới nhất; GET không đổi trạng thái. `WeeklyReview.MarkViewed(number)` chỉ đổi khi `number == LatestNumber` và đang Submitted (idempotent ở mọi trạng thái khác).
  - **Lý do**: Query không có side-effect (CQRS nhẹ của repo); lệnh tường minh test được BR-f09-review-tuan-039.
  - **Trade-off chấp nhận**: Thêm một request khi mở màn.

- `ADR-f09-review-tuan-007`
  - **Quyết định**: Gợi ý bổ sung là domain service `MoreInfoSuggestions.For(StudentSchedule schedule, PlannedSchedule planned, ReviewWeek week, logs, checkIns, ReviewSubmission latest, DateOnly today)` tính khi coach GET review (trường `suggestions` của DTO), theo thứ tự: check-in thiếu (ngày ≤ hôm nay, không dừng, `planned.DailyMetricsOn(d) != None`), buổi chưa có nhật ký, buổi Lưu dở còn bài chưa có set (`Progress`), link Chưa cấp quyền của bản mới nhất. Câu chữ ghép ở Domain (`"Thêm check-in thứ Sáu 20/11"`, `"Ghi nhật ký buổi Pull 2 thứ Bảy 21/11"`, `"Ghi nốt 2 bài Push 2"`, `"Cấp quyền xem ảnh bốn góc"`, `"Cấp quyền xem video form {bài}"`).
  - **Lý do**: BR-f09-review-tuan-048…051 tính trên dữ liệu hiện tại; mục gửi đi là chuỗi coach chọn/gõ nên lưu nguyên văn, không cần mã.
  - **Trade-off chấp nhận**: Mỗi lần mở AD06 đọc thêm nhật ký + check-in của tuần (đã đọc cho bản chụp xem trước nên không thêm truy vấn đáng kể).

- `ADR-f09-review-tuan-008`
  - **Quyết định**: DTO học viên riêng (`Application/Reviews/MyReviewDtos.cs`) không có `InternalNote`, `Mark`, `NextPhaseNote`; DTO coach `AdminReviewDtos.cs`. Ghi chú do chính học viên viết (`MyReviewFormDto.Note`) thêm vào danh sách miễn quét "Note" của `backend/tests/Coaching.Api.IntegrationTests/Architecture/ClientDtoTests.cs` như F11 ADR-007, F12 ADR-008 (test chỉ quét tên property chứa "Note"; `WeekComment`/`Comment` không cần miễn).
  - **Lý do**: NFR-f09-review-tuan-002, CLAUDE.md "Ghi chú nội bộ … không bao giờ có trong DTO của `/api/client`".
  - **Trade-off chấp nhận**: Hai bộ DTO gần giống nhau.

- `ADR-f09-review-tuan-009`
  - **Quyết định**: Link Drive là value object `DriveLink.Parse(string)` (`Domain/Tracking`): `Uri.TryCreate(Absolute)`, scheme `http|https`, `Host` so khớp đúng (không phân biệt hoa thường) `drive.google.com` hoặc `docs.google.com`, độ dài ≤ 2048; lỗi `review.link_invalid` / `review.link_too_long`.
  - **Lý do**: So host chính xác chặn `drive.google.com.evil.com`, `?u=drive.google.com` (BR-f09-review-tuan-012).
  - **Trade-off chấp nhận**: Link rút gọn `goo.gl` bị từ chối.

- `ADR-f09-review-tuan-010`
  - **Quyết định**: Hạn riêng lưu trên `Students` (`ReviewDeadlineOffsetDays tinyint NULL`, `ReviewDeadlineTime time(0) NULL`, cùng NULL hoặc cùng có); `Student.SetReviewDeadline(ReviewDeadline?)`; `PUT /api/admin/students/{id}/review-deadline` (`{offsetDays, time, version}` — `version` là rowversion hồ sơ như mọi lệnh sửa hồ sơ F02), `DELETE ?version=` để bỏ; cả hai trả `StudentDetailDto`; audit `student.review_deadline`. Hạn của review = `DeadlineFor` của hạn riêng có hiệu lực lúc nộp bản 1, lưu `WeeklyReviews.DeadlineAt`; review chưa nộp hiển thị hạn tính từ hạn riêng hiện tại.
  - **Lý do**: BR-f09-review-tuan-006, -007, -055, -056; hạn là thuộc tính của học viên (AD03), không của phase.
  - **Trade-off chấp nhận**: Đổi hạn riêng không áp lại cho review đã nộp (đúng spec).

- `ADR-f09-review-tuan-011`
  - **Quyết định**: F08 đổi: `StudentSnapshot.SubmittedReviews: IReadOnlyList<PendingReview(PhaseId, Week, SubmittedAt)>` thay `SubmittedReviewWeeks`; `CoachTask` loại Review giữ `Weeks` (không `Distinct`, sắp theo `SubmittedAt`) và thêm `Review: ReviewRef(PhaseId, Week)` = review nộp sớm nhất; `DashboardTaskDto.review {phaseId, week}`; FE `rowAction` "Mở review" → `/hoc-vien/:id/review/:phaseId/:tuan`. `ListStudentActivities` sinh một hoạt động cho mỗi `ReviewSubmission` (`reviewSubmitted`, kèm `number`) và mỗi `ReviewResponse` (`reviewResponded`/`reviewMoreInfo`); thêm `ITrackingRepository.ListReviewEventsAsync(studentId)` trả projection `ReviewEvent(ReviewId, Week, Kind, Number, At)` (không kéo JSON `Snapshot`). Câu việc giữ cách ghép F08: hai tuần cùng số ở hai phase ra "2 review chờ xem (tuần 2, 2)" — chấp nhận (BR-f09-review-tuan-057 chỉ yêu cầu đếm đúng).
  - **Lý do**: BR-f09-review-tuan-057…059; giữ chữ "Review tuần n chờ xem"/"k review chờ xem (tuần …)" và nhóm việc như F08.
  - **Trade-off chấp nhận**: Đổi chữ ký record F08 → sửa test F08 liên quan trong cùng task.

- `ADR-f09-review-tuan-012`
  - **Quyết định**: Route admin `/hoc-vien/:id/review` (vào review cần xử lý: review Đã nộp nộp sớm nhất, nếu không có thì review mới nhất có bản; không có review nào → trang trống "Học viên chưa nộp review nào.") và `/hoc-vien/:id/review/:phaseId/:tuan` (`?ban=<n>` xem bản cũ); khối "Đang xem học viên" thêm "Review tuần" giữa "Hồ sơ" và "Giáo án" như prototype. Route học viên `/tien-do` và `/review/:phaseId/:tuan`; nav học viên thêm "Tiến độ" (thứ tự prototype: Hôm nay, Lịch tập, Tiến độ, Dinh dưỡng, Thuật ngữ); tab bar hẹp giữ menu người dùng ở cột cuối → `repeat(6, minmax(0, 1fr))` *(suy ra — prototype 5 cột không có menu)*.
  - **Lý do**: ADR-f02-ho-so-hoc-vien-008, ADR-f01-p1-tai-khoan-hoc-vien-010 (route tiếng Việt); `tuan` là số tuần trong phase nên cần `phaseId`.
  - **Trade-off chấp nhận**: URL dài; tab bar lệch prototype một cột.

- `ADR-f09-review-tuan-013`
  - **Quyết định**: Audit bằng `IAuditLog.Record` trong cùng unit of work: `review.responded`, `review.more_info` (entity `WeeklyReview`, details `{"phaseId","week","number"}`), `student.review_deadline` (entity `Student`, details `{"offsetDays","time"}` hoặc `null` khi bỏ).
  - **Lý do**: NFR-f09-review-tuan-005; CLAUDE.md liệt kê "gửi phản hồi" phải audit.
  - **Trade-off chấp nhận**: Không có màn xem audit (kiểm bằng integration test).

### Component Design
- **Domain/Tracking**
  - `WeeklyReview` (M): `static Submit(studentId, phaseId, week, deadlineAt, ReviewContent content, WeekReport snapshot, at)` (tạo bản 1, `IsLate = ReviewDeadline.IsLate(at, deadlineAt)`); `Resubmit(basedOn, content, snapshot, at)` (Submitted/Viewed/NeedsMoreInfo, `LatestNumber+1`, trạng thái Submitted, `IsLate` giữ); `MarkViewed(number)`; `Respond(number, ReviewFeedback, IReadOnlyCollection<Guid> allowedExercises, byUserId, at)` (Submitted/Viewed/NeedsMoreInfo, ≥ 1 nhận xét không trống, ≤ 2000, bài trong `allowedExercises` — handler truyền `WeekExercises.Of(...)` tính từ lịch hiện tại, mỗi bài một nhận xét); `RequestMoreInfo(number, IReadOnlyList<string> items, byUserId, at)` (Submitted/Viewed, 1–10 mục, mỗi mục trim không trống ≤ 200); `MarkLink(number, LinkKey key, LinkMark mark)` (chỉ bản mới nhất; thay cả list `Videos` bằng list mới để EF nhận thay đổi cột JSON); `Submissions`, `Responses`, `Latest`. `Submit` cũ của F08 đổi tên thành `SubmitLegacy` cho seeder/test F08 (không bản chụp).
  - `ReviewSubmission`, `ReviewResponse` (entity), `ReviewContent(int? Stress, string? Note, DriveLink? Photo, IReadOnlyList<ReviewVideo> Videos)` (`ValidateForSubmit(allowedExercises)`: stress 1–10 bắt buộc; `ValidateForDraft`: stress null hoặc 1–10; ghi chú ≤ 2000; video: bài thuộc tuần, không trùng bài), `ReviewVideo(ExerciseId, ExerciseName, DriveLink Url, LinkMark Mark)`, `LinkMark` (`Unchecked`, `Ok`, `NoAccess`), `LinkKey` (`Photo` | `Video(exerciseId)`), `ReviewFeedback(string? WeekComment, IReadOnlyList<ExerciseComment>, string? InternalNote)`.
  - `ReviewDraft` (aggregate): `Save(ReviewContent content, at)`.
  - `ReviewWeeks`, `ReviewWeek`, `ReviewDeadline`, `ReviewPolicy`, `ReviewCodes` (ADR-003); `WeekExercises.Of(StudentSchedule, ReviewWeek)` → bài (ExerciseId, tên) của các buổi dự kiến trong tuần, theo thứ tự xuất hiện.
  - `WeekReport`, `WeekReportCalculator` (ADR-004); `MoreInfoSuggestions` (ADR-007); `DriveLink` (ADR-009).
  - `IWeeklyReviewRepository` (`GetForUpdateAsync`, `GetAsync`, `ListByStudentAsync`, `Add`), `IReviewDraftRepository` (`GetAsync`, `Add`, `Remove`).
  - `Students/Student.cs` (M): `ReviewDeadline? ReviewDeadline`, `SetReviewDeadline`.
- **Application/Reviews** (mới)
  - `ReviewWeekLoader` — nạp phase (của học viên theo token hoặc theo coach), `StudentSchedule`, moves, logs (kèm `ExerciseLogs`), check-ins tuần n−1…n, stress tuần n−1, rồi `WeekReportCalculator`.
  - Client: `Queries/ListMyReviews.cs`, `Queries/GetMyReview.cs`, `Commands/SaveMyReviewDraft.cs`, `Commands/SubmitMyReview.cs`.
  - Admin: `Queries/ListStudentReviews.cs`, `Queries/GetStudentReview.cs`, `Commands/MarkReviewViewed.cs`, `Commands/RespondReview.cs`, `Commands/RequestReviewMoreInfo.cs`, `Commands/MarkReviewLink.cs`, `Commands/SetReviewDeadline.cs`.
  - `MyReviewDtos.cs`, `AdminReviewDtos.cs`, `WeekReportDto.cs`, `ReviewErrors.cs`.
  - Tracking (M): `Queries/ListStudentActivities.cs`, `TrackingDtos.cs`, `DashboardViews.cs` (ADR-011).
- **Infrastructure**: `Persistence/Configurations/{WeeklyReview,ReviewSubmission,ReviewResponse,ReviewDraft}Configuration.cs` (JSON cột `Videos`, `ExerciseComments`, `Items`, `Snapshot` qua `ValueConverter` `System.Text.Json` theo mẫu `PhaseVersionConfiguration` — `ValueComparer` theo tham chiếu, một `JsonSerializerOptions` dùng chung: enum ghi tên, `UnmappedMemberHandling.Skip`), `StudentConfiguration.cs` (M), `Tracking/WeeklyReviewRepository.cs`, `Tracking/ReviewDraftRepository.cs` (C), `Tracking/TrackingRepository.cs`, `Tracking/DashboardSnapshotReader.cs` (M), DI.
- **Api**: `Controllers/Client/MyReviewsController.cs` (C), `Controllers/Admin/StudentReviewsController.cs` (C), `StudentsController.cs` (M: review-deadline).
- **Database**: `database/changelog/v0.14.0/` (C) + include trong `db.changelog-master.xml`.
- **Frontend admin**: `reviews/review.api.ts`, `reviews/review.models.ts`, `reviews/review-format.ts`, `reviews/review-page.component.*`, `reviews/review-entry.component.ts` (redirect), `students/review-deadline-card.component.ts` (C); `app.routes.ts`, `shell/admin-shell.component.ts`, `shell/viewed-student.ts`, `dashboard/dashboard.models.ts`, `students/student-profile.component.html`, `students/student.models.ts` (M).
- **Frontend client**: `reviews/my-review.api.ts`, `reviews/my-review.models.ts`, `reviews/review-page.component.*`, `progress/progress-page.component.*` (C); `app.routes.ts`, `shell/client-shell.component.ts` (M).

### API Contracts
Client trên `ClientControllerBase` (StudentOnly; coach → 403), không nhận `studentId`; phase/tuần của học viên khác hoặc không có review → 404 `review.not_found`.

| Method | Path | Body | Trả về |
|---|---|---|---|
| GET | `/api/client/me/reviews` | — | `MyReviewListDto` |
| GET | `/api/client/me/reviews/{phaseId}/{week}` | — | `MyReviewDto` |
| PUT | `/api/client/me/reviews/{phaseId}/{week}/draft` | `{stress?, note?, photoUrl?, videos: [{exerciseId, url}]}` | `MyReviewDto` |
| POST | `/api/client/me/reviews/{phaseId}/{week}/submissions` | `{basedOn, stress, note?, photoUrl?, videos}` | `MyReviewDto` |

- `MyReviewListDto { weeks: [{ phaseId, phaseName, week, from, to, deadline, status ("NotSubmitted"|"Draft"|"Submitted"|"Viewed"|"NeedsMoreInfo"|"Responded"), late, submittedAt?, respondedAt? }], feedback: [{ phaseId, phaseName, week, respondedAt, weekComment?, exercises: [{ name, comment }] }] }` — tuần có `LastDay ≤ hôm nay` của mọi phase Running/Paused/Ended, mới nhất trước (BR-f09-review-tuan-024, -025).
- `MyReviewDto { phaseId, phaseName, week, weekCount, from, to, deadline, status, late, latestNumber, canEdit, blockedCode?, report?: WeekReportDto (null = bản F08 cũ không có bản chụp), form: { stress?, note?, photoUrl?, videos: [{ exerciseId, name, url }] }, hasDraft, exercises: [{ exerciseId, name }], moreInfo?: { items, at }, feedback?: { weekComment?, exercises: [{ name, comment }], at } }` — `form` = nháp nếu có, không thì bản mới nhất; `report` = bản chụp của bản mới nhất, chưa nộp → xem trước.
- `WeekReportDto { schemaVersion, sessions: { completed, planned, notCompleted: [{ name, status }] }, metrics: [{ metric, average?, days, dayCount, target?, previous?, change? }], stress?, previousStress?, days: [{ date, session?: { name, status, logged, total }, weightKg?, steps?, sleepHours?, trainingAdherence?, dietAdherence? }], exercises: [{ exerciseId, name, previousSets?, sets?, previousVolume?, volume?, changePercent? }] }` (dùng chung hai phía).

Admin trên `AdminControllerBase` (AdminOnly), học viên phải thuộc coach hiện tại (khác → 404 `student.not_found`).

| Method | Path | Body | Trả về |
|---|---|---|---|
| GET | `/api/admin/students/{id}/reviews` | — | `[AdminReviewWeekDto]` |
| GET | `/api/admin/students/{id}/reviews/{phaseId}/{week}?number=` | — | `AdminReviewDto` |
| POST | `…/{phaseId}/{week}/viewed` | `{number}` | `AdminReviewDto` |
| POST | `…/{phaseId}/{week}/response` | `{number, weekComment?, exercises: [{exerciseId, comment}], internalNote?}` | `AdminReviewDto` |
| POST | `…/{phaseId}/{week}/more-info` | `{number, items: [string]}` | `AdminReviewDto` |
| PUT | `…/{phaseId}/{week}/links` | `{number, key: "photo"\|"<exerciseId>", mark: "Ok"\|"NoAccess"}` | `AdminReviewDto` |
| PUT | `/api/admin/students/{id}/review-deadline` | `{offsetDays, time: "HH:mm", version}` | `StudentDetailDto` (thêm `reviewDeadline?: {offsetDays, time}`) |
| DELETE | `/api/admin/students/{id}/review-deadline?version=` | — | `StudentDetailDto` |

- `AdminReviewWeekDto { phaseId, phaseName, week, weekCount, from, to, status ("NotSubmitted"|…), late, latestNumber, submittedAt? }`.
- `AdminReviewDto { student: { id, fullName }, phaseId, phaseName, week, weekCount, from, to, deadline, late, status, latestNumber, number, submittedAt, versions: [{ number, submittedAt }], stress?, note?, links: [{ key, label, url, mark ("Unchecked"|"Ok"|"NoAccess") }], report?: WeekReportDto, exercises: [{ exerciseId, name }], response?: { weekComment?, exercises: [{ exerciseId, name, comment }], internalNote?, at, by }, moreInfo?: { items, at, by }, suggestions: [string] }` — tuần chưa nộp → 404 `review.not_submitted` (AD06 hiện "Học viên chưa nộp review tuần này."). `suggestions` chỉ khi `number == latestNumber`.
- `deadline` = `WeeklyReviews.DeadlineAt`; NULL (review F08 cũ) hoặc chưa nộp → `DeadlineFor` theo hạn riêng hiện tại.
- Lỗi (`ReviewErrors`): 404 `review.not_found`, 404 `review.not_submitted`, 409 `review.week_not_ended` ("Tuần này chưa tới ngày cuối."), 409 `review.coaching_ended` ("Bạn đã kết thúc coaching, không nộp thêm được."), 409 `review.already_responded` ("Review đã được phản hồi."), 409 `review.not_pending` ("Review không còn chờ xử lý."), 409 `review.stale` ("Review đã có bản mới, hãy tải lại."), 400 `review.stress_required`, 400 `review.stress_invalid`, 400 `review.note_too_long`, 400 `review.link_invalid` ("Chỉ nhận link Google Drive."), 400 `review.link_too_long`, 400 `review.exercise_not_in_week`, 400 `review.duplicate_exercise`, 400 `review.feedback_empty` ("Cần ít nhất một nhận xét."), 400 `review.comment_too_long`, 400 `review.items_empty`, 400 `review.items_too_many`, 400 `review.item_invalid`, 400 `review.deadline_invalid`.

### Data Model / Database Changes
Changeset `database/changelog/v0.14.0/0001-weekly-review.xml` + `scripts/0001-weekly-review.sql` + `rollback/0001-weekly-review.rollback.sql`, `changelog.xml` tag `v0.14.0`; master include `v0.14.0/changelog.xml` (sau v0.13.0 của F12). Không `dotnet ef migrations`.

```sql
ALTER TABLE [WeeklyReviews] ADD [DeadlineAt] datetimeoffset NULL, [IsLate] bit NOT NULL CONSTRAINT [DF_WeeklyReviews_IsLate] DEFAULT 0,
  [LatestNumber] int NOT NULL CONSTRAINT [DF_WeeklyReviews_LatestNumber] DEFAULT 1;
CREATE UNIQUE INDEX [UX_WeeklyReviews_StudentId_PhaseId_WeekNumber] ON [WeeklyReviews]([StudentId],[PhaseId],[WeekNumber]);
CREATE TABLE [WeeklyReviewSubmissions] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewSubmissions] PRIMARY KEY,
  [WeeklyReviewId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewSubmissions_WeeklyReviews] REFERENCES [WeeklyReviews]([Id]) ON DELETE CASCADE,
  [Number] int NOT NULL, [SubmittedAt] datetimeoffset NOT NULL,
  [Stress] tinyint NULL CONSTRAINT [CK_WeeklyReviewSubmissions_Stress] CHECK ([Stress] IS NULL OR [Stress] BETWEEN 1 AND 10),
  [Note] nvarchar(2000) NULL, [PhotoUrl] nvarchar(2048) NULL, [PhotoMark] nvarchar(10) NOT NULL CONSTRAINT [DF_WeeklyReviewSubmissions_PhotoMark] DEFAULT 'Unchecked',
  [Videos] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewSubmissions_Videos] DEFAULT '[]', [Snapshot] nvarchar(max) NULL);
CREATE UNIQUE INDEX [UX_WeeklyReviewSubmissions_ReviewId_Number] ON [WeeklyReviewSubmissions]([WeeklyReviewId],[Number]);
CREATE TABLE [WeeklyReviewResponses] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewResponses] PRIMARY KEY,
  [WeeklyReviewId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewResponses_WeeklyReviews] REFERENCES [WeeklyReviews]([Id]) ON DELETE CASCADE,
  [Kind] nvarchar(10) NOT NULL CONSTRAINT [CK_WeeklyReviewResponses_Kind] CHECK ([Kind] IN ('Responded','MoreInfo')),
  [SubmissionNumber] int NOT NULL, [At] datetimeoffset NOT NULL, [ByUserId] uniqueidentifier NOT NULL,
  [WeekComment] nvarchar(2000) NULL, [ExerciseComments] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewResponses_ExerciseComments] DEFAULT '[]',
  [InternalNote] nvarchar(2000) NULL, [Items] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewResponses_Items] DEFAULT '[]');
CREATE INDEX [IX_WeeklyReviewResponses_ReviewId] ON [WeeklyReviewResponses]([WeeklyReviewId]);
CREATE TABLE [WeeklyReviewDrafts] (
  [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_WeeklyReviewDrafts] PRIMARY KEY,
  [StudentId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewDrafts_Students] REFERENCES [Students]([Id]),
  [PhaseId] uniqueidentifier NOT NULL CONSTRAINT [FK_WeeklyReviewDrafts_Phases] REFERENCES [Phases]([Id]),
  [WeekNumber] int NOT NULL, [Stress] tinyint NULL CONSTRAINT [CK_WeeklyReviewDrafts_Stress] CHECK ([Stress] IS NULL OR [Stress] BETWEEN 1 AND 10),
  [Note] nvarchar(2000) NULL, [PhotoUrl] nvarchar(2048) NULL, [Videos] nvarchar(max) NOT NULL CONSTRAINT [DF_WeeklyReviewDrafts_Videos] DEFAULT '[]',
  [UpdatedAt] datetimeoffset NOT NULL);
CREATE UNIQUE INDEX [UX_WeeklyReviewDrafts_StudentId_PhaseId_WeekNumber] ON [WeeklyReviewDrafts]([StudentId],[PhaseId],[WeekNumber]);
ALTER TABLE [Students] ADD [ReviewDeadlineOffsetDays] tinyint NULL, [ReviewDeadlineTime] time(0) NULL,
  CONSTRAINT [CK_Students_ReviewDeadline] CHECK (([ReviewDeadlineOffsetDays] IS NULL AND [ReviewDeadlineTime] IS NULL)
    OR ([ReviewDeadlineOffsetDays] BETWEEN 0 AND 6 AND [ReviewDeadlineTime] IS NOT NULL));
-- review F08 cũ (chỉ dữ liệu test): một bản 1 không có bản chụp, không stress; hành động coach cũ thành một phản hồi rỗng
INSERT INTO [WeeklyReviewSubmissions]([Id],[WeeklyReviewId],[Number],[SubmittedAt])
  SELECT NEWID(), [Id], 1, [SubmittedAt] FROM [WeeklyReviews]
  WHERE NOT EXISTS (SELECT 1 FROM [WeeklyReviewSubmissions] x WHERE x.[WeeklyReviewId] = [WeeklyReviews].[Id]);
INSERT INTO [WeeklyReviewResponses]([Id],[WeeklyReviewId],[Kind],[SubmissionNumber],[At],[ByUserId])
  SELECT NEWID(), r.[Id], CASE r.[Status] WHEN 'Responded' THEN 'Responded' ELSE 'MoreInfo' END, 1, r.[RespondedAt], c.[UserId]
  FROM [WeeklyReviews] r JOIN [Students] s ON s.[Id] = r.[StudentId] JOIN [Coaches] c ON c.[Id] = s.[CoachId]
  WHERE r.[RespondedAt] IS NOT NULL AND r.[Status] IN ('Responded','NeedsMoreInfo')
    AND NOT EXISTS (SELECT 1 FROM [WeeklyReviewResponses] x WHERE x.[WeeklyReviewId] = r.[Id]);
```
Changeset có precondition `sqlCheck` "không có hai `WeeklyReviews` trùng (StudentId, PhaseId, WeekNumber)" (`onFail="HALT"`), vì unique index sẽ fail trên dữ liệu trùng. Bản cũ không có bản chụp → AD06/HV05 hiện "Bản nộp cũ không có số liệu chụp." *(suy ra)*.

### Data Flow
Nộp review (học viên):
```mermaid
sequenceDiagram
  participant W as Web học viên
  participant C as MyReviewsController
  participant H as SubmitMyReviewHandler
  participant D as Domain (ReviewPolicy, WeekReportCalculator, WeeklyReview)
  participant DB as SQL Server
  W->>C: POST /me/reviews/{phaseId}/{week}/submissions {basedOn, stress, ...}
  C->>H: HandleAsync
  H->>DB: Student theo token, phase (StudentPlanReader), moves, logs, check-ins tuần n−1..n, stress tuần n−1
  H->>D: ReviewWeeks.Of → ReviewPolicy.CheckWrite → WeekReportCalculator (trọn tuần)
  H->>DB: BEGIN TRAN; WeeklyReviews (StudentId, PhaseId, Week) WITH (UPDLOCK, HOLDLOCK)
  alt chưa có (basedOn = 0)
    H->>D: WeeklyReview.Submit(deadline từ hạn riêng hiện tại, content, snapshot) → IsLate
  else đã có (basedOn = LatestNumber)
    H->>D: Resubmit(basedOn, content, snapshot)
  end
  H->>DB: xoá WeeklyReviewDrafts của tuần; SaveChanges; COMMIT
  H-->>W: 200 MyReviewDto
```
Coach mở AD06: `GET …/{phaseId}/{week}` (bản chụp + gợi ý tính sống) → nếu `status == Submitted && number == latestNumber` web gọi `POST …/viewed`.

### Thiết kế giao diện (UI)
- **Design link**: prototype `docs/duobexiuuu-coaching-design.html` (không Figma); bản trích `.kv/sdd/f09-prototype-HvReview.txt`, `.kv/sdd/f09-prototype-Admin-Review.txt`, `.kv/sdd/f09-prototype-HvTienDo.txt` (`.kv/` không commit — thiếu thì trích lại theo dòng ở Meta). Phần không có trong prototype ghi *(suy ra)*.
- **Platform**: Angular admin (desktop-first, rail tối) và client (mobile-first, breakpoint 880px). Token `var(--…)`, Barlow Condensed cho số/tiêu đề, không giá trị mặc định thư viện UI.
- **Màn hình**
  - `Admin-Review` → `/hoc-vien/:id/review/:phaseId/:tuan`: main `flex: 999 1 640px; padding: 28px clamp(16px, 3vw, 40px) 48px; flex-wrap; gap: 28px`; cột trái `flex: 999 1 560px; gap: 24px`: breadcrumb "Hàng chờ review / {tên}" (14px `--muted`, link về `/dashboard?nhom=review`); h1 tên học viên (Barlow 800 46px, line-height 1.05) + dòng "Phase {n}: {tên}, tuần {k}/{tổng} ({dd/MM–dd/MM}). Nộp lúc {HH:mm} {hôm nay|dd/MM}." (15px `--ink2`), *(suy ra)* kèm " Trễ." khi `late`; nhóm "Chọn tuần" (nút 40px radius 999px; tuần đang xem nền `--ink` chữ `--bg` `aria-pressed="true"`; tuần chưa nộp viền dashed `--field` chữ `--faint` `disabled`); *(suy ra)* khi `versions.length > 1` thêm nhóm "Bản 1 / Bản 2" cùng kiểu (`?ban=`), bản cũ có dòng "Đang xem bản {n}, bản mới nhất là bản {m}."; dải trạng thái `ol` 4 cột: Nháp, Đã nộp, Đã xem, Đã phản hồi — *(suy ra)* khi Cần bổ sung bước 4 đổi nhãn "Cần bổ sung" (vì spec OQ-01); "Chỉ tiêu và thực tế" bảng (Chỉ số / Chỉ tiêu phase / Tuần n (màu primary) / Tuần n−1; dòng Buổi tập, Bước trung bình, Cân nặng trung bình, Ngủ trung bình, Tuân thủ tập, Tuân thủ ăn, Stress; chấm 8px `--ok`/`--warn` — *(suy ra)* xanh khi đạt chỉ tiêu tối thiểu (buổi, bước, ngủ), cam khi chưa, không chấm cho cân, tuân thủ, stress theo BR-f08-dashboard-tien-do-024; tuần 1 bỏ cột tuần trước); "Check-in và buổi tập theo ngày" (Ngày "T3 17/11" / Buổi (Hoàn thành `--ok`, Lưu dở "Push 2, 3/5 bài" `--warn`, Nghỉ/Chưa ghi `--faint`) / Cân (kg) / Bước / Ngủ (giờ) / Tập / Ăn; ô trống "chưa nhập"); "Tiến triển bài chính" (Bài / Tuần n−1 "24 kg × 10, 9, 8" / Tuần n / Volume "648 → 650 kg" + "+0,3%" `--ok` — *(suy ra)* âm thì `--warn`); "Học viên ghi chú" blockquote + "Stress tuần: 4/10"; "Ảnh và video" (link mở tab mới, nhãn "Mở được" `--ok` / "Chưa cấp quyền" `--warn` / *(suy ra)* "Chưa kiểm tra" `--faint`; *(suy ra)* bên cạnh mỗi link hai nút nhỏ 36px "Mở được", "Chưa cấp quyền" để đánh dấu, chỉ ở bản mới nhất). Cột phải "Phản hồi" (`flex: 1 1 340px; max-width: 460px; padding: 22px; radius 12px`, h2 Barlow 800 31px): tablist "Theo tuần"/"Theo bài" (nền `--bg`, tab 40px); Theo tuần: "Nhận xét tuần {n}" textarea 7 dòng; Theo bài: select "Bài" (46px) + "Nhận xét cho bài" textarea 5 dòng — *(suy ra)* mỗi bài giữ nhận xét riêng, có danh sách "Đã nhận xét: {bài}…" dưới select; checkbox "Cập nhật giáo án từ tuần {n+1}. Mở Soạn giáo án sau khi gửi, thay đổi có ngày hiệu lực {ngày đầu tuần n+1}." (mặc định bỏ chọn *(suy ra)*; chọn → sau khi gửi điều hướng `/hoc-vien/:id/giao-an/:phaseId`); "Ghi chú nội bộ" textarea placeholder "Chỉ coach thấy"; "Yêu cầu bổ sung" (46px, `aria-expanded`) mở fieldset "Cần học viên bổ sung": mỗi gợi ý là checkbox, chọn sẵn tối đa 10 gợi ý đầu (giới hạn BR-f09-review-tuan-045 — PO chốt 2026-12-14), còn lại bỏ chọn, *(suy ra)* ô "Thêm mục khác" + nút "Thêm", nút "Gửi yêu cầu bổ sung" (44px viền primary); thông báo `role="status"` nền `--okBg`: "Đã gửi phản hồi. Học viên xem được trên trang Tiến độ." / "Đã gửi yêu cầu bổ sung. Review chuyển sang Cần bổ sung và chờ học viên nộp lại bản mới." (sửa câu prototype theo spec OQ-01); "Gửi phản hồi" 52px Barlow 700 22px. Review Đã phản hồi: cột phải hiện nhận xét đã gửi (chỉ đọc) và ẩn hai nút *(suy ra)*; lỗi 409 `review.stale` → dòng `--alert` "Review đã có bản mới, hãy tải lại." + nút "Tải lại".
  - Rail admin: khối "Đang xem học viên" thêm "Review tuần" (link `/hoc-vien/:id/review`, `aria-current` khi URL `/hoc-vien/:id/review/**`). `/hoc-vien/:id/review` không có review → main chỉ có h1 tên học viên và câu "Học viên chưa nộp review nào." *(suy ra)*.
  - `AdHoSo` (thêm *(suy ra)* — prototype không có): thẻ "Hạn review tuần" trong cột phụ hồ sơ: "Mặc định: 23:59 ngày cuối mỗi tuần phase." hoặc "Riêng: {N} ngày sau ngày cuối tuần, {HH:mm}."; nút "Đổi hạn" mở form inline: select "Số ngày sau ngày cuối tuần" (0–6), input `type="time"` "Giờ", "Lưu" (44px primary), "Dùng hạn mặc định" (link). Style như các thẻ hồ sơ F02/F08 (card `--surface` viền `--line` radius 12px padding 16px 18px).
  - `HvReview` → `/review/:phaseId/:tuan`: h1 "Review tuần {n}" (54px rộng / 38px hẹp); dòng "{dd/MM–dd/MM}, hạn {HH:mm} {hôm nay|dd/MM}"; chip trạng thái 13px 600 (Nháp/Chưa nộp `--soft`/`--navInk`; Đã nộp, Coach đã xem, Đã phản hồi `--okBg`/`--okInk`; *(suy ra)* Cần bổ sung `--warnBg`/`--warn`; *(suy ra)* chip phụ "Trễ" `--warnBg`). Lưới `S.cols`: cột trái "Số liệu tuần — Tự tổng hợp từ nhật ký và check-in" (`dl` `S.cols3`: Buổi hoàn thành "4/5" + "Push 2 lưu dở"; Cân nặng TB "72,4 kg" + "−0,3 kg so với tuần 1, 7/7 ngày"; Bước TB "10.840" + "Chỉ tiêu 10–12k, 6/7 ngày"; Ngủ TB; Tuân thủ tập "8,6/10"; Tuân thủ ăn), "Tiến triển bài tập" (tên bài + "650 kg, +0,3%" `--ok` — thay "24 → 26 kg" theo spec Out of Scope). Cột phải (`formCol`, rộng là card 24px): *(suy ra)* khối Cần bổ sung đầu cột (nền `--warnBg`, "Coach cần bạn bổ sung:" + danh sách mục); *(suy ra)* khối Phản hồi của coach khi Đã phản hồi (nền `--soft`, nhận xét tuần + theo bài, ngày); "Mức stress tuần này" radiogroup 10 ô 44px radius 999px, "1 rất thoải mái" / "10 rất căng thẳng"; "Ghi chú cho coach" textarea 4 dòng radius 14px; "Ảnh và video": "Link thư mục Drive ảnh bốn góc" input 48px radius 14px + câu hướng dẫn; mỗi video là thẻ `--soft` "Video form: {bài}" + link, *(suy ra)* nút "Xoá"; "Thêm video theo bài" (46px dashed) mở *(suy ra)* select bài của tuần (bỏ bài đã có video) + input link + "Thêm"; hành động `S.actions` (sticky đáy khi hẹp): thông báo `role="status"` "Đã nộp review tuần {n}. Coach sẽ phản hồi trên trang Tiến độ."; nút chính 50px Barlow 700 20px "Nộp review tuần {n}" / "Nộp lại bản mới" (khi đã có bản); "Lưu nháp" (44px trong suốt `--muted`) — *(suy ra)* thông báo "Đã lưu nháp lúc HH:mm."; lỗi trường *(suy ra)* dưới trường, màu `--alert` (vd. "Chỉ nhận link Google Drive."). `canEdit = false` → input `disabled`, ẩn hành động, dòng *(suy ra)* "Review đã được coach phản hồi." / "Bạn đã kết thúc coaching.".
  - `HvTienDo` (phần F09) → `/tien-do`: h1 "Tiến độ"; *(suy ra)* dòng phụ "Chương trình {tên}, bắt đầu {dd/MM/yyyy}." chỉ khi có dữ liệu chương trình từ F11 (`/api/client/me` — nếu không có thì bỏ); lưới `S.cols`: cột trái "Review các tuần" (mỗi tuần là link card `/review/:phaseId/:tuan` 16px 18px: "Tuần {n}, {phase}" 600, dòng phụ "Hạn {HH:mm} hôm nay"/"Hạn dd/MM HH:mm"/"Nộp dd/MM, coach phản hồi dd/MM", chip trạng thái như HV05; *(suy ra)* "Trễ" trong dòng phụ); thẻ "Kết luận phase {n}" (từ `phase-conclusions`, chip "Đã phản hồi"); cột phải "Phản hồi của coach" (article `--soft` cho phản hồi mới nhất, `--surface` viền cho cái cũ hơn: "Tuần {n} phase {k}, dd/MM" + nhận xét tuần + *(suy ra)* "{bài}: {nhận xét}" từng dòng; kết luận phase "Kết luận phase {n}, dd/MM"), mới nhất trước. Rỗng *(suy ra)*: "Chưa có tuần nào tới hạn review." / "Coach chưa phản hồi review nào.". Không làm dải phase, biểu đồ, "Thay đổi giáo án" (Non-Goals).
  - Shell client: thêm mục "Tiến độ" (icon trend của prototype) vào rail và tab bar; `aria-current="page"` khi URL `/tien-do` hoặc `/review/**`.

---

## 4. Các phương án đã cân nhắc

- **Nháp là trạng thái `Draft` trên `WeeklyReviews`** (như CLAUDE.md liệt kê) — loại: `SubmittedAt NOT NULL`, dashboard/hoạt động F08 đọc mọi dòng theo `SubmittedAt` sẽ coi nháp là "nộp review"; phải lọc ở mọi truy vấn F08.
- **Bản chụp lưu thành bảng chuẩn hoá (ngày, bài, chỉ số)** — loại: ~30 dòng mỗi bản, không có nhu cầu truy vấn; JSON đọc một lần để hiển thị.
- **Tính lại bản chụp khi đọc từ dữ liệu "tại thời điểm nộp"** — loại: nhật ký/check-in không có lịch sử phiên bản, không tái tạo được số cũ (BR-f09-review-tuan-035).
- **"Đã xem" tự đổi trong GET chi tiết** — loại: query có side-effect, test và cache khó; lệnh riêng rõ hơn (ADR-006).

---

## 5. Implementation Map

| # | File | Thay đổi | BR / ADR |
|---|---|---|---|
| 1 | `backend/src/Coaching.Domain/Tracking/{ReviewWeeks,ReviewDeadline,ReviewPolicy,WeekExercises,DriveLink}.cs` (C), `Students/Student.cs` | tuần, hạn, link | BR 001–009, 012–015, 020, 055, 056 · ADR 003, 009, 010 |
| 2 | `backend/src/Coaching.Domain/Tracking/{WeeklyReview,ReviewSubmission,ReviewResponse,ReviewContent,ReviewDraft}.cs` | aggregate, chuyển trạng thái | BR 010, 011, 016–018, 021–023, 039–047, 052, 053, 060 · ADR 001, 002 |
| 3 | `backend/src/Coaching.Domain/Tracking/{WeekReport,WeekReportCalculator}.cs` (C) | bản chụp | BR 028–037 · ADR 004 |
| 4 | `backend/src/Coaching.Domain/Tracking/MoreInfoSuggestions.cs` (C) | gợi ý | BR 048–051 · ADR 007 |
| 5 | `database/changelog/v0.14.0/**` (C), Configurations, `WeeklyReviewRepository`, `ReviewDraftRepository` (C) | schema + repo + khoá | ADR 001, 002, 005, 010 |
| 6 | `backend/src/Coaching.Application/Reviews/**` client + `MyReviewsController` | xem, nháp, nộp | BR 019, 024–027, 038 · ADR 005, 008 · NFR 001–004 |
| 7 | `backend/src/Coaching.Application/Reviews/**` admin + `StudentReviewsController`, `StudentsController` | xem, đã xem, phản hồi, bổ sung, link, hạn | BR 054 · ADR 006, 013 · NFR 005 |
| 8 | `DashboardSnapshotReader.cs`, `CoachTaskRules.cs`, `DashboardSnapshot.cs`, `CoachTask.cs`, `ListStudentActivities.cs`, `TrackingRepository.cs`, `TrackingDtos.cs` | F08 | BR 057–059 · ADR 011 |
| 9 | `frontend/projects/admin/src/app/reviews/**`, shell, dashboard, students | AD06, rail, hạn riêng, "Mở review" | ADR 012 |
| 10 | `frontend/projects/client/src/app/{reviews,progress}/**`, shell | HV05, HV07 | ADR 012 |

Thứ tự: 1 → 2 → 3 → 4 → 5 (sau F12 v0.13.0) → 6 → 7 → 8 → 9 → 10. Backend 3–8 cần F12 Task 1–5 (ExerciseLog, Progress, repo) và F11 Task 1–6 (`StudentSchedule`, `StudentPlanReader`); UI client cần F11 Task 9–10 và F12 Task 11–13 (cùng sửa shell).

---

## 6. Test Strategy

### Acceptance / E2E
Đã khoá trong hai `.feature` (Meta): `@api` qua Reqnroll (token học viên/coach), `@web` 8 kịch bản (nộp ngày cuối tuần, nháp giữ khi đăng nhập lại, danh sách review, học viên xem phản hồi, coach phản hồi, coach yêu cầu bổ sung, coach đặt hạn riêng, mở review từ dashboard), `@manual` NFR-f09-review-tuan-006. Gỡ `@ignore @chua-lam-f09` theo từng task. Given nhật ký/check-in dựng qua API học viên F12 (hoặc `SessionLog.Start` + `RecordSet`), review đã nộp dựng qua API học viên (không `SubmitLegacy`) trừ khi cần trạng thái nhanh. NFR-f09-review-tuan-005 (audit) không có scenario — kiểm bằng integration test.

### Unit / Integration
- Domain: `ReviewWeeksTests` (tuần, tạm dừng, kết thúc giữa tuần, quá hạn, phase Tạm dừng từ đúng ngày cuối gốc của tuần → tuần chưa kết thúc), `ReviewDeadlineTests` (giây 59, offset, nộp 23:59:59.999 không Trễ), `DriveLinkTests` (mọi ❌ của BR-f09-review-tuan-012/013), `WeeklyReviewTests` (mọi chuyển trạng thái, Trễ bản 1, stale, đánh dấu link, giới hạn nhận xét/mục), `ReviewContentTests` (stress, video, ghi chú), `WeekReportCalculatorTests` (trọn tuần, so sánh, stress tuần trước, theo ngày, theo bài, tuần có tạm dừng → mẫu 7 ngày, phase Đã kết thúc giữa tuần → tuần cắt ở ngày kết thúc, mẫu 3 ngày), `MoreInfoSuggestionsTests`. Tên test `BR0xx_…`, `ADR0xx_…`.
- Application: handler với repository giả (nháp/nộp/nộp lại, coach phản hồi + audit, hạn riêng).
- Integration (`Coaching.Api.IntegrationTests/Reviews/`): cô lập A/B (404), coach ↔ học viên chéo route (403), JSON client không chứa ghi chú nội bộ/dấu link, hai POST nộp đồng thời → một review, audit ghi đủ 3 hành động, v0.14.0 mapping + dữ liệu F08 cũ đọc được.
- F08 regression: `CoachTaskRulesTests`, `DashboardSnapshotReader` integration, `ListStudentActivities` tests cập nhật cho chữ ký mới.
- Frontend Vitest: `review-page.component.spec.ts` (admin, client), `progress-page.component.spec.ts`, `review-format.spec.ts`, shell/viewed-student, dashboard `rowAction`.

### Automated verification
- `dotnet test backend/tests/Coaching.Domain.Tests/Coaching.Domain.Tests.csproj`
- `dotnet test backend/tests/Coaching.Application.Tests/Coaching.Application.Tests.csproj`
- `dotnet test backend/tests/Coaching.Api.IntegrationTests/Coaching.Api.IntegrationTests.csproj --filter "FullyQualifiedName~Review|FullyQualifiedName~Tracking"`
- `dotnet test backend/tests/Coaching.Acceptance/Coaching.Acceptance.csproj --filter "Category!=web&Category!=manual"`
- `cd frontend && npx ng test admin --watch=false && npx ng test client --watch=false && npx ng build admin && npx ng build client`
- `cd frontend && npm run e2e` (compose, `AUTH_PERMIT_PER_MINUTE=1000`)

### Manual verification
- So ảnh AD06, HV05, HV07 với prototype ở 390px và 1280px.
- Nộp review 30 lần qua DevTools "Fast 4G": p95 < 1 s (NFR-f09-review-tuan-006).

---

## 7. Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Dữ liệu test có review trùng tuần làm changeset unique index fail | Trung bình (staging) | Precondition `HALT` + câu hướng dẫn xoá dòng trùng; staging chỉ có dữ liệu seed F08 |
| F12 chưa code khi bắt đầu F09 | Cao (chặn backend) | Plan ghi rõ phụ thuộc F12 Task 1–5; mỗi task kiểm file tồn tại trước khi làm |
| `PhaseProgressCalculator` với `today = LastDay + 1` cho phase đang chạy tính sai ngày quá hạn | Thấp | Test `WeekReportCalculatorTests` cho phase Running, Paused, Ended; tuần chỉ tới `LastDay` của chính nó |
| Shell client bị F11/F12/F09 cùng sửa | Trung bình | Task UI F09 làm sau F12 Task 13, sửa tối thiểu (thêm một mục) |
| JSON bản chụp lớn | Thấp | ~5–15 KB mỗi bản |

---

## 8. Cross-Cutting Concerns

### Security
Học viên lấy từ token (`StudentPlanReader`); review tìm theo `(student.Id, phaseId, week)`; coach theo `CoachId` của học viên. DTO tách (ADR-008). NFR-f09-review-tuan-001, -002.

### Performance
Nộp: 1 học viên + 1 phase + moves + logs (2 tuần, kèm bài/set) + check-in 14 ngày + 1 review tuần trước + khoá/ghi — dưới 1 s. GET AD06: review (kèm bản, phản hồi) + dữ liệu tuần cho gợi ý.

### Monitoring & Observability
Log Information khi nộp (phaseId, week, number, late) và khi coach phản hồi/yêu cầu bổ sung (reviewId, number); không log ghi chú, nhận xét, link.

### Backward Compatibility
F08: cột `SubmittedAt`/`RespondedAt` giữ nghĩa; "Review chờ xem" không còn gộp tuần cùng số ở hai phase; "Mở review" đổi đích; hoạt động có thêm các bản nộp cũ và hành động coach cũ. `WeeklyReview.Submit` cũ đổi thành `SubmitLegacy` (seeder/test F08). F11: shell thêm mục "Tiến độ", tab bar 6 cột. F02: hồ sơ thêm thẻ hạn review.

### Migration & Rollout
v0.14.0 qua Liquibase ở CI như các bản trước, sau v0.13.0 (F12). Rollback: xoá cột/constraint `Students.ReviewDeadline*`, bảng `WeeklyReviewDrafts`, `WeeklyReviewResponses`, `WeeklyReviewSubmissions`, unique index, cột `DeadlineAt`/`IsLate`/`LatestNumber` (dữ liệu bản nộp và phản hồi mất).

---

## 9. Open Questions
| # | Question | Owner | Resolution |
|---|---|---|---|
| OQ-01 | Route admin/học viên cho review và Tiến độ? | PO | `/hoc-vien/:id/review[/:phaseId/:tuan]`, `/tien-do`, `/review/:phaseId/:tuan` (ADR-f09-review-tuan-012) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-02 | Đặt hạn riêng ở đâu khi prototype không có? | PO | Thẻ "Hạn review tuần" trên hồ sơ học viên *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-03 | Tab bar học viên 5 mục + menu người dùng? | PO | 6 cột, giữ menu ở cột cuối *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-04 | Dải trạng thái AD06 thể hiện "Cần bổ sung" thế nào? | PO | Bước 4 đổi nhãn "Cần bổ sung" khi review ở trạng thái đó *(suy ra)* — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-05 | Checkbox "Cập nhật giáo án từ tuần sau" mặc định? | PO | Bỏ chọn; chọn thì sau khi gửi điều hướng sang soạn giáo án — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-06 | Review F08 cũ (không bản chụp) hiển thị sao? | Dev | Tạo bản 1 không bản chụp, hiện "Bản nộp cũ không có số liệu chụp." — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-07 | Chấm đạt/chưa đạt ở bảng "Chỉ tiêu và thực tế"? | PO | Chỉ cho buổi, bước, ngủ theo chỉ tiêu tối thiểu; cân, tuân thủ, stress không chấm (BR-f08-dashboard-tien-do-024) — chốt theo đề xuất, user ủy quyền 2026-12-14 |

---

## Addendum (exec-plan, 2026-12-14)
Ghi lại chỗ code thực hiện khác / chi tiết hơn bản thiết kế ở trên (sau review toàn nhánh F09). Status giữ `ready`; phần trên không sửa, mục này là nguồn đúng khi lệch.

### Chữ ký Domain / Application thực tế
- `ADR-f09-review-tuan-004`: `WeekReportCalculator.Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewWeek week, int? stress, int? previousStress)` — thêm tham số `stress` (stress của bản đang tính: nháp khi xem trước, nội dung nộp khi chụp) để `WeekReport.Stress` nằm trong bản chụp; `previousStress` chỉ dùng khi tuần > 1.
- `ReviewWeekLoader.LoadAsync(studentId, Phase phase, week, today)`: caller chỉ nạp phase (học viên: `StudentPlanReader.LoadOwnPhaseAsync` — kiểm quyền như `LoadPhaseAsync` nhưng không nạp lần dời / nhật ký; coach: `AdminReviewLoader`); loader nạp lần dời một lần, nhật ký **chỉ tuần n−1…n** qua `ITrackingRepository.ListLogsWithExercisesAsync(phaseId, from, to)` (kèm `ExerciseLogs` cho `Progress`, split query), check-in cùng khoảng, review tuần n−1. `ListLogsAsync` (tiến độ phase, hoạt động, lịch học viên) giữ dạng F08: chỉ kèm set (NFR-f09-review-tuan-006).
- `ADR-f09-review-tuan-007`: `MoreInfoSuggestions.For(Phase phase, IReadOnlyList<SessionMove> moves, ReviewWeek week, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, ReviewSubmission latest, DateOnly today)` — tự dựng `StudentSchedule` / `PlannedSchedule` từ phase + lần dời (thay cho hai tham số `StudentSchedule schedule, PlannedSchedule planned`).
- `WeeklyReview.Submit(studentId, phaseId, week, deadlineAt, ReviewContent content, string snapshotJson, at)` và `Resubmit(basedOn, content, string snapshotJson, at)` — bản chụp truyền dạng JSON đã serialize (`IReviewSnapshotSerializer`), Domain không phụ thuộc serializer.
- `WeeklyReview.Respond(int number, ReviewFeedback feedback, IReadOnlyList<WeekExercise> weekExercises, Guid byUserId, DateTimeOffset at)` — bài nhận xét được là `WeekExercise` (id + tên, để lưu tên bài vào nhận xét) thay cho `IReadOnlyCollection<Guid> allowedExercises`.
- `ReviewFeedback(string? WeekComment, IReadOnlyList<(Guid ExerciseId, string Comment)> Exercises, string? InternalNote)` — nhận xét bài là tuple (id, nhận xét); tên bài lấy từ `weekExercises` khi tạo `ReviewResponse`.
- `WeeklyReview.MarkLink(int number, Guid? exerciseId, LinkMark mark)` — `null` = ảnh bốn góc, có id = video form của bài (thay cho `LinkKey key`); link không có trong bản mới nhất → `review.not_found`.

### API (§3) — làm rõ
- `PUT …/links`: mọi đầu vào sai của lệnh đánh dấu — thiếu `number`, thiếu / trống `key`, `mark` không phải `Ok` | `NoAccess` — trả **một mã** 400 `review.mark_invalid`. `number` không phải bản mới nhất → 409 `review.stale`.
- `POST …/viewed`, `…/response`, `…/more-info`: thiếu `number` → 409 `review.stale` (coi như dựa trên bản không còn mới nhất — client luôn gửi số bản đang xem). Client `POST …/submissions` thiếu / âm `basedOn` → 409 `review.stale`.
- `/api/client/me/reviews/{phaseId}/{week}` (GET, PUT draft, POST submissions): phase của học viên khác, Nháp hoặc Đã lên lịch → 404 `phase.not_found` (cùng kiểm tra `StudentPlanReader` của F11); phase của học viên nhưng tuần không có review (số tuần ngoài phase, tuần bắt đầu sau ngày kết thúc) → 404 `review.not_found`.
- `GET /api/client/me/reviews`: `weeks[].respondedAt` chỉ có khi `status = "Responded"` (= lúc phản hồi gần nhất của bản mới nhất); Cần bổ sung hoặc đã nộp lại sau đó → `null` (cột `WeeklyReviews.RespondedAt` là hành động coach gần nhất của F08, không dùng thẳng).
- `PUT|DELETE /api/admin/students/{id}/review-deadline`: 400 (`review.deadline_invalid` — số ngày ngoài 0–6 hoặc giờ sai `HH:mm`; `student.version_required`), 404 `student.not_found` (học viên của coach khác), 409 `student.version_conflict` (version cũ). Mã lỗi đọc ở extension `code` của ProblemDetails (cũng là `type`) — FE hai phía đọc `error.code`.

### UI — làm rõ
- `HvReview`: lỗi theo trường (stress, ghi chú, link / video) hiện ngay dưới trường liên quan (`role="alert"`, `--alert`), lỗi khác ở khối hành động; khối "Phản hồi của coach" có dòng ngày phản hồi `dd/MM`. 409 `review.stale` khi nộp: giữ câu lỗi, tự tải lại review (bản mới nhất) nhưng giữ nội dung đang gõ — lần nộp sau dựa trên bản mới nhất *(suy ra)*.
- `HvTienDo`: mọi tuần trong "Review các tuần" là link tới HV05 (prototype chỉ tuần đang mở là link) *(suy ra)*; trạng thái rỗng "Chưa có tuần nào tới hạn review." chỉ khi không có cả tuần lẫn kết luận phase.
- `Admin-Review`: hai nút đánh dấu "Mở được" / "Chưa cấp quyền" nằm **dưới** mỗi link (không bên cạnh), chỉ ở bản mới nhất *(suy ra)*. Lỗi khi tự đánh dấu Đã xem không chặn màn (giữ review đã tải). 404 `review.not_submitted` → "Học viên chưa nộp review tuần này."; 404 khác (phase / tuần không có) → "Không tìm thấy review này." *(suy ra)*.
- `AdHoSo`: thẻ "Hạn review tuần" đặt ngay sau thẻ "Ghi chú nội bộ", trước "Lịch sử coaching"; nút "Huỷ" khoá khi đang lưu.
