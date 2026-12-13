---
doc-id: 2026-12-13-f10-chuyen-phase
status: completed
---

# Spec: F10 — Tổng kết, gia hạn, tạm dừng và chuyển phase (admin)

## 1. Problem & Why
Cuối mỗi phase, coach cần tổng kết kết quả so với chỉ tiêu, ghi kết luận cho học viên và chuẩn bị phase kế tiếp. Trong phase, coach cần gia hạn khi học viên chưa đạt, hoặc tạm dừng khi học viên có việc riêng hay chấn thương, mà lịch tập còn lại không bị mất và các phase đã lên lịch phía sau không bị chồng ngày.

PRD gốc: `docs/prd/F10-chuyen-phase.md` (rule 66, 67, 68, 83). Màn AD07 trong prototype. PO chốt ngày 13/12/2026: mọi lần kết thúc phase đều cần kết luận; gia hạn hay tiếp tục mà chồng phase đã lên lịch thì hệ thống đề xuất lùi phase đó và chỉ áp dụng khi coach xác nhận (thay cho "từ chối" của PRD rule 67). Kết thúc phase, phase kế tiếp tự chạy và lịch sử trạng thái đã có ở F06a; spec này đổi và bổ sung các rule đó.

Quy ước chung: mọi ngày theo giờ Việt Nam; "hôm nay" là ngày Việt Nam hiện tại. Ngày kết thúc dự kiến của phase = ngày bắt đầu + số tuần × 7 − 1, cộng thêm tổng số ngày đã tạm dừng. Phase trong ví dụ: phase 2 bắt đầu 10/11, 4 tuần, kết thúc dự kiến 07/12.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn tổng kết và kết thúc phase kèm kết luận, để học viên biết kết quả phase | BR-f10-chuyen-phase-001, BR-f10-chuyen-phase-002, BR-f10-chuyen-phase-003, BR-f10-chuyen-phase-006, BR-f10-chuyen-phase-007 |
| US-02 | Là học viên, tôi muốn xem kết luận các phase đã kết thúc của tôi, để hiểu mình đã đạt gì | BR-f10-chuyen-phase-004, BR-f10-chuyen-phase-005 |
| US-03 | Là coach, tôi muốn gia hạn phase đang chạy mà không làm chồng các phase đã lên lịch, để học viên có thêm thời gian | BR-f10-chuyen-phase-008, BR-f10-chuyen-phase-009, BR-f10-chuyen-phase-010, BR-f10-chuyen-phase-011, BR-f10-chuyen-phase-012, BR-f10-chuyen-phase-013 |
| US-04 | Là coach, tôi muốn tạm dừng và tiếp tục phase, để lịch tập còn lại được giữ nguyên khi học viên nghỉ | BR-f10-chuyen-phase-014, BR-f10-chuyen-phase-015, BR-f10-chuyen-phase-016, BR-f10-chuyen-phase-017, BR-f10-chuyen-phase-018, BR-f10-chuyen-phase-019, BR-f10-chuyen-phase-020, BR-f10-chuyen-phase-021, BR-f10-chuyen-phase-022, BR-f10-chuyen-phase-023, BR-f10-chuyen-phase-024 |
| US-05 | Là coach, tôi muốn thao tác trên phase tôn trọng trạng thái coaching của học viên | BR-f10-chuyen-phase-025, BR-f10-chuyen-phase-026 |
| US-06 | Là coach, tôi muốn thấy kết quả so với chỉ tiêu và lịch sử trạng thái của phase, để quyết định chuyển phase | BR-f10-chuyen-phase-027, BR-f10-chuyen-phase-028, BR-f10-chuyen-phase-029, BR-f10-chuyen-phase-030 |
| US-07 | Là coach, tôi muốn danh sách việc cần xử lý phản ánh đúng phase đang tạm dừng hay đã gia hạn | BR-f10-chuyen-phase-031, BR-f10-chuyen-phase-032 |

## 3. Business Rules

### Kết thúc và kết luận
- `BR-f10-chuyen-phase-001` — Chỉ phase Đang chạy hoặc Tạm dừng kết thúc được. _(Thay đổi: trước chỉ phase Đang chạy)_
  - ✅ Phase 2 Đang chạy, kết thúc hôm nay 04/12 → Đã kết thúc, ngày kết thúc thực tế 04/12
  - ✅ Phase 2 Tạm dừng từ 01/12, kết thúc hôm nay 05/12 → Đã kết thúc, ngày kết thúc thực tế 05/12
  - ❌ Kết thúc phase Nháp, Đã lên lịch hoặc Đã kết thúc → từ chối, phase giữ nguyên
- `BR-f10-chuyen-phase-002` — Phase chỉ kết thúc được khi kèm kết luận không trống, dài tối đa 2000 ký tự. _(Thay đổi: trước không cần kết luận)_
  - ✅ Kết thúc với kết luận "Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt" → Đã kết thúc, kết luận được lưu
  - ❌ Kết luận trống → từ chối, phase giữ trạng thái
  - ❌ Kết luận chỉ gồm khoảng trắng → coi như trống, từ chối
  - ❌ Kết luận 2001 ký tự → từ chối
- `BR-f10-chuyen-phase-003` — Khi việc kết thúc phase bị từ chối, kết luận cùng lý do và mục tiêu phase tiếp theo gửi kèm không được lưu. _(Thêm mới)_
  - ✅ Kết thúc thành công → phase vừa Đã kết thúc vừa có kết luận
  - ❌ Kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ → kết luận không được lưu, phase vẫn Đang chạy
- `BR-f10-chuyen-phase-004` — Học viên xem được kết luận mới nhất của các phase đã kết thúc của chính mình. _(Thêm mới)_
  - ✅ Phase 2 của học viên A kết thúc với kết luận → A xem được kết luận phase 2
  - ✅ Coach sửa kết luận phase 2 → A xem được bản đã sửa
  - ❌ Học viên B xem kết luận phase của A → từ chối
- `BR-f10-chuyen-phase-005` — Lý do và mục tiêu phase tiếp theo chỉ coach xem được, không bao giờ có trong dữ liệu trả cho học viên. _(Thêm mới)_
  - ✅ Coach xem tổng kết phase 2 → thấy lý do và mục tiêu phase tiếp theo
  - ❌ Dữ liệu học viên A nhận về phase 2 chứa lý do và mục tiêu phase tiếp theo → sai
- `BR-f10-chuyen-phase-006` — Kết luận của phase đã kết thúc sửa hoặc bổ sung được thành nội dung không trống; mỗi lần lưu ghi người sửa và thời điểm. _(Thêm mới)_
  - ✅ Phase kết thúc trước khi có F10, chưa có kết luận → coach bổ sung kết luận → lưu, ghi người sửa và thời điểm
  - ✅ Coach sửa kết luận phase 2 ngày 10/12 → kết luận mới, người sửa và thời điểm 10/12 được lưu
  - ❌ Sửa kết luận thành trống → từ chối, giữ kết luận cũ
- `BR-f10-chuyen-phase-007` — Lý do và mục tiêu phase tiếp theo là tuỳ chọn, dài tối đa 2000 ký tự. _(Thêm mới)_
  - ✅ Kết thúc không ghi lý do và mục tiêu → được
  - ✅ Kết thúc kèm "Chuyển sang Lean bulk 6 tuần, +150 kcal" → lưu
  - ❌ Lý do và mục tiêu 2001 ký tự → từ chối

### Gia hạn
- `BR-f10-chuyen-phase-008` — Chỉ phase Đang chạy gia hạn được. _(Thêm mới)_
  - ✅ Phase 2 Đang chạy, gia hạn 1 tuần → được
  - ❌ Gia hạn phase Tạm dừng, Nháp, Đã lên lịch hoặc Đã kết thúc → từ chối, phase giữ nguyên
- `BR-f10-chuyen-phase-009` — Mỗi lần gia hạn thêm từ 1 đến 52 tuần nguyên, và tổng số tuần của phase sau gia hạn không quá 52. _(Thêm mới)_
  - ✅ Phase 4 tuần gia hạn 1 tuần → 5 tuần
  - ✅ Phase 50 tuần gia hạn 2 tuần → 52 tuần
  - ❌ Gia hạn 0 tuần hoặc số âm → từ chối
  - ❌ Phase 51 tuần gia hạn 2 tuần → 53 tuần, từ chối, phase giữ 51 tuần
- `BR-f10-chuyen-phase-010` — Gia hạn N tuần làm ngày kết thúc dự kiến lùi đúng N × 7 ngày so với ngày kết thúc dự kiến hiện tại. _(Thêm mới)_
  - ✅ Phase 2 kết thúc dự kiến 07/12, gia hạn 1 tuần → kết thúc dự kiến 14/12
  - ✅ Phase đã tạm dừng 5 ngày, kết thúc dự kiến 12/12, gia hạn 1 tuần → 19/12
- `BR-f10-chuyen-phase-011` — Gia hạn chỉ được khi ngày kết thúc dự kiến mới từ hôm nay trở đi. _(Thêm mới)_
  - ✅ Kết thúc dự kiến 07/12, hôm nay 10/12, gia hạn 1 tuần → 14/12, được
  - ❌ Kết thúc dự kiến 07/12, hôm nay 20/12, gia hạn 1 tuần → 14/12 trước hôm nay, từ chối
- `BR-f10-chuyen-phase-012` — Gia hạn làm khoảng ngày của phase chồng lên phase Đã lên lịch trong chương trình chỉ được thực hiện khi coach xác nhận đề xuất lùi các phase bị chồng; không xác nhận thì phase không được gia hạn. _(Thay đổi: PRD rule 67 từ chối gia hạn chồng)_
  - ✅ Phase 3 Đã lên lịch 08/12, gia hạn phase 2 một tuần, coach xác nhận đề xuất → phase 2 kết thúc dự kiến 14/12, phase 3 bắt đầu 15/12
  - ✅ Gia hạn tới 14/12, phase 3 bắt đầu 15/12 → không chồng, gia hạn ngay không cần đề xuất
  - ✅ Phase kế tiếp còn Nháp → không tính chồng, gia hạn ngay
  - ❌ Coach không xác nhận đề xuất → phase 2 giữ kết thúc 07/12, phase 3 giữ 08/12
  - ❌ Hệ thống tự lùi phase 3 khi coach chưa xác nhận → sai
- `BR-f10-chuyen-phase-013` — Phase Đã lên lịch được lùi do phase đứng trước bị kéo dài thì ngày bắt đầu lùi đúng số ngày cần để không chồng, số tuần giữ nguyên, và mọi phase Đã lên lịch phía sau bị chồng theo cũng lùi trong cùng đề xuất. _(Thêm mới)_
  - ✅ Phase 2 kéo dài tới 14/12, phase 3 hẹn 08/12 (4 tuần) → phase 3 lùi sang 15/12, vẫn 4 tuần
  - ✅ Phase 3 hẹn 10/12, phase 2 kéo dài tới 12/12 → phase 3 lùi 3 ngày sang 13/12
  - ✅ Phase 3 lùi 7 ngày làm chồng phase 4 hẹn 05/01 → phase 4 cũng lùi 7 ngày trong cùng đề xuất, coach xác nhận một lần
  - ❌ Phase 3 lùi nhưng phase 4 vẫn chồng phase 3 → sai

### Tạm dừng và tiếp tục
- `BR-f10-chuyen-phase-014` — Chỉ phase Đang chạy tạm dừng được. _(Thêm mới)_
  - ✅ Phase 2 Đang chạy, tạm dừng → Tạm dừng
  - ❌ Tạm dừng phase đang Tạm dừng, Nháp, Đã lên lịch hoặc Đã kết thúc → từ chối
- `BR-f10-chuyen-phase-015` — Ngày tạm dừng của phase là hôm nay. _(Thêm mới)_
  - ✅ Hôm nay 04/12, coach tạm dừng phase 2 → phase 2 tạm dừng từ 04/12
- `BR-f10-chuyen-phase-016` — Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình có phase Tạm dừng, kể cả khi đã tới ngày bắt đầu. _(Thay đổi: thêm điều kiện phase Tạm dừng)_
  - ✅ Phase 2 Tạm dừng, phase 3 hẹn 08/12, hôm nay 09/12 → phase 3 vẫn Đã lên lịch
  - ✅ Phase 2 tiếp tục rồi kết thúc → phase 3 xét tự chạy như thường
- `BR-f10-chuyen-phase-017` — Phase có ngày bắt đầu từ hôm nay trở về trước không phát hành được khi chương trình có phase Tạm dừng. _(Thay đổi: thêm điều kiện phase Tạm dừng)_
  - ✅ Phase 2 Tạm dừng, phát hành phase 3 bắt đầu sau ngày kết thúc dự kiến của phase 2 → được, phase 3 Đã lên lịch
  - ❌ Phase 2 Tạm dừng, phát hành phase 3 bắt đầu hôm nay → từ chối
- `BR-f10-chuyen-phase-018` — Chỉ phase Tạm dừng tiếp tục được, và ngày tiếp tục là hôm nay. _(Thêm mới)_
  - ✅ Phase 2 Tạm dừng từ 04/12, tiếp tục hôm nay 09/12 → Đang chạy, ngày tiếp tục 09/12
  - ❌ Tiếp tục phase Đang chạy hoặc Đã kết thúc → từ chối
  - ❌ Hai coach cùng tiếp tục phase 2 → một lần thành công, lần kia bị từ chối, ngày kết thúc chỉ lùi một lần
- `BR-f10-chuyen-phase-019` — Phase Tạm dừng chỉ tiếp tục được khi coach xác nhận lịch sau khi lùi, gồm ngày kết thúc dự kiến mới và các buổi còn lại. _(Thêm mới)_
  - ✅ Coach xác nhận lịch đã lùi → phase 2 Đang chạy
  - ❌ Tiếp tục khi coach chưa xác nhận lịch → từ chối, phase 2 vẫn Tạm dừng, ngày kết thúc không đổi
- `BR-f10-chuyen-phase-020` — Tiếp tục phase làm ngày kết thúc dự kiến lùi đúng số ngày đã dừng, bằng ngày tiếp tục trừ ngày tạm dừng. _(Thêm mới)_
  - ✅ Dừng 04/12, tiếp tục 09/12 → dừng 5 ngày, kết thúc dự kiến 07/12 → 12/12
  - ✅ Dừng và tiếp tục cùng ngày 04/12 → 0 ngày, kết thúc dự kiến giữ 07/12
  - ✅ Dừng 3 ngày rồi lần sau dừng 2 ngày → kết thúc dự kiến lùi tổng 5 ngày
- `BR-f10-chuyen-phase-021` — Tiếp tục phase làm các buổi chưa tới ngày tại lúc tạm dừng và mốc bắt đầu các tuần còn lại lùi đúng số ngày đã dừng; mỗi tuần vẫn gồm đủ 7 ngày tập. _(Thêm mới)_
  - ✅ Dừng 04/12 (thứ Sáu), tiếp tục 09/12 → buổi hẹn 04/12 chuyển sang 09/12, các buổi sau lùi 5 ngày
  - ✅ Dừng 5 ngày giữa tuần 2 → tuần 2 vẫn có đủ 7 ngày tập, tuần 3 bắt đầu muộn 5 ngày
- `BR-f10-chuyen-phase-022` — Tiếp tục phase làm ngày hiệu lực của phiên bản giáo án đang chờ áp dụng, nếu ngày đó từ ngày tạm dừng trở đi, lùi đúng số ngày đã dừng. _(Thêm mới)_
  - ✅ Bản chờ hiệu lực 06/12, dừng 04/12 → tiếp tục 09/12 → bản chờ hiệu lực 11/12
  - ✅ Bản chờ hiệu lực 03/12 đã áp dụng trước khi dừng → không đổi
- `BR-f10-chuyen-phase-023` — Buổi dự kiến rơi vào những ngày phase đang tạm dừng không được tính là bỏ lỡ trong tiến độ phase. _(Thêm mới)_
  - ✅ Phase 2 dừng 04/12–08/12 → tiến độ không đếm buổi dự kiến nào trong 04/12–08/12 là bỏ lỡ
  - ❌ Tiến độ đếm buổi 04/12 là bỏ lỡ → sai
- `BR-f10-chuyen-phase-024` — Tiếp tục phase làm khoảng ngày của phase chồng lên phase Đã lên lịch trong chương trình chỉ được thực hiện khi coach xác nhận đề xuất lùi các phase bị chồng; không xác nhận thì phase vẫn Tạm dừng. _(Thêm mới — PRD rule 83)_
  - ✅ Dừng 5 ngày, phase 3 hẹn 08/12, coach xác nhận đề xuất → phase 2 Đang chạy, phase 3 bắt đầu 13/12
  - ✅ Dừng 2 ngày, kết thúc dự kiến mới 09/12, phase 3 hẹn 10/12 → không chồng, tiếp tục ngay không cần đề xuất
  - ❌ Coach không xác nhận đề xuất → phase 2 vẫn Tạm dừng, phase 3 giữ 08/12
  - ❌ Hệ thống tự lùi phase 3 khi coach chưa xác nhận → sai

### Trạng thái coaching của học viên
- `BR-f10-chuyen-phase-025` — Phase của học viên có trạng thái coaching Đã kết thúc không gia hạn, tạm dừng hay tiếp tục được. _(Thêm mới)_
  - ✅ Học viên Đang coaching, phase Đang chạy → gia hạn được
  - ✅ Học viên Đã kết thúc coaching, phase Đang chạy → vẫn kết thúc được kèm kết luận
  - ❌ Học viên Đã kết thúc coaching → gia hạn, tạm dừng hoặc tiếp tục phase → từ chối
- `BR-f10-chuyen-phase-026` — Đổi trạng thái coaching của học viên không làm đổi trạng thái phase, và đổi trạng thái phase không làm đổi trạng thái coaching. _(Thêm mới)_
  - ✅ Coach đổi học viên sang coaching Tạm dừng → phase Đang chạy vẫn Đang chạy
  - ✅ Coach tạm dừng phase → trạng thái coaching vẫn Đang coaching

### Kết quả so với chỉ tiêu và lịch sử
- `BR-f10-chuyen-phase-027` — Mỗi chỉ tiêu của phase có giá trị đầu phase, giá trị cuối phase và đánh giá Đạt hoặc Chưa đạt do hệ thống tính theo cùng cách tính tiến độ phase. _(Thêm mới)_
  - ✅ Chỉ tiêu 20 buổi hoàn thành, thực tế 19 → đánh giá theo cùng quy tắc với tiến độ phase
  - ✅ Chỉ tiêu ngủ từ 7 giờ, trung bình cuối phase 6,7 giờ → Chưa đạt
- `BR-f10-chuyen-phase-028` — Chỉ tiêu chưa có số liệu thực tế được đánh giá "Chưa có số liệu" và không chặn việc kết thúc phase. _(Thêm mới)_
  - ✅ Học viên chưa có check-in nào → chỉ tiêu cân nặng "Chưa có số liệu", phase vẫn kết thúc được
- `BR-f10-chuyen-phase-029` — Mỗi lần tạm dừng, tiếp tục hoặc gia hạn thành công ghi một dòng lịch sử của phase gồm người thực hiện, thời điểm, lý do (tuỳ chọn) và ngày kết thúc dự kiến sau thao tác; thao tác bị từ chối hoặc không được xác nhận không ghi dòng nào. _(Thêm mới)_
  - ✅ Gia hạn 1 tuần kèm lý do "chấn thương nhẹ" → 1 dòng: gia hạn 1 tuần, kết thúc 07/12 → 14/12, lý do, người, thời điểm
  - ✅ Tiếp tục sau 5 ngày dừng → 1 dòng: Tạm dừng → Đang chạy, dừng 5 ngày, kết thúc mới 12/12
  - ❌ Gia hạn mà coach không xác nhận đề xuất lùi → không có dòng nào
- `BR-f10-chuyen-phase-030` — Mỗi phase Đã lên lịch bị lùi theo đề xuất được coach xác nhận có một dòng lịch sử riêng gồm ngày bắt đầu cũ, ngày bắt đầu mới, người xác nhận và thời điểm. _(Thêm mới)_
  - ✅ Coach xác nhận lùi phase 3 từ 08/12 sang 13/12 → lịch sử phase 3 có 1 dòng 08/12 → 13/12
  - ✅ Đề xuất lùi cả phase 3 và phase 4 → mỗi phase có 1 dòng riêng

### Việc cần xử lý của coach
- `BR-f10-chuyen-phase-031` — Phase Tạm dừng không được xếp vào nhóm việc "Sắp hết phase" hay "Phase quá hạn". _(Thay đổi: F08 trước chỉ xét phase Đang chạy)_
  - ✅ Phase 2 Tạm dừng, theo lịch còn 3 ngày → không vào "Sắp hết phase"
  - ✅ Phase 2 tiếp tục và còn 5 ngày → vào "Sắp hết phase"
- `BR-f10-chuyen-phase-032` — Số ngày còn lại và số ngày quá hạn của phase tính theo ngày kết thúc dự kiến sau mọi lần gia hạn và tạm dừng. _(Thay đổi: F08 trước tính theo số tuần gốc)_
  - ✅ Phase 2 gia hạn tới 14/12, hôm nay 08/12 → còn 6 ngày, vào "Sắp hết phase"
  - ✅ Phase 2 dừng 5 ngày, kết thúc dự kiến 12/12, hôm nay 10/12 → còn 2 ngày, không quá hạn

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f10-chuyen-phase-001` (Security) — Chỉ coach phụ trách học viên thực hiện được kết thúc, gia hạn, tạm dừng, tiếp tục, xác nhận lùi phase và sửa kết luận; học viên và coach khác bị từ chối, phase không đổi.
- `NFR-f10-chuyen-phase-002` (Consistency) — Mỗi thao tác kết thúc, gia hạn, tiếp tục kèm lùi phase là một đơn vị: hoặc mọi thay đổi (phase hiện tại, các phase bị lùi, kết luận, dòng lịch sử) cùng được lưu, hoặc không thay đổi nào được lưu; hai thao tác đồng thời trên cùng chương trình không tạo ra hai phase chồng ngày hay hai phase Đang chạy/Tạm dừng.
- `NFR-f10-chuyen-phase-003` (Consistency) — Đề xuất lùi được tính lại tại thời điểm coach xác nhận; nếu các phase Đã lên lịch đã đổi so với đề xuất coach thấy thì thao tác bị từ chối và coach phải xem đề xuất mới.

## 5. Out of Scope
- Gợi ý tự động phase tiếp theo (PRD).
- Giới hạn số ngày tạm dừng; nhắc coach khi phase dừng lâu.
- Sửa lịch hoặc bài tập ngay khi tiếp tục (dùng phiên bản giáo án F06b).
- Thông báo cho học viên khi phase tạm dừng, gia hạn hoặc kết thúc.
- Giao diện trang Tiến độ phía học viên (HV07): làm cùng web học viên; F10 chỉ cung cấp kết luận cho dữ liệu học viên.
- Mở lại phase đã kết thúc.
- Tạo phase kế tiếp ngay trong bước tổng kết (dùng soạn và nhân bản phase F05 đã có).

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Gia hạn chồng phase đã lên lịch: từ chối (PRD rule 67) hay đề xuất lùi (prototype)? | Business | ✅ | PO | Đề xuất lùi, coach xác nhận (13/12/2026) |
| OQ-02 | Còn đường kết thúc phase không cần kết luận không? | Business | ✅ | PO | Không, mọi lần kết thúc đều cần kết luận |
| OQ-03 | Giá trị "đầu phase" và "cuối phase" của từng chỉ tiêu lấy ở mốc nào? | Technical | ❌ | Tech-design | Theo định nghĩa tiến độ phase F08 đã có; chốt ở tech-design |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F06a — vòng đời phase, kết thúc, lịch sử trạng thái | feature | available |
| F06b — phiên bản giáo án, bản chờ | feature | available |
| F08 — tiến độ phase, việc cần xử lý | feature | available |
| F12 — nhật ký buổi, check-in (số liệu thực tế) | feature | pending (chưa có số liệu thì "Chưa có số liệu") |
