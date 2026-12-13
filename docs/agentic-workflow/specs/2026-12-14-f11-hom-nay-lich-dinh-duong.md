---
doc-id: 2026-12-14-f11-hom-nay-lich-dinh-duong
status: completed
---

# Spec: F11 — Hôm nay, Lịch và giáo án, Dinh dưỡng, Thuật ngữ (web học viên)

## 1. Problem & Why
Học viên mở web trên điện thoại cần thấy ngay mình đang ở phase nào, tuần nào, hôm nay tập buổi gì và chỉ tiêu hôm nay ra sao; xem được toàn bộ giáo án đang hiệu lực, thực đơn, thực phẩm bổ sung và tra cứu thuật ngữ (RIR, RPE, tempo…). Khi bận, học viên tự dời buổi sang ngày khác trong tuần mà không phải chờ coach. Đến nay web học viên mới có đăng nhập và một trang Hôm nay trống.

PRD gốc: `docs/prd/F11-hom-nay-lich-dinh-duong.md` (rule 38, 70, 71, 82). Màn HV01, HV02, HV06 và Thuật ngữ trong prototype. Ba góc nhìn Product, Developer, Tester đã soát ngày 14/12/2026; PO uỷ quyền chốt các câu hỏi theo đề xuất (mục 6).

Quy ước chung: mọi ngày theo giờ Việt Nam; "hôm nay" là ngày Việt Nam hiện tại. Tuần n của phase là 7 ngày tập bắt đầu từ ngày bắt đầu + 7 × (n − 1), lùi theo số ngày đã tạm dừng trước đó. Ngày kết thúc dự kiến = ngày bắt đầu + số tuần × 7 − 1 + tổng số ngày đã tạm dừng. "Buổi" là buổi trong lịch tuần mẫu của giáo án (mỗi thứ tối đa một buổi). "Nhật ký" của một ngày là bản ghi buổi tập của ngày đó ở bất kỳ trạng thái nào (lưu dở, hoàn thành, bỏ buổi). Phase trong ví dụ: Phase 1 bắt đầu thứ Hai 30/11, 4 tuần (kết thúc dự kiến 27/12), lịch tuần: thứ Hai Push, thứ Ba Pull, thứ Năm Legs, thứ Bảy Upper, còn lại nghỉ.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là học viên, tôi muốn biết phase nào đang áp dụng cho mình và chỉ thấy giáo án coach đã phát hành, để không bị nhầm với bản coach đang soạn | BR-f11-hom-nay-lich-dinh-duong-001, BR-f11-hom-nay-lich-dinh-duong-002, BR-f11-hom-nay-lich-dinh-duong-003, BR-f11-hom-nay-lich-dinh-duong-004 |
| US-02 | Là học viên, tôi muốn thấy buổi tập và chỉ tiêu của hôm nay và từng ngày trong tuần theo đúng giáo án đang hiệu lực, để tập đúng kế hoạch | BR-f11-hom-nay-lich-dinh-duong-005, BR-f11-hom-nay-lich-dinh-duong-006, BR-f11-hom-nay-lich-dinh-duong-007, BR-f11-hom-nay-lich-dinh-duong-008, BR-f11-hom-nay-lich-dinh-duong-009, BR-f11-hom-nay-lich-dinh-duong-010 |
| US-03 | Là học viên, tôi muốn tự dời buổi sang ngày khác trong tuần khi bận, để không bỏ buổi mà không phải chờ coach duyệt | BR-f11-hom-nay-lich-dinh-duong-011, BR-f11-hom-nay-lich-dinh-duong-012, BR-f11-hom-nay-lich-dinh-duong-013, BR-f11-hom-nay-lich-dinh-duong-014, BR-f11-hom-nay-lich-dinh-duong-015, BR-f11-hom-nay-lich-dinh-duong-016, BR-f11-hom-nay-lich-dinh-duong-017, BR-f11-hom-nay-lich-dinh-duong-018, BR-f11-hom-nay-lich-dinh-duong-019, BR-f11-hom-nay-lich-dinh-duong-020 |
| US-04 | Là coach, tôi muốn việc tạm dừng phase không để lại lần dời buổi lệch lịch, để lịch sau khi tiếp tục vẫn đúng | BR-f11-hom-nay-lich-dinh-duong-021 |
| US-05 | Là học viên, tôi muốn xem mục tiêu kcal, macro, thực đơn theo bữa và thực phẩm bổ sung, để ăn đúng kế hoạch | BR-f11-hom-nay-lich-dinh-duong-022, BR-f11-hom-nay-lich-dinh-duong-023 |
| US-06 | Là học viên, tôi muốn tra cứu thuật ngữ coach dùng trong giáo án, để hiểu RIR, RPE, tempo… | BR-f11-hom-nay-lich-dinh-duong-024 |

## 3. Business Rules

### Phase học viên thấy
- `BR-f11-hom-nay-lich-dinh-duong-001` — Học viên xem được nội dung giáo án (buổi, bài, thực đơn, thực phẩm bổ sung, chỉ tiêu, lời dặn lịch tuần) của phase Đang chạy, Tạm dừng hoặc Đã kết thúc của chính mình. _(Thêm mới — PRD rule 38)_
  - ✅ Phase 1 Đang chạy → học viên xem được buổi, bài, thực đơn và chỉ tiêu của phase 1
  - ✅ Phase 1 Tạm dừng → học viên vẫn xem được giáo án phase 1
  - ✅ Phase 1 Đã kết thúc, chưa có phase mới → học viên xem lại được giáo án phase 1
- `BR-f11-hom-nay-lich-dinh-duong-002` — Với phase Đã lên lịch, học viên chỉ biết tên phase và ngày bắt đầu đã hẹn, không thấy nội dung giáo án. _(Thêm mới — PRD rule 38)_
  - ✅ Phase 3 Đã lên lịch từ 08/12 → học viên biết "Phase 3 bắt đầu 08/12"
  - ✅ Phase 3 hẹn 08/12, hôm nay 10/12, phase 2 vẫn đang chạy → học viên biết phase 3 bắt đầu khi phase hiện tại kết thúc
  - ❌ Học viên xem được bài tập hoặc thực đơn của phase Đã lên lịch → sai
- `BR-f11-hom-nay-lich-dinh-duong-003` — Phase Nháp không hiện với học viên dưới bất kỳ hình thức nào, kể cả tên và ngày bắt đầu. _(Thêm mới — PRD rule 38)_
  - ✅ Học viên có phase 1 Đang chạy và phase 2 Nháp → học viên chỉ biết phase 1
  - ❌ Học viên biết phase 2 Nháp tồn tại hoặc ngày bắt đầu của nó → sai
- `BR-f11-hom-nay-lich-dinh-duong-004` — Phase hiện tại của học viên là phase Đang chạy hoặc Tạm dừng; khi không có, là phase Đã lên lịch có ngày hẹn sớm nhất; khi cũng không có, là phase Đã kết thúc gần nhất. _(Thêm mới)_
  - ✅ Phase 1 Đã kết thúc, phase 2 Đang chạy, phase 3 Đã lên lịch → phase hiện tại là phase 2
  - ✅ Phase 2 Đã kết thúc, phase 3 Đã lên lịch 08/12 → phase hiện tại là phase 3, học viên biết "Phase 3 bắt đầu 08/12"
  - ✅ Chỉ có phase 1 Đã kết thúc → phase hiện tại là phase 1
  - ✅ Học viên chưa có phase nào ngoài phase Nháp → không có phase hiện tại, học viên biết coach đang chuẩn bị giáo án

### Buổi và chỉ tiêu theo ngày
- `BR-f11-hom-nay-lich-dinh-duong-005` — Buổi tập, chỉ tiêu, thực đơn và thực phẩm bổ sung của một ngày lấy theo phiên bản giáo án có hiệu lực vào ngày đó theo giờ Việt Nam. _(Thêm mới — PRD rule 70)_
  - ✅ Hôm nay 24/11, bản 2 hiệu lực từ 24/11 → học viên thấy buổi và chỉ tiêu của bản 2
  - ✅ 23:59 ngày 23/11 giờ Việt Nam, bản 2 hiệu lực từ 24/11 → học viên vẫn thấy bản 1
  - ✅ Bản 2 chờ hiệu lực từ thứ Năm 03/12, học viên xem lịch tuần 1 hôm 30/11 → thứ Hai đến thứ Tư theo bản 1, thứ Năm trở đi theo bản 2
  - ❌ Bản đã huỷ hoặc không được áp dụng làm thay đổi buổi hay chỉ tiêu học viên thấy → sai
- `BR-f11-hom-nay-lich-dinh-duong-006` — Buổi đã được dời giữ nội dung (bài, liều, ghi chú) của buổi theo phiên bản có hiệu lực ở ngày gốc. _(Thêm mới)_
  - ✅ Push thứ Hai 30/11 (bản 1) dời sang thứ Tư 02/12, bản 2 hiệu lực từ 01/12 → thứ Tư học viên thấy bài của Push bản 1
  - ✅ Push dời từ thứ Hai sang thứ Tư cùng phiên bản → thứ Tư học viên thấy đúng bài của Push
- `BR-f11-hom-nay-lich-dinh-duong-007` — Ngày phase đang hoặc đã tạm dừng không có buổi tập. _(Thêm mới)_
  - ✅ Phase 1 tạm dừng từ 04/12, hôm nay 05/12 → hôm nay không có buổi, học viên biết phase đang tạm dừng từ 04/12
  - ✅ Phase 1 đã dừng 04/12–08/12 rồi tiếp tục → học viên xem tuần đó thấy 04/12–08/12 không có buổi
- `BR-f11-hom-nay-lich-dinh-duong-008` — Phase Đang chạy đã qua ngày kết thúc dự kiến vẫn có buổi theo lịch tuần cho tới khi coach kết thúc phase. _(Thêm mới)_
  - ✅ Phase 1 kết thúc dự kiến 27/12, hôm nay thứ Hai 28/12, phase vẫn Đang chạy → hôm nay có buổi Push
- `BR-f11-hom-nay-lich-dinh-duong-009` — Phase Đã kết thúc không có buổi tập từ sau ngày kết thúc thực tế. _(Thêm mới)_
  - ✅ Phase 1 kết thúc ngày 20/12, hôm nay thứ Hai 21/12 → hôm nay không có buổi
  - ❌ Học viên thấy buổi Push ngày 21/12 của phase đã kết thúc 20/12 → sai
- `BR-f11-hom-nay-lich-dinh-duong-010` — Buổi kế tiếp là buổi dự kiến có ngày gần nhất sau hôm nay trong phase hiện tại, tính cả các buổi đã dời. _(Thêm mới)_
  - ✅ Hôm nay thứ Hai 30/11 → buổi kế tiếp là Pull, thứ Ba 01/12
  - ✅ Pull đã dời từ thứ Ba 01/12 sang thứ Tư 02/12, hôm nay 30/11 → buổi kế tiếp là Pull, thứ Tư 02/12
  - ✅ Hôm nay là ngày có buổi cuối cùng của phase đã kết thúc ngày đó → không có buổi kế tiếp

### Dời buổi
- `BR-f11-hom-nay-lich-dinh-duong-011` — Chỉ dời được buổi của phase Đang chạy. _(Thêm mới — PRD rule 71)_
  - ✅ Phase 1 Đang chạy, dời Push thứ Hai sang thứ Tư cùng tuần → được
  - ❌ Phase 1 Tạm dừng hoặc Đã kết thúc → từ chối, lịch giữ nguyên
- `BR-f11-hom-nay-lich-dinh-duong-012` — Buổi đã có nhật ký ở bất kỳ trạng thái nào không dời được. _(Thêm mới — PRD rule 71: "buổi đã hoàn thành")_
  - ✅ Push thứ Hai chưa có nhật ký → dời được
  - ❌ Push thứ Hai đã có nhật ký hoàn thành → từ chối, lịch giữ nguyên
  - ❌ Push thứ Hai có nhật ký lưu dở hoặc bỏ buổi → từ chối
- `BR-f11-hom-nay-lich-dinh-duong-013` — Ngày mới của buổi phải thuộc cùng tuần phase với buổi. _(Thêm mới — PRD rule 71)_
  - ✅ Dời Push từ thứ Hai 30/11 sang Chủ nhật 06/12 (ngày cuối tuần 1) → được
  - ❌ Dời Upper thứ Bảy 05/12 sang thứ Hai 07/12 (tuần 2) → từ chối, báo cần liên hệ coach
  - ✅ Phase bắt đầu thứ Tư → tuần 1 từ thứ Tư tới thứ Ba tuần sau; dời buổi thứ Sáu sang thứ Ba kế tiếp → được
- `BR-f11-hom-nay-lich-dinh-duong-014` — Ngày mới của buổi không được trước hôm nay. _(Thêm mới)_
  - ✅ Push thứ Hai 30/11 bị lỡ, chưa có nhật ký, hôm nay thứ Tư 02/12 → dời sang 02/12 hoặc ngày nghỉ sau đó trong tuần được
  - ❌ Hôm nay 02/12, dời Legs thứ Năm 03/12 sang thứ Ba 01/12 → từ chối
- `BR-f11-hom-nay-lich-dinh-duong-015` — Ngày mới của buổi không được sau ngày kết thúc dự kiến của phase. _(Thêm mới)_
  - ✅ Tuần cuối 21/12–27/12, dời Upper thứ Bảy 26/12 sang Chủ nhật 27/12 → được
  - ❌ Phase đã quá ngày kết thúc dự kiến 27/12, hôm nay 28/12, dời Push sang 29/12 → từ chối
- `BR-f11-hom-nay-lich-dinh-duong-016` — Chỉ dời buổi vào ngày chưa có buổi tập và chưa có nhật ký. _(Thêm mới — PRD rule 82)_
  - ✅ Dời Push sang thứ Tư (ngày nghỉ) → được
  - ✅ Push thứ Hai đã dời sang thứ Tư, dời Pull từ thứ Ba sang thứ Hai → được (thứ Hai đã trống)
  - ❌ Dời Pull vào thứ Năm đã có Legs → từ chối, báo ngày đó đã có buổi
  - ❌ Push đã dời sang thứ Tư, dời Pull sang thứ Tư → từ chối, báo ngày đó đã có buổi
  - ❌ Ngày nghỉ thứ Tư đã có nhật ký → từ chối
- `BR-f11-hom-nay-lich-dinh-duong-017` — Dời buổi không làm tăng hay giảm số buổi của tuần: buổi chuyển khỏi ngày cũ và có ở ngày mới. _(Thêm mới — PRD rule 71)_
  - ✅ Dời Push từ thứ Hai sang thứ Tư → tuần 1 vẫn 4 buổi, thứ Hai nghỉ, thứ Tư có Push
  - ✅ Push đã dời sang thứ Tư, dời tiếp sang thứ Sáu → tuần 1 vẫn đúng một buổi Push, ở thứ Sáu; thứ Tư trở lại ngày nghỉ
  - ❌ Sau hai lần dời, Push có ở cả thứ Tư và thứ Sáu → sai
- `BR-f11-hom-nay-lich-dinh-duong-018` — Dời buổi về đúng ngày gốc trả buổi về lịch ban đầu. _(Thêm mới)_
  - ✅ Push thứ Hai đã dời sang thứ Tư, dời về thứ Hai → thứ Hai có Push, thứ Tư nghỉ như ban đầu
- `BR-f11-hom-nay-lich-dinh-duong-019` — Buổi dời có hiệu lực ngay, không cần coach duyệt, và coach thấy buổi ở ngày mới. _(Thêm mới — PRD rule 71)_
  - ✅ Học viên dời Push sang thứ Tư → coach xem tiến độ phase thấy buổi Push dự kiến vào thứ Tư
- `BR-f11-hom-nay-lich-dinh-duong-020` — Học viên có trạng thái coaching Đã kết thúc không dời được buổi. _(Thêm mới)_
  - ✅ Học viên Đang coaching hoặc Tạm dừng coaching, phase Đang chạy → dời được
  - ❌ Học viên Đã kết thúc coaching, phase vẫn Đang chạy → từ chối, vẫn xem được giáo án

### Tạm dừng phase và buổi đã dời
- `BR-f11-hom-nay-lich-dinh-duong-021` — Khi coach tạm dừng phase, mọi lần dời buổi có ngày gốc hoặc ngày mới từ ngày tạm dừng trở đi bị huỷ. _(Thêm mới)_
  - ✅ Push thứ Hai 07/12 dời sang thứ Tư 09/12, coach tạm dừng phase ngày 08/12 → lần dời bị huỷ
  - ✅ Push thứ Hai 30/11 dời sang thứ Tư 02/12, coach tạm dừng ngày 04/12 → lần dời giữ nguyên
  - ❌ Sau khi tiếp tục, buổi đã dời trước lúc dừng xuất hiện ở ngày lệch với lịch đã lùi → sai

### Dinh dưỡng
- `BR-f11-hom-nay-lich-dinh-duong-022` — Mục tiêu kcal và macro hằng ngày học viên thấy bằng tổng các món tính được macro trong thực đơn đang hiệu lực. _(Thêm mới)_
  - ✅ Thực đơn có 4 bữa tổng 2.204 kcal, protein 166 g → mục tiêu mỗi ngày 2.204 kcal, protein 166 g
  - ✅ Bữa có món không tính được macro → món vẫn hiện với lượng, không được cộng vào mục tiêu
  - ✅ Phase chưa có thực đơn → không có mục tiêu kcal, học viên biết coach chưa thêm thực đơn
- `BR-f11-hom-nay-lich-dinh-duong-023` — Mỗi thực phẩm bổ sung học viên thấy kèm ngày dùng theo nhóm: Pre-workout và Post-workout dùng ngày tập, Vitamin và Vi chất dùng mỗi ngày. _(Thêm mới)_
  - ✅ Creatine nhóm Post-workout → học viên thấy dùng vào ngày tập
  - ✅ Vitamin D nhóm Vitamin → học viên thấy dùng mỗi ngày
  - ✅ Phase không có thực phẩm bổ sung → học viên biết phase này không có thực phẩm bổ sung

### Thuật ngữ
- `BR-f11-hom-nay-lich-dinh-duong-024` — Thuật ngữ là bộ nội dung chung cố định theo nhóm, học viên xem được kể cả khi chưa có phase. _(Thêm mới)_
  - ✅ Học viên chưa có phase nào → vẫn xem được toàn bộ thuật ngữ
  - ✅ Học viên chọn nhóm "Cường độ" → chỉ thấy thuật ngữ của nhóm đó

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f11-hom-nay-lich-dinh-duong-001` (Security) — Học viên chỉ xem và chỉ dời buổi trong giáo án của chính mình; phase, buổi, ngày của học viên khác coi như không tồn tại; tài khoản coach không dùng được chức năng dành cho học viên.
- `NFR-f11-hom-nay-lich-dinh-duong-002` (Security) — Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của coach: ghi chú hồ sơ học viên, lý do và mục tiêu phase tiếp theo, thực đơn gốc, lý do và người sửa của phiên bản giáo án, các phiên bản đã huỷ hoặc không áp dụng.
- `NFR-f11-hom-nay-lich-dinh-duong-003` (Consistency) — Hai lần dời buổi đồng thời trên cùng phase không bao giờ tạo ra một ngày có hai buổi hay một buổi xuất hiện hai lần; lần dời đến sau bị từ chối nếu không còn hợp lệ.
- `NFR-f11-hom-nay-lich-dinh-duong-004` (Performance) — Trang Hôm nay hiển thị xong dưới 1 giây trên mạng 4G; API phía học viên p95 dưới 500 ms.

## 5. Out of Scope
- Ghi nhật ký buổi, check-in ngày, số bước thực tế, trạng thái đã tập của từng ngày và nhóm "Việc còn thiếu" (nhật ký, check-in) — F12.
- Nộp review tuần và việc review đến hạn — F09.
- Trang Tiến độ phía học viên (HV07) — sau F12.
- Học viên tự sửa giáo án; dời buổi sang tuần khác (PRD).
- Tự huỷ lần dời khi coach phát hành hay áp dụng phiên bản giáo án mới; nếu khi đó một ngày có hai buổi thì học viên thấy cả hai.
- Thông báo cho coach khi học viên dời buổi; lịch sử ai dời buổi.
- Chế độ offline.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Có cho dời buổi sang ngày đã có buổi khác không? | Business | ✅ | PO | Không (PRD đã chốt) |
| OQ-02 | "Buổi đã hoàn thành" gồm những trạng thái nhật ký nào? | Business | ✅ | PO | Mọi trạng thái (lưu dở, hoàn thành, bỏ buổi) — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-03 | Có cho dời buổi đã lỡ (ngày đã qua) và dời vào ngày đã qua không? | Business | ✅ | PO | Dời buổi đã lỡ được; ngày mới không trước hôm nay — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-04 | Lịch các ngày tương lai hiện theo bản chờ có hiệu lực ngày đó không? | Business | ✅ | PO | Có, mỗi ngày theo phiên bản của chính ngày đó — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-05 | Buổi dời sang ngày thuộc phiên bản khác lấy nội dung bản nào; có tự huỷ dời khi coach đổi lịch không? | Business | ✅ | PO | Giữ nội dung ngày gốc; không tự huỷ (Out of Scope) — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-06 | Tạm dừng phase xử lý các lần dời ra sao? | Business | ✅ | PO | Huỷ các lần dời có ngày từ ngày tạm dừng trở đi — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-07 | Trạng thái coaching Đã kết thúc / Tạm dừng ảnh hưởng gì? | Business | ✅ | PO | Vẫn xem được; Đã kết thúc không dời được, Tạm dừng không ảnh hưởng — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-08 | "Việc còn thiếu" và số bước thực tế ở trang Hôm nay có làm trong F11 không? | Business | ✅ | PO | Không, để F12/F09; F11 hiện chỉ tiêu hôm nay — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |
| OQ-09 | Chỉ có phase Đã kết thúc thì học viên thấy gì? | Business | ✅ | PO | Xem lại được giáo án, không có buổi hôm nay — chốt theo đề xuất, PO uỷ quyền 2026-12-14 |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F01 — đăng nhập học viên | feature | available |
| F05/F06 — giáo án, phát hành, phiên bản | feature | available |
| F08 — lịch buổi dự kiến, dời buổi trong tiến độ | feature | available |
| F10 — tạm dừng phase | feature | available |
| F12 — nhật ký buổi (dữ liệu nhật ký chặn dời buổi) | feature | pending (chưa có nhật ký thì không buổi nào bị chặn) |
