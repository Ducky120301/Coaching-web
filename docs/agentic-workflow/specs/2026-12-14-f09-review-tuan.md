---
doc-id: 2026-12-14-f09-review-tuan
status: completed
---

# Spec: F09 — Review tuần (học viên nộp, coach xử lý)

## 1. Problem & Why
Báo cáo tuần hiện gửi qua chat nên dễ thất lạc và không đối chiếu được với số liệu gốc. F09 cho học viên nộp review gắn đúng một tuần của phase: mức stress, ghi chú, link Google Drive ảnh bốn góc và video form theo bài, kèm số liệu tuần tự tổng hợp từ nhật ký và check-in (F12). Coach mở đúng tuần cần review, đối chiếu chỉ tiêu với thực tế trên bản chụp số liệu lúc nộp, rồi phản hồi theo tuần hoặc theo bài, hoặc yêu cầu học viên bổ sung. Mọi lần nộp lại đều được giữ để đối chiếu. Học viên xem hạn, trạng thái, phản hồi và yêu cầu bổ sung ở phần Tiến độ.

PRD gốc: `docs/prd/F09-review-tuan.md` (rule 50–58, 78, 85). Gồm HV05 (học viên nộp review), AD06 (coach xử lý review) và phần "Review các tuần", "Phản hồi của coach" của HV07 Tiến độ. Ba góc nhìn Product, Developer, Tester đã soát ngày 14/12/2026; PO uỷ quyền chốt mọi câu hỏi theo đề xuất (mục 6).

Quy ước chung: mọi ngày giờ theo giờ Việt Nam, so tới từng giây. "Tuần n" của một phase là tuần thứ n theo lịch phase (7 ngày tập, mốc tuần lùi theo ngày tạm dừng — F10). "Ngày cuối tuần" là ngày cuối của tuần theo lịch đó. "Review" là review của một học viên cho một tuần của một phase; mỗi lần nộp tạo một "bản" (bản 1, bản 2…). Trạng thái review: Đã nộp, Đã xem, Cần bổ sung, Đã phản hồi. "Buổi dự kiến của tuần" là các buổi học viên thấy trong lịch ở các ngày của tuần (đã tính buổi dời — F11).

Ví dụ chuẩn: học viên "Hoàng Minh Đức", Phase 2 "Accumulation 2" bắt đầu thứ Ba 10/11/2026, 4 tuần; tuần 1 = 10–16/11, tuần 2 = 17–23/11, tuần 3 = 24–30/11, tuần 4 = 01–07/12. Lịch tuần: thứ Ba Pull, thứ Tư Push, thứ Năm Posterior, thứ Sáu nghỉ, thứ Bảy Pull 2, Chủ nhật Push 2, thứ Hai nghỉ. Hôm nay 23/11/2026.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là học viên, tôi muốn nộp review gắn đúng tuần kèm stress, ghi chú và link Drive, để coach có đủ thông tin đánh giá tuần tập | BR-f09-review-tuan-001, BR-f09-review-tuan-002, BR-f09-review-tuan-003, BR-f09-review-tuan-004, BR-f09-review-tuan-005, BR-f09-review-tuan-006, BR-f09-review-tuan-007, BR-f09-review-tuan-008, BR-f09-review-tuan-009, BR-f09-review-tuan-010, BR-f09-review-tuan-011, BR-f09-review-tuan-012, BR-f09-review-tuan-013, BR-f09-review-tuan-014, BR-f09-review-tuan-015 |
| US-02 | Là học viên, tôi muốn lưu nháp và nộp lại bản mới, để không mất phần đã điền và sửa được sai sót trước khi coach chốt | BR-f09-review-tuan-016, BR-f09-review-tuan-017, BR-f09-review-tuan-018, BR-f09-review-tuan-019, BR-f09-review-tuan-020, BR-f09-review-tuan-021, BR-f09-review-tuan-022, BR-f09-review-tuan-023 |
| US-03 | Là học viên, tôi muốn thấy hạn, trạng thái, nhãn trễ, phản hồi và yêu cầu bổ sung của coach, để biết mình cần làm gì tiếp | BR-f09-review-tuan-024, BR-f09-review-tuan-025, BR-f09-review-tuan-026, BR-f09-review-tuan-027 |
| US-04 | Là coach, tôi muốn xem số liệu tuần chụp lúc nộp, so với chỉ tiêu và tuần trước, để đánh giá đúng thứ học viên đã báo cáo | BR-f09-review-tuan-028, BR-f09-review-tuan-029, BR-f09-review-tuan-030, BR-f09-review-tuan-031, BR-f09-review-tuan-032, BR-f09-review-tuan-033, BR-f09-review-tuan-034, BR-f09-review-tuan-035, BR-f09-review-tuan-036, BR-f09-review-tuan-037, BR-f09-review-tuan-038 |
| US-05 | Là coach, tôi muốn phản hồi theo tuần hoặc theo bài, ghi chú nội bộ, đánh dấu link, hoặc yêu cầu bổ sung có gợi ý, để xử lý review nhanh và rõ | BR-f09-review-tuan-039, BR-f09-review-tuan-040, BR-f09-review-tuan-041, BR-f09-review-tuan-042, BR-f09-review-tuan-043, BR-f09-review-tuan-044, BR-f09-review-tuan-045, BR-f09-review-tuan-046, BR-f09-review-tuan-047, BR-f09-review-tuan-048, BR-f09-review-tuan-049, BR-f09-review-tuan-050, BR-f09-review-tuan-051, BR-f09-review-tuan-052, BR-f09-review-tuan-053, BR-f09-review-tuan-054, BR-f09-review-tuan-060 |
| US-06 | Là coach, tôi muốn đặt hạn review riêng cho từng học viên, để khớp với nhịp làm việc của học viên đó | BR-f09-review-tuan-055, BR-f09-review-tuan-056 |
| US-07 | Là coach, tôi muốn việc "Review chờ xem" dẫn đúng review và hoạt động gần đây đủ các lần nộp, để không bỏ sót | BR-f09-review-tuan-057, BR-f09-review-tuan-058, BR-f09-review-tuan-059 |

## 3. Business Rules

### Tuần có review và hạn
- `BR-f09-review-tuan-001` — Review chỉ có cho tuần 1 tới tuần cuối theo số tuần của phase ở trạng thái Đang chạy, Tạm dừng hoặc Đã kết thúc. _(Thêm mới)_
  - ✅ Phase 2 Đang chạy, tuần 2 = 17–23/11 → tuần 2 có review
  - ✅ Phase 2 Đã kết thúc, tuần 4 chưa nộp → tuần 4 có review
  - ❌ Phase 2 có 4 tuần, đang chạy quá ngày kết thúc dự kiến, nộp review "tuần 5" → từ chối
  - ❌ Phase 3 Đã lên lịch, nộp review tuần 1 → từ chối
- `BR-f09-review-tuan-002` — Ngày cuối của tuần chứa ngày phase kết thúc là ngày phase kết thúc. _(Thêm mới)_
  - ✅ Coach kết thúc Phase 2 ngày 03/12 (trong tuần 4 = 01–07/12) → ngày cuối tuần 4 là 03/12, hạn mặc định 03/12 23:59:59
- `BR-f09-review-tuan-003` — Tuần bắt đầu sau ngày phase kết thúc không có review. _(Thêm mới)_
  - ✅ Phase 2 kết thúc ngày 20/11 (trong tuần 2) → tuần 1 và tuần 2 có review
  - ❌ Phase 2 kết thúc ngày 20/11, nộp review tuần 3 → từ chối
- `BR-f09-review-tuan-004` — Học viên nộp được review của một tuần kể từ ngày cuối của tuần đó. _(Thêm mới — PRD rule 52)_
  - ✅ 00:00 ngày 23/11, nộp review tuần 2 → nhận
  - ✅ Tuần 2 có tạm dừng 19–20/11 nên kết thúc 25/11, nộp ngày 25/11 → nhận
  - ✅ Tuần 2 chưa nộp, ngày 30/11 nộp review tuần 3 → nhận
  - ✅ Phase 2 đang Tạm dừng từ 26/11, nộp review tuần 2 đã kết thúc 23/11 → nhận
  - ❌ 23:59 ngày 22/11, nộp review tuần 2 → từ chối
  - ❌ Tuần 2 có tạm dừng 19–20/11 nên kết thúc 25/11, nộp ngày 23/11 → từ chối
- `BR-f09-review-tuan-005` — Hạn review mặc định là 23:59:59 ngày cuối tuần. _(Thêm mới — PRD rule 50)_
  - ✅ Tuần 2 kết thúc 23/11, học viên không có hạn riêng → hạn 23/11 23:59:59
  - ✅ Tuần 2 kết thúc 25/11 do tạm dừng → hạn 25/11 23:59:59
- `BR-f09-review-tuan-006` — Hạn review của học viên có hạn riêng là ngày cuối tuần cộng số ngày của hạn riêng, vào giờ và phút của hạn riêng, giây 59. _(Thêm mới — PRD rule 50)_
  - ✅ Đức có hạn riêng "1 ngày sau, 23:59", tuần 2 kết thúc 23/11 → hạn 24/11 23:59:59
  - ✅ Đức có hạn riêng "0 ngày sau, 20:00" → hạn tuần 2 là 23/11 20:00:59
  - ✅ Học viên "Lê Thu Hà" không có hạn riêng → hạn tuần 2 của Hà vẫn 23/11 23:59:59
- `BR-f09-review-tuan-007` — Hạn của một review được chốt vào lúc nộp bản 1. _(Thêm mới)_
  - ✅ Bản 1 tuần 2 nộp 24/11 08:00 với hạn 23/11 23:59:59, sau đó coach đặt hạn riêng "1 ngày sau, 23:59" → review tuần 2 vẫn hạn 23/11 23:59:59
  - ✅ Coach đặt hạn riêng "1 ngày sau, 23:59" trước khi tuần 3 được nộp → tuần 3 hạn 01/12 23:59:59
- `BR-f09-review-tuan-008` — Review có bản 1 nộp sau hạn của review bị gắn nhãn Trễ và vẫn được nhận. _(Thêm mới — PRD rule 51)_
  - ✅ Hạn 23/11 23:59:59, bản 1 nộp 23/11 23:59:59 → không Trễ
  - ✅ Hạn 23/11 23:59:59, bản 1 nộp 24/11 00:00:00 → nhận, Trễ
  - ✅ Bản 1 nộp 24/11 08:00 → nhận, Trễ
- `BR-f09-review-tuan-009` — Nhãn Trễ của review chỉ xét bản 1; các bản nộp lại không đổi nhãn. _(Thêm mới)_
  - ✅ Bản 1 nộp đúng hạn, coach yêu cầu bổ sung, bản 2 nộp 26/11 → review không Trễ
  - ✅ Bản 1 nộp trễ, bản 2 nộp lại → review vẫn Trễ

### Nội dung bản nộp
- `BR-f09-review-tuan-010` — Bản nộp phải có mức stress tuần là số nguyên từ 1 đến 10. _(Thêm mới)_
  - ✅ Stress 4, không ghi chú, không link → nhận
  - ❌ Không có stress → từ chối
  - ❌ Stress 0 → từ chối; ❌ stress 11 → từ chối; ❌ stress 4,5 → từ chối
- `BR-f09-review-tuan-011` — Ghi chú cho coach trong bản nộp và nháp dài tối đa 2000 ký tự. _(Thêm mới)_
  - ✅ Ghi chú "Push 2 chủ nhật hết giờ nên còn 2 bài." → lưu
  - ❌ Ghi chú 2001 ký tự → từ chối
- `BR-f09-review-tuan-012` — Link ảnh và link video trong bản nộp và nháp phải là địa chỉ http hoặc https có tên miền đúng là drive.google.com hoặc docs.google.com. _(Thêm mới — PRD rule 78)_
  - ✅ https://drive.google.com/drive/folders/1aX → lưu
  - ✅ https://docs.google.com/document/d/7Qp → lưu
  - ✅ http://drive.google.com/file/d/7Qp/view → lưu
  - ❌ https://facebook.com/abc → từ chối
  - ❌ https://drive.google.com.evil.com/x → từ chối
  - ❌ https://evil.com/?u=drive.google.com → từ chối
  - ❌ ftp://drive.google.com/x → từ chối
  - ❌ Nháp có link https://facebook.com/abc → từ chối
- `BR-f09-review-tuan-013` — Mỗi link ảnh hoặc video trong review dài tối đa 2048 ký tự. _(Thêm mới)_
  - ✅ Link Drive 300 ký tự → lưu
  - ❌ Link 2049 ký tự → từ chối
- `BR-f09-review-tuan-014` — Video form chỉ gắn được với bài có trong các buổi dự kiến của tuần đó. _(Thêm mới)_
  - ✅ Video form cho Incline dumbbell press, bài có trong buổi Push 2 tuần 2 → lưu
  - ❌ Video cho Squat, bài không có trong buổi nào của tuần 2 → từ chối
- `BR-f09-review-tuan-015` — Mỗi bài có tối đa một link video form trong một bản nộp hoặc nháp. _(Thêm mới)_
  - ✅ Một link cho Incline dumbbell press và một link cho Lat pulldown → lưu
  - ❌ Hai link video cho Incline dumbbell press → từ chối

### Nháp và nộp lại
- `BR-f09-review-tuan-016` — Học viên lưu nháp được stress, ghi chú và link của review một tuần kể từ ngày cuối của tuần đó, không cần stress; nháp được giữ trên máy chủ cho lần mở sau. _(Thêm mới)_
  - ✅ Ngày 23/11 lưu nháp tuần 2 với stress 4 và link ảnh, mở trên máy khác → thấy stress 4 và link đó
  - ✅ Lưu nháp chỉ có ghi chú → lưu
  - ❌ Ngày 21/11 lưu nháp tuần 2 → từ chối
- `BR-f09-review-tuan-017` — Học viên lưu nháp được cho tuần chưa có bản nộp và cho review đang Đã nộp, Đã xem hoặc Cần bổ sung; review Đã phản hồi không lưu nháp được. _(Thêm mới)_
  - ✅ Review tuần 2 Cần bổ sung, học viên sửa link rồi lưu nháp → lưu, review vẫn Cần bổ sung
  - ✅ Review tuần 2 Đã xem, lưu nháp → lưu, review vẫn Đã xem
  - ❌ Review tuần 1 Đã phản hồi, lưu nháp → từ chối
- `BR-f09-review-tuan-018` — Nộp một bản mới xoá nháp của review đó. _(Thêm mới)_
  - ✅ Có nháp stress 4, nộp bản 1 với stress 5 → không còn nháp, bản 1 stress 5
- `BR-f09-review-tuan-019` — Nháp không phải bản nộp: coach không thấy nội dung nháp, và tuần chỉ có nháp vẫn chưa được nộp. _(Thêm mới)_
  - ✅ Tuần 2 chỉ có nháp → coach thấy tuần 2 chưa nộp, không thấy nội dung nháp
  - ✅ Tuần 2 chỉ có nháp, đã qua hạn → chưa có nhãn Trễ
  - ❌ Tuần 2 chỉ có nháp được tính vào "Review chờ xem" → sai
- `BR-f09-review-tuan-020` — Học viên có trạng thái coaching Đã kết thúc không lưu nháp, nộp hay nộp lại review, vẫn xem được review đã có. _(Thêm mới)_
  - ❌ Học viên Đã kết thúc coaching, nộp review tuần 4 → từ chối
  - ❌ Học viên Đã kết thúc coaching, lưu nháp → từ chối
  - ✅ Học viên Đã kết thúc coaching xem review tuần 2 và phản hồi của coach → thấy đủ
  - ✅ Học viên Tạm dừng coaching → nộp được
- `BR-f09-review-tuan-021` — Mỗi học viên có tối đa một review cho mỗi tuần của mỗi phase; mỗi lần nộp thêm một bản đánh số tiếp theo vào review của tuần đó. _(Thêm mới — PRD rule 57)_
  - ✅ Nộp lần đầu tuần 2 → review tuần 2 có bản 1
  - ✅ Nộp lại tuần 2 → review tuần 2 có bản 1 và bản 2, vẫn một review
- `BR-f09-review-tuan-022` — Bản đã nộp không thay đổi nội dung (stress, ghi chú, link) và thời điểm nộp; coach xem được mọi bản của review. _(Thêm mới — PRD rule 57)_
  - ✅ Coach xem review tuần 2 → thấy bản 1 và bản 2, mỗi bản giữ nội dung và thời điểm nộp của nó
  - ❌ Học viên sửa trực tiếp ghi chú của bản 1 đã nộp → từ chối, thay đổi phải nộp thành bản mới
- `BR-f09-review-tuan-023` — Học viên nộp lại được review đang Đã nộp, Đã xem hoặc Cần bổ sung; bản mới đưa review về Đã nộp. _(Thêm mới — PRD rule 57)_
  - ✅ Review Đã xem, học viên dán sai link, nộp lại → bản 2, review Đã nộp
  - ✅ Review Cần bổ sung, học viên sửa link, nộp lại → bản 2, review Đã nộp
  - ✅ Review Đã nộp, học viên nộp lại ngay → bản 2, review Đã nộp
  - ❌ Review Đã phản hồi, học viên nộp lại → từ chối
  - ❌ Học viên lưu nháp khi review Cần bổ sung, coach phản hồi chốt, học viên nộp nháp đó → từ chối

### Học viên xem review
- `BR-f09-review-tuan-024` — Danh sách review của học viên gồm mọi tuần có review của các phase của học viên mà ngày cuối tuần không sau hôm nay, tuần mới nhất trước, mỗi tuần kèm hạn và nhãn Trễ. _(Thêm mới)_
  - ✅ Hôm nay 23/11 → danh sách có tuần 2 (hạn 23/11 23:59:59) rồi tuần 1
  - ✅ Tuần 1 nộp trễ → tuần 1 kèm nhãn Trễ
  - ❌ Ngày 23/11, tuần 3 (24–30/11) có trong danh sách → sai
- `BR-f09-review-tuan-025` — Mỗi tuần trong danh sách của học viên mang trạng thái của review khi đã có bản nộp, Nháp khi chỉ có nháp, và Chưa nộp khi chưa có gì. _(Thêm mới — PRD rule 54)_
  - ✅ Coach mở review tuần 2 vừa nộp → học viên thấy tuần 2 Đã xem
  - ✅ Tuần 2 chỉ có nháp → Nháp
  - ✅ Tuần 2 chưa có nháp hay bản nộp → Chưa nộp
  - ✅ Review tuần 2 Cần bổ sung, học viên đã lưu nháp → vẫn Cần bổ sung
- `BR-f09-review-tuan-026` — Review Đã phản hồi cho học viên thấy nhận xét tuần, nhận xét theo bài và ngày coach phản hồi. _(Thêm mới — PRD rule 55)_
  - ✅ Coach phản hồi tuần 1 ngày 17/11 với nhận xét tuần và nhận xét Incline dumbbell press → học viên thấy cả hai nhận xét, ngày 17/11
- `BR-f09-review-tuan-027` — Review Cần bổ sung cho học viên thấy các mục coach yêu cầu bổ sung. _(Thêm mới — PRD rule 56)_
  - ✅ Coach yêu cầu "Cấp quyền xem video form Incline dumbbell press" → học viên thấy mục đó ở review tuần 2

### Số liệu tuần và bản chụp
- `BR-f09-review-tuan-028` — Số liệu buổi tập của tuần là số buổi Hoàn thành trên số buổi dự kiến, kèm tên và trạng thái các buổi dự kiến chưa Hoàn thành. _(Thêm mới)_
  - ✅ Tuần 2 có 5 buổi dự kiến, 4 Hoàn thành, Push 2 Lưu dở → "4/5", kèm "Push 2 lưu dở"
  - ✅ Posterior Bỏ buổi → Posterior vẫn là buổi dự kiến, kèm "Posterior bỏ buổi"
- `BR-f09-review-tuan-029` — Mỗi chỉ số check-in phase theo dõi (cân nặng, bước, giấc ngủ, tuân thủ tập, tuân thủ ăn) có trung bình tuần chỉ tính trên các ngày có giá trị, kèm số ngày có giá trị trên số ngày của tuần. _(Thêm mới — cách tính F08)_
  - ✅ Cân 7 ngày, trung bình 72,4 kg → "72,4 kg, 7/7 ngày"
  - ✅ Bước có 6 ngày, trung bình 10.840 → "10.840, 6/7 ngày"
  - ✅ Giấc ngủ có 6 ngày, trung bình 7,1 giờ → "7,1 giờ, 6/7 ngày"
  - ✅ Tuân thủ tập có 7 ngày, trung bình 8,6 → "8,6/10, 7/7 ngày"
  - ✅ Tuân thủ ăn có 7 ngày, trung bình 7,9 → "7,9/10, 7/7 ngày"
  - ✅ Không ngày nào có giấc ngủ → giấc ngủ không có trung bình, 0/7 ngày
- `BR-f09-review-tuan-030` — Volume tuần của một bài là tổng kg × reps của các set có đủ kg và reps trong các nhật ký của tuần. _(Thêm mới — cách tính F08)_
  - ✅ Incline dumbbell press 26 kg × 9, 8, 8 → 650 kg
- `BR-f09-review-tuan-031` — Chỉ tiêu trong số liệu tuần lấy từ phiên bản giáo án hiệu lực vào ngày cuối của tuần đó. _(Thêm mới — cách tính F08)_
  - ✅ Phiên bản hiệu lực ngày 23/11 đặt bước 10.000–12.000 → chỉ tiêu bước tuần 2 là 10.000–12.000
  - ✅ Cân nặng có chỉ tiêu coach ghi "Giảm 0,2–0,4 kg/tuần" → nêu nguyên văn
- `BR-f09-review-tuan-032` — Số liệu tuần của review tính trên đủ các ngày của tuần, kể cả ngày cuối tuần khi nộp ngay trong ngày đó. _(Thêm mới)_
  - ✅ Push 2 dời từ Chủ nhật 22/11 sang thứ Hai 23/11, nộp 07:30 ngày 23/11 khi chưa tập → Push 2 vẫn là một trong 5 buổi dự kiến, chưa Hoàn thành
  - ✅ Check-in 23/11 chưa có lúc nộp → cân trung bình tính trên 6/7 ngày
- `BR-f09-review-tuan-033` — Số liệu tuần n được so với tuần n−1 của cùng phase; tuần 1 không có phần so sánh. _(Thêm mới)_
  - ✅ Tuần 2 cân 72,4 kg, tuần 1 cân 72,7 kg → "−0,3 kg so với tuần 1"
  - ✅ Volume Incline dumbbell press tuần 1 648 kg, tuần 2 650 kg → "648 → 650 kg, +0,3%"
  - ✅ Review tuần 1 của Phase 2 → không so với tuần cuối của Phase 1
- `BR-f09-review-tuan-034` — Stress của tuần n−1 trong phần so sánh lấy từ bản nộp mới nhất của review tuần n−1; tuần n−1 chưa nộp thì không có stress so sánh. _(Thêm mới)_
  - ✅ Tuần 1 bản mới nhất stress 5, tuần 2 stress 4 → "4/10" so với "5/10"
  - ✅ Tuần 1 chưa nộp → stress tuần 1 để trống
- `BR-f09-review-tuan-035` — Mỗi bản nộp lưu bản chụp số liệu tuần, phần so sánh và chỉ tiêu tại thời điểm nộp; thay đổi nhật ký, check-in hay giáo án sau đó không đổi bản đã nộp. _(Thêm mới — PRD rule 53)_
  - ✅ Nộp bản 1 rồi sửa check-in 20/11 từ 72,4 thành 71,9 → bản 1 vẫn 72,4
  - ✅ Sau đó nộp bản 2 → bản 2 có 71,9, bản 1 vẫn 72,4
  - ✅ Nộp tuần 2, sau đó sửa check-in tuần 1 → phần so sánh tuần 1 trong bản đã nộp vẫn số cũ
  - ✅ Coach phát hành phiên bản mới đổi chỉ tiêu bước sau khi nộp → bản đã nộp giữ chỉ tiêu cũ
  - ❌ Review đã nộp tự cập nhật theo số liệu mới → sai
- `BR-f09-review-tuan-036` — Bản chụp gồm từng ngày của tuần với buổi tập thực tế (tên buổi, trạng thái nhật ký, tiến độ ghi) và các chỉ số check-in của ngày đó. _(Thêm mới)_
  - ✅ 22/11 Push 2 Lưu dở 3/5 bài, cân 72,2, bước 10.900 → ngày 22/11 có "Push 2, 3/5 bài" và các số đó
  - ✅ 20/11 ngày nghỉ, không nhập bước và giấc ngủ → ngày 20/11 "Nghỉ", bước và giấc ngủ chưa nhập
- `BR-f09-review-tuan-037` — Bản chụp gồm, cho mỗi bài có set trong tuần n hoặc tuần n−1, các set của lần tập gần nhất trong mỗi tuần và volume mỗi tuần. _(Thêm mới)_
  - ✅ Incline dumbbell press tuần 1 "24 kg × 10, 9, 8", tuần 2 "26 kg × 9, 8, 8"
  - ✅ Lat pulldown chỉ có set ở tuần 2 → tuần 1 để trống, không có % thay đổi
- `BR-f09-review-tuan-038` — Học viên xem tuần chưa có bản nộp thấy số liệu tuần tính theo dữ liệu hiện tại. _(Thêm mới)_
  - ✅ Tuần 2 chưa nộp, học viên vừa check-in 23/11 → số liệu tuần 2 tính cả check-in 23/11

### Coach xử lý review
- `BR-f09-review-tuan-039` — Coach mở bản mới nhất của review Đã nộp thì review chuyển sang Đã xem. _(Thêm mới — PRD rule 54)_
  - ✅ Coach mở review tuần 2 Đã nộp → Đã xem
  - ✅ Bản 2 vừa nộp lại (Đã nộp), coach mở bản 2 → Đã xem
  - ❌ Coach mở bản 1 khi bản 2 đang Đã nộp → review vẫn Đã nộp
  - ❌ Coach mở review Cần bổ sung hoặc Đã phản hồi → trạng thái giữ nguyên
  - ❌ Học viên mở review của chính mình → trạng thái giữ nguyên
- `BR-f09-review-tuan-040` — Phản hồi của coach phải có ít nhất một nhận xét không trống, theo tuần hoặc theo bài; ghi chú nội bộ không tính là nhận xét. _(Thêm mới — PRD rule 55)_
  - ✅ Nhận xét tuần và một nhận xét bài → nhận
  - ✅ Chỉ một nhận xét cho Machine shoulder press → nhận
  - ❌ Không có nhận xét nào → từ chối
  - ❌ Nhận xét tuần chỉ có khoảng trắng → từ chối
  - ❌ Chỉ có ghi chú nội bộ "Theo dõi vai trái thêm 2 tuần" → từ chối
- `BR-f09-review-tuan-041` — Nhận xét tuần, mỗi nhận xét theo bài và ghi chú nội bộ dài tối đa 2000 ký tự. _(Thêm mới)_
  - ✅ Nhận xét tuần 500 ký tự → nhận
  - ❌ Nhận xét tuần 2001 ký tự → từ chối
  - ❌ Ghi chú nội bộ 2001 ký tự → từ chối
- `BR-f09-review-tuan-042` — Nhận xét theo bài chỉ cho bài có trong các buổi dự kiến của tuần đó. _(Thêm mới)_
  - ✅ Nhận xét Machine shoulder press, bài có trong tuần 2 → nhận
  - ❌ Nhận xét Squat, bài không có trong tuần 2 → từ chối
- `BR-f09-review-tuan-060` — Mỗi bài có tối đa một nhận xét trong một phản hồi. _(Thêm mới)_
  - ✅ Một nhận xét cho Machine shoulder press và một cho Lat pulldown → nhận
  - ❌ Hai nhận xét cho Machine shoulder press → từ chối
- `BR-f09-review-tuan-043` — Coach phản hồi được review đang Đã nộp, Đã xem hoặc Cần bổ sung; phản hồi chuyển review sang Đã phản hồi. _(Thêm mới — PRD rule 55)_
  - ✅ Review Đã xem, coach gửi nhận xét tuần → Đã phản hồi
  - ✅ Review Cần bổ sung, học viên không nộp lại, coach gửi phản hồi chốt → Đã phản hồi
  - ✅ Học viên Đã kết thúc coaching, review Đã nộp → coach phản hồi được
  - ❌ Review Đã phản hồi, coach gửi thêm phản hồi → từ chối
- `BR-f09-review-tuan-044` — Yêu cầu bổ sung phải có ít nhất một mục. _(Thêm mới — PRD rule 56)_
  - ✅ Một mục "Cấp quyền xem video form Incline dumbbell press" → nhận
  - ✅ Một mục coach tự viết "Quay lại video góc nghiêng" không có trong gợi ý → nhận
  - ❌ Không có mục nào → từ chối
- `BR-f09-review-tuan-045` — Yêu cầu bổ sung có tối đa 10 mục. _(Thêm mới)_
  - ✅ 10 mục → nhận
  - ❌ 11 mục → từ chối, kể cả khi có hơn 10 gợi ý
- `BR-f09-review-tuan-046` — Mỗi mục cần bổ sung không trống và dài tối đa 200 ký tự. _(Thêm mới)_
  - ✅ Mục 120 ký tự → nhận
  - ❌ Mục chỉ có khoảng trắng → từ chối
  - ❌ Mục 201 ký tự → từ chối
- `BR-f09-review-tuan-047` — Coach yêu cầu bổ sung được review đang Đã nộp hoặc Đã xem; yêu cầu chuyển review sang Cần bổ sung. _(Thêm mới — PRD rule 56)_
  - ✅ Review Đã xem, coach yêu cầu "Cấp quyền xem video form" → Cần bổ sung
  - ❌ Review Đã phản hồi, coach yêu cầu bổ sung → từ chối
  - ❌ Review Cần bổ sung, coach yêu cầu bổ sung lần nữa → từ chối
  - ❌ Sau yêu cầu bổ sung review về Đã nộp → sai, phải là Cần bổ sung
- `BR-f09-review-tuan-048` — Gợi ý bổ sung theo dữ liệu hiện tại có một mục thêm check-in cho mỗi ngày của tuần không tạm dừng, không sau hôm nay và chưa có check-in, khi phase theo dõi ít nhất một chỉ số check-in hằng ngày. _(Thêm mới — PRD rule 85)_
  - ✅ Thiếu check-in thứ Sáu 20/11 → gợi ý "Thêm check-in thứ Sáu 20/11"
  - ✅ Học viên đã thêm check-in 20/11 sau khi nộp → không còn gợi ý check-in 20/11
  - ❌ Ngày 19/11 tạm dừng, không check-in → không gợi ý
  - ❌ Phase không theo dõi chỉ số check-in hằng ngày → không gợi ý check-in
- `BR-f09-review-tuan-049` — Gợi ý bổ sung theo dữ liệu hiện tại có một mục ghi nhật ký cho mỗi buổi dự kiến của tuần chưa có nhật ký. _(Thêm mới — PRD rule 85)_
  - ✅ Pull 2 thứ Bảy 21/11 chưa có nhật ký → gợi ý "Ghi nhật ký buổi Pull 2 thứ Bảy 21/11"
  - ❌ Posterior 19/11 Bỏ buổi → không gợi ý
- `BR-f09-review-tuan-050` — Gợi ý bổ sung theo dữ liệu hiện tại có một mục ghi nốt cho mỗi buổi Lưu dở của tuần còn bài chưa có set. _(Thêm mới — PRD rule 85)_
  - ✅ Push 2 Lưu dở 3/5 bài → gợi ý "Ghi nốt 2 bài Push 2"
  - ❌ Pull Hoàn thành 4/5 bài → không gợi ý
- `BR-f09-review-tuan-051` — Gợi ý bổ sung có một mục cấp quyền cho mỗi link của bản mới nhất đang đánh dấu Chưa cấp quyền. _(Thêm mới — PRD rule 85)_
  - ✅ Video Incline dumbbell press đánh dấu Chưa cấp quyền → gợi ý "Cấp quyền xem video form Incline dumbbell press"
  - ✅ Link ảnh bốn góc đánh dấu Chưa cấp quyền → gợi ý "Cấp quyền xem ảnh bốn góc"
  - ❌ Link ảnh đánh dấu Mở được → không gợi ý
- `BR-f09-review-tuan-052` — Coach chỉ đánh dấu được link của bản mới nhất, mỗi link là Mở được hoặc Chưa cấp quyền, ở mọi trạng thái của review. _(Thêm mới)_
  - ✅ Coach đánh dấu link ảnh bản 1 "Mở được", video Incline "Chưa cấp quyền" → lưu
  - ✅ Coach đổi dấu video Incline từ "Chưa cấp quyền" sang "Mở được" khi review đã Đã phản hồi → lưu
  - ❌ Coach đánh dấu link của bản 1 khi đã có bản 2 → từ chối
- `BR-f09-review-tuan-053` — Link của một bản mới nộp ở trạng thái Chưa kiểm tra; dấu đã đặt cho bản cũ giữ nguyên. _(Thêm mới)_
  - ✅ Học viên nộp bản 2 với link video mới → link của bản 2 Chưa kiểm tra, bản 1 vẫn "Chưa cấp quyền"
  - ✅ Bản 2 giữ nguyên link ảnh của bản 1 → link ảnh bản 2 vẫn Chưa kiểm tra
- `BR-f09-review-tuan-054` — Coach không sửa được set, nhật ký, check-in học viên đã ghi hay số liệu trong bản chụp review. _(Thêm mới — PRD rule 58)_
  - ❌ Coach sửa kg một set học viên đã ghi → từ chối
  - ❌ Coach sửa cân nặng check-in 20/11 của học viên → từ chối
  - ✅ Coach thấy số liệu sai → yêu cầu bổ sung để học viên tự sửa và nộp lại

### Hạn riêng
- `BR-f09-review-tuan-055` — Hạn riêng của học viên gồm số ngày sau ngày cuối tuần từ 0 đến 6 và một giờ phút trong ngày. _(Thêm mới — PRD rule 50)_
  - ✅ "1 ngày sau, 23:59" → lưu
  - ✅ "0 ngày sau, 20:00" → lưu
  - ❌ 7 ngày sau → từ chối
  - ❌ −1 ngày → từ chối
- `BR-f09-review-tuan-056` — Học viên không có hạn riêng (hoặc coach đã bỏ hạn riêng) theo hạn mặc định. _(Thêm mới)_
  - ✅ Đức có hạn riêng "1 ngày sau, 23:59", coach bỏ hạn riêng → hạn tuần 3 là 30/11 23:59:59

### Dashboard và hoạt động (thay đổi F08)
- `BR-f09-review-tuan-057` — Review chờ xem của học viên được đếm theo từng phase và tuần, không gộp hai tuần cùng số của hai phase. _(Thay đổi: F08 gộp review chờ xem theo số tuần)_
  - ✅ Tuần 2 Phase 1 và tuần 2 Phase 2 cùng Đã nộp → học viên có 2 review chờ xem
  - ✅ Tuần 2 và tuần 3 cùng Phase 2 Đã nộp → 2 review chờ xem (tuần 2, 3)
- `BR-f09-review-tuan-058` — Việc "Review chờ xem" của học viên đưa coach tới review Đã nộp có bản mới nhất nộp sớm nhất. _(Thay đổi: F08 đưa coach tới hồ sơ học viên)_
  - ✅ Tuần 2 bản mới nhất nộp 23/11, tuần 3 nộp 30/11, cùng Đã nộp → coach được đưa tới review tuần 2
- `BR-f09-review-tuan-059` — Hoạt động gần đây của học viên có một hoạt động cho mỗi bản nộp, mỗi lần coach phản hồi và mỗi lần coach yêu cầu bổ sung; lưu nháp không là hoạt động. _(Thay đổi: F08 chỉ ghi lần nộp gần nhất và lần xử lý gần nhất của coach)_
  - ✅ Nộp bản 1 23/11, coach yêu cầu bổ sung 24/11, nộp bản 2 25/11, coach phản hồi 26/11 → 4 hoạt động, mới nhất trước
  - ✅ Học viên nộp review tuần 1 ngày 17/11, lưu nháp tuần 2 ngày 23/11 → hoạt động gần nhất của học viên vẫn là nộp review tuần 1

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f09-review-tuan-001` (Security) — Học viên chỉ xem, lưu nháp và nộp review của chính mình; review, phase và tuần của học viên khác coi như không tồn tại; coach chỉ xem và xử lý review của học viên mình phụ trách; tài khoản coach không dùng được chức năng của học viên và ngược lại.
- `NFR-f09-review-tuan-002` (Security) — Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của review, dấu Mở được / Chưa cấp quyền của link, ghi chú hồ sơ nội bộ hay mục tiêu phase tiếp theo.
- `NFR-f09-review-tuan-003` (Data) — Bản chụp của mỗi bản nộp đủ để hiển thị lại toàn bộ số liệu tuần, phần so sánh, theo ngày và theo bài mà không đọc dữ liệu gốc.
- `NFR-f09-review-tuan-004` (Consistency) — Hai lần nộp đồng thời cho cùng một tuần không tạo hai review; lệnh nộp lại, phản hồi, yêu cầu bổ sung hay đánh dấu link dựa trên một bản không còn là bản mới nhất bị từ chối.
- `NFR-f09-review-tuan-005` (Audit) — Gửi phản hồi, yêu cầu bổ sung và đổi hạn riêng ghi người thực hiện và thời điểm.
- `NFR-f09-review-tuan-006` (Performance) — API p95 dưới 500 ms; riêng nộp review (tính bản chụp) p95 dưới 1 giây.

## 5. Out of Scope
- Upload ảnh/video lên hệ thống; học viên tự cấp quyền Drive (PRD).
- Chat qua lại trong review; sửa hoặc thu hồi phản hồi đã gửi; phản hồi nhiều lần.
- Email hay thông báo đẩy cho học viên khi coach phản hồi / yêu cầu bổ sung — học viên tự xem ở phần Tiến độ.
- Phần còn lại của HV07 Tiến độ: thẻ các phase, biểu đồ "Trung bình theo tuần", "Thay đổi giáo án" (phần F08 phía học viên, làm sau). F09 chỉ làm "Review các tuần" và "Phản hồi của coach" (kết luận phase hiển thị theo rule đã có của F10).
- Tiến triển bài dạng "24 → 26 kg" / "+3 reps tổng" của prototype — thay bằng volume và % thay đổi theo cách tính F08.
- Review cho ngày quá hạn sau tuần cuối của phase đang chạy.
- Tự cập nhật giáo án từ phản hồi (lựa chọn "Cập nhật giáo án từ tuần sau" chỉ là lối tắt sang soạn giáo án — UI, xem tech-design).
- Coach sửa số liệu học viên (PRD rule 58).
- Lưu nháp trước ngày cuối tuần.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Sau yêu cầu bổ sung review ở trạng thái nào (PRD "Cần bổ sung" vs prototype "về Đã nộp")? | Business | ✅ | PO | Cần bổ sung, theo PRD và dữ liệu F08 (BR-f09-review-tuan-047) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-02 | Phần nào của HV07 Tiến độ thuộc F09? | Business | ✅ | PO | Chỉ "Review các tuần" và "Phản hồi của coach" (kèm kết luận phase F10); phần còn lại để sau (BR-f09-review-tuan-024, BR-f09-review-tuan-026) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-03 | "Lưu nháp" lưu ở đâu, khi nào, coach có thấy, nộp xong nháp ra sao? | Business | ✅ | PO | Lưu máy chủ từ ngày cuối tuần, cả khi đã có bản nộp (trừ Đã phản hồi), coach không thấy, nộp bản mới xoá nháp (BR-f09-review-tuan-016 … BR-f09-review-tuan-019) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-04 | Nộp lại được khi nào? | Business | ✅ | PO | Khi Đã nộp, Đã xem, Cần bổ sung; không khi Đã phản hồi (BR-f09-review-tuan-023) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-05 | Nhãn Trễ xét bản nào, hạn đổi sau khi nộp thì sao? | Business | ✅ | PO | Chỉ bản 1; hạn chốt lúc nộp bản 1 (BR-f09-review-tuan-007, BR-f09-review-tuan-009) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-06 | Hạn riêng "thứ Hai 23:59" biểu diễn thế nào khi tuần phase không gắn thứ? | Business | ✅ | PO | Số ngày sau ngày cuối tuần (0–6) + giờ phút (BR-f09-review-tuan-006, BR-f09-review-tuan-055) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-07 | Coach phản hồi được khi review Cần bổ sung? Phản hồi nhiều lần? | Business | ✅ | PO | Được phản hồi khi Cần bổ sung; không phản hồi thêm sau Đã phản hồi (BR-f09-review-tuan-043) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-08 | Trường nào bắt buộc khi nộp? | Business | ✅ | PO | Chỉ stress 1–10 (BR-f09-review-tuan-010) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-09 | Tuần nào có review khi phase tạm dừng, kết thúc sớm, quá hạn? | Business | ✅ | PO | Tuần 1…số tuần; tuần chứa ngày kết thúc dừng ở ngày đó; không có tuần thêm khi quá hạn (BR-f09-review-tuan-001, BR-f09-review-tuan-002, BR-f09-review-tuan-003) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-10 | Bản chụp gồm gì, so với tuần trước thế nào, tuần 1? | Business | ✅ | PO | Tuần n + n−1 cùng phase, theo ngày, theo bài, chỉ tiêu; tuần 1 không so sánh; trọn tuần kể cả ngày cuối (BR-f09-review-tuan-028 … BR-f09-review-tuan-037) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-11 | Gợi ý bổ sung tính trên bản chụp hay dữ liệu hiện tại? | Business | ✅ | PO | Dữ liệu hiện tại (BR-f09-review-tuan-048 … BR-f09-review-tuan-051) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-12 | Dấu link theo bản nào, học viên có thấy không? | Business | ✅ | PO | Theo từng bản, chỉ bản mới nhất đánh dấu được, học viên không thấy (BR-f09-review-tuan-052, BR-f09-review-tuan-053, NFR-f09-review-tuan-002) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-13 | Video form gắn với bài nào? | Business | ✅ | PO | Bài trong buổi dự kiến của tuần, mỗi bài một link (BR-f09-review-tuan-014, BR-f09-review-tuan-015) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-14 | Link http có nhận không; link giả tên miền? | Business | ❌ | PO | Nhận http và https, tên miền phải đúng (BR-f09-review-tuan-012) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-15 | Học viên Đã kết thúc coaching còn nộp review? | Business | ✅ | PO | Không, vẫn xem; coach vẫn phản hồi (BR-f09-review-tuan-020, BR-f09-review-tuan-043) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-16 | Có gửi thông báo cho học viên? | Business | ❌ | PO | Không (mục 5) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-17 | Dashboard F08 dẫn "Mở review" tới đâu, hoạt động gần đây ghi các lần nộp thế nào? | Business | ✅ | PO | Tới review chờ xem nộp sớm nhất; ghi mỗi bản nộp và mỗi hành động coach (BR-f09-review-tuan-057, BR-f09-review-tuan-058, BR-f09-review-tuan-059) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-18 | Review Đã xem nhưng chưa phản hồi có cần lên dashboard? | Business | ❌ | PO | Không, giữ rule "Review chờ xem" của F08 — chốt theo đề xuất, user ủy quyền 2026-12-14 |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F12 — nhật ký buổi, check-in (nguồn số liệu tuần, gợi ý bổ sung) | feature | ready (code sau F11) |
| F11 — lịch học viên (buổi dự kiến theo ngày, dời buổi), shell web học viên | feature | in progress |
| F08 — cách tính tiến độ phase, dashboard, hoạt động gần đây | feature | available |
| F10 — lịch phase có tạm dừng, kết thúc phase, kết luận phase cho học viên | feature | available |
| F02 — hồ sơ học viên (nơi đặt hạn riêng) | feature | available |
| Google Drive (học viên tự cấp quyền xem cho coach) | service | available |
