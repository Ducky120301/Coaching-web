---
doc-id: 2026-12-14-f12-nhat-ky-checkin
status: completed
---

# Spec: F12 — Nhật ký buổi tập và Check-in ngày (web học viên)

## 1. Problem & Why
Học viên tập xong cần ghi kg, reps từng set, RIR thực tế và ghi chú ngay trên điện thoại; mở máy khác vẫn thấy đúng số đã ghi, xem được lần tập trước và volume để biết lần này tăng tải bao nhiêu. Mỗi ngày học viên check-in cân nặng, bước chân, giấc ngủ, điểm tuân thủ tập và ăn. Đây là nguồn số liệu cho tiến độ phase và dashboard của coach (F08) và cho review tuần (F09). Đến nay nhật ký và check-in mới chỉ có phần đọc phía coach (F08); học viên chưa ghi được gì, trang Hôm nay (F11) còn thiếu nhóm "Việc còn thiếu", số bước thực tế và trạng thái đã tập của từng ngày.

PRD gốc: `docs/prd/F12-nhat-ky-checkin.md` (rule 72, 73, 74, 75, 76, 77, 79, 81; giữ chỉ tiêu buổi đã ghi theo rule 41 của F06). Màn HV03, HV04 và phần HV01 F11 để lại. Ba góc nhìn Product, Developer, Tester đã soát ngày 14/12/2026; PO uỷ quyền chốt mọi câu hỏi theo đề xuất (mục 6).

Quy ước chung: mọi ngày theo giờ Việt Nam; "hôm nay" là ngày Việt Nam hiện tại. "Buổi dự kiến" của một ngày là buổi học viên thấy ở ngày đó trong lịch của phase (đã tính buổi dời, ngày tạm dừng, ngày sau khi phase kết thúc — F11). "Nhật ký" của một buổi là bản ghi buổi đó ở một trong ba trạng thái Lưu dở, Hoàn thành, Bỏ buổi. "Set đã ghi" là set đã lưu lên máy chủ. Phase trong ví dụ: Phase 1 bắt đầu thứ Hai 16/11, 4 tuần, lịch tuần: thứ Hai Push, thứ Ba Pull, thứ Năm Legs, thứ Bảy Upper, còn lại nghỉ; buổi Push có 5 bài.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là học viên, tôi muốn ghi nhật ký đúng buổi của ngày đó theo chỉ tiêu lúc tập, để số liệu khớp giáo án coach giao | BR-f12-nhat-ky-checkin-001, BR-f12-nhat-ky-checkin-002, BR-f12-nhat-ky-checkin-003, BR-f12-nhat-ky-checkin-004, BR-f12-nhat-ky-checkin-005, BR-f12-nhat-ky-checkin-007 |
| US-02 | Là học viên, tôi muốn ghi từng set, RIR thực tế và ghi chú theo bài, được lưu ngay lên máy chủ, để đổi thiết bị không mất dữ liệu | BR-f12-nhat-ky-checkin-008, BR-f12-nhat-ky-checkin-009, BR-f12-nhat-ky-checkin-010, BR-f12-nhat-ky-checkin-011, BR-f12-nhat-ky-checkin-012, BR-f12-nhat-ky-checkin-013, BR-f12-nhat-ky-checkin-014, BR-f12-nhat-ky-checkin-015, BR-f12-nhat-ky-checkin-016 |
| US-03 | Là học viên, tôi muốn đánh dấu buổi Lưu dở, Hoàn thành hoặc Bỏ buổi, để coach biết buổi nào đã tập xong | BR-f12-nhat-ky-checkin-017, BR-f12-nhat-ky-checkin-018, BR-f12-nhat-ky-checkin-019, BR-f12-nhat-ky-checkin-020, BR-f12-nhat-ky-checkin-021, BR-f12-nhat-ky-checkin-022, BR-f12-nhat-ky-checkin-023, BR-f12-nhat-ky-checkin-024 |
| US-04 | Là học viên, tôi muốn thấy lần tập trước, volume từng bài và số bài đã ghi, để biết lần này cần tăng tải bao nhiêu | BR-f12-nhat-ky-checkin-025, BR-f12-nhat-ky-checkin-026, BR-f12-nhat-ky-checkin-027 |
| US-05 | Là học viên, tôi muốn check-in mỗi ngày cân nặng, bước, giấc ngủ, tuân thủ tập và ăn kèm buổi tập thực tế, để coach theo dõi tiến độ | BR-f12-nhat-ky-checkin-006, BR-f12-nhat-ky-checkin-028, BR-f12-nhat-ky-checkin-029, BR-f12-nhat-ky-checkin-030, BR-f12-nhat-ky-checkin-031, BR-f12-nhat-ky-checkin-032, BR-f12-nhat-ky-checkin-033, BR-f12-nhat-ky-checkin-034, BR-f12-nhat-ky-checkin-035, BR-f12-nhat-ky-checkin-036, BR-f12-nhat-ky-checkin-037, BR-f12-nhat-ky-checkin-044 |
| US-06 | Là học viên, tôi muốn sửa hoặc ghi bù nhật ký và check-in của ngày đã qua, để số liệu coach xem luôn đúng | BR-f12-nhat-ky-checkin-038, BR-f12-nhat-ky-checkin-039 |
| US-07 | Là học viên, tôi muốn mở web là biết hôm nay còn thiếu nhật ký hay check-in, đã đi bao nhiêu bước và ngày nào đã tập, để không bỏ sót | BR-f12-nhat-ky-checkin-040, BR-f12-nhat-ky-checkin-041, BR-f12-nhat-ky-checkin-042, BR-f12-nhat-ky-checkin-043 |

## 3. Business Rules

### Buổi và ngày ghi được nhật ký
- `BR-f12-nhat-ky-checkin-001` — Nhật ký chỉ ghi cho buổi dự kiến của một ngày trong lịch của học viên, kể cả buổi đã dời tới ngày đó. _(Thêm mới)_
  - ✅ Push dự kiến thứ Hai 16/11 → ghi được nhật ký Push ngày 16/11
  - ✅ Push dời từ thứ Hai 23/11 sang thứ Tư 25/11 → ghi được nhật ký Push ngày 25/11
  - ❌ Thứ Tư 18/11 là ngày nghỉ, học viên muốn ghi nhật ký tập bù → từ chối; muốn tập bù thì dời buổi sang ngày đó trước
  - ❌ Push đã dời từ thứ Hai 23/11 sang thứ Tư 25/11, ghi nhật ký ngày 23/11 → từ chối
- `BR-f12-nhat-ky-checkin-002` — Không ghi nhật ký cho buổi có ngày sau hôm nay theo giờ Việt Nam. _(Thêm mới — PRD rule 74)_
  - ✅ Hôm nay 17/11, ghi bù nhật ký Push ngày 16/11 → được
  - ✅ 00:05 ngày 23/11 giờ Việt Nam, ghi nhật ký Push ngày 23/11 → được
  - ❌ 23:59 ngày 22/11 giờ Việt Nam, ghi nhật ký Push ngày 23/11 → từ chối
  - ❌ Hôm nay 23/11, ghi nhật ký Pull ngày 24/11 → từ chối
- `BR-f12-nhat-ky-checkin-003` — Nhật ký mới chỉ tạo được cho buổi của phase Đang chạy. _(Thêm mới — PRD rule 79)_
  - ✅ Phase 1 Đang chạy, Push hôm nay chưa có nhật ký, ghi set đầu tiên → tạo nhật ký
  - ❌ Phase 1 Tạm dừng, Push ngày 16/11 chưa có nhật ký, ghi set → từ chối
  - ❌ Phase 1 Đã kết thúc ngày 13/12, Upper ngày 12/12 chưa có nhật ký, ghi set → từ chối
  - ❌ Phase 1 Tạm dừng, bỏ buổi hoặc lưu dở cho Push 16/11 chưa có nhật ký → từ chối
- `BR-f12-nhat-ky-checkin-004` — Phase ở trạng thái Tạm dừng hoặc Đã kết thúc không chặn việc sửa nhật ký đã có của phase đó. _(Thêm mới — PRD rule 81)_
  - ✅ Push 30/11 đang Lưu dở, coach tạm dừng phase ngày 01/12 → học viên vẫn ghi tiếp set của Push 30/11
  - ✅ Phase 1 Đã kết thúc, học viên sửa kg một set của Legs 10/12 → lưu
- `BR-f12-nhat-ky-checkin-005` — Học viên có trạng thái coaching Đã kết thúc không ghi và không sửa nhật ký, vẫn xem được nhật ký đã có. _(Thêm mới)_
  - ✅ Học viên Đang coaching hoặc Tạm dừng coaching → ghi được nhật ký
  - ❌ Học viên Đã kết thúc coaching, sửa kg một set → từ chối, set giữ nguyên
  - ✅ Học viên Đã kết thúc coaching xem lại nhật ký Push 16/11 → thấy đủ các set
- `BR-f12-nhat-ky-checkin-006` — Học viên có trạng thái coaching Đã kết thúc không ghi và không sửa check-in, vẫn xem được check-in đã có. _(Thêm mới)_
  - ✅ Học viên Tạm dừng coaching → check-in được
  - ❌ Học viên Đã kết thúc coaching, check-in hôm nay → từ chối
- `BR-f12-nhat-ky-checkin-007` — Nhật ký giữ chỉ tiêu buổi (danh sách bài, số set, reps, RIR, thời gian nghỉ, ghi chú của coach) theo phiên bản giáo án có hiệu lực ở ngày gốc của buổi tại thời điểm nhật ký được tạo; phiên bản phát hành sau đó không đổi chỉ tiêu của nhật ký đã có. _(Thêm mới — PRD rule 41 của F06)_
  - ✅ 08:00 ngày 23/11 ghi Push theo bản 2 (Bench press 4 × 8–10); 10:00 coach phát hành bản 3 hiệu lực từ 23/11 (Bench press 5 × 6) → nhật ký Push 23/11 vẫn chỉ tiêu 4 × 8–10
  - ✅ Bản 3 hiệu lực từ 23/11, học viên ghi Push 23/11 lần đầu lúc 11:00 → nhật ký theo chỉ tiêu bản 3
  - ✅ Push dời từ thứ Hai 23/11 (bản 2) sang thứ Tư 25/11, bản 3 hiệu lực từ 24/11 → nhật ký Push 25/11 theo chỉ tiêu bản 2
  - ❌ Bản 3 bỏ bài Pec deck, nhật ký Push 23/11 tạo theo bản 2 mất bài Pec deck → sai

### Ghi set
- `BR-f12-nhat-ky-checkin-008` — Kg của set là số từ 0 đến 500, tối đa 2 chữ số thập phân. _(Thêm mới — PRD rule 72)_
  - ✅ 26 kg → lưu; ✅ 22,5 kg → lưu; ✅ 0 kg → lưu
  - ❌ −5 kg → từ chối
  - ❌ 501 kg → từ chối
  - ❌ 22,555 kg → từ chối
- `BR-f12-nhat-ky-checkin-009` — Reps của set là số nguyên từ 0 đến 100. _(Thêm mới — PRD rule 72)_
  - ✅ 26 kg × 10 reps → lưu
  - ✅ 26 kg × 0 reps (thất bại ngay rep đầu) → lưu
  - ❌ Reps −1 → từ chối
  - ❌ Reps 8,5 → từ chối
  - ❌ Reps 101 → từ chối
- `BR-f12-nhat-ky-checkin-010` — Set ghi phải có reps; kg được để trống cho bài không dùng tạ. _(Thêm mới)_
  - ✅ Chống đẩy, 15 reps, không có kg → lưu
  - ❌ 26 kg, không có reps → từ chối
- `BR-f12-nhat-ky-checkin-011` — Mỗi set được lưu lên máy chủ ngay khi học viên ghi, không chờ hoàn thành buổi; thiết bị khác của học viên thấy đúng các set đã lưu. _(Thêm mới — PRD đồng bộ đa thiết bị, rule 73)_
  - ✅ Ghi set cho 3 trong 5 bài trên điện thoại, mở máy tính → thấy đủ 3 bài và mọi set đã ghi
  - ✅ Điện thoại lưu set 3 của Bench press là 26 kg × 9, sau đó máy tính lưu set 3 là 26 kg × 8 → set 3 là 26 kg × 8
- `BR-f12-nhat-ky-checkin-012` — Mỗi bài ghi được tối đa 10 set, không phụ thuộc số set chỉ tiêu. _(Thêm mới)_
  - ✅ Chỉ tiêu 3 set, học viên ghi 4 set → lưu cả 4
  - ✅ Chỉ tiêu 3 set, học viên ghi 2 set → lưu 2
  - ❌ Ghi set thứ 11 của một bài → từ chối
- `BR-f12-nhat-ky-checkin-013` — Học viên xoá được set đã ghi; set đã xoá không còn trong nhật ký. _(Thêm mới)_
  - ✅ Bench press có 3 set, xoá set 2 → nhật ký còn set 1 và set 3, volume Bench press chỉ tính hai set đó
- `BR-f12-nhat-ky-checkin-014` — Chỉ ghi được set cho bài có trong chỉ tiêu của nhật ký. _(Thêm mới)_
  - ✅ Ghi set cho Pec deck, bài thứ 4 của Push → lưu
  - ❌ Ghi set cho bài không có trong buổi Push → từ chối

### RIR thực tế và ghi chú
- `BR-f12-nhat-ky-checkin-015` — RIR thực tế ghi theo bài, nhận một trong các giá trị 0, 1, 2, 3, 4+ và được để trống. _(Thêm mới)_
  - ✅ Bench press RIR thực tế 1 → lưu cho bài Bench press
  - ✅ Không ghi RIR thực tế → bài vẫn được ghi
  - ❌ RIR thực tế 5 → từ chối
  - ❌ RIR thực tế −1 → từ chối
- `BR-f12-nhat-ky-checkin-016` — Ghi chú của nhật ký ghi theo bài và được để trống; nhật ký không có ghi chú chung cho cả buổi. _(Thêm mới)_
  - ✅ Ghi chú "vai hơi đau" cho Bench press → ghi chú gắn với Bench press, các bài khác không có ghi chú
  - ✅ Bài không có ghi chú → bài vẫn được ghi

### Trạng thái buổi
- `BR-f12-nhat-ky-checkin-017` — Mỗi nhật ký có đúng một trạng thái: Lưu dở, Hoàn thành hoặc Bỏ buổi; buổi dự kiến chưa có nhật ký ở trạng thái Chưa ghi. _(Thêm mới — PRD rule 73)_
  - ✅ Push hôm nay chưa ghi gì → Chưa ghi
  - ✅ Push hôm nay đã hoàn thành → Hoàn thành, không đồng thời Lưu dở
- `BR-f12-nhat-ky-checkin-018` — Ghi set đầu tiên cho buổi Chưa ghi tạo nhật ký ở trạng thái Lưu dở. _(Thêm mới — PRD rule 73)_
  - ✅ Push Chưa ghi, ghi set 1 của Incline dumbbell press → nhật ký Push Lưu dở, 1/5 bài
- `BR-f12-nhat-ky-checkin-019` — Buổi chỉ chuyển sang Hoàn thành khi có ít nhất một set đã ghi; được hoàn thành khi chưa ghi đủ mọi bài. _(Thêm mới)_
  - ✅ Ghi set cho 3 trong 5 bài, hoàn thành → Hoàn thành
  - ❌ Nhật ký chưa có set nào, hoàn thành → từ chối, trạng thái giữ nguyên
- `BR-f12-nhat-ky-checkin-020` — Bỏ buổi xoá mọi set và RIR thực tế đã ghi của buổi, giữ ghi chú theo bài. _(Thêm mới)_
  - ✅ Push đang Lưu dở có 3 set và ghi chú "đau gối", bỏ buổi → Bỏ buổi, không còn set, ghi chú "đau gối" vẫn còn
  - ✅ Push Chưa ghi, bỏ buổi → nhật ký Push ở trạng thái Bỏ buổi
  - ❌ Push đã bỏ mà 3 set cũ vẫn được tính volume → sai
- `BR-f12-nhat-ky-checkin-021` — Ghi set vào buổi đang ở trạng thái Bỏ buổi chuyển buổi về Lưu dở. _(Thêm mới)_
  - ✅ Push Bỏ buổi, ghi set 1 của Incline dumbbell press → Push Lưu dở
- `BR-f12-nhat-ky-checkin-022` — Thêm, sửa hoặc xoá set của buổi Hoàn thành giữ trạng thái Hoàn thành khi buổi vẫn còn ít nhất một set. _(Thêm mới — PRD rule 81)_
  - ✅ Sửa kg một set của Push Hoàn thành tuần trước → vẫn Hoàn thành
  - ✅ Push Hoàn thành có 6 set, xoá 1 set → vẫn Hoàn thành
- `BR-f12-nhat-ky-checkin-023` — Buổi Hoàn thành không còn set nào chuyển về Lưu dở. _(Thêm mới)_
  - ✅ Push Hoàn thành chỉ có 1 set, xoá set đó → Push Lưu dở
- `BR-f12-nhat-ky-checkin-024` — Học viên đặt được trạng thái Lưu dở cho buổi đang Chưa ghi, Hoàn thành hoặc Bỏ buổi. _(Thêm mới)_
  - ✅ Push Hoàn thành, đặt lại Lưu dở → Push Lưu dở, các set giữ nguyên
  - ✅ Push Chưa ghi, lưu dở → nhật ký Push Lưu dở chưa có set
  - ✅ Push Bỏ buổi, đặt lại Lưu dở → Push Lưu dở

### Lần tập trước và volume
- `BR-f12-nhat-ky-checkin-025` — Lần tập trước của một bài là các set của cùng bài trong thư viện ở nhật ký gần nhất có ngày trước ngày của buổi đang ghi và có ít nhất một set của bài đó, xét mọi phase của học viên. _(Thêm mới)_
  - ✅ Push 16/11 có Pec deck 55 kg × 14 và 55 kg × 13; đang ghi Push 23/11 → lần trước ngày 16/11: 55 kg × 14, 55 kg × 13
  - ✅ Squat ghi lần cuối ở phase 1, nay đang ghi Legs của phase 2 → lần trước lấy từ phase 1
  - ✅ Push 23/11 không có set Pec deck, Push 16/11 có; đang ghi Push 30/11 → lần trước Pec deck ngày 16/11
  - ✅ Học viên chưa từng ghi Pec deck → không có lần trước
  - ❌ Push 30/11 đã có set Pec deck, đang ghi bù Push 23/11 → lấy lần trước ngày 30/11 là sai
- `BR-f12-nhat-ky-checkin-026` — Volume của một bài trong buổi bằng tổng kg × reps của các set có đủ cả kg và reps. _(Thêm mới — cách tính F08)_
  - ✅ Incline dumbbell press 26 kg × 9, 26 kg × 8, 26 kg × 8 → 650 kg
  - ✅ Chống đẩy 15 reps không có kg → volume 0 kg
- `BR-f12-nhat-ky-checkin-027` — Tiến độ ghi của buổi là số bài có ít nhất một set đã ghi trên tổng số bài trong chỉ tiêu của nhật ký. _(Thêm mới)_
  - ✅ Push 5 bài, 3 bài đã có set → 3/5 bài
  - ✅ Push Chưa ghi → 0/5 bài

### Check-in ngày
- `BR-f12-nhat-ky-checkin-028` — Không check-in cho ngày sau hôm nay theo giờ Việt Nam. _(Thêm mới — PRD rule 74)_
  - ✅ 23:59 ngày 23/11 giờ Việt Nam, check-in ngày 23/11 → lưu
  - ❌ Hôm nay 23/11, check-in ngày 25/11 → từ chối
- `BR-f12-nhat-ky-checkin-029` — Mỗi học viên có tối đa một check-in cho mỗi ngày; lưu lại check-in của ngày đã có thay toàn bộ giá trị cũ bằng giá trị của lần lưu mới, chỉ số để trống ở lần lưu mới thành chưa nhập. _(Thêm mới — PRD rule 75)_
  - ✅ Sáng check-in cân 72,2; sửa thành 72,0 → check-in hôm nay có cân 72,0, vẫn chỉ một check-in
  - ✅ Sáng check-in cân 72,2 và 4.210 bước, tối lưu lại 72,2 và 10.900 bước → check-in hôm nay có 10.900 bước
  - ✅ Sáng check-in cân 72,2 và 7 giờ ngủ, lưu lại chỉ với cân 72,2 → giờ ngủ thành chưa nhập
- `BR-f12-nhat-ky-checkin-030` — Điểm tuân thủ tập và điểm tuân thủ ăn là số nguyên từ 1 đến 10. _(Thêm mới — PRD rule 76; dữ liệu check-in của F08 trước đây nhận cả 0, chưa có living doc nào ghi rule này)_
  - ✅ Tuân thủ tập 8 → lưu; ✅ 1 → lưu; ✅ 10 → lưu
  - ❌ Tuân thủ ăn 11 → từ chối
  - ❌ Tuân thủ tập 0 → từ chối
  - ❌ Tuân thủ tập 7,5 → từ chối
- `BR-f12-nhat-ky-checkin-031` — Cân nặng check-in là số từ 20 đến 300 kg, tối đa 2 chữ số thập phân. _(Thêm mới)_
  - ✅ 72,2 kg → lưu
  - ❌ 0 kg → từ chối
  - ❌ 301 kg → từ chối
- `BR-f12-nhat-ky-checkin-032` — Số giờ ngủ check-in là số từ 0 đến 24, tối đa 2 chữ số thập phân. _(Thêm mới)_
  - ✅ 7,5 giờ → lưu; ✅ 0 giờ → lưu
  - ❌ 25 giờ → từ chối
- `BR-f12-nhat-ky-checkin-033` — Số bước check-in là số nguyên từ 0 đến 100.000. _(Thêm mới)_
  - ✅ 4.210 bước → lưu
  - ❌ 3.150,5 bước → từ chối
  - ❌ 100.001 bước → từ chối
- `BR-f12-nhat-ky-checkin-034` — Vòng eo check-in là số từ 30 đến 300 cm, tối đa 2 chữ số thập phân. _(Thêm mới)_
  - ✅ 78,5 cm → lưu
  - ❌ 10 cm → từ chối
- `BR-f12-nhat-ky-checkin-035` — Check-in phải có ít nhất một trong các chỉ số cân nặng, bước, giờ ngủ, tuân thủ tập, tuân thủ ăn, vòng eo; từng chỉ số đều được để trống. _(Thêm mới)_
  - ✅ Chỉ có cân nặng 72,2 → lưu, các chỉ số khác chưa nhập
  - ✅ Chỉ có tuân thủ ăn 8 → lưu
  - ❌ Không có chỉ số nào, chỉ có ghi chú → từ chối
  - ❌ Không có chỉ số nào và không có ghi chú → từ chối
- `BR-f12-nhat-ky-checkin-036` — Check-in của ngày đã có nhật ký cho biết buổi tập thực tế là tên buổi và trạng thái của nhật ký cùng ngày. _(Thêm mới — PRD rule 77)_
  - ✅ Đã hoàn thành Push hôm nay → check-in hôm nay có buổi Push, hoàn thành
  - ✅ Push hôm nay đang lưu dở → check-in hôm nay có buổi Push, lưu dở
  - ✅ Đã bỏ buổi Push hôm nay → check-in hôm nay có buổi Push, bỏ buổi
- `BR-f12-nhat-ky-checkin-044` — Check-in của ngày chưa có nhật ký cho biết buổi dự kiến theo lịch kèm "chưa ghi nhật ký", hoặc ngày nghỉ khi ngày đó không có buổi dự kiến. _(Thêm mới — PRD rule 77)_
  - ✅ Hôm nay có Push nhưng chưa ghi nhật ký → check-in hôm nay có Push, chưa ghi nhật ký
  - ✅ Thứ Tư nghỉ theo lịch → check-in thứ Tư là ngày nghỉ
- `BR-f12-nhat-ky-checkin-037` — Việc học viên chưa có phase, hoặc phase của học viên đang ở bất kỳ trạng thái nào, không chặn check-in. _(Thêm mới)_
  - ✅ Phase 1 đang Tạm dừng → check-in hôm nay được
  - ✅ Học viên chưa có phase nào được phát hành → check-in được
  - ✅ Ngày giữa hai phase → check-in được

### Sửa ngày đã qua
- `BR-f12-nhat-ky-checkin-038` — Thời gian đã trôi qua không chặn việc sửa nhật ký của ngày đã qua; tiến độ phase coach xem tính lại theo số mới. _(Thêm mới — PRD rule 81)_
  - ✅ Sửa kg một set của Push tuần trước từ 26 thành 28 → lưu; volume Push trong tiến độ phase của coach tăng tương ứng
- `BR-f12-nhat-ky-checkin-039` — Thời gian đã trôi qua không chặn việc ghi mới hoặc sửa check-in của ngày đã qua. _(Thêm mới — PRD rule 81)_
  - ✅ Hôm nay 23/11, ghi bù check-in ngày 20/11 → lưu
  - ✅ Sửa cân của check-in 20/11 → lưu; trung bình cân tuần trong tiến độ phase tính lại

### Việc còn thiếu hôm nay và trạng thái tập theo ngày
- `BR-f12-nhat-ky-checkin-040` — Việc còn thiếu hôm nay có nhật ký buổi hôm nay khi hôm nay có buổi dự kiến và nhật ký buổi đó đang Chưa ghi hoặc Lưu dở, kèm tiến độ ghi. _(Thêm mới)_
  - ✅ Push hôm nay Chưa ghi → còn thiếu nhật ký buổi Push, chưa ghi 0/5 bài
  - ✅ Push hôm nay Lưu dở 3/5 bài → còn thiếu nhật ký buổi Push, 3/5 bài
  - ✅ Push hôm nay Hoàn thành hoặc Bỏ buổi → không còn thiếu nhật ký
  - ✅ Hôm nay là ngày nghỉ → không có việc nhật ký
- `BR-f12-nhat-ky-checkin-041` — Việc còn thiếu hôm nay có check-in hôm nay khi học viên chưa check-in ngày hôm nay. _(Thêm mới)_
  - ✅ Hôm nay ngày nghỉ, chưa check-in → còn thiếu check-in hôm nay
  - ✅ Đã check-in hôm nay chỉ với cân nặng → không còn thiếu check-in
- `BR-f12-nhat-ky-checkin-042` — Bước chân hôm nay là số bước trong check-in hôm nay, so với chỉ tiêu bước tối thiểu của ngày: còn lại bằng chỉ tiêu tối thiểu trừ số bước (không nhỏ hơn 0), tỉ lệ đạt bằng số bước chia chỉ tiêu tối thiểu (tối đa 100%). _(Thêm mới)_
  - ✅ Check-in hôm nay 3.150 bước, chỉ tiêu 8.000–10.000 → 3.150 bước, còn 4.850, đạt 39% chỉ tiêu tối thiểu
  - ✅ 9.000 bước, chỉ tiêu 8.000–10.000 → còn 0
  - ✅ Chưa check-in bước hôm nay → 0 bước, còn 8.000
  - ✅ Phase không đặt chỉ tiêu bước, check-in 5.000 bước → 5.000 bước, không có số còn lại
- `BR-f12-nhat-ky-checkin-043` — Mỗi ngày có buổi dự kiến trong lịch của học viên mang trạng thái tập theo nhật ký của ngày đó: Đã tập (Hoàn thành), Lưu dở, Bỏ buổi hoặc Chưa tập. _(Thêm mới — thay trạng thái "Chưa tập" cố định của F11)_
  - ✅ Push 16/11 Hoàn thành → ngày 16/11 Đã tập
  - ✅ Pull 17/11 Lưu dở → ngày 17/11 Lưu dở
  - ✅ Legs 19/11 Bỏ buổi → ngày 19/11 Bỏ buổi
  - ✅ Upper 21/11 chưa có nhật ký → ngày 21/11 Chưa tập

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f12-nhat-ky-checkin-001` (Security) — Học viên chỉ ghi, sửa và xem nhật ký, check-in của chính mình; nhật ký, set, check-in, phase và ngày của học viên khác coi như không tồn tại; tài khoản coach không dùng được chức năng ghi nhật ký, check-in dành cho học viên.
- `NFR-f12-nhat-ky-checkin-002` (Security) — Dữ liệu trả cho học viên trong nhật ký và check-in không chứa ghi chú nội bộ của coach (ghi chú hồ sơ học viên, lý do và người sửa phiên bản giáo án, mục tiêu phase tiếp theo).
- `NFR-f12-nhat-ky-checkin-003` (Performance) — Lưu một set phản hồi dưới 300 ms ở p95; các API khác phía học viên p95 dưới 500 ms.
- `NFR-f12-nhat-ky-checkin-004` (Consistency) — Hai thiết bị cùng ghi một buổi không bao giờ tạo hai nhật ký cho một buổi; hai lần lưu cùng một set thì lần lưu sau thắng; các set khác nhau ghi từ hai thiết bị đều được giữ.

## 5. Out of Scope
- Chế độ offline, hàng chờ đồng bộ khi mất mạng (PRD) — câu "Nếu mất mạng, bản ghi sẽ chờ đồng bộ" trong prototype không làm.
- Đồng hồ đếm giờ nghỉ (PRD).
- Ghi bài ngoài giáo án, thay bài; ghi nhật ký ngày nghỉ (tập bù) mà không dời buổi trước.
- Ghi chú chung cho cả buổi (ghi chú chung của ngày dùng ghi chú check-in).
- Coach sửa nhật ký hoặc check-in của học viên.
- Ảnh, video trong nhật ký.
- Trang Tiến độ phía học viên (HV07).
- Review tuần và bản chụp số liệu của review đã nộp (F09, PRD rule 53): F12 chỉ đảm bảo sửa ngày cũ được; "review đã nộp giữ số cũ" kiểm ở F09.
- Hai buổi trong một ngày của cùng phase.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Ngày nghỉ theo lịch có ghi nhật ký tập bù được không? | Business | ✅ | PO | Không; tập bù thì dời buổi sang ngày đó trước (BR-f12-nhat-ky-checkin-001) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-02 | Phase Tạm dừng / Đã kết thúc thì ghi nhật ký thế nào? | Business | ✅ | PO | Chỉ tạo mới khi phase Đang chạy; nhật ký đã có sửa được (BR-f12-nhat-ky-checkin-003, BR-f12-nhat-ky-checkin-004) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-03 | Học viên Đã kết thúc coaching còn ghi/sửa được không? | Business | ✅ | PO | Không ghi, không sửa; vẫn xem (BR-f12-nhat-ky-checkin-005, BR-f12-nhat-ky-checkin-006), nhất quán với chặn dời buổi của F11 — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-04 | Chỉ tiêu buổi đã ghi giữ theo phiên bản nào, từ lúc nào? | Business | ✅ | PO | Phiên bản hiệu lực ở ngày gốc của buổi tại lúc nhật ký được tạo (BR-f12-nhat-ky-checkin-007) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-05 | Giới hạn kg, reps và số set mỗi bài? | Business | ✅ | PO | Kg 0–500 (2 chữ số thập phân), reps nguyên 0–100, 1–10 set mỗi bài (BR-f12-nhat-ky-checkin-008, BR-f12-nhat-ky-checkin-009, BR-f12-nhat-ky-checkin-012) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-06 | Set chỉ có kg hoặc chỉ có reps? | Business | ✅ | PO | Bắt buộc reps, kg được trống (BR-f12-nhat-ky-checkin-010) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-07 | RIR thực tế và ghi chú theo bài hay theo buổi? | Business | ✅ | PO | Theo bài như prototype, không có ghi chú buổi (BR-f12-nhat-ky-checkin-015, BR-f12-nhat-ky-checkin-016) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-08 | Hoàn thành buổi khi chưa có set? Bỏ buổi khi đã có set thì set ra sao? Đổi trạng thái qua lại được không? | Business | ✅ | PO | Hoàn thành cần ≥ 1 set; bỏ buổi xoá set và RIR, giữ ghi chú (giữ volume F08 đúng); được đặt lại Lưu dở từ mọi trạng thái (BR-f12-nhat-ky-checkin-019, BR-f12-nhat-ky-checkin-020, BR-f12-nhat-ky-checkin-024) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-09 | "Lần trước" xét phạm vi nào? | Business | ✅ | PO | Nhật ký gần nhất trước ngày đang ghi có set của cùng bài thư viện, mọi phase (BR-f12-nhat-ky-checkin-025) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-10 | Giới hạn chỉ số check-in, check-in trống? | Business | ✅ | PO | Cân 20–300 kg, ngủ 0–24 giờ, bước nguyên 0–100.000, vòng eo 30–300 cm; phải có ≥ 1 chỉ số (BR-f12-nhat-ky-checkin-031 … BR-f12-nhat-ky-checkin-035) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-11 | Hai thiết bị cùng sửa check-in một ngày? | Business | ❌ | PO | Lần lưu sau thay toàn bộ giá trị (BR-f12-nhat-ky-checkin-029); chấp nhận rủi ro ghi đè vì mỗi lần sửa đều nạp bản đang có — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-12 | Check-in khi phase Tạm dừng hoặc chưa có phase? | Business | ✅ | PO | Được (BR-f12-nhat-ky-checkin-037) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-13 | Việc còn thiếu hôm nay gồm gì? | Business | ✅ | PO | Nhật ký buổi hôm nay khi Chưa ghi/Lưu dở; check-in hôm nay khi chưa check-in (BR-f12-nhat-ky-checkin-040, BR-f12-nhat-ky-checkin-041) — chốt theo đề xuất, user ủy quyền 2026-12-14 |
| OQ-14 | Check-in cũ có điểm tuân thủ 0 xử lý sao? | Technical | ❌ | Dev | Không còn hợp lệ từ F12 (BR-f12-nhat-ky-checkin-030); dữ liệu cũ (chỉ môi trường test) xử lý ở tech-design — chốt theo đề xuất, user ủy quyền 2026-12-14 |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F01 — đăng nhập học viên | feature | available |
| F06 — phiên bản giáo án theo ngày | feature | available |
| F08 — dữ liệu nhật ký, check-in, cách tính volume, buổi hoàn thành, tiến độ phase | feature | available |
| F10 — tạm dừng, kết thúc phase; trạng thái coaching | feature | available |
| F11 — lịch học viên (buổi dự kiến theo ngày, dời buổi), trang Hôm nay, lịch tuần | feature | in progress (F12 cần lịch tuần của F11 cho trạng thái tập theo ngày) |
| F09 — bản chụp số liệu review đã nộp | feature | pending |
