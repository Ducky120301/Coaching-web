---
doc-id: 2026-12-01-f05a-phase-buoi-tap
status: completed
---

# Spec: F05a — Phase và buổi tập

## 1. Problem & Why
Coach cần soạn giáo án nhanh cho từng học viên: một phase gồm thông tin chung (tên, ngày bắt đầu, số tuần, mục tiêu), một lịch tuần mẫu lặp lại cho mọi tuần, các buổi tập và bài tập trong từng buổi với liều cụ thể. PRD: `docs/prd/F05-soan-giao-an.md`.

F05 được tách 3 phần: F05a (spec này) — phase, lịch tuần, buổi, bài; F05b — thực đơn, thực phẩm bổ sung, chỉ tiêu, check-in; F05c — nhân bản phase. Phase ở F05 luôn là Nháp; phát hành, điều kiện phát hành, các trạng thái Đã lên lịch/Đang chạy/Kết thúc, phiên bản và lịch sử thao tác thuộc F06. Spec này cũng hiện thực hai điều thư viện bài tập (F03) đã chốt chờ giáo án: giáo án giữ bản chụp bài tập, và bài đang có trong giáo án thì không xoá được.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn tạo phase nháp cho một học viên với tên, ngày bắt đầu, số tuần, số buổi mỗi tuần, mục tiêu và ghi chú lịch tuần, để chuẩn bị giáo án. | BR-f05a-phase-buoi-tap-001, BR-f05a-phase-buoi-tap-002, BR-f05a-phase-buoi-tap-003, BR-f05a-phase-buoi-tap-004, BR-f05a-phase-buoi-tap-005, BR-f05a-phase-buoi-tap-006, BR-f05a-phase-buoi-tap-007, BR-f05a-phase-buoi-tap-008, BR-f05a-phase-buoi-tap-009, BR-f05a-phase-buoi-tap-010, BR-f05a-phase-buoi-tap-011, BR-f05a-phase-buoi-tap-031 |
| US-02 | Là coach, tôi muốn tạo các buổi tập và xếp vào các thứ trong tuần, áp dụng cho mọi tuần của phase. | BR-f05a-phase-buoi-tap-012, BR-f05a-phase-buoi-tap-013, BR-f05a-phase-buoi-tap-014, BR-f05a-phase-buoi-tap-015, BR-f05a-phase-buoi-tap-016, BR-f05a-phase-buoi-tap-017, BR-f05a-phase-buoi-tap-018, BR-f05a-phase-buoi-tap-019 |
| US-03 | Là coach, tôi muốn thêm bài từ thư viện vào buổi với Sets, Reps, RIR/RPE, thời gian nghỉ và ghi chú. | BR-f05a-phase-buoi-tap-020, BR-f05a-phase-buoi-tap-021, BR-f05a-phase-buoi-tap-022, BR-f05a-phase-buoi-tap-023, BR-f05a-phase-buoi-tap-024, BR-f05a-phase-buoi-tap-025, BR-f05a-phase-buoi-tap-026, BR-f05a-phase-buoi-tap-027, BR-f05a-phase-buoi-tap-028, BR-f05a-phase-buoi-tap-034 |
| US-04 | Là coach, tôi muốn lưu nháp không ghi đè thay đổi của nơi khác và xoá được phase nháp. | BR-f05a-phase-buoi-tap-029, BR-f05a-phase-buoi-tap-030 |
| US-05 | Là coach, tôi muốn giáo án không đổi khi thư viện bài tập thay đổi, và thư viện không xoá được bài đang dùng. | BR-f05a-phase-buoi-tap-032, BR-f05a-phase-buoi-tap-033 |

## 3. Business Rules

### Chương trình và phase
- `BR-f05a-phase-buoi-tap-001` — Mỗi học viên có đúng một chương trình; mọi phase của học viên thuộc chương trình đó.
  - ✅ Học viên mới chưa có phase, coach tạo phase đầu tiên → chương trình của học viên có 1 phase
  - ✅ Coach tạo thêm phase thứ hai → cùng chương trình, có 2 phase
- `BR-f05a-phase-buoi-tap-002` — Phase mới tạo luôn ở trạng thái Nháp, và một chương trình có thể có nhiều phase Nháp cùng lúc.
  - ✅ Tạo phase "PPL + Upper" → trạng thái Nháp
  - ✅ Học viên đã có 1 phase nháp, coach tạo thêm phase nháp khác → có 2 phase nháp
- `BR-f05a-phase-buoi-tap-003` — Tên phase là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối.
  - ✅ "PPL + Upper" → lưu được
  - ❌ Tên trống → báo thiếu tên phase
  - ❌ Tên 101 ký tự → không lưu
- `BR-f05a-phase-buoi-tap-004` — Ngày bắt đầu phase là bắt buộc, kể cả ngày trong quá khứ.
  - ✅ Ngày bắt đầu 30/11/2026 → lưu được
  - ✅ Ngày bắt đầu hôm qua → lưu được
  - ❌ Không có ngày bắt đầu → báo thiếu ngày bắt đầu
- `BR-f05a-phase-buoi-tap-005` — Số tuần của phase là số nguyên từ 1 đến 52.
  - ✅ 1 tuần → lưu được
  - ✅ 52 tuần → lưu được
  - ❌ 0 tuần → không lưu
  - ❌ 53 tuần → không lưu
- `BR-f05a-phase-buoi-tap-006` — Tuần thứ n của phase là khối 7 ngày bắt đầu từ ngày (ngày bắt đầu phase + 7×(n−1)), tính theo giờ Việt Nam.
  - ✅ Bắt đầu thứ Ba 10/11 → tuần 1 là 10–16/11, tuần 2 là 17–23/11
  - ❌ Tuần 1 tính từ thứ Hai 09/11 → sai
- `BR-f05a-phase-buoi-tap-007` — Ngày kết thúc của phase là ngày bắt đầu + 7×số tuần − 1.
  - ✅ Bắt đầu 10/11, 4 tuần → kết thúc 07/12
  - ✅ Bắt đầu 29/12/2026, 2 tuần → kết thúc 11/01/2027
  - ❌ Bắt đầu 10/11, 4 tuần mà kết thúc 08/12 → sai
- `BR-f05a-phase-buoi-tap-008` — Khoảng ngày của một phase không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong cùng chương trình.
  - ✅ Phase đã lên lịch kết thúc 07/12, phase nháp mới bắt đầu 08/12 → lưu được
  - ❌ Phase đã lên lịch kết thúc 07/12, phase nháp mới bắt đầu 05/12 → từ chối, báo trùng với phase đó
- `BR-f05a-phase-buoi-tap-009` — Khoảng ngày của các phase Nháp được phép chồng lên nhau.
  - ✅ Hai phase nháp cùng bắt đầu 08/12 → lưu được cả hai
- `BR-f05a-phase-buoi-tap-010` — Mục tiêu phase không bắt buộc và dài tối đa 200 ký tự.
  - ✅ "Recomp · giảm mỡ, tăng cơ" → lưu được
  - ✅ Để trống → lưu được
  - ❌ 201 ký tự → không lưu
- `BR-f05a-phase-buoi-tap-011` — Ghi chú lịch tuần không bắt buộc và dài tối đa 2000 ký tự.
  - ✅ "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper." → lưu được
  - ❌ 2001 ký tự → không lưu
- `BR-f05a-phase-buoi-tap-031` — Coach chỉ tạo và sửa phase cho học viên đang coaching hoặc đang tạm dừng.
  - ✅ Học viên đang tạm dừng → tạo phase nháp được
  - ❌ Học viên đã kết thúc coaching → không tạo được phase
  - ❌ Học viên đã kết thúc coaching, sửa phase nháp cũ → không lưu

### Lịch tuần và buổi tập
- `BR-f05a-phase-buoi-tap-012` — Số buổi mỗi tuần của phase là số nguyên từ 1 đến 7.
  - ✅ 4 buổi mỗi tuần → lưu được
  - ❌ 0 buổi → không lưu
  - ❌ 8 buổi → không lưu
- `BR-f05a-phase-buoi-tap-013` — Phase có một lịch tuần mẫu áp dụng y hệt cho mọi tuần của phase.
  - ✅ Push thứ Hai, Pull thứ Ba, phase 4 tuần → cả 4 tuần đều Push thứ Hai, Pull thứ Ba
- `BR-f05a-phase-buoi-tap-014` — Mỗi thứ trong lịch tuần mẫu có tối đa một buổi.
  - ✅ Thứ Sáu có buổi Legs → lưu được
  - ❌ Thứ Hai có cả Push và Pull → không lưu
- `BR-f05a-phase-buoi-tap-015` — Mỗi buổi được xếp vào tối đa một thứ; xếp buổi sang thứ khác thì thứ cũ trở thành ngày nghỉ.
  - ✅ Push đang ở thứ Hai, xếp Push sang thứ Năm → thứ Năm là Push, thứ Hai là ngày nghỉ
  - ❌ Push vừa ở thứ Hai vừa ở thứ Năm → không lưu
- `BR-f05a-phase-buoi-tap-016` — Phase nháp lưu được khi số buổi đã xếp ngày khác số buổi mỗi tuần, khi có buổi chưa xếp ngày, hoặc khi có buổi chưa có bài.
  - ✅ 4 buổi mỗi tuần, mới xếp 3 buổi vào ngày → lưu được, buổi còn lại là chưa xếp ngày
  - ✅ Buổi Upper chưa có bài → lưu được
- `BR-f05a-phase-buoi-tap-017` — Tên buổi là bắt buộc và dài tối đa 100 ký tự.
  - ✅ Buổi "Legs" → lưu được
  - ❌ Buổi không có tên → báo thiếu tên buổi
  - ❌ Tên buổi 101 ký tự → không lưu
- `BR-f05a-phase-buoi-tap-018` — Kiểu buổi không bắt buộc; nếu có thì thuộc một trong PUSH, PULL, LEGS, UPPER, LOWER, FULL BODY, POS, ANT, ARMS, CHEST + BACK, SHOULDERS + ARMS, GLUTES, QUADS.
  - ✅ Kiểu LEGS → lưu được
  - ✅ Không chọn kiểu → lưu được
  - ❌ Kiểu "CARDIO" → không lưu
- `BR-f05a-phase-buoi-tap-019` — Xoá một buổi thì bỏ buổi đó cùng các bài trong buổi, và thứ đang xếp buổi đó trở thành ngày nghỉ.
  - ✅ Xoá Legs đang ở thứ Sáu → không còn buổi Legs, thứ Sáu là ngày nghỉ
  - ❌ Thứ Sáu vẫn trỏ tới buổi Legs đã xoá → sai

### Bài tập trong buổi
- `BR-f05a-phase-buoi-tap-020` — Bài tập thêm vào buổi phải là bài đang không ẩn trong thư viện bài tập của coach.
  - ✅ Thêm "Hack Squat" đang không ẩn → thêm được
  - ❌ Thêm bài đang ẩn → không thêm được
- `BR-f05a-phase-buoi-tap-021` — Một bài tập được xuất hiện nhiều lần trong cùng một buổi, mỗi lần với liều và ghi chú riêng.
  - ✅ Squat 3 sets 6–8 và Squat 2 sets 10–12 trong cùng buổi → lưu cả hai
- `BR-f05a-phase-buoi-tap-022` — Các bài trong buổi có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu.
  - ✅ Đưa bài thứ 3 lên vị trí thứ 2 rồi lưu → mở lại thấy đúng thứ tự mới
- `BR-f05a-phase-buoi-tap-023` — Sets của bài trong giáo án là một trong 1, 2, 3, 4, 5, 6.
  - ✅ 3 sets → lưu được
  - ❌ 7 sets → không lưu
- `BR-f05a-phase-buoi-tap-024` — Reps của bài trong giáo án là một trong 5–6, 6–8, 8–10, 8–12, 8–20, 10–12, 10–15, 12–15, 15–20, 20–30, AMRAP.
  - ✅ 8–10 → lưu được
  - ✅ AMRAP → lưu được
  - ✅ 10–15, 8–20 → lưu được (PO bổ sung 2026-12-27)
  - ❌ 10–14 → không lưu
- `BR-f05a-phase-buoi-tap-025` — RIR của bài trong giáo án là một trong 0, 1, 2, 3, 4, 0–1, 1–2, 2–3.
  - ✅ RIR 1–2 → lưu được
  - ❌ RIR 5 → không lưu
- `BR-f05a-phase-buoi-tap-026` — RPE của bài luôn bằng 10 − RIR, áp dụng cho từng đầu của khoảng; nhập một chỉ số thì chỉ số còn lại tự tính.
  - ✅ RIR 2 → RPE 8
  - ✅ RIR 1–2 → RPE 8–9
  - ✅ Nhập RPE 9–10 → RIR 0–1
  - ❌ Lưu RIR 2 cùng RPE 9 → không lưu được
- `BR-f05a-phase-buoi-tap-027` — Thời gian nghỉ của bài trong giáo án là một trong 45, 60, 90, 120, 150, 180, 240 giây.
  - ✅ 90 giây → lưu được
  - ❌ 100 giây → không lưu
- `BR-f05a-phase-buoi-tap-028` — Ghi chú của bài trong buổi không bắt buộc và dài tối đa 500 ký tự.
  - ✅ "Ghế dốc lên 30°" → lưu được
  - ❌ 501 ký tự → không lưu
- `BR-f05a-phase-buoi-tap-034` — Bài mới thêm vào buổi nhận liều mặc định của bài trong thư viện theo từng giá trị Sets/Reps/RIR/nghỉ nếu giá trị đó thuộc danh sách của giáo án; giá trị còn lại lấy mặc định 3 sets, 8–10 reps, RIR 1–2, nghỉ 120 giây.
  - ✅ Bài có liều mặc định 3 sets, 10–12 reps, RIR 1–2, nghỉ 90 giây → bài mới 3 sets, 10–12, RIR 1–2, 90 giây
  - ✅ Bài có liều mặc định 8 sets, 10–14 reps, RIR 1, nghỉ 100 giây → bài mới 3 sets, 8–10, RIR 1, 120 giây
  - ✅ Bài chưa có liều mặc định → bài mới 3 sets, 8–10, RIR 1–2, 120 giây

### Lưu nháp và xoá
- `BR-f05a-phase-buoi-tap-029` — Bản lưu dựa trên một phiên bản phase đã cũ (phase vừa được lưu ở nơi khác) bị từ chối.
  - ✅ Mở phase, sửa, lưu → lưu được
  - ❌ Hai nơi cùng mở một phase; nơi thứ nhất lưu xong, nơi thứ hai lưu → từ chối, báo tải lại; bản của nơi thứ nhất được giữ
- `BR-f05a-phase-buoi-tap-030` — Coach xoá được phase Nháp; phase đã xoá không còn trong chương trình của học viên.
  - ✅ Xoá phase nháp "Thử PPL" → chương trình không còn phase đó

### Thư viện bài tập và giáo án
- `BR-f05a-phase-buoi-tap-032` — Bài trong buổi giữ bản chụp thông tin bài lúc thêm (tên, nhóm cơ, dụng cụ, link video); sửa, đổi tên hay ẩn bài trong thư viện không làm đổi giáo án.
  - ✅ Đổi tên bài trong thư viện → giáo án vẫn hiện tên cũ
  - ✅ Ẩn bài trong thư viện → bài vẫn còn trong giáo án đã có
  - ❌ Đổi link video trong thư viện mà giáo án hiện video mới → sai
- `BR-f05a-phase-buoi-tap-033` — Bài tập đang có trong ít nhất một phase của coach (kể cả phase Nháp) thì không xoá được khỏi thư viện, chỉ ẩn được.
  - ✅ Xoá bài không nằm trong phase nào → xoá được
  - ❌ Xoá "Hack Squat" đang có trong phase nháp của học viên A → từ chối, gợi ý ẩn
  - ✅ Xoá phase nháp duy nhất có "Hack Squat", rồi xoá bài → xoá được

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f05a-phase-buoi-tap-001` (Performance) — Mở và lưu một phase 52 tuần, 7 buổi, mỗi buổi 12 bài có p95 < 500 ms.
- `NFR-f05a-phase-buoi-tap-002` (Security) — Coach chỉ truy cập chương trình và phase của học viên mình; học viên không truy cập được chức năng soạn giáo án.
- `NFR-f05a-phase-buoi-tap-003` (Data safety) — Coach rời đi khi còn thay đổi chưa lưu thì được hỏi xác nhận trước khi bỏ thay đổi (PRD §6).

## 5. Out of Scope
- Thực đơn, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in (F05b); nhân bản phase (F05c).
- Phát hành và điều kiện phát hành (quy tắc 34, 35 của PRD F05), chuyển trạng thái Đã lên lịch/Đang chạy/Kết thúc, phiên bản giáo án, lịch sử thao tác (F06). Ràng buộc chồng ngày với phase Đã lên lịch/Đang chạy có hiệu lực khi F06 tạo ra các phase đó.
- Soạn riêng từng tuần, tuần deload, periodization tự động; superset/giant-set có cấu trúc (ghi vào ghi chú).
- Hai buổi trong cùng một ngày; tự động lưu.
- Học viên xem giáo án (F11).

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Chia F05 thế nào? | Business | ✅ | PO | 3 spec F05a → F05b → F05c; quy tắc 34, 35 của PRD F05 sang F06 (2026-12-01) |
| OQ-02 | Lịch tuần mẫu hay soạn từng tuần? | Business | ✅ | PO | Một lịch tuần mẫu lặp lại (2026-12-01) |
| OQ-03 | Một buổi nhiều thứ? | Business | ✅ | PO | Buổi ≤ 1 thứ, thứ ≤ 1 buổi (2026-12-01) |
| OQ-04 | Giới hạn liều? | Business | ✅ | PO | Theo danh sách giá trị của prototype (2026-12-01) |
| OQ-05 | Liều mặc định thư viện ngoài danh sách? | Business | ✅ | PO | Lấy từng giá trị hợp lệ, còn lại mặc định giáo án (2026-12-01) |
| OQ-06 | Chồng ngày (quy tắc 33 của PRD F05) khi chỉ có nháp? | Business | ✅ | PO | Chỉ chặn với phase đã phát hành; nháp không chặn nhau (2026-12-01) |
| OQ-07 | Số tuần tối đa? | Business | ✅ | PO | 1–52 (2026-12-01) |
| OQ-08 | Số chương trình / nháp, xoá nháp? | Business | ✅ | PO | 1 chương trình, nhiều nháp, xoá được nháp (2026-12-01) |
| OQ-09 | Trạng thái học viên? | Business | ✅ | PO | Đang coaching + Tạm dừng được, Đã kết thúc không (2026-12-01) |
| OQ-10 | Bài lặp trong buổi? | Business | ✅ | PO | Được (2026-12-01) |
| OQ-11 | Độ dài tên phase/buổi (100), mục tiêu (200), ghi chú lịch (2000), ghi chú bài (500), nhóm cơ chính, thời lượng dự kiến | Business | ❌ | PO | PO duyệt các giới hạn đề xuất (2026-12-01). Nhóm cơ chính (≤ 200) và thời lượng dự kiến (Khoảng 45/60/75 phút) là thông tin tham khảo của buổi, chi tiết ở tech-design |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F02 Hồ sơ học viên (học viên, trạng thái coaching) | feature | available |
| F03 Thư viện bài tập (bài, liều mặc định, điểm cắm "đang dùng") | feature | available |
| F06 Phát hành — tạo phase Đã lên lịch/Đang chạy cho quy tắc chồng ngày | feature | pending |
