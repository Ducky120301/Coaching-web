---
doc-id: 2026-12-05-f06b-phien-ban-giao-an
status: completed
---

# Spec: F06b — Phiên bản giáo án

## 1. Problem & Why
Sau F06a, phase Đang chạy bị khoá hoàn toàn: coach thấy học viên mỏi vai giữa phase cũng không đổi được một bài. Muốn sửa, coach phải kết thúc phase và soạn phase mới, mất lịch sử và làm lệch tuần. PRD `docs/prd/F06-phat-hanh-phien-ban.md` (quy tắc 40, 41, phần "sửa chỉ tiêu" của quy tắc 42, danh sách phiên bản trong mục UX) yêu cầu: chỉnh phase đang chạy bằng phiên bản mới có ngày hiệu lực và lý do, hệ thống ghi người sửa và thời điểm, phần đã tập giữ chỉ tiêu cũ.

F06b mở lại khả năng sửa phase Đang chạy, nhưng chỉ qua phiên bản. Giá trị cốt lõi là dữ liệu đúng: mỗi ngày của phase có đúng một phiên bản áp dụng, phiên bản cũ không bao giờ bị đổi. Trang Hôm nay của học viên (F11, P4) và nhật ký buổi tập (F12, P5) sẽ lấy nội dung theo phiên bản áp dụng ngày tập; F06b chỉ làm phía coach và dữ liệu, chưa có màn học viên và chưa có nhật ký.

PO chốt 8 quyết định ngày 05/12 (7 trong discovery, OQ-08 khi viết spec) trong discovery (phạm vi phiên bản, số bản chờ, thời điểm có Bản 1, nhân bản, hiệu lực hôm nay, ngày hiệu lực tối đa, tóm tắt thay đổi); các quy tắc dưới đây đã theo kết quả đó. "Hôm nay" trong ví dụ là 23/11/2026, phase 2 Đang chạy từ 10/11 đến 07/12 (4 tuần), mọi ngày theo giờ Việt Nam.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn chỉnh giáo án phase đang chạy bằng một phiên bản mới có ngày hiệu lực và lý do, để học viên tập theo nội dung mới từ đúng ngày đó mà phần đã tập không bị đổi. | BR-f06b-phien-ban-giao-an-001, BR-f06b-phien-ban-giao-an-002, BR-f06b-phien-ban-giao-an-003, BR-f06b-phien-ban-giao-an-004, BR-f06b-phien-ban-giao-an-005, BR-f06b-phien-ban-giao-an-006, BR-f06b-phien-ban-giao-an-007, BR-f06b-phien-ban-giao-an-008, BR-f06b-phien-ban-giao-an-009, BR-f06b-phien-ban-giao-an-010, BR-f06b-phien-ban-giao-an-011, BR-f06b-phien-ban-giao-an-012, BR-f06b-phien-ban-giao-an-026, BR-f06b-phien-ban-giao-an-027 |
| US-02 | Là coach, tôi muốn sửa hoặc huỷ phiên bản chưa tới ngày hiệu lực, để chữa nhầm trước khi học viên tập. | BR-f06b-phien-ban-giao-an-013, BR-f06b-phien-ban-giao-an-014, BR-f06b-phien-ban-giao-an-015, BR-f06b-phien-ban-giao-an-016 |
| US-03 | Là coach, tôi muốn xem các phiên bản của phase (số bản, ngày hiệu lực, thay đổi gì, vì sao, ai sửa, lúc nào), để biết giáo án đã thay đổi thế nào. | BR-f06b-phien-ban-giao-an-017, BR-f06b-phien-ban-giao-an-018, BR-f06b-phien-ban-giao-an-019, BR-f06b-phien-ban-giao-an-020 |
| US-04 | Là coach, tôi muốn phase có sẵn Bản 1 khi bắt đầu chạy và nội dung phase luôn là nội dung phiên bản áp dụng hôm nay. | BR-f06b-phien-ban-giao-an-021, BR-f06b-phien-ban-giao-an-022, BR-f06b-phien-ban-giao-an-023, BR-f06b-phien-ban-giao-an-024 |
| US-05 | Là coach, tôi muốn nhân bản một phase đã có nhiều phiên bản mà lấy đúng nội dung mới nhất. | BR-f06b-phien-ban-giao-an-025 |

## 3. Business Rules
Living doc liên quan: `features/giao-an/phat-hanh/phat-hanh-vong-doi.feature` (F06a) và `features/giao-an/soan/nhan-ban-phase.feature` (F05c). Quy tắc 032 của F06a ("Nội dung và thông tin của phase Đang chạy không sửa trực tiếp được") giữ nguyên câu chữ và hành vi: sửa trực tiếp vẫn bị từ chối; F06b thêm đường sửa qua phiên bản. Các quy tắc nhân bản 014 → 016 của F05c (tên, thông tin, buổi lấy từ phase nguồn) được làm rõ bởi BR-f06b-phien-ban-giao-an-025 khi phase nguồn có phiên bản. Mọi quy tắc dưới đây là Thêm mới.

**Tạo phiên bản**
- `BR-f06b-phien-ban-giao-an-001` — Nội dung của phase Đang chạy thay đổi được bằng cách tạo một phiên bản mới. _(Thêm mới)_
  - ✅ Phase 2 Đang chạy, coach tạo phiên bản đổi Machine shoulder press từ 3 lên 4 set, hiệu lực 24/11, lý do "vai trái mỏi" → phiên bản được lưu, chờ tới 24/11
  - ✅ Coach tạo phiên bản đổi thực đơn ngày tập và thêm chỉ tiêu 10.000 bước → phiên bản được lưu
- `BR-f06b-phien-ban-giao-an-002` — Tên phase, mục tiêu và ghi chú lịch tuần của phase Đang chạy thay đổi được qua phiên bản. _(Thêm mới)_
  - ✅ Coach tạo phiên bản đổi tên phase thành "Phase 2 — giảm tải" và đổi mục tiêu, hiệu lực 24/11 → phiên bản được lưu với tên và mục tiêu mới
- `BR-f06b-phien-ban-giao-an-003` — Phiên bản không đổi được ngày bắt đầu và số tuần của phase. _(Thêm mới)_
  - ✅ Phiên bản giữ nguyên ngày bắt đầu 10/11 và 4 tuần → lưu được
  - ❌ Phiên bản đổi số tuần từ 4 lên 6 → từ chối
  - ❌ Phiên bản đổi ngày bắt đầu sang 12/11 → từ chối
- `BR-f06b-phien-ban-giao-an-004` — Chỉ phase Đang chạy tạo được phiên bản. _(Thêm mới)_
  - ✅ Phase 2 Đang chạy → tạo được
  - ❌ Phase đã Kết thúc → từ chối
  - ❌ Phase Đã lên lịch hoặc Nháp → từ chối (phase này sửa trực tiếp như trước)
- `BR-f06b-phien-ban-giao-an-005` — Phase của học viên đã kết thúc coaching không tạo được phiên bản. _(Thêm mới)_
  - ✅ Học viên đang coaching hoặc đang tạm dừng coaching → tạo được
  - ❌ Học viên đã kết thúc coaching, phase vẫn Đang chạy → từ chối
- `BR-f06b-phien-ban-giao-an-006` — Phiên bản bắt buộc có lý do không rỗng. _(Thêm mới)_
  - ✅ Lý do "vai trái mỏi" → lưu
  - ❌ Lý do rỗng hoặc chỉ có khoảng trắng → từ chối
- `BR-f06b-phien-ban-giao-an-007` — Người tạo và thời điểm tạo phiên bản là người đang thực hiện và thời điểm hệ thống lúc tạo. _(Thêm mới)_
  - ✅ Coach tạo phiên bản lúc 23/11 10:40 → phiên bản ghi coach đó, 23/11 10:40
  - ❌ Yêu cầu tạo kèm tên người sửa hoặc thời điểm tự đặt → giá trị đó bị bỏ qua, phiên bản vẫn ghi người đang thực hiện và giờ hệ thống
- `BR-f06b-phien-ban-giao-an-008` — Ngày hiệu lực của phiên bản không sớm hơn hôm nay theo giờ Việt Nam. _(Thêm mới)_
  - ✅ Hiệu lực 23/11 (hôm nay) → được
  - ✅ Hiệu lực 24/11 → được
  - ❌ Hiệu lực 22/11 → từ chối
  - ✅ Lúc 00:05 ngày 23/11 giờ Việt Nam (22/11 17:05 giờ UTC), hiệu lực 23/11 → được
- `BR-f06b-phien-ban-giao-an-009` — Ngày hiệu lực không muộn hơn ngày kết thúc dự kiến của phase, khi hôm nay chưa qua ngày kết thúc dự kiến. _(Thêm mới)_
  - ✅ Hiệu lực 07/12 (ngày kết thúc dự kiến) → được
  - ❌ Hiệu lực 08/12 → từ chối
- `BR-f06b-phien-ban-giao-an-010` — Phase Đang chạy đã qua ngày kết thúc dự kiến chỉ nhận phiên bản có ngày hiệu lực là hôm nay. _(Thêm mới)_
  - ✅ Phase hết dự kiến 07/12, hôm nay 09/12, hiệu lực 09/12 → được
  - ❌ Phase hết dự kiến 07/12, hôm nay 09/12, hiệu lực 10/12 → từ chối
- `BR-f06b-phien-ban-giao-an-011` — Hai phiên bản của cùng một phase không có cùng ngày hiệu lực. _(Thêm mới)_
  - ✅ Phase có phiên bản hiệu lực 10/11, tạo phiên bản hiệu lực 24/11 → được
  - ❌ Phase đã có phiên bản hiệu lực 24/11, tạo phiên bản khác hiệu lực 24/11 → từ chối
  - ❌ Phase đã có phiên bản hiệu lực 23/11 (hôm nay), tạo phiên bản khác hiệu lực 23/11 → từ chối
- `BR-f06b-phien-ban-giao-an-012` — Mỗi phase có tối đa một phiên bản chưa tới ngày hiệu lực. _(Thêm mới)_
  - ✅ Phase chưa có phiên bản chờ, tạo phiên bản hiệu lực 28/11 → được
  - ❌ Phase đang có phiên bản chờ hiệu lực 28/11, tạo phiên bản hiệu lực 01/12 → từ chối
  - ✅ Phiên bản mới nhất hiệu lực 23/11 (hôm nay, đã áp dụng), tạo phiên bản hiệu lực 28/11 → được
- `BR-f06b-phien-ban-giao-an-026` — Nội dung của một phiên bản phải khác nội dung của phiên bản liền trước nó. _(Thêm mới)_
  - ✅ Phiên bản đổi Machine shoulder press từ 3 lên 4 set so với Bản 1 → lưu được
  - ❌ Phiên bản có nội dung y hệt Bản 1, chỉ khác lý do và ngày hiệu lực → từ chối, không tạo phiên bản
  - ❌ Sửa phiên bản chờ cho nội dung trở về y hệt phiên bản liền trước → từ chối
- `BR-f06b-phien-ban-giao-an-027` — Nội dung của phiên bản phải đủ điều kiện phát hành: có ít nhất một buổi được xếp vào một thứ, mỗi buổi đã xếp thứ có ít nhất một bài, không có buổi chưa xếp thứ. _(Thêm mới — PO chốt 05/12 sau review cuối)_
  - ✅ Phiên bản đổi Machine shoulder press từ 3 lên 4 set, các buổi đều đã xếp thứ và đủ bài → lưu được
  - ❌ Phiên bản bỏ hết bài của buổi Push (đã xếp thứ) → từ chối, nêu buổi Push
  - ❌ Phiên bản có một buổi chưa xếp thứ → từ chối, nêu buổi đó

**Sửa, huỷ phiên bản**
- `BR-f06b-phien-ban-giao-an-013` — Phiên bản chưa tới ngày hiệu lực sửa được nội dung, ngày hiệu lực và lý do. _(Thêm mới)_
  - ✅ Phiên bản chờ hiệu lực 28/11, hôm nay 23/11, đổi lại thành 5 set → được, ngày 28/11 dùng nội dung 5 set
  - ✅ Phiên bản chờ hiệu lực 28/11, đổi ngày hiệu lực sang 30/11 → được
  - ❌ Phiên bản chờ hiệu lực 28/11, đổi ngày hiệu lực sang 20/11 → từ chối (ngày hiệu lực sớm hơn hôm nay)
- `BR-f06b-phien-ban-giao-an-014` — Phiên bản chưa tới ngày hiệu lực huỷ được; phiên bản đã huỷ không bao giờ được áp dụng. _(Thêm mới)_
  - ✅ Phiên bản chờ hiệu lực 28/11, coach huỷ → ngày 28/11 dùng phiên bản trước đó
- `BR-f06b-phien-ban-giao-an-015` — Phiên bản đã tới ngày hiệu lực không sửa và không huỷ được. _(Thêm mới)_
  - ✅ Hôm nay 24/11, phiên bản hiệu lực 24/11 vẫn giữ nguyên nội dung; muốn đổi thì coach tạo phiên bản mới
  - ❌ Hôm nay 24/11, sửa phiên bản hiệu lực 24/11 → từ chối
  - ❌ Huỷ Bản 1 → từ chối
- `BR-f06b-phien-ban-giao-an-016` — Khi phase kết thúc, phiên bản chưa tới ngày hiệu lực của phase đó không bao giờ được áp dụng. _(Thêm mới)_
  - ✅ Phiên bản chờ hiệu lực 28/11, coach kết thúc phase ngày 26/11 → phiên bản đó ở trạng thái chưa áp dụng, không có ngày nào dùng nó
  - ❌ Sau khi phase kết thúc ngày 26/11, ngày 28/11 dùng phiên bản đó → sai

**Phiên bản áp dụng, danh sách, lịch sử**
- `BR-f06b-phien-ban-giao-an-017` — Phiên bản áp dụng cho một ngày của phase là phiên bản còn hiệu lực có ngày hiệu lực muộn nhất không sau ngày đó, tính từ 00:00 giờ Việt Nam của ngày hiệu lực. _(Thêm mới)_
  - ✅ Bản 1 hiệu lực 10/11, Bản 2 hiệu lực 24/11 → ngày 23/11 dùng Bản 1, ngày 24/11 dùng Bản 2
  - ✅ Bản 2 hiệu lực 23/11, tạo lúc 10:00 ngày 23/11 → ngày 23/11 dùng Bản 2
  - ✅ Ngày 09/11 (trước ngày bắt đầu phase) → không có phiên bản áp dụng
  - ❌ Ngày 20/11 dùng Bản 2 (hiệu lực 24/11) → sai
- `BR-f06b-phien-ban-giao-an-018` — Tạo hoặc sửa một phiên bản không làm thay đổi nội dung của phiên bản khác. _(Thêm mới)_
  - ✅ Bản 1 có 3 set, Bản 2 hiệu lực 24/11 có 4 set → nội dung ngày 20/11 vẫn 3 set, ngày 24/11 là 4 set
  - ❌ Sửa phiên bản chờ làm Bản 1 đổi theo → sai
- `BR-f06b-phien-ban-giao-an-019` — Mỗi phiên bản có tóm tắt thay đổi do hệ thống liệt kê, so với phiên bản liền trước nó. _(Thêm mới)_
  - ✅ Bản 2 đổi Machine shoulder press từ 3 lên 4 set và đổi tên phase → tóm tắt liệt kê "Machine shoulder press: 3 → 4 set" và "đổi tên phase"
  - ✅ Bản 1 → tóm tắt "Phát hành ban đầu"
- `BR-f06b-phien-ban-giao-an-020` — Tạo, sửa và huỷ phiên bản đều ghi một dòng lịch sử phase gồm người thực hiện, thời điểm, số bản, ngày hiệu lực và lý do; thao tác bị từ chối không ghi lịch sử. _(Thêm mới)_
  - ✅ Coach tạo Bản 2 hiệu lực 24/11, lý do "vai trái mỏi" lúc 23/11 10:40 → lịch sử phase có một dòng tạo Bản 2 với đủ các thông tin đó
  - ✅ Coach huỷ phiên bản chờ → lịch sử có một dòng huỷ
  - ❌ Tạo phiên bản bị từ chối vì thiếu lý do → không có phiên bản mới và không có dòng lịch sử

**Bản 1 và nội dung phase**
- `BR-f06b-phien-ban-giao-an-021` — Khi phase chuyển sang Đang chạy, phase có Bản 1 mang nội dung của phase tại lúc đó, hiệu lực từ ngày bắt đầu phase, lý do "Phát hành ban đầu". _(Thêm mới)_
  - ✅ Phase 2 phát hành 08/11 hẹn 10/11, tự chạy ngày 10/11 → Bản 1 hiệu lực 10/11, lý do "Phát hành ban đầu"
  - ✅ Phase phát hành và chạy ngay ngày 23/11 → Bản 1 hiệu lực 23/11
  - ✅ Phase Đã lên lịch được sửa nội dung rồi mới chạy → Bản 1 mang nội dung đã sửa
  - ✅ Coach kết thúc phase trước và chọn giữ ngày hẹn 08/12 cho phase kế tiếp → Bản 1 của phase kế tiếp hiệu lực 08/12
- `BR-f06b-phien-ban-giao-an-022` — Phase chưa từng Đang chạy không có phiên bản. _(Thêm mới)_
  - ✅ Phase Đã lên lịch bắt đầu 08/12 → không có phiên bản nào
  - ❌ Phase Nháp có Bản 1 → sai
- `BR-f06b-phien-ban-giao-an-023` — Nội dung của phase Đang chạy hoặc đã Kết thúc tại một ngày là nội dung của phiên bản áp dụng ngày đó. _(Thêm mới)_
  - ✅ Hôm nay 24/11, Bản 2 (tên "Phase 2 — giảm tải") áp dụng → tên phase hôm nay là "Phase 2 — giảm tải", buổi và liều theo Bản 2
  - ✅ Xem phase 2 tại ngày 20/11 → nội dung theo Bản 1
- `BR-f06b-phien-ban-giao-an-024` — Nội dung hiện tại của phase đã Kết thúc là nội dung của phiên bản áp dụng vào ngày kết thúc thực tế. _(Thêm mới)_
  - ✅ Phase kết thúc 26/11, Bản 2 áp dụng từ 24/11, phiên bản chờ 28/11 chưa áp dụng → nội dung hiện tại của phase theo Bản 2

**Nhân bản**
- `BR-f06b-phien-ban-giao-an-025` — Nhân bản một phase có phiên bản thì bản nhân bản mang nội dung của phiên bản mới nhất chưa bị huỷ (kể cả chưa tới ngày hiệu lực) và không mang theo phiên bản nào. _(Thêm mới — làm rõ quy tắc nhân bản 014 → 016 của F05c)_
  - ✅ Phase 2 có Bản 1 và Bản 2 chờ hiệu lực 28/11 → bản nhân bản là phase Nháp mang nội dung Bản 2, không có phiên bản nào
  - ✅ Phase đã Kết thúc có Bản 1 → 3 → bản nhân bản mang nội dung Bản 3
  - ✅ Phase 2 có Bản 2 chờ đã bị huỷ → bản nhân bản mang nội dung Bản 1

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f06b-phien-ban-giao-an-001` (Tính đúng theo ngày) — Mọi phép tính "hôm nay", ngày hiệu lực và phiên bản áp dụng dùng ngày theo giờ Việt Nam (UTC+7) của đồng hồ hệ thống; cách xác định phiên bản áp dụng cho một ngày có một nguồn duy nhất để trang Hôm nay (F11) và nhật ký (F12) dùng lại.
- `NFR-f06b-phien-ban-giao-an-002` (Đồng thời) — Hai thao tác cùng lúc trên phiên bản của một phase (tạo, sửa, huỷ) không tạo ra hai phiên bản chờ hay hai phiên bản cùng ngày hiệu lực; thao tác đến sau trên dữ liệu đã cũ nhận báo xung đột và không đổi gì.
- `NFR-f06b-phien-ban-giao-an-003` (Bảo mật) — Chỉ coach sở hữu học viên tạo, sửa, huỷ và xem phiên bản; học viên và coach khác không gọi được các thao tác này (phase của học viên khác xử lý như không tồn tại).
- `NFR-f06b-phien-ban-giao-an-004` (Hiệu năng) — Tạo, sửa, huỷ phiên bản và xem danh sách phiên bản của một phase có p95 dưới 500 ms với phase 4 tuần, 7 buổi, mỗi buổi 10 bài.

## 5. Out of Scope
- Phía học viên xem nội dung theo phiên bản và thấy mốc thay đổi — F11 (P4); F06b chỉ bảo đảm dữ liệu và cách xác định phiên bản áp dụng.
- Nhật ký buổi tập và giữ chỉ tiêu của buổi đã ghi — F12 (P5); quy tắc 41 của PRD được kiểm ở F06b bằng nội dung phiên bản theo ngày (BR-f06b-phien-ban-giao-an-017, BR-f06b-phien-ban-giao-an-018).
- Gia hạn phase, đổi số tuần hoặc ngày bắt đầu của phase đang chạy — F10 (P3).
- Tạm dừng / tiếp tục phase — F10.
- Gửi email báo học viên có phiên bản mới (PRD out-of-scope).
- So sánh chi tiết hai phiên bản bất kỳ (ngoài tóm tắt thay đổi so với bản liền trước).
- Giao diện tạo, sửa, xem phiên bản (nút, màn, khối danh sách trên màn Phát hành/Soạn) — thuộc tech-design.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Phạm vi phiên bản: phần nào của phase đổi được qua phiên bản? | Business | ✅ | PO | PO chốt 05/12: tất cả nội dung, kể cả tên, mục tiêu, ghi chú lịch tuần; không gồm ngày bắt đầu và số tuần. |
| OQ-02 | Một phase có bao nhiêu phiên bản chờ cùng lúc? | Business | ✅ | PO | PO chốt 05/12: tối đa một; muốn đổi thì sửa hoặc huỷ bản chờ. |
| OQ-03 | Bản 1 có từ lúc nào? | Business | ✅ | PO | PO chốt 05/12: lúc phase chuyển sang Đang chạy, nội dung tại lúc đó, hiệu lực từ ngày bắt đầu. |
| OQ-04 | Nhân bản phase có nhiều phiên bản lấy bản nào? | Business | ✅ | PO | PO chốt 05/12: bản mới nhất chưa bị huỷ, kể cả chưa tới ngày hiệu lực. |
| OQ-05 | Phiên bản có hiệu lực ngay hôm nay được không? | Business | ✅ | PO | PO chốt 05/12: được (đúng PRD); buổi đã ghi trước đó giữ chỉ tiêu đã ghi — phần nhật ký thuộc F12. |
| OQ-06 | Ngày hiệu lực tối đa? | Business | ✅ | PO | PO chốt 05/12: không muộn hơn ngày kết thúc dự kiến; phase đã quá ngày kết thúc dự kiến thì chỉ hôm nay. |
| OQ-07 | Tóm tắt thay đổi lấy từ đâu? | Business | ✅ | PO | PO chốt 05/12: hệ thống tự liệt kê so với bản liền trước; coach chỉ ghi lý do. |
| OQ-08 | Phiên bản không có thay đổi nào so với phiên bản liền trước có được tạo không? Lựa chọn: (a) từ chối, không tạo phiên bản rỗng; (b) cho tạo (chỉ để ghi lý do/mốc). Đề xuất (a). | Business | ✅ | PO | PO chốt 05/12: (a) từ chối — BR-f06b-phien-ban-giao-an-026. |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F06a — vòng đời phase (Đang chạy, Kết thúc, tự chạy, lịch sử phase) | feature | available (completed) |
| F05a/F05b/F05c — nội dung phase, nhân bản | feature | available |
| F11 (P4), F12 (P5) — dùng phiên bản áp dụng theo ngày | feature | pending (sau F06b) |
