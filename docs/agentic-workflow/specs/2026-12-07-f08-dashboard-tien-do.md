---
doc-id: 2026-12-07-f08-dashboard-tien-do
status: completed
---

# Spec: F08 — Dashboard việc cần xử lý và hồ sơ tiến độ (admin)

## 1. Problem & Why
Một coach quản lý nhiều học viên cần biết ngay ai đang chờ phản hồi, ai thiếu dữ liệu, ai sắp hết hoặc đã quá hạn phase, ai chưa có phase kế tiếp, ai chưa kích hoạt tài khoản. Từ đó coach đi thẳng tới việc cần làm. Trên hồ sơ học viên, coach cần thấy chỉ tiêu so với thực tế theo từng tuần và so sánh với phase trước, để quyết định có chỉnh giáo án không. Số liệu (buổi hoàn thành, trung bình check-in, volume) phải tính giống nhau ở mọi nơi.

PRD gốc: `docs/prd/F08-dashboard-tien-do.md` (rule 59…65 và 80). Spec này gồm phần admin: dashboard (AD02) và hồ sơ tiến độ (AD03). PO chốt ngày 07/12/2026 làm trọn phần admin ngay, dù dữ liệu phía học viên (nhật ký buổi tập, check-in ngày của F12, review tuần của F09) chưa có. Các rule dưới đây dùng các khái niệm nghiệp vụ mà F12 và F09 định nghĩa:
- **Nhật ký buổi:** mỗi buổi dự kiến có tối đa một nhật ký, ở trạng thái Lưu dở, Hoàn thành hoặc Bỏ buổi. Set có kg (≥ 0) và reps (số nguyên ≥ 0), được thiếu một trong hai. Học viên dời được buổi sang ngày khác trong cùng tuần, và buổi dời vẫn là một buổi.
- **Check-in ngày:** tối đa một check-in mỗi ngày, gồm cân nặng, bước, ngủ, tuân thủ tập, tuân thủ ăn và vòng eo. Chỉ số nào cũng được để trống.
- **Review tuần:** có các trạng thái Đã nộp, Đã xem, Đã phản hồi, Cần bổ sung. Nộp lại tạo bản mới.

Quy ước chung: mọi ngày tính theo giờ Việt Nam. "Hôm nay" là ngày Việt Nam hiện tại. Ngày kết thúc dự kiến của phase = ngày bắt đầu + số tuần × 7 − 1. Tuần thứ n gồm 7 ngày, bắt đầu từ ngày bắt đầu phase + 7 × (n − 1). Phase kế tiếp là phase Nháp hoặc Đã lên lịch có ngày bắt đầu sớm nhất sau phase đang chạy của cùng học viên.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn thấy học viên nào đang cần xử lý việc gì, để làm đúng việc trong ngày | BR-f08-dashboard-tien-do-001, BR-f08-dashboard-tien-do-002, BR-f08-dashboard-tien-do-003, BR-f08-dashboard-tien-do-004, BR-f08-dashboard-tien-do-005, BR-f08-dashboard-tien-do-006, BR-f08-dashboard-tien-do-007, BR-f08-dashboard-tien-do-008, BR-f08-dashboard-tien-do-009, BR-f08-dashboard-tien-do-010, BR-f08-dashboard-tien-do-016, BR-f08-dashboard-tien-do-017 |
| US-02 | Là coach, tôi muốn tìm và lọc học viên theo trạng thái và phase, để thu hẹp danh sách khi có nhiều học viên | BR-f08-dashboard-tien-do-011, BR-f08-dashboard-tien-do-012, BR-f08-dashboard-tien-do-013, BR-f08-dashboard-tien-do-014, BR-f08-dashboard-tien-do-015 |
| US-03 | Là coach, tôi muốn xem chỉ tiêu so với thực tế theo từng tuần của phase, để quyết định có chỉnh giáo án không | BR-f08-dashboard-tien-do-018, BR-f08-dashboard-tien-do-019, BR-f08-dashboard-tien-do-020, BR-f08-dashboard-tien-do-021, BR-f08-dashboard-tien-do-023, BR-f08-dashboard-tien-do-024, BR-f08-dashboard-tien-do-025, BR-f08-dashboard-tien-do-029 |
| US-04 | Là coach, tôi muốn so sánh phase đang xem với phase liền trước, để thấy học viên có tiến bộ không | BR-f08-dashboard-tien-do-022, BR-f08-dashboard-tien-do-026, BR-f08-dashboard-tien-do-027 |
| US-05 | Là coach, tôi muốn xem hoạt động gần đây của học viên, để biết họ còn theo chương trình | BR-f08-dashboard-tien-do-028 |

## 3. Business Rules

**Nhóm việc**

- `BR-f08-dashboard-tien-do-001` — Học viên chưa kết thúc coaching thuộc nhóm "Sắp hết phase" khi phase đang chạy của họ còn từ 0 đến 7 ngày tới ngày kết thúc dự kiến. _(Thêm mới — PRD rule 63)_
  - ✅ Phase kết thúc 14/12, hôm nay 07/12 (còn 7 ngày) → thuộc nhóm
  - ✅ Phase kết thúc 07/12, hôm nay 07/12 (còn 0 ngày) → thuộc nhóm
  - ✅ Phase 1 tuần bắt đầu hôm nay (còn 6 ngày) → thuộc nhóm ngay từ ngày đầu
  - ❌ Phase kết thúc 15/12, hôm nay 07/12 (còn 8 ngày) → không thuộc nhóm
  - ❌ Phase kết thúc 06/12, hôm nay 07/12 → không thuộc nhóm này
  - ❌ 00:30 ngày 08/12 giờ Việt Nam (vẫn là 07/12 theo UTC), phase kết thúc 07/12 → không thuộc nhóm này
  - ✅ Học viên Tạm dừng, phase còn 3 ngày → thuộc nhóm
  - ❌ Học viên đã kết thúc coaching, phase còn 3 ngày → không thuộc nhóm

- `BR-f08-dashboard-tien-do-002` — Học viên chưa kết thúc coaching thuộc nhóm "Phase quá hạn" khi phase đang chạy của họ đã qua ngày kết thúc dự kiến và coach chưa kết thúc phase. _(Thêm mới — PRD rule 80)_
  - ✅ Phase 2 kết thúc dự kiến 07/12, hôm nay 09/12, chưa kết thúc → thuộc nhóm
  - ✅ 00:30 ngày 08/12 giờ Việt Nam, phase kết thúc dự kiến 07/12 → thuộc nhóm
  - ❌ Phase 2 đã được coach kết thúc → không thuộc nhóm
  - ❌ Hôm nay đúng ngày kết thúc dự kiến → không thuộc nhóm
  - ❌ Học viên đã kết thúc coaching vẫn còn phase đang chạy quá hạn → không thuộc nhóm

- `BR-f08-dashboard-tien-do-003` — Việc của một phase quá hạn nêu số ngày đã quá hạn và phase kế tiếp kèm trạng thái của phase đó, nếu có phase kế tiếp. _(Thêm mới — PRD rule 80)_
  - ✅ Quá hạn 2 ngày, phase 3 Đã lên lịch → "Quá 2 ngày, phase 3 đã lên lịch"
  - ✅ Quá hạn 1 ngày, phase 3 Nháp → "Quá 1 ngày, phase 3 đang nháp"
  - ✅ Có phase 3 Đã lên lịch và phase 4 Nháp bắt đầu sau → chỉ nêu phase 3
  - ✅ Quá hạn 1 ngày, không có phase kế tiếp → "Quá 1 ngày"

- `BR-f08-dashboard-tien-do-004` — Học viên chưa kết thúc coaching, có phase đang chạy, thuộc nhóm "Chưa có phase sau" khi không có phase kế tiếp. _(Thêm mới — PRD rule 64; ví dụ trong PRD bị đảo ✅/❌, spec ghi lại đúng)_
  - ✅ Phase 2 đang chạy, không có phase nào sau → thuộc nhóm, việc "Chưa có phase kế tiếp"
  - ✅ Phase 2 đang chạy đã quá hạn, không có phase nào sau → thuộc nhóm
  - ❌ Phase 2 đang chạy, phase 3 Nháp → không thuộc nhóm
  - ❌ Phase 2 đang chạy, phase 3 Đã lên lịch → không thuộc nhóm
  - ❌ Phase 3 từng Đã lên lịch rồi bị thu hồi về Nháp → vẫn có phase kế tiếp, không thuộc nhóm

- `BR-f08-dashboard-tien-do-005` — Học viên chưa kết thúc coaching, không có phase nào đang chạy, Nháp hoặc Đã lên lịch, thuộc nhóm "Chưa có phase sau". _(Thêm mới)_
  - ✅ Học viên vừa kích hoạt, chưa có phase nào → thuộc nhóm, việc "Chưa có phase nào"
  - ❌ Học viên đã kết thúc coaching, mọi phase đã kết thúc → không thuộc nhóm
  - ✅ Mọi phase của học viên đã kết thúc → thuộc nhóm, việc "Chưa có phase kế tiếp"
  - ❌ Học viên chỉ có một phase Nháp → không thuộc nhóm
  - ❌ Học viên chỉ có một phase Đã lên lịch → không thuộc nhóm

- `BR-f08-dashboard-tien-do-006` — Học viên Đang coaching (không Tạm dừng) có phase đang chạy thuộc nhóm "Thiếu log, check-in" khi trong hôm qua hoặc hôm kia, nếu ngày đó nằm trong phase và phase có ít nhất một chỉ số check-in hằng ngày (cân nặng, bước, ngủ, tuân thủ), học viên không có check-in nào cho ngày đó. _(Thêm mới — PRD rule 65)_
  - ✅ Hôm nay thứ Hai 07/12, không có check-in thứ Bảy 05/12 và Chủ nhật 06/12 → thuộc nhóm, việc "Thiếu check-in 2 ngày"
  - ✅ Chủ nhật là ngày nghỉ tập và không có check-in → vẫn tính thiếu check-in
  - ✅ Phase bắt đầu hôm qua, hôm qua không có check-in → thuộc nhóm (chỉ xét hôm qua)
  - ✅ Check-in hôm qua chỉ có cân nặng, bỏ trống các chỉ số khác → đã có check-in, không thiếu
  - ❌ Hôm nay chưa check-in, hôm qua và hôm kia đã có → không thuộc nhóm (hôm nay không xét)
  - ❌ Phase bắt đầu hôm nay → không có ngày để xét, không thuộc nhóm
  - ❌ Phase chỉ theo dõi vòng eo, không có chỉ số hằng ngày → không xét thiếu check-in
  - ❌ Học viên Tạm dừng, không có check-in hai ngày qua → không thuộc nhóm

- `BR-f08-dashboard-tien-do-007` — Học viên Đang coaching (không Tạm dừng) có phase đang chạy thuộc nhóm "Thiếu log, check-in" khi có buổi dự kiến vào hôm qua hoặc hôm kia, trong phase, mà chưa có nhật ký nào; buổi đã dời được xét theo ngày mới. _(Thêm mới — PRD rule 65)_
  - ✅ Buổi Pull dự kiến Chủ nhật 06/12 chưa có nhật ký, hôm nay 07/12 → thuộc nhóm, việc "Thiếu nhật ký 1 buổi"
  - ❌ Buổi thứ Bảy có nhật ký Lưu dở → đã ghi, không thiếu
  - ❌ Buổi Chủ nhật có nhật ký Bỏ buổi → đã ghi, không thiếu
  - ❌ Buổi thứ Bảy đã dời sang hôm nay → thứ Bảy không thiếu
  - ❌ Buổi dự kiến hôm nay chưa có nhật ký → không xét

- `BR-f08-dashboard-tien-do-008` — Học viên chưa kết thúc coaching thuộc nhóm "Review chờ xem" khi có ít nhất một review tuần ở trạng thái Đã nộp; mỗi học viên được tính một lần, việc nêu số review và các tuần. _(Thêm mới)_
  - ✅ Review tuần 2 Đã nộp → thuộc nhóm, việc "Review tuần 2 chờ xem"
  - ✅ Review tuần 2 nộp trễ → thuộc nhóm
  - ✅ Review tuần 2 và tuần 3 cùng Đã nộp → nhóm đếm 1 học viên, việc "2 review chờ xem (tuần 2, 3)"
  - ✅ Bản nộp lại sau khi coach yêu cầu bổ sung → thuộc nhóm
  - ❌ Review Đã xem nhưng chưa phản hồi → không thuộc nhóm
  - ❌ Review Đã phản hồi hoặc Cần bổ sung → không thuộc nhóm

- `BR-f08-dashboard-tien-do-009` — Học viên chưa kết thúc coaching, có tài khoản chưa kích hoạt, thuộc nhóm "Chờ kích hoạt". _(Thêm mới)_
  - ✅ Tài khoản chờ kích hoạt → thuộc nhóm, việc "Chưa kích hoạt tài khoản"
  - ❌ Tài khoản đã kích hoạt → không thuộc nhóm

- `BR-f08-dashboard-tien-do-010` — Việc cần xử lý của một học viên liệt kê mọi việc theo thứ tự: review chờ xem, phase quá hạn, thiếu log/check-in, sắp hết phase, chưa có phase sau, chờ kích hoạt; học viên không có việc nào có việc "Không có việc". _(Thêm mới)_
  - ✅ Sắp hết phase và không có phase kế tiếp → "Sắp hết phase, chưa có phase kế tiếp"
  - ✅ Review chờ xem và thiếu check-in → việc review đứng trước
  - ✅ Học viên không thuộc nhóm nào → "Không có việc"
  - ✅ Học viên đã kết thúc coaching → "Không có việc"

**Tìm và lọc**

- `BR-f08-dashboard-tien-do-011` — Tìm học viên khớp theo tên hoặc email, không phân biệt chữ hoa/thường và dấu tiếng Việt. _(Thêm mới)_
  - ✅ Tìm "duc" → ra "Hoàng Minh Đức"
  - ✅ Tìm "TRANG.NT" → ra học viên có email trang.nt@gmail.com
  - ❌ Tìm "xyz" không khớp ai → danh sách trống

- `BR-f08-dashboard-tien-do-012` — Lọc theo trạng thái học viên gồm Tất cả, Đang coaching, Chờ kích hoạt, Tạm dừng, Đã kết thúc; "Tất cả" không gồm học viên Đã kết thúc. _(Thêm mới)_
  - ✅ Lọc "Tất cả" → thấy học viên Đang coaching, Chờ kích hoạt, Tạm dừng; không thấy học viên Đã kết thúc
  - ✅ Lọc "Đã kết thúc" → chỉ thấy học viên Đã kết thúc
  - ✅ Lọc "Chờ kích hoạt" → chỉ thấy học viên có tài khoản chưa kích hoạt

- `BR-f08-dashboard-tien-do-013` — Lọc theo phase (Tất cả, Đang chạy, Đã lên lịch, Nháp) khớp theo phase hiện tại của học viên: phase đang chạy, nếu không có thì phase Nháp hoặc Đã lên lịch có ngày bắt đầu sớm nhất. _(Thêm mới)_
  - ✅ Học viên có phase 2 đang chạy và phase 3 Nháp, lọc "Đang chạy" → có học viên đó
  - ❌ Cùng học viên đó, lọc "Nháp" → không có học viên đó
  - ✅ Học viên chỉ có phase 1 Đã lên lịch, lọc "Đã lên lịch" → có học viên đó

- `BR-f08-dashboard-tien-do-014` — Số đếm của mỗi nhóm việc chỉ tính các học viên khớp tìm kiếm và bộ lọc đang áp dụng. _(Thêm mới)_
  - ✅ Có 3 học viên chờ review, tìm "trang" chỉ khớp 1 trong số đó → nhóm "Review chờ xem" đếm 1
  - ✅ Lọc "Tạm dừng" và chọn nhóm "Sắp hết phase" → chỉ học viên Tạm dừng có phase sắp hết

- `BR-f08-dashboard-tien-do-015` — Một học viên thuộc nhiều nhóm việc được đếm ở mỗi nhóm đó và đếm một lần trong "Tất cả". _(Thêm mới)_
  - ✅ Học viên vừa sắp hết phase vừa chưa có phase sau → cả hai nhóm đếm 1, "Tất cả" đếm 1

**Thông tin từng học viên trên dashboard**

- `BR-f08-dashboard-tien-do-016` — Hoạt động gần nhất của học viên là hành động mới nhất do chính học viên làm (nộp review, check-in, ghi hoặc cập nhật nhật ký buổi), tính theo thời điểm thao tác; học viên chưa kích hoạt tài khoản lấy lần gửi thông tin đăng nhập gần nhất. _(Thêm mới)_
  - ✅ Check-in 07:10 và nộp review 07:30 cùng sáng → "Nộp review 07:30"
  - ✅ Hôm nay sửa check-in của ngày 20/11 → hoạt động gần nhất là lần sửa hôm nay
  - ✅ Học viên chưa kích hoạt, gửi thông tin đăng nhập ngày 20/11 → "Gửi thông tin đăng nhập 20/11"
  - ❌ Coach phản hồi review lúc 08:00 sau khi học viên nộp lúc 07:30 → hoạt động gần nhất vẫn là "Nộp review 07:30"
  - ✅ Học viên đã kích hoạt, chưa có hành động nào → "Chưa có hoạt động"

- `BR-f08-dashboard-tien-do-017` — Phase và tuần của học viên nêu phase hiện tại cùng vị trí trong phase: tuần đang chạy và khoảng ngày của tuần, tuần cuối kèm ngày kết thúc, phase chưa bắt đầu kèm ngày bắt đầu, phase quá hạn kèm số ngày quá hạn; riêng học viên Tạm dừng nêu phase hiện tại kèm ngày bắt đầu tạm dừng thay cho vị trí trong phase. _(Thêm mới)_
  - ✅ Phase 4 tuần bắt đầu 10/11, hôm nay 23/11 → "Tuần 2/4, 17–23/11"
  - ✅ Hôm nay trong tuần 4/4, kết thúc 29/11 → "Tuần 4/4, kết thúc 29/11"
  - ✅ Phase Đã lên lịch bắt đầu 01/12 → "Bắt đầu 01/12"
  - ✅ Phase đang chạy quá hạn 2 ngày → "Quá hạn 2 ngày"
  - ✅ Học viên Tạm dừng từ 15/11 → "Tạm dừng từ 15/11"
  - ✅ Học viên không có phase nào → "Chưa có phase"

**Chỉ số tiến độ**

- `BR-f08-dashboard-tien-do-018` — Số buổi hoàn thành chỉ đếm buổi có nhật ký Hoàn thành. _(Thêm mới — PRD rule 59)_
  - ✅ 3 buổi Hoàn thành, 1 Lưu dở, 1 Bỏ buổi → 3
  - ❌ Đếm cả buổi Lưu dở → sai

- `BR-f08-dashboard-tien-do-019` — Số buổi dự kiến của một khoảng thời gian là số buổi theo lịch tuần của phiên bản giáo án có hiệu lực vào từng ngày, tính từ ngày đầu khoảng tới hôm qua, hoặc tới hết khoảng nếu khoảng đã qua; buổi đã dời vẫn là một buổi và buổi Bỏ buổi vẫn được đếm. _(Thêm mới)_
  - ✅ Phase 5 buổi/tuần đã chạy trọn 2 tuần, 9 buổi Hoàn thành → "9/10"
  - ✅ Phiên bản mới hiệu lực từ thứ Tư bỏ buổi thứ Sáu → tuần đó có 4 buổi dự kiến
  - ✅ Buổi thứ Hai dời sang thứ Ba → tuần vẫn có đủ số buổi dự kiến như lịch
  - ✅ Phase đã kết thúc 4 tuần × 5 buổi, 19 buổi Hoàn thành → "19/20"
  - ❌ Buổi dự kiến hôm nay → chưa vào số buổi dự kiến

- `BR-f08-dashboard-tien-do-020` — Trung bình của mỗi chỉ số check-in chỉ tính trên các ngày có giá trị và đi kèm số ngày có giá trị trên số ngày đã qua của khoảng đó; khoảng không có ngày nào có giá trị thì không có trung bình. _(Thêm mới — PRD rule 60)_
  - ✅ Tuần đã xong, cân nặng nhập 5/7 ngày → trung bình 5 ngày, "5/7 ngày"
  - ✅ Tuần đang chạy, hôm nay là ngày 3, đã nhập 2 ngày → "2/3 ngày"
  - ✅ Bước nhập 0 ở một ngày → 0 là giá trị hợp lệ, vẫn tính vào trung bình
  - ✅ Tuần không có ngày nào nhập → "—", không phải 0
  - ❌ Ngày không nhập bị tính là 0 → sai

- `BR-f08-dashboard-tien-do-021` — Volume là tổng kg × reps của các set có đủ cả kg và reps, ở mọi buổi đã có nhật ký. _(Thêm mới — PRD rule 61)_
  - ✅ 3 set 26 kg × 10 reps → 780
  - ✅ Buổi Lưu dở có 2 set 20 kg × 10 reps → cộng 400
  - ✅ Set 0 kg × 12 reps → cộng 0
  - ❌ Set có kg mà thiếu reps → không tính vào volume

- `BR-f08-dashboard-tien-do-022` — Thay đổi tiến triển của một bài chỉ được tính giữa các lần tập cùng một bài trong thư viện, khi cả hai bên đều có volume lớn hơn 0. _(Thêm mới — PRD rule 62; điều kiện "cùng cách ghi tải" bỏ theo PO)_
  - ✅ Incline DB press tuần 1 và tuần 2 → có thay đổi
  - ❌ Incline DB press so với Smith incline (hai bài khác nhau trong thư viện) → không so sánh
  - ❌ Bài chỉ có ở phase 2 → không có thay đổi
  - ❌ Bài chỉ có set 0 kg ở phase 1 → không có thay đổi

- `BR-f08-dashboard-tien-do-023` — Chỉ tiêu và thực tế của phase gồm mỗi tuần đã bắt đầu của phase, với chỉ tiêu lấy từ phiên bản giáo án có hiệu lực trong tuần đó. _(Thêm mới)_
  - ✅ Phase 8 tuần đang ở tuần 3 → có tuần 1, 2, 3; chưa có tuần 4–8
  - ✅ Tuần đang chạy → số liệu tạm tới hiện tại
  - ✅ Phase đã kết thúc → có mọi tuần
  - ✅ Bản 2 đổi chỉ tiêu bước từ tuần 2 → tuần 1 theo chỉ tiêu cũ, tuần 2 theo chỉ tiêu mới
  - ✅ Chỉ tiêu buổi tập của một tuần là số buổi dự kiến của tuần đó

- `BR-f08-dashboard-tien-do-024` — Chỉ tiêu cân nặng được nêu nguyên văn như coach ghi và chỉ số tuân thủ không có chỉ tiêu; hai chỉ số này không được đánh giá đạt hay không đạt. _(Thêm mới)_
  - ✅ Chỉ tiêu "Giảm 0,2–0,4 kg/tuần", trung bình tuần 72,7 kg → nêu cả hai, không đánh giá
  - ✅ Tuân thủ ăn trung bình 8,2 → chỉ tiêu "—"
  - ✅ Bước có chỉ tiêu 10.000–12.000, trung bình 9.620 → nêu cả chỉ tiêu và thực tế

- `BR-f08-dashboard-tien-do-025` — Chỉ số check-in mà phase không theo dõi không có trong chỉ tiêu và thực tế của phase đó. _(Thêm mới)_
  - ✅ Phase không theo dõi vòng eo → không có vòng eo
  - ✅ Phase theo dõi cân nặng, bước, ngủ, tuân thủ → có đủ bốn chỉ số đó

- `BR-f08-dashboard-tien-do-026` — Phase được so sánh với phase liền trước của cùng học viên (phase kết thúc gần nhất trước nó); trung bình phase tính trên mọi ngày có giá trị trong phase. _(Thêm mới)_
  - ✅ Phase 2 đang chạy, phase 1 đã kết thúc → so phase 2 với phase 1
  - ✅ Phase 3 đang chạy, phase 1 và 2 đã kết thúc → so với phase 2
  - ✅ Phase 1 tuần 1 nhập 7 ngày cân, tuần 2 nhập 1 ngày → trung bình phase = trung bình của 8 ngày
  - ❌ Phase đầu tiên của học viên → không có phase để so sánh

- `BR-f08-dashboard-tien-do-027` — Thay đổi giữa hai phase nêu chênh lệch tuyệt đối kèm đơn vị cho chỉ số check-in, phần trăm cho volume theo bài, và hai tỉ lệ cho buổi hoàn thành; không kèm nhãn đánh giá. _(Thêm mới)_
  - ✅ Cân nặng trung bình 73,4 kg → 72,6 kg → "−0,8 kg"
  - ✅ Bước trung bình 9.400 → 10.230 → "+830"
  - ✅ Volume Lat pulldown mỗi tuần 1.480 kg → 1.638 kg → "+10,7%"
  - ✅ Buổi hoàn thành 19/20 và 9/10 → nêu hai tỉ lệ, không có nhãn "Giữ ổn định"
  - ✅ Một bên không có trung bình → không có thay đổi

- `BR-f08-dashboard-tien-do-028` — Hoạt động gần đây của học viên gồm hành động của học viên, của coach và của hệ thống, mới nhất trước; các hoạt động cùng thời điểm luôn giữ cùng một thứ tự. _(Thêm mới)_
  - ✅ Có "23/11 07:30 Nộp review tuần 2", "17/11 20:15 Coach phản hồi review tuần 1", "10/11 00:00 Phase 2 bắt đầu chạy" → đúng thứ tự mới nhất trước
  - ✅ Hai hoạt động cùng 07:30 → mỗi lần xem đều cùng thứ tự

- `BR-f08-dashboard-tien-do-029` — Phase đang chạy đã quá ngày kết thúc dự kiến vẫn tính các ngày quá hạn vào phase khi tính buổi dự kiến, trung bình check-in và thiếu log/check-in. _(Thêm mới)_
  - ✅ Phase 4 tuần kết thúc 07/12, hôm nay 10/12, chưa kết thúc → ngày 08–09/12 vẫn xét thiếu check-in và vào trung bình phase
  - ✅ Phase quá hạn sang tuần 5 → có tuần 5 trong chỉ tiêu và thực tế
  - ❌ Phase đã được coach kết thúc 07/12 → ngày sau 07/12 không thuộc phase

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f08-dashboard-tien-do-001` (Performance) — Danh sách việc cần xử lý cùng số đếm các nhóm tải xong dưới 1 giây với 1000 học viên; dữ liệu được nạp bằng một số truy vấn cố định, không truy vấn riêng từng học viên (PO chốt 07/12/2026).
- `NFR-f08-dashboard-tien-do-002` (Security) — Chỉ coach xem được dashboard và tiến độ; mỗi coach chỉ thấy học viên của mình; học viên không gọi được các dữ liệu này.
- `NFR-f08-dashboard-tien-do-003` (Correctness) — Mọi phép tính ngày, tuần, "hôm nay", "hôm qua" theo giờ Việt Nam (UTC+7).
- `NFR-f08-dashboard-tien-do-004` (Consistency) — Buổi hoàn thành, buổi dự kiến, trung bình check-in và volume dùng một cách tính duy nhất ở mọi nơi hiển thị.

## 5. Out of Scope
- Trang Tiến độ phía học viên (HV07) — làm ở P5.
- Xuất báo cáo; thông báo đẩy.
- Import Excel (F07, hoãn).
- Chỉ tiêu tuân thủ trong giáo án; nhãn đánh giá kiểu "Giữ ổn định"; chấm đạt/không đạt cân nặng.
- "Cách ghi tải" (mỗi tay / tổng) khi so sánh bài.
- Chọn hai phase bất kỳ để so sánh.
- Trạng thái phase Tạm dừng và gia hạn (F10). Khi F10 thêm, các nhóm việc dùng ngày kết thúc hiệu lực.
- Ghi dữ liệu phía học viên (F12, F09). Cho tới khi web học viên có, mọi học viên đang chạy phase sẽ thuộc nhóm "Thiếu log, check-in" trên staging; PO chấp nhận ngày 07/12/2026.
- Màn hình, bố trí và câu chữ hiển thị chi tiết theo prototype `Admin-Dashboard` và `AdHoSo` → tech-design.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | "2 ngày gần nhất" của PRD rule 65 là những ngày nào? | Business | ✅ | PO | Hôm qua và hôm kia, chỉ ngày trong phase (07/12) |
| OQ-02 | Buổi ở trạng thái nào là "đã ghi"? | Business | ✅ | PO | Hoàn thành, Lưu dở, Bỏ buổi (07/12) |
| OQ-03 | Review chờ xem gồm trạng thái nào? | Business | ✅ | PO | Chỉ Đã nộp; nhiều review → một học viên (07/12) |
| OQ-04 | Học viên Tạm dừng / Đã kết thúc có vào nhóm việc? | Business | ✅ | PO | Đã kết thúc: không nhóm nào; Tạm dừng: mọi nhóm trừ thiếu log (07/12) |
| OQ-05 | Học viên chưa có phase nào? | Business | ✅ | PO | Vào "Chưa có phase sau" (07/12) |
| OQ-06 | Xét thiếu check-in thế nào? | Business | ✅ | PO | Mọi ngày, khi phase có chỉ số hằng ngày; chỉ cần có check-in (07/12) |
| OQ-07 | Mẫu số buổi hoàn thành? | Business | ✅ | PO | Buổi dự kiến tới hôm qua theo phiên bản từng ngày (07/12) |
| OQ-08 | Volume lấy set nào? So bài theo gì? | Business | ✅ | PO | Mọi set đủ kg và reps của mọi buổi đã ghi; cùng bài trong thư viện (07/12) |
| OQ-09 | So sánh phase với phase nào, hiện gì? | Business | ✅ | PO | Phase liền trước, chỉ số chênh lệch, không nhãn (07/12) |
| OQ-10 | Ngày quá hạn có tính vào phase? | Business | ✅ | PO | Có (07/12) |
| OQ-11 | Số đếm nhóm theo bộ lọc? Mặc định? | Business | ✅ | PO | Đếm sau tìm/lọc; mặc định ẩn Đã kết thúc (07/12) |
| OQ-12 | Hoạt động gần nhất gồm gì? | Business | ✅ | PO | Dashboard: hành động của học viên; hồ sơ: cả coach và hệ thống (07/12) |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F12 — nhật ký buổi tập, check-in ngày (dữ liệu) | feature | pending (P5) |
| F09 — review tuần (trạng thái review) | feature | pending (P3) |
| F11 — dời buổi trong tuần | feature | pending (P4) |
| F06a / F06b — phase, vòng đời, phiên bản giáo án | feature | available |
| F01 — trạng thái tài khoản | feature | available |
