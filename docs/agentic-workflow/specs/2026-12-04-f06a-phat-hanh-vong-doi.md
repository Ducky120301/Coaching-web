---
doc-id: 2026-12-04-f06a-phat-hanh-vong-doi
status: completed
---

# Spec: F06a — Phát hành phase và vòng đời phase

## 1. Problem & Why
Sau F05, coach soạn được một phase đầy đủ (lịch tuần, buổi, bài, thực đơn, chỉ tiêu, check-in) nhưng phase luôn là Nháp: học viên chưa bao giờ nhận được giáo án, và coach không có cách chuẩn bị phase kế tiếp trong lúc phase hiện tại còn chạy. PRD: `docs/prd/F06-phat-hanh-phien-ban.md` (quy tắc 36, 37, 39, 42, 43 và yêu cầu tự chuyển trạng thái lúc 00:00 giờ Việt Nam) và `docs/prd/F05-soan-giao-an.md` (quy tắc 34, 35 — điều kiện phát hành, chuyển sang F06 theo F05a OQ-01).

F06 được tách 2 phần: **F06a** (spec này) — kiểm tra trước khi phát hành, phát hành ngay hoặc lên lịch, tự chuyển Đã lên lịch → Đang chạy, kết thúc phase, chọn ngày bắt đầu cho phase kế tiếp đã quá hẹn, thu hồi lịch, khoá sửa phase đã chạy, lịch sử đổi trạng thái; **F06b** — phiên bản giáo án cho phase đang chạy (quy tắc 40, 41 của PRD F06), danh sách phiên bản. Trong khoảng giữa F06a và F06b, phase Đang chạy chỉ đọc.

Mỗi chương trình có tối đa một phase Đang chạy. Prototype mô tả "Phát hành ngay" là học viên thấy phase mới khi phase trước kết thúc; quy tắc 36 của PRD nói ngày bắt đầu từ hôm nay trở về trước thì Đang chạy ngay. PO chốt (OQ-05): phát hành với ngày bắt đầu từ hôm nay trở về trước chỉ được khi chương trình không còn phase nào Đang chạy; còn phase Đang chạy thì coach kết thúc phase đó trước, hoặc lên lịch phase mới với ngày bắt đầu sau hôm nay. Trạng thái Tạm dừng thuộc F10; các quy tắc dưới đây viết cho các trạng thái hiện có (Nháp, Đã lên lịch, Đang chạy, Kết thúc).

Spec được viết khi PO vắng (2026-12-04, chạy qua đêm); PO chốt OQ-01 → OQ-11 ngày 04/12 (§6), quy tắc đã cập nhật theo kết quả chốt. "Hôm nay" trong ví dụ là 04/12/2026, mọi ngày theo giờ Việt Nam.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn hệ thống kiểm tra phase trước khi phát hành, để không giao cho học viên một giáo án thiếu buổi hay thiếu bài, và biết các điểm nên bổ sung. | BR-f06a-phat-hanh-vong-doi-001, BR-f06a-phat-hanh-vong-doi-002, BR-f06a-phat-hanh-vong-doi-003, BR-f06a-phat-hanh-vong-doi-004, BR-f06a-phat-hanh-vong-doi-005, BR-f06a-phat-hanh-vong-doi-006, BR-f06a-phat-hanh-vong-doi-007, BR-f06a-phat-hanh-vong-doi-008, BR-f06a-phat-hanh-vong-doi-009, BR-f06a-phat-hanh-vong-doi-010, BR-f06a-phat-hanh-vong-doi-011 |
| US-02 | Là coach, tôi muốn phát hành ngay hoặc lên lịch một phase, và lên lịch được phase kế tiếp khi phase hiện tại của học viên còn đang chạy, để học viên chuyển phase liền mạch. | BR-f06a-phat-hanh-vong-doi-012, BR-f06a-phat-hanh-vong-doi-013, BR-f06a-phat-hanh-vong-doi-014 |
| US-03 | Là coach, tôi muốn phase đã lên lịch tự bắt đầu đúng ngày theo giờ Việt Nam, nhưng không chạy chồng lên phase đang chạy. | BR-f06a-phat-hanh-vong-doi-015, BR-f06a-phat-hanh-vong-doi-016, BR-f06a-phat-hanh-vong-doi-017, BR-f06a-phat-hanh-vong-doi-018 |
| US-04 | Là coach, tôi muốn tự quyết định khi nào kết thúc một phase, kể cả trước hoặc sau ngày kết thúc dự kiến. | BR-f06a-phat-hanh-vong-doi-019, BR-f06a-phat-hanh-vong-doi-020, BR-f06a-phat-hanh-vong-doi-021, BR-f06a-phat-hanh-vong-doi-022, BR-f06a-phat-hanh-vong-doi-023 |
| US-05 | Là coach, khi kết thúc phase mà phase kế tiếp đã quá ngày hẹn, tôi muốn chọn phase kế tiếp bắt đầu hôm nay hay giữ ngày đã hẹn. | BR-f06a-phat-hanh-vong-doi-024, BR-f06a-phat-hanh-vong-doi-025, BR-f06a-phat-hanh-vong-doi-026, BR-f06a-phat-hanh-vong-doi-027 |
| US-06 | Là coach, tôi muốn thu hồi hoặc sửa một phase đã lên lịch khi phát hiện sai, và chắc chắn phase đã chạy không bị sửa lén. | BR-f06a-phat-hanh-vong-doi-028, BR-f06a-phat-hanh-vong-doi-029, BR-f06a-phat-hanh-vong-doi-030, BR-f06a-phat-hanh-vong-doi-031, BR-f06a-phat-hanh-vong-doi-032, BR-f06a-phat-hanh-vong-doi-033 |
| US-07 | Là coach, tôi muốn mọi lần phase đổi trạng thái hoặc phase đã lên lịch bị sửa đều có vết ai làm, lúc nào. | BR-f06a-phat-hanh-vong-doi-034, BR-f06a-phat-hanh-vong-doi-035 |

## 3. Business Rules
Mọi quy tắc dưới đây là Thêm mới (living doc mới). Quy tắc soạn phase của F05a/F05b/F05c giữ nguyên.

### Điều kiện phát hành
- `BR-f06a-phat-hanh-vong-doi-001` — Chỉ phase Nháp được phát hành.
  - ✅ Phase 3 đang Nháp → phát hành được
  - ❌ Phase 3 đã Đã lên lịch, phát hành lần nữa → từ chối, phase giữ nguyên
  - ❌ Phase đang Đang chạy hoặc đã Kết thúc → từ chối
- `BR-f06a-phat-hanh-vong-doi-002` — Phase của học viên đã kết thúc coaching không phát hành được.
  - ✅ Học viên đang coaching → phát hành được
  - ✅ Học viên đang tạm dừng coaching → phát hành được
  - ✅ Học viên chưa kích hoạt tài khoản → phát hành được
  - ❌ Học viên đã kết thúc coaching → từ chối, phase vẫn Nháp
- `BR-f06a-phat-hanh-vong-doi-003` — Phase được phát hành phải có ít nhất một buổi được xếp vào một thứ trong tuần.
  - ✅ Phase 1 tuần chỉ có buổi Full body xếp Chủ nhật, đủ bài → phát hành được
  - ❌ Phase chưa có buổi nào → từ chối, báo phase chưa có buổi tập
- `BR-f06a-phat-hanh-vong-doi-004` — Mỗi buổi đã xếp thứ của phase được phát hành phải có ít nhất một bài; khi từ chối, mọi buổi thiếu bài đều được nêu tên.
  - ✅ 5 buổi, buổi nào cũng có bài → phát hành được
  - ❌ Buổi Pull (Thứ Ba) và buổi Legs (Thứ Sáu) cùng chưa có bài → từ chối, nêu cả Pull và Legs
- `BR-f06a-phat-hanh-vong-doi-005` — Phase được phát hành không được có buổi chưa xếp vào thứ nào (OQ-01).
  - ✅ Mọi buổi đều đã xếp thứ → phát hành được
  - ❌ Buổi Cardio đã soạn bài nhưng chưa xếp thứ → từ chối, nêu buổi Cardio
- `BR-f06a-phat-hanh-vong-doi-006` — Phase có ngày kết thúc dự kiến trước hôm nay vẫn phát hành được; coach tự kết thúc phase đó (OQ-04).
  - ✅ Bắt đầu 10/11, 4 tuần (kết thúc dự kiến 07/12) → phát hành được
  - ✅ Bắt đầu 01/10, 4 tuần (kết thúc dự kiến 28/10), chương trình không có phase Đang chạy → phát hành được, Đang chạy
  - ❌ Hệ thống tự kết thúc phase vừa phát hành vì đã qua ngày kết thúc dự kiến → sai
- `BR-f06a-phat-hanh-vong-doi-007` — Khoảng ngày của phase được phát hành không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong cùng chương trình.
  - ✅ Phase 2 Đang chạy 10/11–07/12, phát hành phase 3 bắt đầu 08/12 → phát hành được
  - ❌ Phase 3 Nháp 01/12–28/12 trong khi phase 2 Đang chạy 10/11–07/12 → từ chối, nêu phase 2 và khoảng ngày của nó
  - ❌ Hai phase Nháp cùng 08/12–04/01, phát hành phase thứ nhất rồi phát hành phase thứ hai → phase thứ hai bị từ chối
### Cảnh báo không chặn phát hành
- `BR-f06a-phat-hanh-vong-doi-008` — Bài trong phase chưa có video mẫu tạo một cảnh báo cho mỗi bài và không chặn phát hành (OQ-02).
  - ✅ Landmine press chưa có video → có cảnh báo cho Landmine press, vẫn phát hành được
  - ✅ Landmine press có ở 3 buổi → chỉ một cảnh báo cho Landmine press
  - ✅ Coach thêm video cho Landmine press trong thư viện trước khi phát hành → không còn cảnh báo
- `BR-f06a-phat-hanh-vong-doi-009` — Số buổi đã xếp thứ khác số buổi mỗi tuần đã khai báo của phase tạo cảnh báo và không chặn phát hành.
  - ✅ Khai báo 5 buổi/tuần, mới xếp 4 buổi → cảnh báo "4/5 buổi", vẫn phát hành được
  - ✅ Khai báo 5, xếp đủ 5 → không cảnh báo
- `BR-f06a-phat-hanh-vong-doi-010` — Thực đơn của phase không có món nào tạo cảnh báo và không chặn phát hành (OQ-03).
  - ✅ Phase chỉ giao lịch tập, thực đơn trống → cảnh báo thực đơn trống, vẫn phát hành được
  - ✅ Thực đơn có 4 bữa đủ món → không cảnh báo
- `BR-f06a-phat-hanh-vong-doi-011` — Phase không theo dõi chỉ số check-in nào tạo cảnh báo và không chặn phát hành.
  - ✅ Coach bỏ chọn cả 5 chỉ số check-in → cảnh báo, vẫn phát hành được
  - ✅ Theo dõi bước, ngủ, cân nặng → không cảnh báo
### Trạng thái khi phát hành
- `BR-f06a-phat-hanh-vong-doi-012` — Phase được phát hành với ngày bắt đầu từ hôm nay trở về trước, khi chương trình không có phase Đang chạy, chuyển ngay sang Đang chạy.
  - ✅ Phát hành hôm nay, bắt đầu hôm nay, chương trình chưa có phase chạy → Đang chạy, đang ở tuần 1
  - ✅ Học viên cũ, bắt đầu 10/11, phát hành 04/12 → Đang chạy, đang ở tuần 4 (01/12–07/12)
- `BR-f06a-phat-hanh-vong-doi-013` — Phase có ngày bắt đầu từ hôm nay trở về trước không phát hành được khi chương trình đang có phase Đang chạy (OQ-05).
  - ❌ Phase 2 hết hạn 30/11 nhưng vẫn Đang chạy, phát hành phase 3 bắt đầu 01/12 → từ chối, nêu phase 2 đang chạy; phase 3 vẫn Nháp, phase 2 vẫn Đang chạy
  - ✅ Cùng trường hợp trên, coach kết thúc phase 2 rồi phát hành phase 3 → phase 3 Đang chạy
  - ✅ Phase 2 vẫn Đang chạy, coach phát hành phase 3 bắt đầu 08/12 → phase 3 Đã lên lịch
- `BR-f06a-phat-hanh-vong-doi-014` — Phase được phát hành với ngày bắt đầu sau hôm nay chuyển sang Đã lên lịch.
  - ✅ Phát hành 04/12, bắt đầu 08/12 → Đã lên lịch
  - ❌ Phase chuyển Đang chạy ngay khi phát hành dù bắt đầu 08/12 → sai
### Tự chuyển Đã lên lịch → Đang chạy
- `BR-f06a-phat-hanh-vong-doi-015` — Phase Đã lên lịch chuyển sang Đang chạy khi ngày hiện tại theo giờ Việt Nam đã tới ngày bắt đầu và chương trình không có phase Đang chạy.
  - ✅ Phase 3 hẹn 08/12, phase 2 đã Kết thúc → từ 00:00 ngày 08/12 giờ Việt Nam, phase 3 Đang chạy
  - ✅ Lúc 23:59 ngày 07/12 giờ Việt Nam (16:59 UTC) → phase 3 vẫn Đã lên lịch
  - ✅ Hệ thống ngừng hoạt động qua 00:00 ngày 08/12, chạy lại lúc 07:00 → phase 3 Đang chạy
  - ✅ Coach đổi ngày bắt đầu của phase Đã lên lịch thành hôm nay khi chương trình không có phase chạy → phase Đang chạy
  - ❌ Phase 3 chuyển Đang chạy ngày 07/12 → sai
- `BR-f06a-phat-hanh-vong-doi-016` — Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình đang có phase Đang chạy, kể cả khi đã quá ngày bắt đầu.
  - ✅ Tới 08/12 mà phase 2 vẫn Đang chạy → phase 3 giữ Đã lên lịch
  - ❌ Phase 3 chạy chồng lên phase 2 → sai
- `BR-f06a-phat-hanh-vong-doi-017` — Khi chương trình có nhiều phase Đã lên lịch cùng đã tới ngày bắt đầu, chỉ phase có ngày bắt đầu sớm nhất chuyển sang Đang chạy.
  - ✅ Phase 3 hẹn 25/11 (1 tuần) và phase 4 hẹn 02/12 cùng đang chờ, chương trình không còn phase Đang chạy → chỉ phase 3 Đang chạy, phase 4 vẫn Đã lên lịch
- `BR-f06a-phat-hanh-vong-doi-018` — Phase Đã lên lịch của học viên đã kết thúc coaching không tự chuyển sang Đang chạy (OQ-06).
  - ✅ Học viên kết thúc coaching 05/12, phase 3 hẹn 08/12 → ngày 08/12 phase 3 vẫn Đã lên lịch
  - ✅ Học viên tạm dừng coaching, phase 3 hẹn 08/12 → ngày 08/12 phase 3 Đang chạy
### Kết thúc phase
- `BR-f06a-phat-hanh-vong-doi-019` — Chỉ phase Đang chạy kết thúc được.
  - ✅ Phase 2 Đang chạy → kết thúc được
  - ❌ Kết thúc phase Nháp hoặc Đã lên lịch → từ chối
  - ❌ Kết thúc phase đã Kết thúc → từ chối, không ghi thêm lịch sử
- `BR-f06a-phat-hanh-vong-doi-020` — Ngày kết thúc thực tế của phase là ngày coach kết thúc, theo giờ Việt Nam, kể cả trước ngày kết thúc dự kiến.
  - ✅ Phase hết dự kiến 07/12, coach kết thúc 09/12 → Kết thúc, ngày kết thúc 09/12
  - ✅ Phase hết dự kiến 28/12, coach kết thúc sớm 04/12 → Kết thúc, ngày kết thúc 04/12
- `BR-f06a-phat-hanh-vong-doi-021` — Phase Đang chạy không tự kết thúc khi qua ngày kết thúc dự kiến.
  - ✅ Phase hết dự kiến 07/12, ngày 08/12 coach chưa kết thúc → vẫn Đang chạy
  - ❌ Hệ thống tự kết thúc phase ngày 08/12 → sai
- `BR-f06a-phat-hanh-vong-doi-022` — Phase đã Kết thúc không chuyển lại sang trạng thái nào khác.
  - ❌ Mở lại phase đã Kết thúc thành Đang chạy → từ chối
- `BR-f06a-phat-hanh-vong-doi-023` — Lý do kết thúc phase là tuỳ chọn; lý do coach ghi (nếu có) được lưu cùng dòng lịch sử kết thúc (OQ-07).
  - ✅ Coach kết thúc phase 2 không ghi lý do → Kết thúc, dòng lịch sử không có lý do
  - ✅ Coach kết thúc phase 2 với lý do "Học viên chấn thương vai" → Kết thúc, dòng lịch sử kết thúc có lý do đó
### Phase kế tiếp khi kết thúc
- `BR-f06a-phat-hanh-vong-doi-024` — Khi phase Đang chạy kết thúc mà chương trình có phase Đã lên lịch đã tới hoặc quá ngày hẹn, phase Đã lên lịch có ngày hẹn sớm nhất chuyển sang Đang chạy ngay trong cùng lần kết thúc.
  - ✅ Phase 3 hẹn 08/12, coach kết thúc phase 2 ngày 10/12 → phase 2 Kết thúc và phase 3 Đang chạy cùng lúc
  - ✅ Phase 3 hẹn đúng hôm nay 10/12, kết thúc phase 2 ngày 10/12 → phase 3 Đang chạy, bắt đầu 10/12
- `BR-f06a-phat-hanh-vong-doi-025` — Ngày bắt đầu của phase kế tiếp được chạy khi kết thúc phase trước chỉ có thể là hôm nay hoặc ngày đã hẹn; coach không chọn thì là hôm nay.
  - ✅ Phase 3 hẹn 08/12, kết thúc phase 2 ngày 10/12, giữ mặc định → phase 3 bắt đầu 10/12, tuần 1 là 10/12–16/12
  - ✅ Coach chọn giữ 08/12 → phase 3 bắt đầu 08/12, tuần 1 là 08/12–14/12
  - ❌ Coach chọn 09/12 → từ chối, không phase nào đổi trạng thái
  - ❌ Phase 3 lấy ngày 08/12 khi coach không chọn → sai
- `BR-f06a-phat-hanh-vong-doi-026` — Khi phase kế tiếp được bắt đầu hôm nay (coach chọn hoặc mặc định) mà khoảng ngày mới chồng lên phase Đã lên lịch khác trong chương trình, phase kế tiếp bắt đầu theo ngày đã hẹn và coach được báo là đã giữ ngày hẹn (OQ-08).
  - ✅ Phase 3 hẹn 01/12–28/12, phase 4 hẹn 05/01, kết thúc phase 2 ngày 04/12 chọn hôm nay → không chồng, phase 3 04/12–31/12, không có thông báo giữ ngày
  - ✅ Phase 3 hẹn 01/12–28/12, phase 4 hẹn 29/12, kết thúc phase 2 ngày 04/12 chọn hôm nay (04/12–31/12 sẽ chồng phase 4) → phase 2 Kết thúc, phase 3 Đang chạy từ 01/12, coach được báo đã giữ ngày hẹn 01/12 vì chồng phase 4
  - ❌ Phase 3 chạy 04/12–31/12 chồng lên phase 4 → sai
- `BR-f06a-phat-hanh-vong-doi-027` — Khi phase Đang chạy kết thúc, phase Đã lên lịch có ngày hẹn sau hôm nay giữ Đã lên lịch và ngày hẹn.
  - ✅ Phase 3 hẹn 15/12, kết thúc phase 2 ngày 10/12 → phase 3 vẫn Đã lên lịch, bắt đầu 15/12
### Thu hồi, xoá và sửa
- `BR-f06a-phat-hanh-vong-doi-028` — Phase Đã lên lịch thu hồi được về Nháp, giữ nguyên nội dung và ngày bắt đầu (OQ-09).
  - ✅ Phase 3 Đã lên lịch 08/12, coach thu hồi → phase 3 Nháp, bắt đầu 08/12, nội dung không đổi
  - ❌ Thu hồi phase Đang chạy → từ chối
- `BR-f06a-phat-hanh-vong-doi-029` — Phase Đã lên lịch, Đang chạy hoặc Kết thúc không xoá được.
  - ❌ Xoá phase 3 Đã lên lịch → từ chối (thu hồi về Nháp trước rồi mới xoá)
  - ❌ Xoá phase 2 Đã kết thúc → từ chối
  - ✅ Thu hồi phase 3 về Nháp rồi xoá → xoá được
- `BR-f06a-phat-hanh-vong-doi-030` — Nội dung của phase Đã lên lịch sửa được như phase Nháp (OQ-10).
  - ✅ Phase 3 Đã lên lịch, coach đổi bài Bench press thành Incline bench press và lưu → phase 3 vẫn Đã lên lịch với bài mới
- `BR-f06a-phat-hanh-vong-doi-031` — Lưu phase Đã lên lịch bị từ chối nếu kết quả không còn đủ buổi để phát hành: không có buổi nào được xếp thứ, có buổi đã xếp thứ mà không có bài, hoặc có buổi chưa xếp thứ.
  - ❌ Phase 3 Đã lên lịch, coach xoá hết bài của buổi Legs và lưu → từ chối, nêu buổi Legs, phase 3 giữ nội dung cũ
  - ✅ Phase 3 Đã lên lịch, coach thêm một bài vào buổi Push và lưu → lưu được
- `BR-f06a-phat-hanh-vong-doi-032` — Nội dung và thông tin của phase Đang chạy không sửa trực tiếp được (OQ-11).
  - ❌ Lưu thay đổi số set của Bench press trong phase 2 Đang chạy → từ chối, phase 2 không đổi
  - ❌ Đổi ngày bắt đầu hoặc số tuần của phase 2 Đang chạy → từ chối
- `BR-f06a-phat-hanh-vong-doi-033` — Nội dung và thông tin của phase đã Kết thúc không sửa được.
  - ❌ Lưu thay đổi tên phase 1 đã Kết thúc → từ chối
  - ✅ Nhân bản phase 1 đã Kết thúc thành phase Nháp mới cho học viên khác → được, phase 1 không đổi
### Lịch sử
- `BR-f06a-phat-hanh-vong-doi-034` — Mỗi lần phase đổi trạng thái được ghi một dòng lịch sử gồm trạng thái trước, trạng thái sau, người thực hiện (hoặc Hệ thống khi tự chuyển), thời điểm, và ngày bắt đầu hoặc ngày kết thúc có liên quan.
  - ✅ Coach phát hành phase 3 lúc 15:20 ngày 27/10, bắt đầu 29/10 → một dòng "Nháp → Đã lên lịch, coach, 27/10 15:20, bắt đầu 29/10"
  - ✅ Phase 3 tự chạy ngày 29/10 → một dòng "Đã lên lịch → Đang chạy, Hệ thống, 29/10 00:00"
  - ✅ Coach kết thúc phase 2 và phase 3 chạy cùng lúc → hai dòng, một cho phase 2, một cho phase 3
  - ❌ Phát hành bị từ chối vì buổi thiếu bài → không có dòng lịch sử nào
- `BR-f06a-phat-hanh-vong-doi-035` — Mỗi lần lưu thay đổi nội dung của phase Đã lên lịch được ghi một dòng lịch sử gồm người thực hiện và thời điểm.
  - ✅ Coach sửa phase 3 Đã lên lịch lúc 09:10 ngày 05/12 → một dòng "sửa phase đã lên lịch, coach, 05/12 09:10"
  - ✅ Lưu nháp phase Nháp → không ghi lịch sử

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f06a-phat-hanh-vong-doi-001` (Reliability) — Việc tự chuyển Đã lên lịch → Đang chạy cho kết quả như nhau dù cơ chế chuyển chạy 0, 1 hay nhiều lần, chạy trễ, hay chạy cùng lúc với thao tác của coach: mỗi phase chuyển đúng một lần và có đúng một dòng lịch sử. Trạng thái coach và học viên đọc được luôn phản ánh quy tắc chuyển, không phụ thuộc hoàn toàn vào việc cơ chế chạy đúng 00:00.
- `NFR-f06a-phat-hanh-vong-doi-002` (Data integrity) — Không có cách nào, kể cả hai thao tác đồng thời (hai tab phát hành, kết thúc cùng lúc tự chuyển), khiến một chương trình có hai phase Đang chạy hoặc hai phase đã phát hành chồng ngày; thao tác thua nhận lỗi xung đột và không thay đổi gì.
- `NFR-f06a-phat-hanh-vong-doi-003` (Data integrity) — Kết thúc phase cùng việc chạy phase kế tiếp và các dòng lịch sử là trọn vẹn: hoặc tất cả xảy ra, hoặc không có gì thay đổi.
- `NFR-f06a-phat-hanh-vong-doi-004` (Time) — Mọi phép so sánh "hôm nay", "đã tới ngày bắt đầu", ngày kết thúc thực tế dùng ngày theo giờ Việt Nam (UTC+7), không theo giờ máy chủ.
- `NFR-f06a-phat-hanh-vong-doi-005` (Security) — Coach chỉ kiểm tra, phát hành, kết thúc, thu hồi phase của học viên mình; phase của coach khác được xử lý như không tồn tại; học viên không gọi được các thao tác này.
- `NFR-f06a-phat-hanh-vong-doi-006` (Performance) — Kiểm tra trước khi phát hành, phát hành, kết thúc và thu hồi một phase ở mức tối đa của F05a/F05b có p95 < 500 ms.

## 5. Out of Scope
- Phiên bản giáo án cho phase Đang chạy (ngày hiệu lực, lý do), Bản 1 khi phát hành, danh sách phiên bản, phiên bản nào được nhân bản — F06b. Đến khi có F06b, phase Đang chạy chỉ đọc.
- Tạm dừng / Tiếp tục, gia hạn, tổng kết phase, màn xem lịch sử đổi trạng thái — F10. Khi F10 thêm Tạm dừng, các quy tắc "chương trình có phase Đang chạy" mở rộng thành "Đang chạy hoặc Tạm dừng".
- Phía học viên thấy gì theo trạng thái phase (PRD F11 quy tắc 38) — P4.
- Email hoặc thông báo cho học viên khi phase được phát hành hay đổi trạng thái.
- Dòng "Thay đổi so với phase trước" ở phần xem trước của prototype (không có dữ liệu so sánh giữa hai phase).
- Màn xem trước, danh sách kiểm tra, lựa chọn "khi nào phát hành", hộp xác nhận kết thúc và chọn ngày cho phase kế tiếp — tech-design, mục UI.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Buổi đã soạn nhưng chưa xếp vào thứ nào (F05a cho phép ở Nháp) có chặn phát hành không (BR-f06a-phat-hanh-vong-doi-005)? Lựa chọn: (a) chặn; (b) chỉ cảnh báo, học viên không thấy buổi đó; (c) bỏ qua. Đề xuất (a): buổi không có ngày thì học viên không bao giờ tập, gần như chắc là sót. | Business | ✅ | PO | PO chốt 04/12: (a) chặn. |
| OQ-02 | Cảnh báo thiếu video (BR-f06a-phat-hanh-vong-doi-008) xét theo đâu? Lựa chọn: (a) theo thư viện hiện tại (bài còn trong thư viện), và khi phát hành thì bản chụp của bài thiếu video lấy video mới từ thư viện; (b) theo bản chụp trong phase (thêm video ở thư viện không làm hết cảnh báo); (c) theo cả hai. Đề xuất (a): coach thêm video trong thư viện là hết cảnh báo, học viên nhận video. | Business | ✅ | PO | PO chốt 04/12: (a) theo thư viện, khi phát hành lấy video mới từ thư viện. |
| OQ-03 | Thực đơn trống có chặn phát hành không (BR-f06a-phat-hanh-vong-doi-010)? Lựa chọn: (a) chỉ cảnh báo; (b) chặn. Đề xuất (a): có học viên chỉ giao lịch tập; F05b OQ-10 đã để quyết định này cho F06. | Business | ✅ | PO | PO chốt 04/12: (a) chỉ cảnh báo. |
| OQ-04 | Phase có ngày kết thúc dự kiến trước hôm nay (đã qua toàn bộ) có phát hành được không (BR-f06a-phat-hanh-vong-doi-006)? Lựa chọn: (a) từ chối; (b) cho phát hành thành Đang chạy, coach tự kết thúc; (c) phát hành thẳng sang Kết thúc. Đề xuất (a): không còn buổi nào để tập, gần như chắc là nhập nhầm ngày. | Business | ✅ | PO | PO chốt 04/12: (b) cho phát hành, coach tự kết thúc. |
| OQ-05 | Phát hành với ngày bắt đầu từ hôm nay trở về trước khi chương trình còn phase Đang chạy (BR-f06a-phat-hanh-vong-doi-013)? Lựa chọn: (a) phase mới Đã lên lịch và chờ, chạy khi phase trước kết thúc (khớp câu chữ prototype "thấy khi phase 2 kết thúc"); (b) từ chối; (c) tự kết thúc phase trước. Đề xuất (a); (c) trái quy tắc phase không tự kết thúc. Đây là cách hiểu quy tắc 36 của PRD trong trường hợp này. | Business | ✅ | PO | PO chốt 04/12: (b) từ chối; coach kết thúc phase đang chạy trước hoặc lên lịch ngày sau hôm nay. |
| OQ-06 | Trạng thái coaching ảnh hưởng thế nào (BR-f06a-phat-hanh-vong-doi-002, BR-f06a-phat-hanh-vong-doi-018)? Đề xuất: đã kết thúc coaching → không phát hành, phase Đã lên lịch không tự chạy; tạm dừng coaching → phát hành và tự chạy bình thường (tạm dừng phase là việc của F10). Lựa chọn khác: tạm dừng coaching cũng không tự chạy. | Business | ✅ | PO | PO chốt 04/12: theo đề xuất (kết thúc coaching chặn; tạm dừng bình thường). |
| OQ-07 | Kết thúc phase có đòi lý do không (BR-f06a-phat-hanh-vong-doi-023)? Lựa chọn: (a) không, chỉ xác nhận; (b) lý do tuỳ chọn; (c) bắt buộc lý do khi kết thúc sớm. Đề xuất (a): tổng kết phase có kết luận bắt buộc ở F10. | Business | ✅ | PO | PO chốt 04/12: (b) lý do tuỳ chọn, lưu vào lịch sử kết thúc. |
| OQ-08 | Chọn "bắt đầu hôm nay" cho phase kế tiếp mà chồng phase Đã lên lịch sau nữa (BR-f06a-phat-hanh-vong-doi-026)? Lựa chọn: (a) từ chối lựa chọn đó, coach giữ ngày hẹn hoặc dời phase sau nữa trước; (b) đề xuất lùi phase sau nữa (kiểu quy tắc 83 của F10); (c) cho chồng. Đề xuất (a): hiếm gặp, đơn giản. | Business | ✅ | PO | PO chốt 04/12: không từ chối — tự giữ ngày đã hẹn và báo coach. |
| OQ-09 | Có thu hồi phase Đã lên lịch về Nháp không (BR-f06a-phat-hanh-vong-doi-028)? Đề xuất: có, kèm lịch sử — phát hành nhầm ngày là trường hợp thường gặp. Lựa chọn khác: không hỗ trợ. | Business | ✅ | PO | PO chốt 04/12: có. |
| OQ-10 | Sửa phase Đã lên lịch thế nào (BR-f06a-phat-hanh-vong-doi-030)? Lựa chọn: (a) sửa trực tiếp như nháp, vẫn phải đủ buổi để phát hành và không chồng ngày, có lịch sử; (b) phải thu hồi về Nháp rồi phát hành lại; (c) phải tạo phiên bản. Đề xuất (a): học viên chưa thấy nội dung, chưa ai tập. | Business | ✅ | PO | PO chốt 04/12: (a) sửa trực tiếp. |
| OQ-11 | Trước khi có F06b, phase Đang chạy sửa được gì (BR-f06a-phat-hanh-vong-doi-032)? Lựa chọn: (a) không sửa được gì (chỉ đọc), kể cả tên và mục tiêu; (b) cho sửa tên/mục tiêu/ghi chú lịch trực tiếp, nội dung tập chờ F06b. Đề xuất (a); F06b quyết định phần nào đi qua phiên bản. | Business | ✅ | PO | PO chốt 04/12: (a) chỉ đọc; chưa có dữ liệu thật nên không cần chuyển đổi dữ liệu cũ. |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F05a/F05b/F05c — phase Nháp, lịch tuần, buổi, bài, thực đơn, chỉ số check-in, quy tắc chồng ngày, nhân bản | feature | available |
| F03 Thư viện bài tập — video mẫu của bài | feature | available |
| F02 Hồ sơ học viên — trạng thái coaching | feature | available |
| F06b Phiên bản giáo án — mở lại khả năng sửa phase Đang chạy | feature | pending |
| F10 Tạm dừng / Tiếp tục phase | feature | pending |
