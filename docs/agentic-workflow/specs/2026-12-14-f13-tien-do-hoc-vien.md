---
doc-id: 2026-12-14-f13-tien-do-hoc-vien
status: completed
---

# Spec: F13 — Trang Tiến độ học viên (HV07), phần còn lại

## 1. Problem & Why
Học viên cần một chỗ để thấy mình đang ở đâu trong lộ trình coaching, các tuần gần đây tiến triển ra sao và giáo án đã đổi gì, từ ngày nào. Trang Tiến độ hiện mới có phần review tuần, phản hồi của coach và kết luận phase (F09, F10). F13 làm phần còn lại của HV07: ngày bắt đầu chương trình, danh sách các phase (đã qua, đang chạy, sắp tới), trung bình cân nặng, bước và giấc ngủ theo tuần, và các mốc thay đổi giáo án. Mốc thay đổi quan trọng nhất: học viên phải biết từ ngày nào cần tập khác đi.

Nguồn: docx nghiệp vụ, màn HV07 ("Xem lịch sử phase, nhật ký và biểu đồ tuần, kết luận cuối phase, phản hồi của coach và mốc hiệu lực khi giáo án thay đổi"); `docs/prd/F08-dashboard-tien-do.md` (mục In-Scope "Trang Tiến độ của học viên", rule 59–61); `docs/prd/F06-phat-hanh-phien-ban.md` (rule 40: "học viên thấy mốc thay đổi"); phần Out of Scope của spec F09. Ba góc nhìn Product, Developer, Tester đã soát ngày 14/12/2026. PO uỷ quyền chốt mọi câu hỏi theo đề xuất (xem mục 6).

Quy ước chung:
- Mọi ngày tính theo giờ Việt Nam. "Hôm nay" là ngày Việt Nam hiện tại.
- "Phase có nội dung" là phase Đang chạy, Tạm dừng hoặc Đã kết thúc.
- Tuần n của một phase là 7 ngày tập bắt đầu từ ngày bắt đầu + 7 × (n − 1), lùi theo số ngày đã tạm dừng trước đó (F10).
- Ngày kết thúc dự kiến = ngày bắt đầu + số tuần × 7 − 1 + tổng số ngày đã tạm dừng.
- "Trung bình tuần" của một chỉ số check-in là con số mà tab tiến độ của coach đang tính (F08): trung bình trên các ngày có giá trị trong phần đã qua của tuần.
- Phiên bản giáo án (F06b) có ngày hiệu lực, lý do, tóm tắt thay đổi tự sinh, và một trong các trạng thái: đang chờ, đang áp dụng, đã được thay, đã huỷ, không được áp dụng.

Ví dụ chuẩn: học viên "Phạm Hoàng Quân".
- Phase "Accumulation 1": 13/10/2026–09/11/2026, 4 tuần, coach kết thúc ngày 09/11.
- Phase "Accumulation 2": bắt đầu thứ Ba 10/11/2026, 4 tuần, Đang chạy. Tuần 1 = 10–16/11, tuần 2 = 17–23/11.
- Phase "Intensification": Đã lên lịch, hẹn 08/12/2026.
- Hôm nay là 23/11/2026.
- Phiên bản 2 của Accumulation 2: tạo ngày 23/11, hiệu lực 24/11 (đang chờ), tóm tắt "Machine shoulder press: 3 → 4 set", lý do coach ghi "vai trái mỏi ở set cuối".

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là học viên, tôi muốn thấy chương trình và các phase của mình (đã qua, đang chạy, sắp tới), để biết mình đang ở đâu trong lộ trình | BR-f13-tien-do-hoc-vien-001, BR-f13-tien-do-hoc-vien-002, BR-f13-tien-do-hoc-vien-003, BR-f13-tien-do-hoc-vien-004, BR-f13-tien-do-hoc-vien-005, BR-f13-tien-do-hoc-vien-006, BR-f13-tien-do-hoc-vien-007, BR-f13-tien-do-hoc-vien-008, BR-f13-tien-do-hoc-vien-009 |
| US-02 | Là học viên, tôi muốn xem trung bình cân nặng, bước và giấc ngủ theo tuần, để thấy xu hướng của mình qua các tuần gần đây | BR-f13-tien-do-hoc-vien-010, BR-f13-tien-do-hoc-vien-011, BR-f13-tien-do-hoc-vien-012, BR-f13-tien-do-hoc-vien-013, BR-f13-tien-do-hoc-vien-014, BR-f13-tien-do-hoc-vien-015 |
| US-03 | Là học viên, tôi muốn thấy giáo án đã đổi gì và có hiệu lực từ ngày nào, để tập đúng phiên bản | BR-f13-tien-do-hoc-vien-016, BR-f13-tien-do-hoc-vien-017, BR-f13-tien-do-hoc-vien-018, BR-f13-tien-do-hoc-vien-019 |

## 3. Business Rules

### Chương trình và các phase
- `BR-f13-tien-do-hoc-vien-001` — Ngày bắt đầu chương trình của học viên là ngày bắt đầu sớm nhất trong các phase Đang chạy, Tạm dừng hoặc Đã kết thúc của học viên. Học viên chưa có phase nào như vậy thì không có ngày bắt đầu chương trình. _(Thêm mới)_
  - ✅ Accumulation 1 bắt đầu 13/10/2026 đã kết thúc, Accumulation 2 đang chạy → "Chương trình bắt đầu 13/10/2026."
  - ✅ Học viên chỉ có phase Đã lên lịch hẹn 08/12/2026 → không có ngày bắt đầu chương trình
  - ❌ Học viên có phase Nháp ngày 01/09/2026 và Accumulation 1 bắt đầu 13/10/2026 → ngày bắt đầu là 13/10/2026, không phải 01/09/2026
- `BR-f13-tien-do-hoc-vien-002` — Danh sách phase của học viên gồm các phase Đã kết thúc, Đang chạy, Tạm dừng và Đã lên lịch, xếp theo ngày bắt đầu tăng dần. Phase Nháp không có trong danh sách. _(Thêm mới)_
  - ✅ Accumulation 1 đã kết thúc, Accumulation 2 đang chạy, Intensification đã lên lịch → danh sách lần lượt là Accumulation 1, Accumulation 2, Intensification
  - ❌ Học viên còn phase Nháp "Peak" → "Peak" không có trong danh sách, không lộ tên hay ngày
- `BR-f13-tien-do-hoc-vien-003` — Số thứ tự "Phase n" của một phase là vị trí của phase đó trong danh sách phase của học viên (không gồm phase Nháp), đếm từ 1 theo ngày bắt đầu. _(Thêm mới)_
  - ✅ Accumulation 1, Accumulation 2, Intensification → Phase 1, Phase 2, Phase 3
  - ❌ Phase bắt đầu sớm thứ hai là phase Nháp, phase bắt đầu sớm thứ ba đang chạy → phase đang chạy là "Phase 2", không phải "Phase 3"
- `BR-f13-tien-do-hoc-vien-004` — Phase Đã kết thúc được nêu với khoảng ngày từ ngày bắt đầu tới ngày kết thúc thực tế, và trạng thái Đã kết thúc. _(Thêm mới)_
  - ✅ Accumulation 1 bắt đầu 13/10, coach kết thúc 09/11 → "13/10–09/11", Đã kết thúc
  - ❌ Coach kết thúc sớm ngày 05/11 mà khoảng ngày vẫn ghi tới ngày kết thúc dự kiến 09/11 → sai
- `BR-f13-tien-do-hoc-vien-005` — Phase Đang chạy chưa qua ngày kết thúc dự kiến được nêu với khoảng ngày từ ngày bắt đầu tới ngày kết thúc dự kiến, cùng tuần hiện tại trên tổng số tuần. _(Thêm mới)_
  - ✅ Accumulation 2 bắt đầu 10/11, 4 tuần, hôm nay 23/11 → "10/11–07/12", "Đang chạy, tuần 2/4"
  - ✅ 00:00 ngày 24/11 giờ Việt Nam → "Đang chạy, tuần 3/4"
  - ✅ 23:59 ngày 23/11 giờ Việt Nam → "Đang chạy, tuần 2/4"
  - ✅ Accumulation 2 đã tạm dừng 3 ngày rồi tiếp tục → ngày kết thúc dự kiến là 10/12, tuần hiện tại tính theo mốc tuần đã lùi 3 ngày
  - ✅ Hôm nay đúng ngày kết thúc dự kiến 07/12 → "Đang chạy, tuần 4/4"
- `BR-f13-tien-do-hoc-vien-006` — Phase Đang chạy đã qua ngày kết thúc dự kiến được nêu với số ngày đã quá hạn thay cho tuần hiện tại. _(Thêm mới)_
  - ✅ Kết thúc dự kiến 07/12, hôm nay 09/12, coach chưa kết thúc phase → "Đang chạy, quá hạn 2 ngày"
  - ❌ Hôm nay 09/12 mà nêu "tuần 5/4" → sai
- `BR-f13-tien-do-hoc-vien-007` — Phase Tạm dừng được nêu với ngày bắt đầu tạm dừng thay cho tuần hiện tại. _(Thêm mới)_
  - ✅ Accumulation 2 tạm dừng từ 20/11, hôm nay 23/11 → "Tạm dừng từ 20/11"
- `BR-f13-tien-do-hoc-vien-008` — Phase Đã lên lịch được nêu với tên và ngày hẹn. Khi ngày hẹn đã tới mà học viên vẫn còn phase Đang chạy hoặc Tạm dừng, phase đó được nêu là bắt đầu khi phase hiện tại kết thúc, thay cho ngày hẹn. _(Thêm mới)_
  - ✅ Intensification hẹn 08/12, hôm nay 23/11 → "Phase 3, từ 08/12", tên "Intensification"
  - ✅ Hôm nay 10/12, Accumulation 2 vẫn đang chạy → "Phase 3, khi phase 2 kết thúc"
  - ❌ Học viên không có phase Đã lên lịch nào → danh sách không có phase giữ chỗ cho phase sắp tới
- `BR-f13-tien-do-hoc-vien-009` — Học viên không có phase nào ngoài phase Nháp thì danh sách phase trống và học viên biết coach đang chuẩn bị giáo án. _(Thêm mới)_
  - ✅ Học viên chỉ có một phase Nháp → danh sách phase trống, "Coach đang chuẩn bị giáo án."
  - ✅ Học viên chưa có phase nào → danh sách phase trống, "Coach đang chuẩn bị giáo án."

### Trung bình theo tuần
- `BR-f13-tien-do-hoc-vien-010` — Biểu đồ trung bình theo tuần gồm tối đa 6 tuần đã bắt đầu gần nhất của các phase Đang chạy, Tạm dừng hoặc Đã kết thúc của học viên, theo thứ tự thời gian, kể cả tuần đang diễn ra và tuần quá hạn của phase đang chạy. _(Thêm mới)_
  - ✅ Accumulation 1 có 4 tuần, Accumulation 2 đang ở tuần 2 → 6 tuần: P1 T1, P1 T2, P1 T3, P1 T4, P2 T1, P2 T2
  - ✅ Học viên mới ở tuần 2 của phase đầu tiên → chỉ 2 tuần, không thêm tuần trống cho đủ 6
  - ✅ Phase 4 tuần đang chạy quá hạn sang tuần 5 → tuần 5 có trong biểu đồ
  - ✅ Học viên chưa có tuần nào đã bắt đầu → không có tuần nào trong biểu đồ
  - ❌ Tuần 1 của Intensification (Đã lên lịch) → không có trong biểu đồ
- `BR-f13-tien-do-hoc-vien-011` — Giá trị của một tuần cho cân nặng, bước và giấc ngủ là trung bình tuần của chỉ số đó: chỉ tính các ngày có giá trị trong phần đã qua của tuần, và tuần của phase kết thúc giữa tuần chỉ tính tới ngày kết thúc. _(Thêm mới — PRD rule 60)_
  - ✅ Tuần P2 T2 nhập cân 5 trên 7 ngày → giá trị là trung bình của 5 ngày đó
  - ✅ Tuần đang diễn ra mới qua 3 ngày, nhập cân cả 3 ngày → giá trị là trung bình 3 ngày
  - ✅ Accumulation 2 kết thúc ngày 25/11, giữa tuần 3 (24–30/11) → giá trị P2 T3 chỉ tính 24/11 và 25/11
  - ❌ Ngày không nhập cân được tính là 0 kg → sai
  - ❌ Check-in ngày 27/11 (sau khi Accumulation 2 kết thúc) được tính vào P2 T3 → sai
- `BR-f13-tien-do-hoc-vien-012` — Tuần không có ngày nào có giá trị của một chỉ số, hoặc thuộc phase không theo dõi chỉ số đó, vẫn có mặt trong biểu đồ của chỉ số nhưng không có giá trị. _(Thêm mới)_
  - ✅ Accumulation 1 không theo dõi giấc ngủ → biểu đồ giấc ngủ vẫn có P1 T1…P1 T4, các tuần này không có giá trị
  - ✅ Tuần P2 T1 không nhập cân ngày nào → biểu đồ cân nặng có P2 T1 không giá trị
  - ❌ Tuần không nhập cân có giá trị 0 → sai
- `BR-f13-tien-do-hoc-vien-013` — Mỗi tuần trong biểu đồ được gọi bằng số thứ tự phase và số tuần trong phase. _(Thêm mới)_
  - ✅ Tuần 2 của Phase 2 → "P2 T2"
  - ✅ Tuần 5 quá hạn của Phase 2 → "P2 T5"
- `BR-f13-tien-do-hoc-vien-014` — Nhận xét của biểu đồ một chỉ số nêu mức tăng hoặc giảm giữa tuần sớm nhất và tuần muộn nhất có giá trị trong biểu đồ, kèm số tuần cách nhau, và không đánh giá tốt xấu hay đạt chỉ tiêu. Biểu đồ có ít hơn hai tuần có giá trị thì không có nhận xét. _(Thêm mới)_
  - ✅ Cân P1 T1 73,8 kg, P2 T2 72,4 kg → "Giảm 1,4 kg so với 5 tuần trước."
  - ✅ Bước P1 T1 8.900, P2 T2 10.840 → "Tăng 1.940 bước so với 5 tuần trước."
  - ✅ Giấc ngủ P1 T3 7,0 giờ, P2 T2 7,0 giờ → "Không đổi so với 3 tuần trước."
  - ✅ Chỉ P2 T2 có giá trị cân → không có nhận xét
  - ❌ "Tuần 2 phase 2 lần đầu đạt chỉ tiêu 10.000 bước." → không có
- `BR-f13-tien-do-hoc-vien-015` — Giá trị cân nặng và giấc ngủ được làm tròn tới một chữ số thập phân, viết bằng dấu phẩy; giá trị bước được làm tròn tới số nguyên, phân nghìn bằng dấu chấm; số 5 ở chữ số bị bỏ được làm tròn ra xa số 0. _(Thêm mới)_
  - ✅ 73,84 kg → "73,8"
  - ✅ 9.296,6 bước → "9.297"
  - ✅ 6,95 giờ → "7,0"

### Thay đổi giáo án
- `BR-f13-tien-do-hoc-vien-016` — Ngoài mốc phát hành của mỗi phase, mốc thay đổi giáo án của học viên gồm các phiên bản sau phiên bản đầu tiên, ở trạng thái đang chờ, đang áp dụng hoặc đã được thay, của các phase Đang chạy, Tạm dừng hoặc Đã kết thúc của học viên. Phiên bản đã huỷ hoặc không được áp dụng không là mốc. _(Thêm mới — PRD F06 rule 40)_
  - ✅ Phiên bản 2 tạo 23/11 hiệu lực 24/11, hôm nay 23/11 → có mốc "Hiệu lực từ 24/11"
  - ✅ Phiên bản 2 đã được phiên bản 3 thay → vẫn có mốc của phiên bản 2
  - ❌ Phiên bản 3 coach đã huỷ → không có mốc
  - ❌ Phiên bản chờ của phase đã kết thúc trước ngày hiệu lực → không có mốc
  - ❌ Phase Intensification đã lên lịch → không có mốc nào của phase này
- `BR-f13-tien-do-hoc-vien-017` — Các mốc thay đổi giáo án xếp theo ngày hiệu lực mới nhất trước. Ngày hiệu lực của mốc là ngày hiệu lực hiện tại của phiên bản, kể cả khi đã bị lùi do tạm dừng. _(Thêm mới)_
  - ✅ Mốc hiệu lực 24/11 đứng trước mốc hiệu lực 10/11
  - ✅ Mốc của Accumulation 2 đứng trước mốc của Accumulation 1
  - ✅ Phiên bản chờ hiệu lực 26/11, phase tạm dừng 2 ngày → "Hiệu lực từ 28/11"
- `BR-f13-tien-do-hoc-vien-018` — Mỗi phase Đang chạy, Tạm dừng hoặc Đã kết thúc có một mốc phát hành, hiệu lực từ ngày bắt đầu phase, nêu "Phát hành phase n: {tên phase}.", kể cả khi phase chưa có phiên bản nào được ghi nhận. _(Thêm mới)_
  - ✅ Accumulation 2 bắt đầu 10/11 → "Hiệu lực từ 10/11", "Phát hành phase 2: Accumulation 2."
  - ✅ Phase đã chạy từ trước khi hệ thống ghi phiên bản → vẫn có mốc phát hành ở ngày bắt đầu
  - ❌ Mốc phát hành nêu "Coach phát hành 08/11" → sai
- `BR-f13-tien-do-hoc-vien-019` — Mốc của một phiên bản không phải phiên bản đầu tiên của phase nêu ngày hiệu lực, các dòng tóm tắt thay đổi và ngày coach tạo phiên bản. Mốc không nêu lý do, người sửa hay số phiên bản, và bỏ dòng tóm tắt về thực đơn gốc. Mốc không còn dòng tóm tắt nào thì nêu "Cập nhật giáo án." _(Thêm mới)_
  - ✅ Phiên bản 2 → "Hiệu lực từ 24/11", "Machine shoulder press: 3 → 4 set", "Coach sửa 23/11."
  - ✅ Phiên bản chỉ có dòng "Chốt lại thực đơn gốc" → "Cập nhật giáo án.", "Coach sửa 23/11."
  - ❌ Mốc nêu "Lý do: vai trái mỏi ở set cuối" → sai
  - ❌ Mốc nêu tên coach hoặc "Bản 2" → sai

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f13-tien-do-hoc-vien-001` (Security) — Học viên chỉ xem được tiến độ, phase và mốc thay đổi giáo án của chính mình (xác định từ phiên đăng nhập, không nhận mã học viên từ yêu cầu); tài khoản coach không dùng được chức năng này.
- `NFR-f13-tien-do-hoc-vien-002` (Security) — Dữ liệu trả cho học viên không bao giờ chứa lý do, người sửa hay số của phiên bản giáo án, phiên bản đã huỷ hoặc không được áp dụng, bất kỳ thông tin nào của phase Nháp, thực đơn gốc, ghi chú hồ sơ nội bộ, lý do và mục tiêu phase tiếp theo.
- `NFR-f13-tien-do-hoc-vien-003` (Consistency) — Trung bình tuần của học viên dùng đúng một cách tính với tab tiến độ của coach (yêu cầu nhất quán của spec F08): cùng tuần, cùng chỉ số thì cùng con số.
- `NFR-f13-tien-do-hoc-vien-004` (Performance) — Dữ liệu trang Tiến độ trả về với p95 dưới 500 ms cho học viên có tới 10 phase.
- `NFR-f13-tien-do-hoc-vien-005` (Correctness) — Mọi phép tính ngày, tuần, "hôm nay" theo giờ Việt Nam (UTC+7).

## 5. Out of Scope
- Tên chương trình và nơi coach nhập tên chương trình; mục tiêu tập luyện trên dòng chương trình.
- Thẻ giữ chỗ "Coach đang chuẩn bị" cho phase sắp tới khi chưa có phase Đã lên lịch (prototype có).
- Đánh giá đạt hay không đạt chỉ tiêu trên biểu đồ; nhận xét kiểu "lần đầu đạt chỉ tiêu", "ổn định quanh 7 giờ" (prototype có).
- Biểu đồ volume, buổi hoàn thành, vòng eo, tuân thủ phía học viên; chọn khoảng tuần, xem quá 6 tuần; số ngày có giá trị ("5/7 ngày") phía học viên.
- Lý do, người sửa, số phiên bản và ngày coach phát hành phía học viên (prototype hiện lý do — giữ yêu cầu bảo mật đã có của spec F11); ghi chú riêng cho học viên khi sửa giáo án; email hay thông báo khi có phiên bản mới (F06).
- Khối nhật ký buổi tập trên trang Tiến độ (nhật ký xem ở Lịch tập và Hôm nay — F11, F12).
- "Review các tuần", "Phản hồi của coach", kết luận phase — đã có ở F09/F10, không đổi.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Prototype hiện lý do sửa và "Coach sửa dd/MM" cho học viên, trong khi spec F11 coi lý do và người sửa phiên bản là nội bộ. Học viên thấy gì? | Business | ✅ | PO | Không hiện lý do, người sửa, số phiên bản; hiện ngày hiệu lực, tóm tắt thay đổi và ngày coach tạo phiên bản (BR-f13-tien-do-hoc-vien-019) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-02 | Thẻ "Coach đang chuẩn bị" của prototype ứng với phase nào khi phase Nháp không được lộ? | Business | ✅ | PO | Không có thẻ giữ chỗ; phase Đã lên lịch hiện tên và ngày hẹn (BR-f13-tien-do-hoc-vien-008); chỉ có Nháp thì "Coach đang chuẩn bị giáo án." (BR-f13-tien-do-hoc-vien-009) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-03 | Chương trình không có tên; dòng "Chương trình Recomposition, bắt đầu …" ghi gì? | Business | ✅ | PO | "Chương trình bắt đầu dd/MM/yyyy.", không dùng mục tiêu tập luyện (BR-f13-tien-do-hoc-vien-001) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-04 | "Phase n" đánh số thế nào khi phase không lưu số thứ tự? | Business | ✅ | PO | Vị trí theo ngày bắt đầu, không tính Nháp (BR-f13-tien-do-hoc-vien-003) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-05 | Phase quá hạn, phase tạm dừng nêu gì thay tuần hiện tại? | Business | ✅ | PO | "quá hạn k ngày", "Tạm dừng từ dd/MM" như cách coach thấy ở dashboard (BR-f13-tien-do-hoc-vien-006, BR-f13-tien-do-hoc-vien-007) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-06 | Tuần nào vào biểu đồ; tuần không có giá trị và chỉ số phase không theo dõi xử lý ra sao? | Business | ✅ | PO | 6 tuần gần nhất kể cả tuần đang diễn ra và tuần quá hạn; tuần không có giá trị vẫn giữ chỗ (BR-f13-tien-do-hoc-vien-010, BR-f13-tien-do-hoc-vien-012) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-07 | Câu nhận xét dưới biểu đồ tính thế nào? | Business | ✅ | PO | Mức tăng/giảm giữa tuần có giá trị sớm nhất và muộn nhất, kèm số tuần cách nhau, không đánh giá (BR-f13-tien-do-hoc-vien-014) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-08 | Nhiều phiên bản cùng ngày hiệu lực, thứ tự mốc? | Business | ✅ | PO | Mới nhất trước (BR-f13-tien-do-hoc-vien-017); hai phiên bản đang chờ/đang áp dụng cùng ngày hiệu lực không xảy ra (F06b từ chối) nên không có rule riêng — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-09 | Mốc phát hành có kèm ngày coach phát hành không? | Business | ❌ | PO | Không (BR-f13-tien-do-hoc-vien-018) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-10 | Làm tròn số trên biểu đồ? | Business | ❌ | PO | BR-f13-tien-do-hoc-vien-015 — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-11 | Có hiện số ngày có giá trị ("5/7 ngày", PRD rule 60) cho học viên? | Business | ❌ | PO | Không ở MVP (mục 5) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |
| OQ-12 | "Nhật ký" trong mô tả HV07 của docx có cần khối riêng trên trang Tiến độ? | Business | ❌ | PO | Không, nhật ký xem ở Lịch tập và Hôm nay (mục 5) — chốt theo đề xuất, PO ủy quyền 2026-12-14 |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F08 — cách tính trung bình tuần (tab tiến độ của coach) | feature | available |
| F06b — phiên bản giáo án, tóm tắt thay đổi, trạng thái phiên bản | feature | available |
| F10 — tạm dừng, kết thúc phase, lùi mốc tuần và ngày hiệu lực | feature | available |
| F11 — phase học viên thấy được, shell web học viên | feature | available |
| F12 — check-in ngày (nguồn số liệu) | feature | available |
| F09 — trang Tiến độ hiện có (review các tuần, phản hồi của coach) | feature | available |
