---
doc-id: 2026-12-15-f14-chinh-hanh-vi-nho
status: completed
---

# Spec: F14 — Chỉnh hành vi nhỏ sau chạy thử

## 1. Problem & Why
Chạy thử F08–F13 lộ ra 12 chỗ hành vi lệch ý đồ hoặc lệch prototype: ghi chú nhật ký mất khi lưu lỗi, câu báo sai trạng thái phase, lịch không xem được tuần quá hạn, trung bình phase mất chỉ số bị bỏ giữa phase, xem trước gia hạn hứa sai với coach… PO chốt hướng cho từng mục ngày 15/12/2026 (nguồn `.kv/sdd/minors-batch-triage.md`, mục P1–P12). F14 gom các mục đó thành một đợt sửa nhỏ, phần lớn ở web, vài chỗ ở API, không đổi dữ liệu lưu trữ.

Ba góc nhìn Product, Developer, Tester đã soát ngày 15/12/2026. PO ủy quyền chốt mọi câu hỏi theo đề xuất (mục 6). Mục 8 "hai lựa chọn đánh dấu link đặt cạnh link" là bố trí thuần hiển thị → ghi ở tech-design, không thành BR.

Quy ước chung: mọi ngày theo giờ Việt Nam. Tuần n của phase = 7 ngày tập từ ngày bắt đầu + 7 × (n − 1), lùi theo ngày tạm dừng (F10). "N" = số tuần dự kiến của phase. Ví dụ chuẩn: học viên "Phạm Hoàng Quân", "Phase 1" bắt đầu thứ Hai 30/11/2026, 4 tuần, kết thúc dự kiến 27/12/2026, thứ Hai tập Push, thứ Ba tập Pull.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là học viên, tôi muốn ghi nhật ký không mất ghi chú và hiểu vì sao không ghi được, để nhật ký đầy đủ và không phải đoán | BR-f14-chinh-hanh-vi-nho-001, BR-f14-chinh-hanh-vi-nho-002, BR-f14-chinh-hanh-vi-nho-022 |
| US-02 | Là học viên, tôi muốn xem đủ các tuần có buổi tập và nhận câu báo đúng khi dời buổi, để tập đúng lịch | BR-f14-chinh-hanh-vi-nho-003, BR-f14-chinh-hanh-vi-nho-004, BR-f14-chinh-hanh-vi-nho-005, BR-f14-chinh-hanh-vi-nho-006, BR-f14-chinh-hanh-vi-nho-007, BR-f14-chinh-hanh-vi-nho-008, BR-f14-chinh-hanh-vi-nho-009, BR-f14-chinh-hanh-vi-nho-010 |
| US-03 | Là học viên, tôi muốn biết mỗi nhóm thực phẩm bổ sung dùng vào ngày nào, để dùng đúng | BR-f14-chinh-hanh-vi-nho-011 |
| US-04 | Là coach, tôi muốn thấy bài nào đã có nhận xét khi soạn phản hồi review, để không bỏ sót bài | BR-f14-chinh-hanh-vi-nho-012 |
| US-05 | Là coach, tôi muốn dashboard và tiến độ phase hiện đúng trạng thái và số liệu, để quyết định không nhầm | BR-f14-chinh-hanh-vi-nho-013, BR-f14-chinh-hanh-vi-nho-014, BR-f14-chinh-hanh-vi-nho-015, BR-f14-chinh-hanh-vi-nho-016, BR-f14-chinh-hanh-vi-nho-017, BR-f14-chinh-hanh-vi-nho-018, BR-f14-chinh-hanh-vi-nho-019, BR-f14-chinh-hanh-vi-nho-020, BR-f14-chinh-hanh-vi-nho-021 |
| US-06 | Là coach, tôi muốn xem trước gia hạn/tiếp tục phase bị từ chối giống lệnh thật, để không được hứa một việc không làm được | BR-f14-chinh-hanh-vi-nho-023 |

## 3. Business Rules

### Nhật ký buổi tập (học viên)
- `BR-f14-chinh-hanh-vi-nho-001` — Ghi chú theo bài chưa lưu được của nhật ký được tự gửi lại ngay khi một lần ghi kế tiếp bất kỳ của nhật ký đó thành công (ghi hoặc xoá set, RIR, ghi chú bài khác, trạng thái buổi); lần gửi lại mang ghi chú mới nhất học viên đã viết và RIR mới nhất máy chủ đã nhận. _(Thay đổi: trước đây chỉ gửi lại khi học viên rời ô ghi chú lần sau — F12)_
  - ✅ Ghi chú "vai hơi đau" của Incline dumbbell press lưu lỗi mạng, học viên lưu set 1 của Chest press thành công → "vai hơi đau" được lưu, tải lại nhật ký vẫn thấy
  - ✅ Ghi chú của hai bài cùng lưu lỗi, lần ghi kế tiếp thành công → cả hai ghi chú được lưu
  - ✅ Ghi chú bài A lưu lỗi, lần ghi kế tiếp là ghi chú bài C thành công → ghi chú C lưu, ghi chú A được gửi lại
  - ✅ Lần ghi kế tiếp thành công là bỏ buổi → ghi chú vẫn được gửi lại (bỏ buổi giữ ghi chú)
  - ❌ Lần ghi kế tiếp cũng lỗi → ghi chú vẫn là chưa lưu, chờ lần ghi thành công sau
  - ❌ Ghi chú bài A lưu lỗi, học viên chọn RIR 2 cho bài A (lần lưu mang cả ghi chú) thành công → không có lần gửi lại nào ghi RIR cũ đè RIR 2
- `BR-f14-chinh-hanh-vi-nho-002` — Ghi mới cho buổi chưa có nhật ký của phase Đã kết thúc bị từ chối với lý do riêng "Phase đã kết thúc, không ghi được buổi mới.", khác lý do của phase Tạm dừng. _(Thay đổi: trước đây phase Đã kết thúc báo chung lý do "Phase đang tạm dừng, không ghi được buổi mới." — F12)_
  - ✅ "Phase 1" đã kết thúc 21/11/2026, học viên ghi set cho buổi Push 16/11/2026 chưa có nhật ký → từ chối, "Phase đã kết thúc, không ghi được buổi mới."
  - ✅ "Phase 1" tạm dừng từ 20/11/2026, ghi set cho buổi 16/11/2026 chưa có nhật ký → từ chối, "Phase đang tạm dừng, không ghi được buổi mới."
  - ✅ Học viên Đã kết thúc coaching và phase Đã kết thúc → lý do là "Bạn đã kết thúc coaching."
  - ❌ Phase Đã kết thúc mà học viên được báo phase đang tạm dừng → sai
- `BR-f14-chinh-hanh-vi-nho-022` — Câu hướng dẫn "Ghi tạ và reps từng set ngay sau mỗi bài." đi kèm buổi hôm nay chỉ khi buổi đó Chưa ghi hoặc Lưu dở. _(Thay đổi: trước đây luôn có — F11/F12)_
  - ✅ Buổi Push hôm nay Lưu dở 3/7 bài → có câu hướng dẫn
  - ✅ Buổi Push hôm nay Chưa ghi → có câu hướng dẫn
  - ❌ Buổi Push hôm nay Hoàn thành hoặc Bỏ buổi → không có câu hướng dẫn

### Lịch và dời buổi (học viên)
- `BR-f14-chinh-hanh-vi-nho-003` — Lần dời buổi của học viên bị từ chối vì lịch dời vừa thay đổi ở nơi khác cùng lúc được báo "Lịch vừa thay đổi, tải lại để xem mới nhất."; câu báo cùng tình huống phía coach không đổi. _(Thay đổi: trước đây học viên nhận câu dành cho coach "Trạng thái phase của học viên vừa thay đổi ở nơi khác. Tải lại rồi thử lại." — F11)_
  - ✅ Coach tạm dừng phase huỷ lần dời đúng lúc học viên dời tiếp buổi đó → học viên được báo "Lịch vừa thay đổi, tải lại để xem mới nhất."
  - ❌ Học viên nhận câu nói về "trạng thái phase của học viên" → sai
- `BR-f14-chinh-hanh-vi-nho-004` — Lịch của một phase có nội dung xem được các tuần từ tuần 1 tới tuần muộn hơn giữa tuần N và tuần chứa ngày mốc của phase: phase Đang chạy lấy ngày muộn hơn giữa hôm nay và ngày của buổi kế tiếp; phase Tạm dừng lấy ngày liền trước ngày bắt đầu tạm dừng; phase Đã kết thúc lấy ngày kết thúc thực tế. Tuần ngoài khoảng đó bị từ chối như tuần không thuộc phase. _(Thay đổi: trước đây chỉ xem được tuần 1…N — F11)_
  - ✅ Hôm nay thứ Hai 28/12/2026, "Phase 1" (4 tuần) vẫn Đang chạy → xem được tuần 5 (28/12–03/01)
  - ✅ Hôm nay thứ Bảy 26/12/2026, buổi kế tiếp là Push thứ Hai 28/12/2026 → xem được tuần 5
  - ✅ "Phase 1" Đã kết thúc ngày 29/12/2026 → xem được tuần 5
  - ✅ Học viên xem tuần 5 → số tuần dự kiến của phase vẫn là 4
  - ❌ Hôm nay 28/12/2026, học viên xin xem tuần 7 → từ chối, tuần không thuộc phase
  - ❌ Hôm nay 16/12/2026, buổi kế tiếp 21/12/2026 thuộc tuần 4 → xin xem tuần 5 bị từ chối
- `BR-f14-chinh-hanh-vi-nho-005` — Lịch của phase Đang chạy đã qua ngày kết thúc dự kiến mở sẵn tuần chứa hôm nay khi học viên không chỉ định tuần. _(Thay đổi: trước đây mở tuần cuối N — F11)_
  - ✅ Hôm nay 29/12/2026, "Phase 1" 4 tuần Đang chạy → mở sẵn tuần 5
  - ✅ Học viên chỉ định tuần 2 → mở tuần 2
- `BR-f14-chinh-hanh-vi-nho-006` — Mỗi ngày của tuần quá hạn thuộc phase Đang chạy có buổi theo lịch tuần, kể cả các ngày sau hôm nay. _(Thêm mới)_
  - ✅ Hôm nay chủ nhật 27/12/2026 là ngày kết thúc dự kiến, buổi kế tiếp Push thứ Hai 28/12/2026 → tuần 5 có Push 28/12 và Pull 29/12
  - ✅ Hôm nay thứ Hai 28/12/2026 → tuần 5 có Pull thứ Ba 29/12/2026
  - ❌ Tuần 5 chỉ có buổi tới hôm nay, các ngày sau hôm nay trống → sai
  - ❌ Học viên dời Push 28/12/2026 sang 30/12/2026 → vẫn bị từ chối vì sau ngày kết thúc dự kiến
- `BR-f14-chinh-hanh-vi-nho-007` — Lần dời buổi vào ngày đã có buổi bị từ chối với câu "Ngày này đã có buổi.", kể cả khi hai lần dời cùng lúc nhắm một ngày. _(Thay đổi: câu báo cũ "Ngày đó đã có buổi tập." — F11)_
  - ✅ Dời Pull thứ Ba 01/12/2026 sang thứ Năm 03/12/2026 đã có Legs → từ chối, "Ngày này đã có buổi."
  - ✅ Hai lần dời cùng lúc vào thứ Tư 02/12/2026 → một lần thành công, lần kia bị từ chối với "Ngày này đã có buổi."
- `BR-f14-chinh-hanh-vi-nho-008` — Lịch của phase Đã kết thúc mở sẵn tuần chứa ngày kết thúc thực tế khi học viên không chỉ định tuần. _(Thêm mới — đã có từ bản sửa cuối F11, F14 khoá thành rule)_
  - ✅ "Phase 1" kết thúc sớm ngày 10/12/2026 → mở sẵn tuần 2 (07/12–13/12)
  - ✅ Học viên chỉ định tuần 3 → mở tuần 3
  - ❌ Mở sẵn tuần 4 không có buổi nào → sai
- `BR-f14-chinh-hanh-vi-nho-009` — Khi tải lịch của tuần học viên vừa chọn thất bại, học viên được báo lỗi cho tuần vừa chọn và không còn thấy lịch của tuần trước đó như thể là tuần vừa chọn. _(Thêm mới)_
  - ✅ Đang xem tuần 1, chọn tuần 2, tải lỗi → báo "Không tải được lịch tập. Thử lại sau.", không thấy buổi của tuần 1
  - ❌ Đang ở tuần 2 mà vẫn thấy buổi tuần 1 → sai
  - ❌ Chọn tuần 2 rồi tuần 3, kết quả tuần 2 về sau → học viên vẫn thấy tuần 3
- `BR-f14-chinh-hanh-vi-nho-010` — Lời nhắc của một ngày nghỉ trong lịch dùng chỉ tiêu bước và nước của phiên bản giáo án có hiệu lực vào chính ngày nghỉ đó; chỉ tiêu nào phiên bản không đặt thì không nhắc. _(Thay đổi: trước đây dùng chỉ tiêu của hôm nay cho mọi tuần — F11)_
  - ✅ Bản 1 (8.000–10.000 bước, 3 lít) hiệu lực tới 13/12/2026, bản 2 (từ 10.000 bước, 3 lít) từ 14/12/2026, hôm nay 16/12 → ngày nghỉ Chủ nhật 06/12/2026: "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, uống 3 lít nước, ăn theo thực đơn như ngày tập."
  - ✅ Phiên bản đổi giữa tuần → mỗi ngày nghỉ theo phiên bản của chính ngày đó
  - ✅ Phiên bản không đặt chỉ tiêu nước → "Ngày nghỉ. Đi bộ đủ 8.000–10.000 bước, ăn theo thực đơn như ngày tập."

### Dinh dưỡng (học viên)
- `BR-f14-chinh-hanh-vi-nho-011` — Mỗi nhóm thực phẩm bổ sung được nêu kèm "{tên nhóm}, {Chỉ ngày tập | Mỗi ngày}". _(Thay đổi: trước đây chỉ nêu ngày dùng — F11)_
  - ✅ Nhóm Post-workout → "Post-workout, Chỉ ngày tập"
  - ✅ Nhóm Vitamin → "Vitamin, Mỗi ngày"
  - ✅ Nhóm Vi chất → "Vi chất, Mỗi ngày"

### Review tuần (coach)
- `BR-f14-chinh-hanh-vi-nho-012` — Khi soạn phản hồi review, coach thấy "Đã nhận xét: {bài}, {bài}…" gồm các bài đã có nhận xét không trống trong phản hồi đang soạn, theo thứ tự bài của tuần; chưa bài nào có nhận xét thì không có dòng này. _(Thêm mới)_
  - ✅ Coach viết nhận xét cho Squat và Bench press → "Đã nhận xét: Squat, Bench press"
  - ✅ Coach xoá hết nhận xét của Bench press → "Đã nhận xét: Squat"
  - ❌ Nhận xét chỉ gồm khoảng trắng vẫn được tính → sai

### Dashboard và tiến độ phase (coach)
- `BR-f14-chinh-hanh-vi-nho-013` — Khi việc cần xử lý đang được tải, coach được báo đang tải, không được báo là không có việc hay không có học viên. _(Thêm mới)_
  - ✅ Mạng chậm, dữ liệu chưa về → "Đang tải việc cần xử lý…"
  - ❌ Dữ liệu chưa về mà coach thấy "Không còn việc trong nhóm này…" → sai
- `BR-f14-chinh-hanh-vi-nho-014` — Tìm kiếm hoặc lọc theo trạng thái, theo phase không ra học viên nào thì coach được báo "Không tìm thấy học viên phù hợp.", khác câu của nhóm việc rỗng. _(Thêm mới — đã có từ bản sửa cuối F08, F14 khoá thành rule)_
  - ✅ Tìm "zzz" → "Không tìm thấy học viên phù hợp."
  - ✅ Không tìm, không lọc, nhóm "Review chờ xem" rỗng → "Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp."
  - ✅ Coach chưa có hồ sơ học viên nào → "Chưa có hồ sơ học viên nào."
- `BR-f14-chinh-hanh-vi-nho-015` — Ở mọi trang của khu vực coach, coach thấy các nhóm việc kèm số đếm mà không cần mở dashboard trước; số đếm khi chưa mở dashboard là số không tìm kiếm, không lọc; tải số đếm lỗi thì các nhóm vẫn có, không kèm số. _(Thêm mới)_
  - ✅ Coach đăng nhập rồi mở thẳng hồ sơ một học viên → thấy "Review chờ xem 2", "Phase quá hạn 1"…
  - ✅ Coach xử lý xong một review rồi mở lại dashboard → số đếm "Review chờ xem" giảm theo
  - ✅ Tải số đếm lỗi → vẫn thấy các nhóm, không có số
- `BR-f14-chinh-hanh-vi-nho-016` — Tên học viên trong danh sách việc cần xử lý dẫn tới hồ sơ của học viên đó. _(Thêm mới — đã có từ F08, F14 khoá thành rule)_
  - ✅ Coach chọn tên "Hoàng Minh Đức" → mở hồ sơ của Hoàng Minh Đức
- `BR-f14-chinh-hanh-vi-nho-017` — Tiến độ phase coach đang xem luôn được gọi bằng tên phase coach vừa chọn, kể cả khi số liệu của phase đó chưa tải xong hoặc tải lỗi. _(Thêm mới)_
  - ✅ Đang xem "Phase 2", chọn "Phase 1", số liệu chưa về → "Chỉ tiêu và thực tế Phase 1"
  - ❌ Số liệu "Phase 1" tải lỗi mà vẫn gọi "Chỉ tiêu và thực tế Phase 2" → sai
- `BR-f14-chinh-hanh-vi-nho-018` — Giá trị trung bình cân nặng, ngủ, tuân thủ tập, tuân thủ ăn, vòng eo và số buổi hoàn thành trung bình mỗi tuần trong tiến độ, so sánh và tổng kết phase của coach luôn có đúng một chữ số thập phân, viết bằng dấu phẩy; bước là số nguyên, phân nghìn bằng dấu chấm; không có giá trị thì "—". _(Thay đổi: trước đây bỏ chữ số thập phân 0 — "8", "7 giờ" — F08)_
  - ✅ Tuân thủ ăn 8 → "8,0"
  - ✅ Ngủ 7 giờ → "7,0 giờ"; cân 72,66 kg → "72,7 kg"; buổi hoàn thành trung bình 4,8 mỗi tuần → "4,8"
  - ✅ Bước 9.620 → "9.620"
  - ✅ Không ngày nào có cân → "—"
  - ❌ Tuân thủ ăn 8 hiện "8" → sai

### Trung bình phase (coach)
- `BR-f14-chinh-hanh-vi-nho-019` — Một chỉ số check-in có trong trung bình phase và so sánh phase khi ít nhất một tuần đã bắt đầu của phase theo dõi chỉ số đó; bộ chỉ số của một tuần là bộ của phiên bản có hiệu lực vào ngày cuối được tính của tuần. _(Thay đổi: trước đây chỉ gồm chỉ số của phiên bản có hiệu lực ở ngày cuối được tính của phase — F08)_
  - ✅ Vòng eo được theo dõi tuần 1–2, phiên bản mới từ tuần 3 bỏ vòng eo → trung bình phase vẫn có vòng eo
  - ✅ Vòng eo được theo dõi nhưng không ngày nào có giá trị → có vòng eo, giá trị "—"
  - ❌ Phase chưa tuần nào theo dõi vòng eo → không có vòng eo
- `BR-f14-chinh-hanh-vi-nho-020` — Trung bình phase của một chỉ số check-in tính trên các ngày có giá trị thuộc những tuần đã bắt đầu theo dõi chỉ số đó; ngày thuộc tuần không theo dõi chỉ số không được tính. _(Thay đổi: trước đây tính trên mọi ngày có giá trị trong phase — F08)_
  - ✅ Vòng eo tuần 1 đều 80 cm, tuần 2 đều 79 cm, tuần 3 bỏ theo dõi nhưng học viên vẫn nhập 70 cm → trung bình phase 79,5 cm
  - ✅ Phiên bản bỏ vòng eo có hiệu lực thứ Tư tuần 4 → cả tuần 4 không tính vòng eo, khớp với tiến độ theo tuần
  - ✅ Phase 1 tuần 1 nhập cân 7 ngày đều 74 kg, tuần 2 nhập 1 ngày 70 kg, cả hai tuần theo dõi cân → trung bình phase 73,5 kg
- `BR-f14-chinh-hanh-vi-nho-021` — Chỉ tiêu đi kèm trung bình phase của một chỉ số là chỉ tiêu của tuần cuối cùng theo dõi chỉ số đó. _(Thay đổi: trước đây lấy chỉ tiêu ở ngày cuối được tính của phase — F08)_
  - ✅ Ngủ "từ 7 giờ" ở tuần 1–3, phiên bản tuần 4 bỏ ngủ → chỉ tiêu ngủ của phase "từ 7 giờ"
  - ✅ Bước 8.000–10.000 ở tuần 1–2, 10.000–12.000 từ tuần 3 → chỉ tiêu bước của phase 10.000–12.000

### Chuyển phase (coach)
- `BR-f14-chinh-hanh-vi-nho-023` — Xem trước gia hạn và xem trước tiếp tục phase của học viên Đã kết thúc coaching bị từ chối với lý do "Học viên đã kết thúc coaching.", như lệnh gia hạn, tiếp tục. _(Thay đổi: trước đây xem trước vẫn trả ngày kết thúc mới và đề xuất lùi — F10)_
  - ✅ Học viên Đã kết thúc coaching, coach xem trước gia hạn "Phase 2" thêm 1 tuần → từ chối, "Học viên đã kết thúc coaching."
  - ✅ Học viên Đã kết thúc coaching, "Phase 2" tạm dừng, coach xem trước tiếp tục → từ chối
  - ✅ Học viên Tạm dừng coaching → xem trước gia hạn vẫn có ngày kết thúc mới
  - ❌ Xem trước cho ngày kết thúc mới rồi lệnh gia hạn bị từ chối → sai

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f14-chinh-hanh-vi-nho-001` (Compatibility) — Không đổi dữ liệu lưu trữ; dữ liệu đã có (nhật ký, lần dời, phiên bản, check-in) cho kết quả mới mà không cần chuyển đổi.
- `NFR-f14-chinh-hanh-vi-nho-002` (Security) — Học viên chỉ xem lịch, kể cả tuần quá hạn, của chính mình; dữ liệu trả cho học viên vẫn không chứa ghi chú nội bộ của coach (giữ yêu cầu F11).
- `NFR-f14-chinh-hanh-vi-nho-003` (Performance) — Các nhóm việc kèm số đếm trên mọi trang khu vực coach không làm số lần tải việc cần xử lý vượt một lần mỗi lần mở dashboard hoặc mở khu vực coach; API giữ p95 < 500 ms.
- `NFR-f14-chinh-hanh-vi-nho-004` (Correctness) — Mọi phép tính ngày, tuần, "hôm nay" theo giờ Việt Nam (UTC+7).

## 5. Out of Scope
- Thêm index cơ sở dữ liệu (triage P13) — để sau khi có số liệu chậm.
- e2e F01 "Học viên đã kích hoạt nhận được link đặt lại" chập chờn (triage P14) — để sau, lấy log API khi tái diễn.
- Dời buổi trong tuần quá hạn (giữ rule F11: không dời tới sau ngày kết thúc dự kiến); nhãn "quá hạn" riêng cho tuần quá hạn.
- Thời điểm dùng theo nhóm thực phẩm bổ sung (prototype "Trước buổi tập") — hệ thống không lưu.
- Lưu nháp ghi chú trên máy khi học viên rời trang trước lần gửi lại.
- Danh sách review tuần (F09) không thêm tuần quá hạn — giữ như cũ.
- Định dạng thay đổi giữa hai phase ("+0,2 giờ", "0") — giữ quy tắc F08.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Tuần quá hạn: mở rộng lịch hay cắt buổi kế tiếp ở ngày kết thúc dự kiến? | Business | ✅ | PO | Mở rộng lịch tới tuần chứa buổi kế tiếp/hôm nay, giữ cách tìm buổi kế tiếp (BR-f14-chinh-hanh-vi-nho-004, BR-f14-chinh-hanh-vi-nho-005, BR-f14-chinh-hanh-vi-nho-006) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-02 | Lời nhắc ngày nghỉ theo phiên bản của tuần hay của ngày? | Business | ✅ | PO | Của chính ngày nghỉ (BR-f14-chinh-hanh-vi-nho-010) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-03 | "{nhóm}" trên nhãn thực phẩm bổ sung là gì? | Business | ✅ | PO | Tên nhóm (Pre-workout, Post-workout, Vitamin, Vi chất), dù trùng tiêu đề nhóm (BR-f14-chinh-hanh-vi-nho-011) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-04 | Trung bình phase tính theo tuần theo dõi hay theo ngày theo dõi? | Business | ✅ | PO | Theo tuần, khớp tiến độ theo tuần (BR-f14-chinh-hanh-vi-nho-019, BR-f14-chinh-hanh-vi-nho-020, BR-f14-chinh-hanh-vi-nho-021); tổng kết F10 dùng chung kết quả — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-05 | Xem trước tiếp tục có từ chối như xem trước gia hạn? | Business | ✅ | PO | Có, cùng lý do (BR-f14-chinh-hanh-vi-nho-023) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-06 | Lần gửi lại ghi chú lỗi thì sao; rời trang trước khi gửi lại? | Business | ❌ | PO | Vẫn chưa lưu, chờ lần ghi thành công sau; rời trang thì mất (mục 5) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-07 | Định dạng một chữ số thập phân áp dụng cho thay đổi giữa phase? | Business | ❌ | PO | Không, chỉ giá trị (BR-f14-chinh-hanh-vi-nho-018) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-08 | Số đếm nhóm việc khi chưa mở dashboard, tải lỗi? | Business | ❌ | PO | Số không lọc; lỗi thì không kèm số (BR-f14-chinh-hanh-vi-nho-015) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |
| OQ-09 | Lỗi xung đột đồng thời nào phía học viên dùng câu mới? | Business | ❌ | PO | Mọi xung đột đồng thời khi học viên dời buổi (BR-f14-chinh-hanh-vi-nho-003) — chốt theo đề xuất, PO ủy quyền 2026-12-15 |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F08 — dashboard, tiến độ phase, cách tính trung bình | feature | available |
| F09 — xử lý review tuần (AD06) | feature | available |
| F10 — gia hạn, tạm dừng, tiếp tục phase | feature | available |
| F11 — hôm nay, lịch, dời buổi, dinh dưỡng | feature | available |
| F12 — nhật ký buổi tập | feature | available |
