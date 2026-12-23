---
doc-id: 2026-12-23-f15-import-giao-an-claude
status: ready
---

# Spec: F15 — Import giáo án từ file Claude

## 1. Problem & Why
Coach đang có một lượng học viên với giáo án soạn sẵn bằng Claude (trang HTML "Giáo án · <tên học viên>" do Claude tạo, nhúng dữ liệu giáo án dạng JSON). Onboard các học viên này vào hệ thống phải soạn tay lại từng phase, buổi, bài, thực đơn, thực phẩm bổ sung — rất mất thời gian. F15 cho coach nạp file đó vào hồ sơ một học viên để tạo các phase Nháp, với điều kiện **mọi bài tập và thực phẩm đều lấy từ thư viện của coach** để dữ liệu sạch, nhất quán với phase soạn tay.

Nguồn: yêu cầu PO ngày 23/12/2026 + file mẫu (giáo án "Hoang Minh Duc", 2 phase). Ba góc nhìn Product, Developer, Tester đã soát ngày 23/12/2026; PO chốt 4 quyết định (mục 6). Liên quan PRD F07 (Import Excel giáo án — vẫn hoãn): F15 giữ nguyên tắc "kiểm tra toàn bộ, có lỗi thì không nhập gì" của F07. Phase tạo bằng import là phase Nháp bình thường: mọi rule soạn phase (F05) và phát hành (F06) áp như phase tạo tay.

Ví dụ chuẩn: học viên "Phạm Hoàng Quân" (đang coaching), file mẫu có "Phase 2: Accumulation 2" (4 tuần, 5 buổi/tuần, ngày trong file 10/11/2026) và "Phase 3: Intensification 1" (4 tuần, 5 buổi/tuần). Mọi ngày theo giờ Việt Nam.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn nạp file giáo án Claude vào hồ sơ một học viên để tạo các phase Nháp, để onboard học viên đang có mà không soạn tay | BR-f15-import-giao-an-claude-001, BR-f15-import-giao-an-claude-002, BR-f15-import-giao-an-claude-003, BR-f15-import-giao-an-claude-004, BR-f15-import-giao-an-claude-005, BR-f15-import-giao-an-claude-006, BR-f15-import-giao-an-claude-007, BR-f15-import-giao-an-claude-008, BR-f15-import-giao-an-claude-009, BR-f15-import-giao-an-claude-010, BR-f15-import-giao-an-claude-011 |
| US-02 | Là coach, tôi muốn mọi bài tập và thực phẩm của phase import đều lấy từ thư viện của tôi, để dữ liệu sạch và giống phase soạn tay | BR-f15-import-giao-an-claude-012, BR-f15-import-giao-an-claude-013, BR-f15-import-giao-an-claude-014, BR-f15-import-giao-an-claude-015 |
| US-03 | Là coach, tôi muốn xem trước và tự quyết những giá trị file ghi khác cách hệ thống nhận, để giáo án không bị đổi âm thầm | BR-f15-import-giao-an-claude-016, BR-f15-import-giao-an-claude-017, BR-f15-import-giao-an-claude-018, BR-f15-import-giao-an-claude-019, BR-f15-import-giao-an-claude-020, BR-f15-import-giao-an-claude-021, BR-f15-import-giao-an-claude-022, BR-f15-import-giao-an-claude-023, BR-f15-import-giao-an-claude-024, BR-f15-import-giao-an-claude-025, BR-f15-import-giao-an-claude-026, BR-f15-import-giao-an-claude-027, BR-f15-import-giao-an-claude-028 |
| US-04 | Là coach, tôi muốn import hoặc tạo đủ, hoặc không tạo gì, để không có giáo án dở dang | BR-f15-import-giao-an-claude-029, BR-f15-import-giao-an-claude-030, BR-f15-import-giao-an-claude-031 |

## 3. Business Rules
Tất cả rule là _Thêm mới_ (feature mới, chưa có living docs).

### Nhận file
- `BR-f15-import-giao-an-claude-001` — File import chỉ được nhận khi là trang HTML giáo án Claude có khối dữ liệu giáo án đọc được với ít nhất một phase; file khác bị từ chối toàn bộ với lý do "Không phải file giáo án Claude".
  - ✅ File HTML giáo án Claude có 2 phase → được nhận, sang bước xem trước
  - ❌ File .xlsx hoặc .pdf → từ chối, "Không phải file giáo án Claude"
  - ❌ File HTML không có khối dữ liệu giáo án → từ chối toàn bộ
  - ❌ Khối dữ liệu giáo án hỏng hoặc không có phase nào → từ chối toàn bộ
- `BR-f15-import-giao-an-claude-002` — File import lớn hơn 5 MB bị từ chối toàn bộ.
  - ✅ File 200 KB → được nhận
  - ❌ File 6 MB → từ chối, báo file vượt 5 MB
- `BR-f15-import-giao-an-claude-003` — Mỗi phase trong file phải có tên, số tuần, số buổi mỗi tuần, lịch tuần 7 ngày và danh sách buổi, và lịch tuần chỉ được trỏ tới buổi có trong phase đó; file có phase thiếu hoặc trỏ sai bị từ chối toàn bộ.
  - ✅ "Phase 2: Accumulation 2" có đủ phần và lịch tuần trỏ tới 5 buổi của nó → được nhận
  - ❌ Một phase không có lịch tuần → từ chối toàn bộ file
  - ❌ Lịch tuần thứ Năm trỏ tới buổi không có trong phase → từ chối toàn bộ file
- `BR-f15-import-giao-an-claude-004` — Phần dữ liệu không thuộc phase trong file (thuật ngữ, gói, cấp độ, tổng quan, thông tin coach, tổng macro dự kiến, tên học viên) không được nhập và không làm file bị từ chối.
  - ✅ File có danh sách thuật ngữ và gói tập → phần đó bị bỏ qua, phase vẫn nhập
  - ✅ File ghi tên "Hoang Minh Duc", import vào hồ sơ "Phạm Hoàng Quân" → phase thuộc "Phạm Hoàng Quân", tên trong file chỉ để tham khảo

### Học viên, phase và ngày
- `BR-f15-import-giao-an-claude-005` — Import chỉ tạo được phase cho học viên đang coaching hoặc tạm dừng coaching của chính coach.
  - ✅ "Phạm Hoàng Quân" đang coaching → import được
  - ❌ Học viên đã kết thúc coaching → từ chối, không tạo gì
- `BR-f15-import-giao-an-claude-006` — Mỗi lần import coach chọn ít nhất một phase trong file; mặc định mọi phase của file đều được chọn.
  - ✅ File 2 phase, giữ mặc định → cả 2 phase được chọn
  - ✅ Chỉ chọn "Phase 3: Intensification 1" → chỉ phase đó được nhập
  - ❌ Bỏ chọn hết → không tạo được
- `BR-f15-import-giao-an-claude-007` — Mỗi phase được chọn thành một phase Nháp mới của học viên; import không phát hành phase và không sửa hay ghi đè phase đã có.
  - ✅ Chọn 2 phase → học viên có thêm 2 phase Nháp
  - ✅ Import lại cùng file → thêm 2 phase Nháp mới, các phase cũ giữ nguyên
  - ✅ Phase Nháp import trùng ngày với phase Đang chạy → vẫn tạo được (Nháp được chồng ngày, chặn ở lúc phát hành)
  - ❌ Coach muốn phase import tự phát hành → không có; phát hành theo luồng phát hành thường
- `BR-f15-import-giao-an-claude-008` — Phase đầu tiên được chọn bắt đầu vào ngày coach chọn; ngày gợi ý là ngày bắt đầu ghi trong file.
  - ✅ File ghi 10/11/2026, coach giữ nguyên → phase đầu bắt đầu 10/11/2026
  - ✅ Coach đổi sang 04/01/2027 → phase đầu bắt đầu 04/01/2027
  - ❌ Không có ngày bắt đầu → không tạo được
- `BR-f15-import-giao-an-claude-009` — Mỗi phase được chọn sau phase đầu bắt đầu ngay ngày sau ngày kết thúc của phase được chọn liền trước nó.
  - ✅ Phase đầu bắt đầu 10/11/2026, 4 tuần (kết thúc 07/12/2026) → phase sau bắt đầu 08/12/2026
  - ✅ Chỉ chọn một phase → không có phase nối tiếp
- `BR-f15-import-giao-an-claude-010` — Tên phase, số tuần, số buổi mỗi tuần, mục tiêu và ghi chú lịch tuần của phase import lấy theo file.
  - ✅ "Phase 2: Accumulation 2", 4 tuần, 5 buổi/tuần, mục tiêu "Recomposition" → phase Nháp mang đúng các giá trị đó
- `BR-f15-import-giao-an-claude-011` — Buổi được xếp vào thứ theo lịch tuần của file; buổi không có trong lịch tuần vẫn được nhập nhưng chưa xếp thứ.
  - ✅ Lịch: thứ Hai Pull, thứ Ba Push, thứ Tư Posterior, thứ Năm nghỉ, thứ Sáu Pull 2, thứ Bảy Push 2, Chủ nhật nghỉ → 5 buổi xếp đúng thứ
  - ✅ Buổi có trong phase nhưng lịch tuần không trỏ tới → nhập, chưa xếp thứ

### Bài tập và thực phẩm từ thư viện
- `BR-f15-import-giao-an-claude-012` — Bài tập trong file khớp với một bài đang hiện trong thư viện của coach khi trùng tên (sau khi bỏ tiền tố thứ tự như "A.", "C1.", không phân biệt hoa thường và dấu) và trùng dụng cụ; thứ tự bài trong buổi theo file.
  - ✅ "A. Rack Pull", dụng cụ Barbell, thư viện có Rack Pull / Barbell đang hiện → khớp bài đó
  - ✅ "C1. Cable Crossover (High-to-Low)", dụng cụ Cable → khớp "Cable Crossover (High-to-Low)" / Cable
  - ❌ Thư viện chỉ có Rack Pull với dụng cụ Dumbbell → chưa khớp
  - ❌ Rack Pull / Barbell có trong thư viện nhưng đang ẩn → chưa khớp
  - ❌ "Rack Pulls" (gần giống) → chưa khớp, không đoán
- `BR-f15-import-giao-an-claude-013` — Thực phẩm trong thực đơn của file khớp với một thực phẩm đang hiện trong thư viện của coach khi trùng tên (không phân biệt hoa thường và dấu).
  - ✅ "Cơm trắng" → khớp "Cơm trắng"
  - ❌ "Ức gà đã nấu chín", thư viện chỉ có "Ức gà (cân sống)" → chưa khớp
  - ❌ "Cơm trắng" có trong thư viện nhưng đang ẩn → chưa khớp
- `BR-f15-import-giao-an-claude-014` — Với mỗi tên bài tập hoặc thực phẩm chưa khớp, coach chọn một mục đang hiện trong thư viện cho tên đó (áp cho mọi chỗ dùng tên đó trong lần import) hoặc bỏ mọi dòng dùng tên đó; import không tự tạo mục mới trong thư viện.
  - ✅ Coach chọn "Ức gà (cân sống)" cho "Ức gà đã nấu chín" → mọi dòng "Ức gà đã nấu chín" dùng "Ức gà (cân sống)"
  - ✅ Coach bỏ "Nordic Curl" (không có trong thư viện) → phase tạo không có bài đó
  - ❌ Coach muốn tạo bài mới từ tên trong file → không có; phải thêm vào thư viện trước
- `BR-f15-import-giao-an-claude-015` — Video, nhóm cơ, dụng cụ của bài tập và nhóm, đơn vị, macro của thực phẩm trong phase import lấy theo mục thư viện tại lúc tạo, không theo file.
  - ✅ Video trong file khác video của bài trong thư viện → phase dùng video thư viện
  - ✅ File ghi macro "Cơm trắng" khác thư viện → phase dùng macro thư viện

### Giá trị cần coach xác nhận
- `BR-f15-import-giao-an-claude-016` — Sets, reps, RIR, thời gian nghỉ của bài trong file thuộc đúng các mức hệ thống nhận được nhập nguyên.
  - ✅ reps "8–10" → 8-10
  - ✅ nghỉ "120s" → 120 giây
  - ✅ reps "AMRAP" → AMRAP
- `BR-f15-import-giao-an-claude-017` — Sets, reps, RIR, thời gian nghỉ của bài trong file không thuộc các mức hệ thống nhận (kể cả để trống) có giá trị gợi ý hợp lệ gần nhất, và coach phải xác nhận hoặc sửa từng giá trị trước khi tạo.
  - ✅ reps "4–6" → gợi ý 5-6, coach xác nhận → bài dùng 5-6
  - ✅ RIR trống → gợi ý RIR mặc định của bài trong thư viện, coach đổi thành 0-1 → bài dùng 0-1
  - ✅ nghỉ "100s" → gợi ý 90 giây, coach xác nhận
  - ❌ Còn một giá trị chưa xác nhận → không tạo được
- `BR-f15-import-giao-an-claude-018` — Lượng thực phẩm trong file ghi đúng đơn vị của thực phẩm thư viện và đúng quy tắc lượng của đơn vị đó được nhập nguyên.
  - ✅ "150 gram" Cơm trắng (đơn vị gram) → 150
  - ✅ "3 quả" Trứng gà (đơn vị quả) → 3
  - ✅ "1 spoon" thực phẩm đơn vị muỗng → 1
- `BR-f15-import-giao-an-claude-019` — Lượng thực phẩm trong file ghi dạng khoảng, sai quy tắc lượng của đơn vị, hoặc khác đơn vị của thực phẩm thư viện có giá trị gợi ý, và coach phải xác nhận hoặc sửa từng lượng trước khi tạo.
  - ✅ "80-90 gram" → gợi ý 85, coach xác nhận
  - ✅ "1.5 gram" (gram phải là số nguyên) → gợi ý 2, coach sửa thành 1
  - ✅ "2-3 thìa" → gợi ý 2,5 thìa, coach xác nhận
  - ✅ "1 spoon" nhưng thực phẩm thư viện tính theo gram → coach nhập lượng gram
  - ❌ Còn một lượng chưa xác nhận → không tạo được
- `BR-f15-import-giao-an-claude-020` — Mã buổi trong file trùng một trong các kiểu buổi hệ thống có được nhận làm kiểu buổi; tên buổi giữ theo file.
  - ✅ Buổi "Pull" mã "PULL" → kiểu PULL, tên "Pull"
  - ✅ Mã "POS" → kiểu POS
- `BR-f15-import-giao-an-claude-021` — Mã buổi trong file không trùng kiểu buổi nào có kiểu gợi ý (bỏ hậu tố số để ra kiểu gốc; không suy ra được thì không có kiểu), và coach phải xác nhận hoặc sửa kiểu buổi trước khi tạo.
  - ✅ "PULL 2" → gợi ý PULL, coach xác nhận
  - ✅ "UPPER 1" → gợi ý UPPER, coach xác nhận
  - ✅ "LOWER + ARMS" → gợi ý không có kiểu, coach chọn LOWER
  - ❌ Còn một kiểu buổi chưa xác nhận → không tạo được
- `BR-f15-import-giao-an-claude-022` — Chỉ tiêu bước chân, nước, muối của phase trong file đọc được rõ thành một khoảng hoặc một số được nhập (khoảng thành chỉ tiêu trong khoảng, một số thành chỉ tiêu đúng mức); chỉ tiêu ngủ và cân nặng không có trong file được để trống.
  - ✅ bước chân "10,000–12,000" → 10.000–12.000 bước
  - ✅ nước "3 lít" → 3 lít; muối "5 gram" → 5 gram
  - ✅ File không có chỉ tiêu ngủ → chỉ tiêu ngủ để trống
- `BR-f15-import-giao-an-claude-023` — Chỉ tiêu bước chân, nước, muối trong file không đọc được rõ thành một khoảng hoặc một số có giá trị gợi ý (hoặc gợi ý để trống), và coach phải xác nhận hoặc sửa trước khi tạo.
  - ✅ bước chân "12,000–15,000 · tuần 7–8: 13,500–16,500" → gợi ý 12.000–15.000, coach xác nhận
  - ✅ nước "uống đủ" → gợi ý để trống, coach xác nhận
  - ❌ Còn một chỉ tiêu chưa xác nhận → không tạo được
- `BR-f15-import-giao-an-claude-024` — Chỉ số check-in của phase import là bộ mặc định của hệ thống.
  - ✅ Phase import → check-in cân nặng, bước chân, giấc ngủ, mức tuân thủ
- `BR-f15-import-giao-an-claude-025` — Thực phẩm bổ sung trong file được nhập theo tên và liều ghi trong file, nhóm xác định theo tiêu đề nhóm của file: Pre-workout là Trước tập, Post-workout là Sau tập, tiêu đề bắt đầu bằng "Vitamin" là Vitamin, tiêu đề bắt đầu bằng "Vi chất" là Vi chất.
  - ✅ "Creatine – 5 gram" nhóm "Pre-workout" → bổ sung Trước tập "Creatine", liều "5 gram"
  - ✅ "Vitamin D3 & K2 – 1 pill" nhóm "Vitamin hằng ngày" → nhóm Vitamin
  - ✅ "Magnesium – 150mg" nhóm "Vi chất khác" → nhóm Vi chất
- `BR-f15-import-giao-an-claude-026` — Thực phẩm bổ sung có tiêu đề nhóm trong file không xác định được nhóm thì coach phải chọn một trong bốn nhóm trước khi tạo.
  - ✅ Nhóm "Intra-workout" → coach chọn Trước tập
  - ❌ Còn nhóm chưa chọn → không tạo được
- `BR-f15-import-giao-an-claude-027` — Ghi chú của bài trong phase import gộp từ ghế (bench), kiểu cầm (grip) và ghi chú của bài trong file, theo thứ tự đó, tối đa 500 ký tự; ghi chú gộp dài hơn có gợi ý cắt còn 500 ký tự và coach phải xác nhận hoặc sửa.
  - ✅ bench "30°", grip "Neutral", ghi chú "Chậm pha hạ" → "Bench 30° · Grip Neutral · Chậm pha hạ"
  - ✅ Cả ba trống → ghi chú trống
  - ❌ Ghi chú gộp 620 ký tự chưa xác nhận → không tạo được
- `BR-f15-import-giao-an-claude-028` — Bữa ăn của phase import lấy tên, giờ bắt đầu, giờ kết thúc và thứ tự món theo file; giờ để trống trong file thì bữa không có giờ.
  - ✅ "Wake Up Meal", giờ trống → bữa "Wake Up Meal" không có giờ
  - ✅ "Meal 1" 07:00–08:00 → bữa "Meal 1" 07:00–08:00

### Tất cả hoặc không
- `BR-f15-import-giao-an-claude-029` — Import không tạo phase nào khi còn tên chưa khớp chưa xử lý, giá trị chưa xác nhận hoặc nhóm bổ sung chưa chọn ở bất kỳ phase được chọn nào.
  - ✅ Mọi tên đã khớp hoặc đã xử lý, mọi giá trị đã xác nhận → tạo đủ các phase Nháp được chọn trong một lần
  - ❌ "Phase 3: Intensification 1" còn một lượng chưa xác nhận → cả "Phase 2: Accumulation 2" cũng không được tạo
- `BR-f15-import-giao-an-claude-030` — Lúc tạo, import kiểm tra lại thư viện; bài tập hoặc thực phẩm đã chọn mà không còn đang hiện trong thư viện thì không tạo phase nào và báo đủ mọi mục như vậy.
  - ✅ Thư viện không đổi từ lúc xem trước → tạo được
  - ❌ "Rack Pull" bị ẩn sau khi xem trước → không tạo gì, báo "Rack Pull" không còn trong thư viện
  - ❌ Hai thực phẩm bị ẩn sau khi xem trước → báo cả hai, không dừng ở mục đầu
- `BR-f15-import-giao-an-claude-031` — Phase import phải thỏa mọi ràng buộc nội dung của phase soạn tay (độ dài tên phase, tên buổi, ghi chú; số tuần 1–52; số buổi mỗi tuần 1–7; mỗi thứ tối đa một buổi); phase vi phạm thì không tạo phase nào và báo đủ mọi vi phạm.
  - ✅ Phase 4 tuần, 5 buổi/tuần, tên 23 ký tự → tạo được
  - ❌ Tên phase dài 120 ký tự → không tạo gì, báo tên phase quá 100 ký tự
  - ❌ Phase 60 tuần → không tạo gì, báo số tuần ngoài 1–52

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f15-import-giao-an-claude-001` (Security) — Nội dung file chỉ được đọc như dữ liệu: không chạy script, không tải tài nguyên ngoài nào ghi trong file; văn bản lấy từ file hiển thị lại cho coach không được thực thi như mã.
- `NFR-f15-import-giao-an-claude-002` (Security) — Coach chỉ import được cho học viên của mình và chỉ ánh xạ vào thư viện bài tập / thực phẩm của mình.
- `NFR-f15-import-giao-an-claude-003` (Performance) — Đọc và đối chiếu một file 5 MB, 2 phase, ~80 bài, ~50 món trả kết quả xem trước trong p95 < 3 giây; tạo phase p95 < 3 giây.

## 5. Out of Scope
- Import Excel giáo án (F07 vẫn hoãn); định dạng khác ngoài trang HTML giáo án Claude; dán dữ liệu thuần.
- Tự tạo bài tập / thực phẩm vào thư viện; tên gọi khác (alias) cho thư viện; so khớp gần đúng.
- Import cho nhiều học viên trong một lần; tự phát hành hay lên lịch phase; import nhật ký, check-in lịch sử.
- Cảnh báo macro thư viện lệch tổng macro dự kiến ghi trong file; đánh dấu phase "từ import".
- Bố trí màn hình xem trước (nơi coach chọn phase, ngày, ánh xạ, xác nhận giá trị) → tech-design.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Tên bài/thực phẩm không khớp thư viện xử lý thế nào? | Business | ✅ | PO | Coach chọn tay một mục thư viện cho tên đó hoặc bỏ dòng; không tự tạo mục mới (PO chốt 23/12/2026) |
| OQ-02 | Giá trị file app không nhận (reps, RIR, lượng, mã buổi) xử lý thế nào? | Business | ✅ | PO | Hệ thống gợi ý, coach xác nhận từng giá trị (PO chốt 23/12/2026) |
| OQ-03 | File nhiều phase, một ngày bắt đầu chung? | Business | ✅ | PO | Coach chọn phase (mặc định hết), chọn ngày phase đầu, phase sau nối tiếp (PO chốt 23/12/2026) |
| OQ-04 | Thực phẩm bổ sung (chưa có thư viện riêng) nhập thế nào? | Business | ✅ | PO | Nhập theo chữ, nhóm theo tiêu đề, nhóm lạ coach chọn (PO chốt 23/12/2026) |
| OQ-05 | Gộp bench/grip/ghi chú, ghi chú lịch tuần, buổi không trong lịch | Business | ❌ | PO | Chốt theo đề xuất (PO ủy quyền chạy pipeline 23/12/2026): gộp vào ghi chú bài; ghi chú lịch lấy theo file; buổi không trong lịch nhập chưa xếp thứ |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| Thư viện bài tập (F03) và thực phẩm (F04) đã có dữ liệu | feature | available |
| Soạn phase / thực đơn / phát hành (F05, F06) | feature | available |
| Cấu trúc dữ liệu giáo án trong trang HTML Claude (không có schema chính thức — theo file mẫu 23/12/2026) | external | available |
