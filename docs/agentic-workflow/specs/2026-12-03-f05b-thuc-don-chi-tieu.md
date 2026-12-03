---
doc-id: 2026-12-03-f05b-thuc-don-chi-tieu
status: completed
---

# Spec: F05b — Thực đơn và chỉ tiêu

## 1. Problem & Why
Sau khi có phase, lịch tuần và buổi tập (F05a), coach cần soạn phần dinh dưỡng và chỉ tiêu của phase: thực đơn theo bữa với món chọn từ thư viện thực phẩm, tổng kcal/macro tự tính, đổi món giữ macro chính, thực đơn gốc để khôi phục, thực phẩm bổ sung, chỉ tiêu hoạt động (bước, ngủ, nước, muối, cân nặng) và các chỉ số học viên phải check-in. Hiện coach tính macro bằng tay và quy đổi lượng khi đổi món cũng bằng tay nên dễ sai. PRD: `docs/prd/F04-thu-vien-thuc-pham-thuc-don.md` phần B (quy tắc 24, 25, 26, 27, 86) và `docs/prd/F05-soan-giao-an.md` (chỉ tiêu, check-in).

F05b là phần 2/3 của F05; phase vẫn luôn là Nháp và được lưu cả phase một lần như F05a. Spec này cũng hiện thực hai điều thư viện thực phẩm (F04) đã chốt chờ giáo án: thực đơn giữ bản chụp số liệu thực phẩm, và thực phẩm đang có trong thực đơn thì không xoá được, chỉ ẩn. Mọi quyết định của PO (OQ-01 đến OQ-06 ngày 2026-12-01, OQ-07 đến OQ-23 ngày 2026-12-03) nằm ở §6.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn soạn một thực đơn theo bữa cho phase, mỗi bữa có tên và giờ ăn, để học viên biết ăn gì trong ngày. | BR-f05b-thuc-don-chi-tieu-001, BR-f05b-thuc-don-chi-tieu-002, BR-f05b-thuc-don-chi-tieu-003, BR-f05b-thuc-don-chi-tieu-004, BR-f05b-thuc-don-chi-tieu-005, BR-f05b-thuc-don-chi-tieu-006, BR-f05b-thuc-don-chi-tieu-007 |
| US-02 | Là coach, tôi muốn thêm món từ thư viện thực phẩm với lượng cụ thể và thấy kcal/macro của món, bữa, ngày tự tính, để không phải tính tay. | BR-f05b-thuc-don-chi-tieu-008, BR-f05b-thuc-don-chi-tieu-009, BR-f05b-thuc-don-chi-tieu-010, BR-f05b-thuc-don-chi-tieu-011, BR-f05b-thuc-don-chi-tieu-012, BR-f05b-thuc-don-chi-tieu-013, BR-f05b-thuc-don-chi-tieu-014, BR-f05b-thuc-don-chi-tieu-015, BR-f05b-thuc-don-chi-tieu-016, BR-f05b-thuc-don-chi-tieu-017, BR-f05b-thuc-don-chi-tieu-018 |
| US-03 | Là coach, tôi muốn đổi món mà lượng tự tính lại để giữ macro chính, để đổi món nhanh mà không lệch thực đơn. | BR-f05b-thuc-don-chi-tieu-019, BR-f05b-thuc-don-chi-tieu-020, BR-f05b-thuc-don-chi-tieu-021, BR-f05b-thuc-don-chi-tieu-022 |
| US-04 | Là coach, tôi muốn chốt một thực đơn gốc, thấy món nào đã khác gốc và khôi phục được về gốc. | BR-f05b-thuc-don-chi-tieu-023, BR-f05b-thuc-don-chi-tieu-024, BR-f05b-thuc-don-chi-tieu-025, BR-f05b-thuc-don-chi-tieu-026, BR-f05b-thuc-don-chi-tieu-027 |
| US-05 | Là coach, tôi muốn ghi các thực phẩm bổ sung theo nhóm, liều và thời điểm dùng, để học viên biết dùng gì vào ngày tập và mỗi ngày. | BR-f05b-thuc-don-chi-tieu-028, BR-f05b-thuc-don-chi-tieu-029, BR-f05b-thuc-don-chi-tieu-030, BR-f05b-thuc-don-chi-tieu-031, BR-f05b-thuc-don-chi-tieu-032, BR-f05b-thuc-don-chi-tieu-033, BR-f05b-thuc-don-chi-tieu-034 |
| US-06 | Là coach, tôi muốn đặt chỉ tiêu bước, ngủ, nước, muối, cân nặng cho phase, để học viên có mục tiêu rõ. | BR-f05b-thuc-don-chi-tieu-035, BR-f05b-thuc-don-chi-tieu-036, BR-f05b-thuc-don-chi-tieu-037, BR-f05b-thuc-don-chi-tieu-038, BR-f05b-thuc-don-chi-tieu-039, BR-f05b-thuc-don-chi-tieu-040, BR-f05b-thuc-don-chi-tieu-041, BR-f05b-thuc-don-chi-tieu-042 |
| US-07 | Là coach, tôi muốn chọn các chỉ số học viên phải check-in, để chỉ thu những số liệu tôi cần. | BR-f05b-thuc-don-chi-tieu-043, BR-f05b-thuc-don-chi-tieu-044, BR-f05b-thuc-don-chi-tieu-045, BR-f05b-thuc-don-chi-tieu-046 |
| US-08 | Là coach, tôi muốn phần dinh dưỡng và chỉ tiêu được lưu an toàn như phần buổi tập, và thư viện không xoá được thực phẩm đang có trong thực đơn. | BR-f05b-thuc-don-chi-tieu-047, BR-f05b-thuc-don-chi-tieu-048, BR-f05b-thuc-don-chi-tieu-049 |

## 3. Business Rules
Mọi quy tắc dưới đây là Thêm mới (feature mới, living doc riêng). BR-f05b-thuc-don-chi-tieu-010 và BR-f05b-thuc-don-chi-tieu-049 hiện thực trên thực đơn hai quy tắc đã có của F04 (bản chụp số liệu, xoá thực phẩm đang dùng); quy tắc của F04 giữ nguyên.

### Thực đơn và bữa
- `BR-f05b-thuc-don-chi-tieu-001` — Mỗi phase có đúng một thực đơn, dùng chung cho mọi ngày của phase (không tách ngày tập và ngày nghỉ).
  - ✅ Phase 4 tuần có thực đơn 5 bữa → ngày tập và ngày nghỉ của cả 4 tuần đều theo thực đơn 5 bữa đó
  - ❌ Phase có một thực đơn ngày tập và một thực đơn ngày nghỉ khác nhau → không lưu
- `BR-f05b-thuc-don-chi-tieu-002` — Tên bữa là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối.
  - ✅ "Bữa sáng" → lưu được
  - ✅ "Wake Up Meal" → lưu được
  - ❌ Tên bữa trống hoặc chỉ có khoảng trắng → báo thiếu tên bữa
  - ❌ Tên bữa 101 ký tự → không lưu
- `BR-f05b-thuc-don-chi-tieu-003` — Giờ ăn của bữa không bắt buộc; bữa có giờ ăn thì có giờ bắt đầu, giờ kết thúc không bắt buộc; bữa không có giờ bắt đầu thì không có giờ kết thúc.
  - ✅ "Bữa sáng" 07:00–08:00 → lưu được
  - ✅ "Wake Up Meal" không có giờ ăn → lưu được
  - ✅ "Bữa sáng" chỉ có giờ bắt đầu 07:00, không có giờ kết thúc → lưu được
  - ❌ Bữa chỉ có giờ kết thúc 08:00, không có giờ bắt đầu → không lưu
- `BR-f05b-thuc-don-chi-tieu-004` — Bữa có cả giờ bắt đầu và giờ kết thúc thì giờ bắt đầu không được sau giờ kết thúc.
  - ✅ 07:00–08:00 → lưu được
  - ✅ 12:00–12:00 → lưu được
  - ❌ 08:00–07:00 → từ chối, báo giờ bắt đầu sau giờ kết thúc
- `BR-f05b-thuc-don-chi-tieu-005` — Các bữa trong thực đơn có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu.
  - ✅ Đưa "Bữa phụ" lên trước "Bữa trưa" rồi lưu → mở lại thấy "Bữa phụ" đứng trước "Bữa trưa"
- `BR-f05b-thuc-don-chi-tieu-006` — Các món trong một bữa có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu.
  - ✅ Đưa "Whey" lên đầu "Bữa sáng" rồi lưu → mở lại thấy "Whey" là món đầu tiên của bữa
- `BR-f05b-thuc-don-chi-tieu-007` — Phase nháp lưu được khi thực đơn chưa có bữa nào hoặc có bữa chưa có món.
  - ✅ Phase chưa soạn thực đơn → lưu được
  - ✅ "Bữa tối" chưa có món → lưu được

### Món trong bữa
- `BR-f05b-thuc-don-chi-tieu-008` — Thực phẩm được thêm vào bữa, hoặc được chọn để thay cho một món, phải là thực phẩm đang không ẩn trong thư viện thực phẩm của coach.
  - ✅ Thêm "Cơm trắng" đang không ẩn → thêm được
  - ❌ Thêm "Táo" đang ẩn → không thêm được
  - ❌ Đổi "Ức gà" sang "Tôm" đang ẩn → không đổi được
  - ❌ Thêm thực phẩm thuộc thư viện của coach khác → không thêm được
- `BR-f05b-thuc-don-chi-tieu-009` — Một thực phẩm được xuất hiện nhiều lần trong thực đơn, kể cả trong cùng một bữa, mỗi lần với lượng riêng.
  - ✅ "Trứng gà" 2 quả ở "Bữa sáng" và 1 quả ở "Bữa phụ" → lưu cả hai
  - ✅ "Hạnh nhân" 10 gram và 20 gram cùng trong "Bữa sáng" → lưu cả hai
- `BR-f05b-thuc-don-chi-tieu-010` — Món trong thực đơn giữ bản chụp thông tin thực phẩm lúc thêm (tên, nhóm macro chính, đơn vị tính, kcal/Carb/Fat/Protein hoặc không tính macro); sửa, đổi tên hay ẩn thực phẩm trong thư viện không làm đổi thực đơn.
  - ✅ Sửa Protein "Ức gà" trong thư viện từ 22,5 thành 23 → món ức gà đã có trong thực đơn vẫn tính theo 22,5
  - ✅ Đổi tên "Cơm trắng" trong thư viện thành "Cơm gạo tẻ" → thực đơn vẫn có món "Cơm trắng"
  - ✅ Ẩn "Dứa" trong thư viện → món "Dứa" vẫn còn trong thực đơn đã có
  - ❌ Thực đơn tự đổi theo số liệu mới của thư viện → sai
- `BR-f05b-thuc-don-chi-tieu-011` — Lượng của món tính theo gram là số nguyên lớn hơn 0, không có mức tối đa.
  - ✅ 200 gram → lưu được
  - ✅ 1 gram → lưu được
  - ✅ 6000 gram → lưu được
  - ❌ 0 gram → không lưu
  - ❌ 150,5 gram → không lưu
- `BR-f05b-thuc-don-chi-tieu-012` — Lượng của món tính theo quả, scoop, muỗng hoặc thìa là bội số của 0,5 và lớn hơn 0, không có mức tối đa.
  - ✅ 2 quả → lưu được
  - ✅ 1,5 scoop → lưu được
  - ✅ 60,5 muỗng → lưu được
  - ❌ 0 quả → không lưu
  - ❌ 1,3 quả → không lưu
  - ❌ "2-3" thìa → không lưu

### Số liệu và tổng
- `BR-f05b-thuc-don-chi-tieu-013` — Số liệu (kcal, Carb, Fat, Protein) của món tính theo gram bằng số liệu trong 100g nhân lượng chia 100.
  - ✅ Ức gà 200 gram, Protein 23 trong 100g → món có 46g Protein
  - ✅ Cơm trắng 250 gram, 130 kcal trong 100g → món có 325 kcal
- `BR-f05b-thuc-don-chi-tieu-014` — Số liệu (kcal, Carb, Fat, Protein) của món tính theo quả, scoop, muỗng hoặc thìa bằng số liệu của 1 đơn vị nhân lượng.
  - ✅ Trứng gà 2 quả, Protein 6,3 mỗi quả → món có 12,6g Protein
  - ✅ Whey 1,5 scoop, 92 kcal mỗi scoop → món có 138 kcal
- `BR-f05b-thuc-don-chi-tieu-015` — Món là thực phẩm không tính macro góp 0 vào mọi tổng kcal, Carb, Fat, Protein.
  - ✅ "Muối hồng" 2 gram (không tính macro) trong "Bữa trưa" → tổng bữa trưa không đổi khi thêm hoặc bỏ món này
  - ❌ Món không tính macro làm tổng bữa báo thiếu số liệu hoặc không tính được → sai
- `BR-f05b-thuc-don-chi-tieu-016` — Tổng kcal, Carb, Fat, Protein của một bữa là tổng số liệu các món trong bữa, luôn được tính lại và coach không sửa tay được.
  - ✅ "Bữa sáng" có món 300 kcal và món 150 kcal → tổng bữa 450 kcal
  - ✅ Bỏ món 150 kcal → tổng bữa còn 300 kcal
  - ❌ Coach đặt tổng bữa sáng là 500 kcal → không lưu được giá trị sửa tay
- `BR-f05b-thuc-don-chi-tieu-017` — Tổng kcal, Carb, Fat, Protein của ngày là tổng số liệu của mọi món trong mọi bữa của thực đơn.
  - ✅ Ba bữa có tổng 700, 800, 600 kcal → tổng ngày 2100 kcal
  - ✅ Thực đơn chưa có món → tổng ngày 0 kcal, Carb 0, Fat 0, Protein 0
- `BR-f05b-thuc-don-chi-tieu-018` — Tổng bữa và tổng ngày được cộng từ số liệu chưa làm tròn của từng món; số liệu của món, bữa và ngày chỉ làm tròn tới 1 chữ số thập phân khi trình bày, dùng dấu phẩy thập phân.
  - ✅ Ba món, mỗi món 0,04g Fat → tổng bữa 0,12g, trình bày 0,1g
  - ✅ Món có 46g Protein → trình bày 46,0g
  - ❌ Làm tròn từng món thành 0,0g rồi cộng ra tổng 0,0g → sai

### Đổi món
- `BR-f05b-thuc-don-chi-tieu-019` — Macro chính của thực phẩm theo nhóm: Đạm là Protein; Tinh bột, Trái cây và Rau là Carb; Chất béo là Fat; nhóm Khác không có macro chính.
  - ✅ "Chuối (bỏ vỏ)" nhóm Trái cây → macro chính là Carb
  - ✅ "Dầu ô liu" nhóm Chất béo → macro chính là Fat
  - ✅ "Bột quế" nhóm Khác → không có macro chính
- `BR-f05b-thuc-don-chi-tieu-020` — Đổi một món sang thực phẩm cùng nhóm macro chính, khi cả hai cùng tính theo gram, cả hai có macro chính lớn hơn 0 và lượng tính ra (đã làm tròn) ít nhất 1 gram, thì lượng món mới được tự tính để lượng macro chính bằng món cũ.
  - ✅ Ức gà 200 gram (46g Protein) đổi sang cá trắng (Protein 20 trong 100g) → cá trắng 230 gram
  - ✅ Cơm trắng 250 gram đổi sang khoai lang cùng nhóm Tinh bột → lượng khoai lang tự tính theo Carb
  - ❌ Món mới giữ nguyên 200 gram → sai
- `BR-f05b-thuc-don-chi-tieu-021` — Lượng món được tự tính khi đổi món làm tròn tới 1 gram, phần lẻ từ 0,5 trở lên làm tròn lên.
  - ✅ Tính ra 233,5 gram → lượng 234 gram
  - ✅ Tính ra 233,4 gram → lượng 233 gram
  - ❌ Lưu lượng 233,4 gram → sai
- `BR-f05b-thuc-don-chi-tieu-022` — Đổi một món sang thực phẩm khác nhóm macro chính, thuộc nhóm Khác, không tính macro, có macro chính bằng 0, khác đơn vị tính với món cũ, hoặc đổi từ một món như vậy, hoặc khi lượng tính ra làm tròn thành 0 gram, thì lượng không tự tính; coach nhập lượng món mới.
  - ✅ Đổi ức gà sang cơm trắng → coach nhập gram cơm, tổng tính lại sau khi nhập
  - ✅ Đổi muối hồng sang bột quế → coach nhập lượng
  - ✅ Đổi ức gà (gram) sang trứng gà (quả) cùng nhóm Đạm → coach nhập số quả
  - ✅ Đổi 1 gram rau (Carb 0,3 trong 100g) sang rau có Carb 7 trong 100g, lượng tính ra 0 gram sau làm tròn → coach nhập lượng
  - ❌ Đổi ức gà sang cơm trắng mà lượng cơm tự quy đổi theo lượng đạm của ức gà → sai

### Thực đơn gốc
- `BR-f05b-thuc-don-chi-tieu-023` — Coach chốt được thực đơn hiện tại làm thực đơn gốc của phase; chốt lại thì bản gốc mới thay bản gốc cũ.
  - ✅ Chốt gốc khi thực đơn có 5 bữa → thực đơn gốc là đúng 5 bữa đó với các món và lượng lúc chốt
  - ✅ Đổi vài món rồi chốt lại → thực đơn gốc là bản vừa chốt, không còn bản cũ
- `BR-f05b-thuc-don-chi-tieu-024` — Khi phase đã có thực đơn gốc, món đã đổi thực phẩm, đã đổi lượng, hoặc được thêm so với thực đơn gốc được đánh dấu là khác gốc.
  - ✅ Chốt gốc, đổi ức gà sang cá trắng và thêm chuối vào bữa sáng → 2 món được đánh dấu khác gốc
  - ✅ Chốt gốc, đổi lượng cơm từ 250 gram thành 200 gram → món cơm được đánh dấu khác gốc
  - ✅ Đổi cá trắng về lại ức gà 200 gram như gốc → món đó không còn đánh dấu
  - ❌ Món đã đổi trông giống món gốc, không có đánh dấu → sai
- `BR-f05b-thuc-don-chi-tieu-025` — Khi phase đã có thực đơn gốc, bữa có món bị bỏ so với thực đơn gốc được đánh dấu là khác gốc.
  - ✅ Chốt gốc, bỏ "Hạnh nhân" khỏi "Bữa sáng" → "Bữa sáng" được đánh dấu khác gốc
  - ✅ Thêm lại "Hạnh nhân" 20 gram như gốc → "Bữa sáng" không còn đánh dấu
- `BR-f05b-thuc-don-chi-tieu-026` — Khi phase chưa có thực đơn gốc, không món và bữa nào được đánh dấu khác gốc.
  - ✅ Phase chưa chốt gốc, đổi và thêm nhiều món → không có đánh dấu nào
- `BR-f05b-thuc-don-chi-tieu-027` — Về thực đơn gốc đưa thực đơn về đúng bản gốc đã chốt (các bữa, giờ ăn, món, lượng, thứ tự và bản chụp số liệu lúc chốt) và không còn đánh dấu khác gốc.
  - ✅ Chốt gốc, đổi ức gà sang cá trắng, thêm chuối, bỏ hạnh nhân; về thực đơn gốc → thực đơn giống bản đã chốt, không còn đánh dấu
  - ✅ Thêm một bữa mới sau khi chốt gốc; về thực đơn gốc → bữa mới không còn
  - ✅ Thư viện sửa Protein "Ức gà" sau khi chốt gốc; về thực đơn gốc → món ức gà tính theo số liệu lúc chốt
  - ❌ Phase chưa có thực đơn gốc → không về thực đơn gốc được, thực đơn giữ nguyên

### Thực phẩm bổ sung
- `BR-f05b-thuc-don-chi-tieu-028` — Tên thực phẩm bổ sung là chữ tự do, bắt buộc, dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối.
  - ✅ "Creatine" → lưu được
  - ✅ "Vitamin D3 & K2" (không có trong thư viện thực phẩm) → lưu được
  - ❌ Tên trống → báo thiếu tên thực phẩm bổ sung
  - ❌ Tên 101 ký tự → không lưu
- `BR-f05b-thuc-don-chi-tieu-029` — Liều dùng của thực phẩm bổ sung là chữ tự do, không bắt buộc, dài tối đa 100 ký tự.
  - ✅ "5 gram" → lưu được
  - ✅ "1 serving" → lưu được
  - ✅ "Omega 3" để trống liều → lưu được
  - ❌ Liều 101 ký tự → không lưu
- `BR-f05b-thuc-don-chi-tieu-030` — Nhóm của thực phẩm bổ sung là bắt buộc và thuộc một trong Pre-workout, Post-workout, Vitamin, Vi chất.
  - ✅ "Creatine" nhóm Pre-workout → lưu được
  - ✅ "Omega 3" nhóm Vi chất → lưu được
  - ❌ Không có nhóm → báo thiếu nhóm
  - ❌ Nhóm "Protein" → không lưu
- `BR-f05b-thuc-don-chi-tieu-031` — Thời điểm dùng thực phẩm bổ sung là chữ tự do, không bắt buộc, dài tối đa 100 ký tự.
  - ✅ "Trước buổi tập" → lưu được
  - ✅ "Bữa sáng 07:00–08:00" → lưu được
  - ✅ Để trống → lưu được
  - ❌ 101 ký tự → không lưu
- `BR-f05b-thuc-don-chi-tieu-032` — Thực phẩm bổ sung nhóm Pre-workout hoặc Post-workout chỉ áp dụng vào ngày tập.
  - ✅ "Creatine" 5 gram, Pre-workout → chỉ dùng vào ngày có buổi tập
  - ❌ "Glutamine" nhóm Post-workout áp dụng cả ngày nghỉ → sai
- `BR-f05b-thuc-don-chi-tieu-033` — Thực phẩm bổ sung nhóm Vitamin hoặc Vi chất áp dụng mỗi ngày của phase.
  - ✅ "Vitamin C" 1000mg, Vitamin → dùng cả ngày tập và ngày nghỉ
  - ❌ "Zinc" nhóm Vi chất chỉ áp dụng ngày tập → sai
- `BR-f05b-thuc-don-chi-tieu-034` — Các thực phẩm bổ sung của phase có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu.
  - ✅ Đưa "Creatine" lên trước "Hydration Product" trong nhóm Pre-workout rồi lưu → mở lại thấy đúng thứ tự mới

### Chỉ tiêu hoạt động
- `BR-f05b-thuc-don-chi-tieu-035` — Các chỉ tiêu hoạt động của phase (bước mỗi ngày, ngủ, nước, muối, cân nặng) đều không bắt buộc.
  - ✅ Phase chỉ có chỉ tiêu bước 10.000–12.000, các chỉ tiêu khác để trống → lưu được
  - ✅ Phase không có chỉ tiêu nào → lưu được
- `BR-f05b-thuc-don-chi-tieu-036` — Chỉ tiêu bước (bước), ngủ (giờ), nước (lít) và muối (gram) là một số, hoặc một khoảng có cả "từ" và "đến", hoặc một khoảng chỉ có "từ".
  - ✅ Nước 3 lít → lưu được
  - ✅ Bước 10.000–12.000 → lưu được
  - ✅ Ngủ từ 7 giờ → lưu được
  - ❌ Bước chỉ có "đến 12.000" → không lưu
  - ❌ Muối "khoảng 5 gram" → không lưu
- `BR-f05b-thuc-don-chi-tieu-037` — Mọi giá trị của chỉ tiêu bước, ngủ, nước, muối không âm.
  - ✅ Muối 0 gram → lưu được
  - ❌ Nước −1 lít → không lưu
- `BR-f05b-thuc-don-chi-tieu-038` — Chỉ tiêu dạng khoảng có giá trị "từ" không lớn hơn giá trị "đến".
  - ✅ Bước 10.000–12.000 → lưu được
  - ✅ Ngủ 8–8 giờ → lưu được
  - ❌ Bước 12.000–10.000 → từ chối, báo "từ" lớn hơn "đến"
- `BR-f05b-thuc-don-chi-tieu-039` — Giá trị chỉ tiêu bước là số nguyên.
  - ✅ Bước 8.000 → lưu được
  - ❌ Bước 8.000,5 → không lưu
- `BR-f05b-thuc-don-chi-tieu-040` — Giá trị chỉ tiêu ngủ, nước và muối có tối đa 1 chữ số thập phân.
  - ✅ Ngủ từ 7,5 giờ → lưu được
  - ✅ Nước 2,5 lít → lưu được
  - ❌ Muối 2,25 gram → không lưu
- `BR-f05b-thuc-don-chi-tieu-041` — Giá trị chỉ tiêu bước, ngủ, nước, muối không có mức tối đa; chỉ cần không âm (BR-f05b-thuc-don-chi-tieu-037) và "từ" không lớn hơn "đến" (BR-f05b-thuc-don-chi-tieu-038).
  - ✅ Bước 150.000 → lưu được
  - ✅ Nước 21 lít → lưu được
  - ✅ Muối từ 60 gram → lưu được
- `BR-f05b-thuc-don-chi-tieu-042` — Chỉ tiêu cân nặng là chữ mô tả tự do, dài tối đa 200 ký tự.
  - ✅ "Giảm 0,2–0,3 kg/tuần" → lưu được
  - ✅ "Giữ cân" → lưu được
  - ❌ 201 ký tự → không lưu

### Chỉ số check-in
- `BR-f05b-thuc-don-chi-tieu-043` — Các chỉ số học viên phải check-in của phase là một tập con (có thể rỗng) của: Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn, Vòng eo.
  - ✅ Chọn Cân nặng và Vòng eo → học viên phải check-in đúng hai chỉ số này
  - ✅ Không chọn chỉ số nào → lưu được, học viên không phải check-in chỉ số nào
  - ❌ Chọn Nước → không lưu
  - ❌ Chọn Muối → không lưu
- `BR-f05b-thuc-don-chi-tieu-044` — Chỉ số check-in Cân nặng, Bước, Ngủ và Tuân thủ tập và ăn được check-in mỗi ngày.
  - ✅ Chọn Cân nặng → học viên check-in cân nặng mỗi ngày của phase
  - ❌ Cân nặng chỉ check-in mỗi tuần → sai
- `BR-f05b-thuc-don-chi-tieu-045` — Chỉ số check-in Vòng eo được check-in mỗi tuần.
  - ✅ Chọn Vòng eo → học viên check-in vòng eo mỗi tuần của phase
  - ❌ Vòng eo check-in mỗi ngày → sai
- `BR-f05b-thuc-don-chi-tieu-046` — Phase mới tạo có sẵn các chỉ số check-in Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn; Vòng eo chưa được chọn.
  - ✅ Tạo phase mới → chỉ số check-in là Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn
  - ✅ Coach bỏ Ngủ và chọn thêm Vòng eo rồi lưu → chỉ số check-in là Cân nặng, Bước, Tuân thủ tập và ăn, Vòng eo

### Lưu, quyền và thư viện
- `BR-f05b-thuc-don-chi-tieu-047` — Thay đổi thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu hoặc chỉ số check-in dựa trên một phiên bản phase đã cũ (phase vừa được lưu ở nơi khác) bị từ chối.
  - ✅ Mở phase, đổi món, lưu → lưu được
  - ❌ Hai nơi cùng mở một phase; nơi thứ nhất đổi chỉ tiêu bước và lưu xong, nơi thứ hai thêm món rồi lưu → từ chối, báo tải lại; bản của nơi thứ nhất được giữ
- `BR-f05b-thuc-don-chi-tieu-048` — Thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu và chỉ số check-in của phase chỉ thay đổi được khi học viên đang coaching hoặc đang tạm dừng.
  - ✅ Học viên đang tạm dừng → coach thêm món vào thực đơn và lưu được
  - ❌ Học viên đã kết thúc coaching, coach đổi chỉ tiêu ngủ của phase nháp cũ → không lưu
- `BR-f05b-thuc-don-chi-tieu-049` — Thực phẩm đang có trong thực đơn hoặc thực đơn gốc của ít nhất một phase của coach (kể cả phase Nháp) thì không xoá được khỏi thư viện, chỉ ẩn được.
  - ✅ Xoá "Khế" không nằm trong thực đơn nào → xoá được
  - ❌ Xoá "Cơm trắng" đang có trong thực đơn phase nháp của học viên A → từ chối, gợi ý ẩn
  - ❌ Xoá "Hạnh nhân" đã bị bỏ khỏi thực đơn nhưng còn trong thực đơn gốc → từ chối, gợi ý ẩn
  - ✅ Xoá phase nháp duy nhất có "Cơm trắng", rồi xoá "Cơm trắng" → xoá được
  - ✅ Bỏ món "Dứa" khỏi thực đơn duy nhất có nó (và không có trong thực đơn gốc), lưu, rồi xoá "Dứa" → xoá được

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f05b-thuc-don-chi-tieu-001` (Performance) — Mở và lưu một phase gồm phần buổi tập ở mức tối đa của F05a cùng thực đơn 8 bữa, mỗi bữa 15 món, thực đơn gốc cùng cỡ và 20 thực phẩm bổ sung có p95 < 500 ms.
- `NFR-f05b-thuc-don-chi-tieu-002` (Security) — Coach chỉ truy cập và thay đổi được thực đơn, thực phẩm bổ sung, chỉ tiêu và chỉ số check-in của phase thuộc học viên mình, và chỉ đưa vào thực đơn được thực phẩm trong thư viện của mình; học viên không soạn hay sửa được giáo án.
- `NFR-f05b-thuc-don-chi-tieu-003` (Data) — Phase đã tạo trước F05b vẫn mở và lưu được: thực đơn trống, chưa có thực đơn gốc, không có thực phẩm bổ sung, chỉ tiêu trống, chỉ số check-in theo mặc định của phase mới.
- `NFR-f05b-thuc-don-chi-tieu-004` (Data safety) — Coach rời đi khi còn thay đổi chưa lưu ở phần dinh dưỡng hoặc chỉ tiêu thì được hỏi xác nhận trước khi bỏ thay đổi, như phần buổi tập.

## 5. Out of Scope
- Thực đơn riêng cho ngày tập và ngày nghỉ; thực đơn riêng từng tuần.
- Check-in nước và muối; học viên nhập số liệu check-in (F12).
- Thực phẩm bổ sung chọn từ thư viện; tính macro cho thực phẩm bổ sung.
- Học viên xem thực đơn, thực phẩm bổ sung, chỉ tiêu (F11).
- Nhân bản phase kèm thực đơn và thực đơn gốc (F05c).
- Điều kiện phát hành liên quan thực đơn/chỉ tiêu, phiên bản giáo án khi sửa phase đang chạy, audit log sửa chỉ tiêu (F06).
- Import thực đơn/phase từ Excel (F07, PO chốt 2026-12-02 chưa làm).
- Đánh dấu khác gốc theo giờ ăn hoặc tên bữa; giới hạn số bữa, số món, số thực phẩm bổ sung.
- Chặn trùng tên bữa hoặc tên thực phẩm bổ sung.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Thực đơn chung hay tách ngày tập/ngày nghỉ? | Business | ✅ | PO | Một thực đơn chung cho mọi ngày (2026-12-01) |
| OQ-02 | Bước lượng món ngoài gram? | Business | ✅ | PO | Gram số nguyên; quả/scoop/muỗng/thìa theo bước 0,5 (2026-12-01) |
| OQ-03 | Macro chính để quy đổi cho Trái cây, Rau; khi nào không tự quy đổi? | Business | ✅ | PO | Trái cây, Rau dùng Carb; khác nhóm, nhóm Khác, không tính macro, macro chính 0, khác đơn vị thì coach nhập (2026-12-01) |
| OQ-04 | Làm tròn lượng quy đổi? | Business | ✅ | PO | Tới 1 gram, từ 0,5 làm tròn lên (2026-12-01) |
| OQ-05 | Thực phẩm bổ sung: nguồn, trường, nhóm? | Business | ✅ | PO | Chữ tự do; tên bắt buộc; liều, thời điểm không bắt buộc; 4 nhóm; Pre/Post-workout chỉ ngày tập, Vitamin/Vi chất hằng ngày (2026-12-01) |
| OQ-06 | Chỉ tiêu, chỉ số check-in, thực phẩm đang dùng? | Business | ✅ | PO | Bước/ngủ/nước/muối là số hoặc khoảng; cân nặng là chữ ≤ 200; check-in Cân nặng, Bước, Ngủ, Tuân thủ hằng ngày, Vòng eo hằng tuần; nước/muối không check-in; thực phẩm trong thực đơn phase nháp cũng tính đang dùng (2026-12-01) |
| OQ-07 | Độ dài: tên bữa 100; tên, liều, thời điểm của thực phẩm bổ sung 100 (BR-f05b-thuc-don-chi-tieu-002, BR-f05b-thuc-don-chi-tieu-028, BR-f05b-thuc-don-chi-tieu-029, BR-f05b-thuc-don-chi-tieu-031). Đề xuất: theo các giới hạn này (cùng mức tên phase/buổi của F05a và tên thực phẩm của F04). | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-08 | Bữa được có giờ bắt đầu mà không có giờ kết thúc không (BR-f05b-thuc-don-chi-tieu-003)? Lựa chọn: (a) có cả hai hoặc không có; (b) cho một đầu. Đề xuất (a). | Business | ❌ | PO | PO chốt 2026-12-03: bữa có cả hai giờ, không có giờ nào, hoặc chỉ có giờ bắt đầu; chỉ có giờ kết thúc thì không lưu; có cả hai thì giờ bắt đầu không sau giờ kết thúc |
| OQ-09 | Thứ tự bữa, món, thực phẩm bổ sung có giữ theo coach sắp xếp không (BR-f05b-thuc-don-chi-tieu-005, BR-f05b-thuc-don-chi-tieu-006, BR-f05b-thuc-don-chi-tieu-034)? Đề xuất: có, như thứ tự bài trong buổi ở F05a. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-10 | Phase nháp có lưu được với thực đơn trống hoặc bữa chưa có món không (BR-f05b-thuc-don-chi-tieu-007)? Đề xuất: có; điều kiện đủ thực đơn để phát hành chốt ở F06. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-11 | Một thực phẩm có được lặp trong thực đơn, kể cả cùng bữa (BR-f05b-thuc-don-chi-tieu-009)? Đề xuất: có, như bài lặp trong buổi ở F05a. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-12 | Lượng tối đa của món (BR-f05b-thuc-don-chi-tieu-011, BR-f05b-thuc-don-chi-tieu-012)? Đề xuất: gram 1–5000; quả/scoop/muỗng/thìa 0,5–50. | Business | ✅ | PO | PO chốt 2026-12-03: không có mức tối đa; lượng > 0, gram số nguyên, đơn vị khác bước 0,5 |
| OQ-13 | Lượng quy đổi ra 0 gram hoặc quá 5000 gram thì sao (BR-f05b-thuc-don-chi-tieu-020, BR-f05b-thuc-don-chi-tieu-022)? Lựa chọn: (a) không tự tính, coach nhập; (b) kẹp về 1 hoặc 5000. Đề xuất (a). | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất (a); vì lượng không có mức tối đa (OQ-12) nên chỉ còn trường hợp quy đổi ra 0 gram → không tự tính, coach nhập |
| OQ-14 | Đánh dấu khác gốc: chỉ đổi lượng có tính không; món bị bỏ đánh dấu thế nào; bữa thêm sau khi chốt (BR-f05b-thuc-don-chi-tieu-024, BR-f05b-thuc-don-chi-tieu-025, BR-f05b-thuc-don-chi-tieu-027)? Đề xuất: đổi lượng cũng đánh dấu món; món bị bỏ thì đánh dấu bữa chứa nó; món trong bữa mới là món thêm; về gốc bỏ bữa mới. | Business | ✅ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-15 | Thực phẩm chỉ còn trong thực đơn gốc có tính là đang dùng (BR-f05b-thuc-don-chi-tieu-049)? Đề xuất: có, để về thực đơn gốc luôn khôi phục món còn trong thư viện. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-16 | Độ chính xác và mức trần chỉ tiêu (BR-f05b-thuc-don-chi-tieu-039, BR-f05b-thuc-don-chi-tieu-040, BR-f05b-thuc-don-chi-tieu-041)? Đề xuất: bước số nguyên ≤ 100.000; ngủ ≤ 24 giờ, nước ≤ 20 lít, muối ≤ 50 gram, tối đa 1 chữ số thập phân. | Business | ❌ | PO | PO chốt 2026-12-03: không có mức trần; chỉ cần không âm và "từ" ≤ "đến"; bước số nguyên, ngủ/nước/muối tối đa 1 chữ số thập phân |
| OQ-17 | Chỉ số check-in mặc định của phase mới, và có cho bỏ hết không (BR-f05b-thuc-don-chi-tieu-043, BR-f05b-thuc-don-chi-tieu-046)? Đề xuất: mặc định như prototype (Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn; Vòng eo không chọn); cho bỏ hết. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-18 | Nhóm thực phẩm bổ sung có bắt buộc không (BR-f05b-thuc-don-chi-tieu-030)? Đề xuất: bắt buộc, vì nhóm quyết định ngày áp dụng. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-19 | Giới hạn số bữa, số món mỗi bữa, số thực phẩm bổ sung? Đề xuất: không giới hạn ở MVP; NFR-f05b-thuc-don-chi-tieu-001 đo ở 8 bữa × 15 món, 20 thực phẩm bổ sung. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-20 | Phase đã tạo trước F05b nhận chỉ số check-in nào (NFR-f05b-thuc-don-chi-tieu-003)? Đề xuất: mặc định như phase mới. | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất |
| OQ-21 | Prototype `AdSoanGiaoAn` không có: nút chốt thực đơn gốc, thêm/sửa tên/xoá/sắp xếp bữa, sắp xếp món, đánh dấu bữa có món bị bỏ, phần thực phẩm bổ sung, ô chỉ tiêu nước và muối; và chốt gốc có hiệu lực ngay hay khi "Lưu nháp"? Đề xuất: theo phần *suy ra* ở tech-design §3 UI (nút "Chốt làm thực đơn gốc"; ↑ ↓ ✕ như bảng bài; "+ Thêm bữa"; khối thực phẩm bổ sung 4 nhóm theo HvDinhDuong; ô Nước, Muối cùng kiểu); chốt gốc là thay đổi của bản nháp, lưu khi bấm "Lưu nháp". | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất — duyệt các phần UI suy ra; chốt gốc lưu khi bấm "Lưu nháp"; số liệu luôn hiện 1 chữ số thập phân ("46,0"); ô chọn khi đổi món liệt kê cả thực phẩm nhóm khác |
| OQ-22 | Sau khi chốt gốc, coach xoá cả một bữa thì đánh dấu khác gốc ở đâu (BR-f05b-thuc-don-chi-tieu-025 chỉ nói bữa còn lại có món bị bỏ)? Lựa chọn: (a) không đánh dấu riêng, nút "Về thực đơn gốc" vẫn bật và khôi phục bữa đó; (b) thêm dòng báo "Thực đơn có bữa bị bỏ so với gốc". Đề xuất (a). | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất (a) |
| OQ-23 | Coach chốt thực đơn gốc khi thực đơn đang rỗng (chưa có bữa/món) thì sao? Lựa chọn: (a) coi như chưa có thực đơn gốc — không đánh dấu khác gốc; (b) gốc là "rỗng" — mọi món thêm sau đều bị đánh dấu. Đề xuất (a) (plan đang theo (a)). | Business | ❌ | PO | PO chốt 2026-12-03: theo đề xuất (a) |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F05a Phase và buổi tập (phase nháp, lưu cả phase, chống ghi đè, trạng thái học viên) | feature | available |
| F04 Thư viện thực phẩm (thực phẩm, nhóm, đơn vị, số liệu, ẩn; điểm cắm "đang dùng" hiện luôn trả chưa dùng) | feature | available |
| F06 Phát hành — điều kiện phát hành dùng thực đơn/chỉ tiêu; phiên bản và audit log sửa chỉ tiêu | feature | pending |
| F11/F12 — học viên xem thực đơn, chỉ tiêu và check-in theo các chỉ số đã chọn | feature | pending |
