---
doc-id: 2026-12-03-f05c-nhan-ban-phase
status: draft
---

# Spec: F05c — Nhân bản phase

## 1. Problem & Why
Coach thường giao cho học viên mới một giáo án gần giống giáo án đã soạn cho học viên khác, hoặc dùng lại phase cũ của chính học viên làm phase tiếp theo. Soạn lại từ đầu lịch tuần, buổi, bài, liều, thực đơn, thực phẩm bổ sung, chỉ tiêu và chỉ số check-in tốn thời gian và dễ sót. PRD: `docs/prd/F05-soan-giao-an.md` (quy tắc 31; phạm vi "nhân bản phase cũ của bất kỳ học viên nào, tìm theo tên học viên / tên phase"; không có thư viện template riêng).

F05c là phần 3/3 của F05, dựa trên phase sau F05a (thông tin phase, lịch tuần mẫu, buổi, bài) và F05b (thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in). Nhân bản tạo một phase Nháp mới cho một học viên đích, chép toàn bộ nội dung phase nguồn trừ ngày bắt đầu; bản nhân bản và phase nguồn độc lập hai chiều. Quyết định của PO ngày 2026-12-01 nằm trong discovery; các điểm chưa chốt nằm ở §6 (OQ-01 đến OQ-09), tạm theo đề xuất.

Thư viện bài tập (F03) và thực phẩm (F04) không cho xoá bài/thực phẩm đang có trong phase, nên phase nguồn không thể chứa bài/thực phẩm đã bị xoá khỏi thư viện; nó chỉ có thể chứa bài/thực phẩm đã ẩn hoặc đã sửa sau khi soạn — các trường hợp này được giữ nguyên theo bản chụp.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn tìm phase cũ theo tên học viên hoặc tên phase trong mọi học viên của mình, để chọn phase làm nguồn nhân bản. | BR-f05c-nhan-ban-phase-001, BR-f05c-nhan-ban-phase-002, BR-f05c-nhan-ban-phase-003, BR-f05c-nhan-ban-phase-004 |
| US-02 | Là coach, tôi muốn nhân bản phase đã chọn cho một học viên với ngày bắt đầu mới, để có ngay một phase nháp cho học viên đó. | BR-f05c-nhan-ban-phase-005, BR-f05c-nhan-ban-phase-006, BR-f05c-nhan-ban-phase-007, BR-f05c-nhan-ban-phase-008, BR-f05c-nhan-ban-phase-009, BR-f05c-nhan-ban-phase-010, BR-f05c-nhan-ban-phase-011, BR-f05c-nhan-ban-phase-012, BR-f05c-nhan-ban-phase-013, BR-f05c-nhan-ban-phase-014 |
| US-03 | Là coach, tôi muốn bản nhân bản có đủ mọi nội dung của phase nguồn, giữ đúng bản chụp, để chỉ cần cá nhân hoá phần khác biệt. | BR-f05c-nhan-ban-phase-015, BR-f05c-nhan-ban-phase-016, BR-f05c-nhan-ban-phase-017, BR-f05c-nhan-ban-phase-018, BR-f05c-nhan-ban-phase-019, BR-f05c-nhan-ban-phase-020, BR-f05c-nhan-ban-phase-021, BR-f05c-nhan-ban-phase-022, BR-f05c-nhan-ban-phase-023, BR-f05c-nhan-ban-phase-024, BR-f05c-nhan-ban-phase-025 |
| US-04 | Là coach, tôi muốn sửa bản nhân bản mà không ảnh hưởng phase nguồn hay học viên khác, và ngược lại. | BR-f05c-nhan-ban-phase-026, BR-f05c-nhan-ban-phase-027, BR-f05c-nhan-ban-phase-028 |
| US-05 | Là coach, tôi muốn thư viện không xoá được bài tập hay thực phẩm đang có trong bản nhân bản. | BR-f05c-nhan-ban-phase-029, BR-f05c-nhan-ban-phase-030 |

## 3. Business Rules
Mọi quy tắc dưới đây là Thêm mới (feature mới, living doc riêng). Các quy tắc soạn phase của F05a/F05b vẫn áp dụng cho bản nhân bản sau khi tạo (đó là một phase Nháp bình thường); quy tắc của F05a/F05b giữ nguyên.

### Tìm phase nguồn
- `BR-f05c-nhan-ban-phase-001` — Phase tìm được để nhân bản là phase của mọi học viên thuộc coach, ở mọi trạng thái phase (kể cả Nháp và đã kết thúc).
  - ✅ Tìm "PPL" → thấy phase nháp "PPL + Upper" của học viên C
  - ✅ Học viên D có phase đã kết thúc "Cut 8 tuần" → tìm "Cut" thấy phase đó
  - ❌ Phase "PPL Pro" thuộc học viên của coach khác → không tìm thấy
- `BR-f05c-nhan-ban-phase-002` — Phase của học viên ở mọi trạng thái coaching (đang coaching, tạm dừng, đã kết thúc) đều tìm được để nhân bản.
  - ✅ Học viên E đã kết thúc coaching, có phase "Bulk 12 tuần" → tìm "Bulk" thấy phase đó
  - ✅ Học viên F đang tạm dừng → tìm tên "F" thấy các phase của F
- `BR-f05c-nhan-ban-phase-003` — Một phase khớp khi tìm nếu tên phase hoặc tên học viên sở hữu phase chứa từ khoá, không phân biệt chữ hoa/thường và dấu tiếng Việt.
  - ✅ Từ khoá "upper" → thấy phase "PPL + Upper"
  - ✅ Từ khoá "nguyen" → thấy mọi phase của học viên "Nguyễn Văn A"
  - ❌ Từ khoá "Legs" khi không phase nào có "Legs" trong tên và không học viên nào có "Legs" trong tên → không có kết quả (dù có buổi tên "Legs" trong phase)
- `BR-f05c-nhan-ban-phase-004` — Phase thuộc học viên của coach khác không nhân bản được và được xử lý như không tồn tại.
  - ❌ Coach nhân bản phase của học viên thuộc coach khác → báo không tìm thấy, không tạo phase nào

### Học viên đích và phase mới
- `BR-f05c-nhan-ban-phase-005` — Học viên đích của nhân bản phải là học viên của coach; học viên của coach khác được xử lý như không tồn tại.
  - ✅ Nhân bản phase của C cho học viên A của mình → tạo được
  - ❌ Nhân bản cho học viên thuộc coach khác → báo không tìm thấy, không tạo phase nào
- `BR-f05c-nhan-ban-phase-006` — Học viên đích phải đang coaching hoặc đang tạm dừng.
  - ✅ Học viên A đang coaching → nhân bản được
  - ✅ Học viên B đang tạm dừng → nhân bản được
  - ❌ Học viên đích đã kết thúc coaching → từ chối, không tạo phase nào
- `BR-f05c-nhan-ban-phase-007` — Mỗi lần nhân bản tạo đúng một phase cho đúng một học viên đích.
  - ✅ Nhân bản phase của C cho A → chỉ A có thêm một phase
  - ✅ Muốn có cho A và B → nhân bản hai lần, mỗi lần một học viên
- `BR-f05c-nhan-ban-phase-008` — Học viên đích được là chính học viên sở hữu phase nguồn.
  - ✅ Nhân bản phase 1 của A cho A → A có thêm một phase nháp, phase 1 vẫn còn
- `BR-f05c-nhan-ban-phase-009` — Bản nhân bản là một phase mới ở trạng thái Nháp, thuộc chương trình của học viên đích, bất kể trạng thái của phase nguồn.
  - ✅ Nhân bản phase đã kết thúc của C cho A → A có thêm một phase Nháp
  - ✅ A chưa có phase nào → sau khi nhân bản, chương trình của A có 1 phase Nháp
  - ❌ Bản nhân bản mang trạng thái đã kết thúc của phase nguồn → sai
- `BR-f05c-nhan-ban-phase-010` — Ngày bắt đầu của bản nhân bản là bắt buộc và do coach nhập khi nhân bản, kể cả ngày trong quá khứ.
  - ✅ Nhân bản phase của C cho A, ngày bắt đầu 08/12/2026 → A có phase nháp bắt đầu 08/12/2026
  - ✅ Ngày bắt đầu hôm qua → tạo được
  - ❌ Không nhập ngày bắt đầu → báo thiếu ngày bắt đầu, không tạo phase nào
- `BR-f05c-nhan-ban-phase-011` — Bản nhân bản không lấy ngày bắt đầu của phase nguồn.
  - ✅ Phase nguồn bắt đầu 03/11, coach nhập 08/12 → bản nhân bản bắt đầu 08/12
  - ❌ Bản nhân bản bắt đầu 03/11 như phase nguồn → sai
- `BR-f05c-nhan-ban-phase-012` — Khoảng ngày của bản nhân bản (từ ngày bắt đầu mới, theo số tuần chép từ phase nguồn) không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong chương trình của học viên đích.
  - ✅ A có phase đã lên lịch kết thúc 07/12; nhân bản phase 4 tuần, bắt đầu 08/12 → tạo được
  - ❌ A có phase đã lên lịch kết thúc 07/12; nhân bản phase 4 tuần, bắt đầu 05/12 → từ chối, báo trùng với phase đó, không tạo phase nào
- `BR-f05c-nhan-ban-phase-013` — Khoảng ngày của bản nhân bản được phép chồng lên khoảng ngày của các phase Nháp trong chương trình của học viên đích.
  - ✅ A có phase nháp bắt đầu 08/12; nhân bản cho A, bắt đầu 08/12 → tạo được, A có 2 phase nháp
- `BR-f05c-nhan-ban-phase-014` — Tên của bản nhân bản ban đầu là tên phase nguồn.
  - ✅ Nhân bản "PPL + Upper" của C cho A → A có phase nháp "PPL + Upper"
  - ✅ Nhân bản "PPL + Upper" của A cho A → A có hai phase cùng tên "PPL + Upper"

### Nội dung được chép
- `BR-f05c-nhan-ban-phase-015` — Bản nhân bản có cùng số tuần, số buổi mỗi tuần, mục tiêu và ghi chú lịch tuần với phase nguồn.
  - ✅ Phase nguồn 4 tuần, 4 buổi mỗi tuần, mục tiêu "Recomp · giảm mỡ, tăng cơ", ghi chú "Nghỉ Thứ 4 và Chủ nhật." → bản nhân bản có đúng các giá trị đó
  - ✅ Phase nguồn không có mục tiêu → bản nhân bản không có mục tiêu
- `BR-f05c-nhan-ban-phase-016` — Bản nhân bản có đủ các buổi của phase nguồn, theo đúng thứ tự, mỗi buổi giữ tên, kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú.
  - ✅ Phase nguồn có Push (PUSH), Pull (PULL), Legs (LEGS), Upper (UPPER) → bản nhân bản có 4 buổi đó theo cùng thứ tự và cùng thông tin
  - ❌ Bản nhân bản thiếu buổi Upper → sai
- `BR-f05c-nhan-ban-phase-017` — Mỗi buổi của bản nhân bản được xếp vào cùng thứ trong lịch tuần mẫu như buổi tương ứng của phase nguồn; buổi chưa xếp ngày ở phase nguồn vẫn chưa xếp ngày.
  - ✅ Phase nguồn: Push thứ Hai, Pull thứ Ba, Legs thứ Sáu, Upper chưa xếp ngày → bản nhân bản y hệt
  - ❌ Bản nhân bản xếp Upper vào thứ Bảy → sai
- `BR-f05c-nhan-ban-phase-018` — Mỗi buổi của bản nhân bản có đủ các bài của buổi tương ứng ở phase nguồn, theo đúng thứ tự, mỗi bài giữ Sets, Reps, RIR/RPE, thời gian nghỉ và ghi chú.
  - ✅ Buổi Legs nguồn: Hack Squat 3 sets 6–8 RIR 1–2 nghỉ 150 giây "Chân hẹp", rồi Leg Curl 3 sets 10–12 → bản nhân bản y hệt
  - ✅ Buổi có Squat hai lần với liều khác nhau → bản nhân bản có cả hai lần
- `BR-f05c-nhan-ban-phase-019` — Mỗi bài của bản nhân bản giữ đúng bản chụp thông tin bài (tên, nhóm cơ, dụng cụ, link video) của bài tương ứng ở phase nguồn, không lấy lại từ thư viện bài tập.
  - ✅ Thư viện đổi tên "Hack Squat" thành "Hack Squat máy" sau khi soạn phase của C → bản của A vẫn là "Hack Squat"
  - ✅ Bài "Sissy Squat" đã ẩn trong thư viện nhưng có trong phase của C → bản của A vẫn có "Sissy Squat"
  - ❌ Bản nhân bản hiện link video mới của thư viện → sai
- `BR-f05c-nhan-ban-phase-020` — Thực đơn của bản nhân bản có đủ các bữa của phase nguồn theo đúng thứ tự, mỗi bữa giữ tên, giờ ăn và các món theo đúng thứ tự với lượng của từng món.
  - ✅ Thực đơn nguồn 5 bữa, "Bữa sáng" 07:00–08:00 có Trứng gà 2 quả rồi Yến mạch 50 gram → bản nhân bản y hệt
  - ✅ Phase nguồn chưa có thực đơn → bản nhân bản chưa có thực đơn
- `BR-f05c-nhan-ban-phase-021` — Mỗi món của bản nhân bản giữ đúng bản chụp thông tin thực phẩm (tên, nhóm macro chính, đơn vị tính, kcal/Carb/Fat/Protein hoặc không tính macro) của món tương ứng ở phase nguồn, không lấy lại từ thư viện thực phẩm.
  - ✅ Thư viện sửa Protein "Ức gà" từ 22,5 thành 23 sau khi soạn phase của C → món ức gà trong bản của A vẫn tính theo 22,5
  - ✅ "Dứa" đã ẩn trong thư viện nhưng có trong thực đơn của C → bản của A vẫn có món "Dứa"
  - ❌ Tổng kcal của bản nhân bản khác tổng kcal của phase nguồn → sai
- `BR-f05c-nhan-ban-phase-022` — Bản nhân bản có thực đơn gốc giống thực đơn gốc của phase nguồn (bữa, giờ ăn, món, lượng, thứ tự, bản chụp); phase nguồn chưa có thực đơn gốc thì bản nhân bản cũng chưa có.
  - ✅ Phase của C đã chốt thực đơn gốc → về thực đơn gốc trên bản của A cho ra đúng thực đơn gốc của C
  - ✅ Phase của C chưa chốt thực đơn gốc → bản của A chưa có thực đơn gốc
- `BR-f05c-nhan-ban-phase-023` — Các món và bữa đang được đánh dấu khác gốc ở phase nguồn cũng được đánh dấu khác gốc ở bản nhân bản, và chỉ những món, bữa đó.
  - ✅ Phase của C có cá trắng đổi từ ức gà và "Bữa sáng" bị bỏ hạnh nhân so với gốc → bản của A đánh dấu đúng món cá trắng và "Bữa sáng"
  - ❌ Bản của A đánh dấu mọi món là khác gốc → sai
- `BR-f05c-nhan-ban-phase-024` — Bản nhân bản có đủ thực phẩm bổ sung của phase nguồn theo đúng thứ tự, mỗi thực phẩm bổ sung giữ tên, liều, nhóm và thời điểm dùng.
  - ✅ Phase nguồn có "Creatine" 5 gram Pre-workout "Trước buổi tập" và "Omega 3" Vi chất → bản nhân bản y hệt
- `BR-f05c-nhan-ban-phase-025` — Bản nhân bản có cùng chỉ tiêu hoạt động (bước, ngủ, nước, muối, cân nặng) và cùng tập chỉ số check-in với phase nguồn, kể cả khi tập chỉ số check-in của phase nguồn rỗng.
  - ✅ Phase nguồn: bước 10.000–12.000, ngủ từ 7 giờ, cân nặng "Giảm 0,2–0,3 kg/tuần", check-in Cân nặng và Vòng eo → bản nhân bản y hệt
  - ✅ Phase nguồn không chọn chỉ số check-in nào → bản nhân bản cũng không có chỉ số check-in nào
  - ❌ Bản nhân bản nhận chỉ số check-in mặc định của phase mới thay vì của phase nguồn → sai
- `BR-f05c-nhan-ban-phase-026` — Bản nhân bản lấy nội dung phase nguồn đã lưu tại thời điểm nhân bản.
  - ✅ Phase của C lưu lần cuối có 4 buổi → bản của A có 4 buổi
  - ❌ Nơi khác đang sửa phase của C (thêm buổi thứ 5, chưa lưu) mà bản của A có buổi thứ 5 → sai

### Độc lập hai chiều
- `BR-f05c-nhan-ban-phase-027` — Sửa bản nhân bản không làm đổi phase nguồn hay bất kỳ bản nhân bản nào khác.
  - ✅ Nhân bản phase của C cho A và B, sửa liều Hack Squat trong bản của A → bản của B và phase của C không đổi
  - ❌ Bản của B đổi theo bản của A → sai
- `BR-f05c-nhan-ban-phase-028` — Sửa hoặc xoá phase nguồn sau khi nhân bản không làm đổi bản nhân bản.
  - ✅ Đổi món trong thực đơn của C sau khi nhân bản → bản của A không đổi
  - ✅ Xoá phase nguồn (Nháp) của C → bản của A vẫn còn nguyên

### Thư viện và bản nhân bản
- `BR-f05c-nhan-ban-phase-029` — Bài tập có trong bản nhân bản (kể cả khi bản nhân bản là Nháp) thì không xoá được khỏi thư viện bài tập, chỉ ẩn được.
  - ❌ Xoá phase nguồn của C, rồi xoá "Hack Squat" vẫn còn trong bản của A → từ chối, gợi ý ẩn
  - ✅ Xoá cả phase của C và bản của A (đều Nháp, là hai phase duy nhất có "Hack Squat"), rồi xoá "Hack Squat" → xoá được
- `BR-f05c-nhan-ban-phase-030` — Thực phẩm có trong thực đơn hoặc thực đơn gốc của bản nhân bản (kể cả khi bản nhân bản là Nháp) thì không xoá được khỏi thư viện thực phẩm, chỉ ẩn được.
  - ❌ Xoá phase nguồn của C, rồi xoá "Cơm trắng" vẫn còn trong thực đơn bản của A → từ chối, gợi ý ẩn
  - ❌ "Hạnh nhân" chỉ còn trong thực đơn gốc của bản của A → không xoá được, gợi ý ẩn

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f05c-nhan-ban-phase-001` (Performance) — Nhân bản một phase ở mức tối đa của F05a và F05b (52 tuần, 7 buổi × 12 bài, thực đơn 8 bữa × 15 món, thực đơn gốc cùng cỡ, 20 thực phẩm bổ sung) có p95 < 500 ms.
- `NFR-f05c-nhan-ban-phase-002` (Performance) — Tìm phase nguồn trên 200 học viên, mỗi học viên 10 phase, có p95 < 500 ms.
- `NFR-f05c-nhan-ban-phase-003` (Security) — Coach chỉ tìm, xem làm nguồn và nhân bản được phase của học viên mình, và chỉ nhân bản cho học viên của mình; học viên không truy cập được chức năng nhân bản.
- `NFR-f05c-nhan-ban-phase-004` (Data integrity) — Nhân bản là trọn vẹn: hoặc tạo đủ phase mới với toàn bộ nội dung, hoặc không tạo gì; không có phase nháp nhân bản dở.

## 5. Out of Scope
- Nhân bản cho nhiều học viên trong một lần.
- Thư viện template riêng (PRD F05 chỉ nhân bản phase cũ).
- Phase có nhiều phiên bản giáo án: khi có (F06), nhân bản lấy phiên bản nào chốt ở F06.
- Nhân bản một phần phase (chỉ buổi tập, chỉ thực đơn…); nhân bản một buổi hay một bữa riêng lẻ.
- Ghi nhớ bản nhân bản được tạo từ phase nào; audit log cho thao tác nhân bản (danh sách audit của CLAUDE.md không gồm nhân bản).
- Nhân bản phase giữa các coach.
- Màn hình, ô tìm kiếm, bố cục kết quả và luồng thao tác nhân bản (tech-design, mục UI).

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Tên mặc định của bản nhân bản (BR-f05c-nhan-ban-phase-014)? Lựa chọn: (a) giữ nguyên tên phase nguồn; (b) "Bản sao của <tên>"; (c) coach bắt buộc nhập tên khi nhân bản. Đề xuất (a): coach đổi tên sau trong phase nháp; (b) có thể vượt 100 ký tự. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-02 | Khi nhân bản, coach chỉ nhập ngày bắt đầu hay được sửa luôn tên/số tuần (BR-f05c-nhan-ban-phase-010, BR-f05c-nhan-ban-phase-015)? Đề xuất: chỉ nhập ngày bắt đầu; mọi thứ khác sửa sau trên phase nháp vừa tạo. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-03 | Cách khớp từ khoá khi tìm (BR-f05c-nhan-ban-phase-003)? Đề xuất: chứa từ khoá, không phân biệt hoa/thường và dấu tiếng Việt, khớp tên phase hoặc tên học viên; từ khoá trống thì liệt kê mọi phase của coach. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-04 | Ngày bắt đầu của bản nhân bản được là ngày quá khứ không (BR-f05c-nhan-ban-phase-010)? Đề xuất: được, giống phase tạo mới ở F05a. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-05 | Kiểm tra chồng ngày (BR-f05c-nhan-ban-phase-012) có tính phase Tạm dừng không? Đề xuất: dùng đúng quy tắc chồng ngày hiện có của phase (Đã lên lịch, Đang chạy); có thêm Tạm dừng hay không chốt ở F06 và áp dụng chung cho mọi phase. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-06 | Phase nguồn có bài/thực phẩm đã ẩn hoặc đã sửa trong thư viện thì bản nhân bản giữ bản chụp cũ hay cập nhật (BR-f05c-nhan-ban-phase-019, BR-f05c-nhan-ban-phase-021)? Discovery 2026-12-01 đã chốt giữ bản chụp; chỉ cần PO xác nhận bản nhân bản vẫn chứa bài/thực phẩm đang ẩn (dù không thêm mới được bài/thực phẩm ẩn). Đề xuất: giữ. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-07 | Đánh dấu khác gốc ở bản nhân bản (BR-f05c-nhan-ban-phase-023): giữ y như phase nguồn hay coi thực đơn hiện tại là gốc mới? Đề xuất: giữ y như phase nguồn (chép cả thực đơn gốc và quan hệ món/bữa với gốc), để "về thực đơn gốc" trên bản nhân bản hoạt động như ở phase nguồn. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-08 | Nhân bản lấy nội dung nào khi phase nguồn đang được sửa ở nơi khác (BR-f05c-nhan-ban-phase-026)? Đề xuất: nội dung đã lưu gần nhất; thay đổi chưa lưu không được chép. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-09 | Prototype không có màn nhân bản (chỉ có mục rail "Giáo án và template" ở `AdSoanGiaoAn`). Đề xuất: lối vào "Nhân bản phase cũ" trên màn Giáo án của học viên đích; tìm theo từ khoá → chọn phase nguồn → nhập ngày bắt đầu → mở phase nháp vừa tạo; chi tiết ở tech-design §UI (phần suy ra). | UX | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-10 | BR-f05c-nhan-ban-phase-004 (phase của học viên coach khác không nhân bản được) chỉ có ví dụ ❌ "coach khác", và MVP chỉ có 1 coach nên coach không gặp trường hợp này khi dùng thật (chỉ request tự chế mới gửi được); ví dụ "coach khác" của BR-f05c-nhan-ban-phase-001 và BR-f05c-nhan-ban-phase-005 cũng vậy. Lựa chọn: (a) chuyển BR-f05c-nhan-ban-phase-004 thành một phần của NFR-f05c-nhan-ban-phase-003 (phủ bằng integration test phân quyền, không có scenario living doc); (b) giữ là BR, viết scenario @api dựng coach thứ hai bằng dữ liệu test. Đề xuất (a), giống F05b (thực phẩm của coach khác → integration test phân quyền). Tạm thời living doc không có scenario cho BR-f05c-nhan-ban-phase-004 (cảnh báo coverage được chấp nhận). | Business | ❌ | PO | (chờ PO — tạm theo đề xuất) |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F05a Phase và buổi tập (phase nháp, chương trình, lịch tuần, buổi, bài, bản chụp bài, quy tắc chồng ngày, trạng thái học viên) | feature | available |
| F05b Thực đơn và chỉ tiêu (thực đơn, thực đơn gốc và đánh dấu khác gốc, thực phẩm bổ sung, chỉ tiêu, chỉ số check-in, bản chụp thực phẩm) | feature | available |
| F03/F04 Thư viện bài tập, thực phẩm (ẩn, chặn xoá bài/thực phẩm đang dùng) | feature | available |
| F02 Hồ sơ học viên (tên học viên, trạng thái coaching, coach sở hữu) | feature | available |
| F06 Phát hành — phase Đã lên lịch/Đang chạy cho quy tắc chồng ngày; phiên bản giáo án khi nhân bản phase có nhiều phiên bản | feature | pending |
