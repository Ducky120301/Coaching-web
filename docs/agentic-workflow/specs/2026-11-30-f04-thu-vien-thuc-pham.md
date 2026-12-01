---
doc-id: 2026-11-30-f04-thu-vien-thuc-pham
status: completed
---

# Spec: F04 — Thư viện thực phẩm

## 1. Problem & Why
Hiện coach tính kcal và macro của thực đơn bằng tay nên dễ sai. Thư viện thực phẩm cho coach lưu mỗi thực phẩm một lần: tên, nhóm macro chính, đơn vị tính, kcal, Carb, Fat, Protein. Khi soạn thực đơn ở F05, coach chỉ chọn thực phẩm và nhập lượng. PRD: `docs/prd/F04-thu-vien-thuc-pham-thuc-don.md`.

Spec này chỉ gồm phần thư viện (P1). Thực đơn theo bữa, đổi món giữ macro, về thực đơn gốc và thực phẩm bổ sung nằm trong phase nên làm cùng F05. Thực đơn chưa có ở P1, nên quy tắc "chỉ xoá thực phẩm chưa dùng" và "thực đơn giữ bản chụp số liệu" được chốt bây giờ, nhưng chỉ kiểm đầy đủ được khi F05 xong.

## 2. User Stories
| ID | User Story | Related BRs |
|----|------------|-------------|
| US-01 | Là coach, tôi muốn thêm và sửa thực phẩm với nhóm macro, đơn vị tính và số liệu dinh dưỡng một lần, để sau này soạn thực đơn chỉ cần chọn món và nhập lượng. | BR-f04-thu-vien-thuc-pham-001, BR-f04-thu-vien-thuc-pham-002, BR-f04-thu-vien-thuc-pham-003, BR-f04-thu-vien-thuc-pham-004, BR-f04-thu-vien-thuc-pham-005, BR-f04-thu-vien-thuc-pham-006, BR-f04-thu-vien-thuc-pham-007, BR-f04-thu-vien-thuc-pham-012, BR-f04-thu-vien-thuc-pham-013 |
| US-02 | Là coach, tôi muốn tìm và lọc thực phẩm theo tên và nhóm, để chọn đúng món nhanh. | BR-f04-thu-vien-thuc-pham-008, BR-f04-thu-vien-thuc-pham-010, BR-f04-thu-vien-thuc-pham-011 |
| US-03 | Là coach, tôi muốn ẩn, bỏ ẩn và xoá thực phẩm, để thư viện gọn mà không làm hỏng thực đơn đã có. | BR-f04-thu-vien-thuc-pham-008, BR-f04-thu-vien-thuc-pham-009 |
| US-04 | Là coach, tôi muốn thư viện có sẵn các thực phẩm tôi vẫn dùng, để không phải nhập lại. | NFR-f04-thu-vien-thuc-pham-003 |

## 3. Business Rules

### Thực phẩm
- `BR-f04-thu-vien-thuc-pham-001` — Tên thực phẩm là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối.
  - ✅ "Cơm trắng" → lưu được
  - ✅ Tên đúng 100 ký tự → lưu được
  - ❌ Tên trống hoặc chỉ có khoảng trắng → báo thiếu tên
  - ❌ Tên 101 ký tự → không lưu
- `BR-f04-thu-vien-thuc-pham-002` — Mỗi thực phẩm trong thư viện của coach là duy nhất theo tên, kể cả thực phẩm đang ẩn và bất kể đơn vị tính; hai tên chỉ khác chữ hoa/thường, dấu tiếng Việt, khoảng trắng thừa hoặc kiểu dấu gạch (-, –, —) được coi là trùng.
  - ✅ "Cơm trắng" và "Cơm gạo lứt (cân chín)" → tạo được cả hai
  - ✅ "Khoai lang luộc (cân chín)" và "Khoai lang (cân sống)" → tạo được cả hai
  - ✅ Sửa số liệu "Ức gà (cân sống)" và giữ nguyên tên → lưu được
  - ✅ Coach B thêm "Ức gà" khi coach A đã có "Ức gà" → được
  - ❌ Thêm "uc ga (CÂN  SỐNG)" khi đã có "Ức gà (cân sống)" → báo trùng, không tạo
  - ❌ Thêm "tom" khi đã có "Tôm" đang ẩn → báo trùng, gợi ý bỏ ẩn thực phẩm đó
  - ❌ Thêm "Whey" tính theo gram khi đã có "Whey" tính theo scoop → báo trùng
  - ❌ Đổi tên "Cá tuyết" thành "cá rô phi" khi đã có "Cá rô phi" → báo trùng, giữ tên cũ
- `BR-f04-thu-vien-thuc-pham-003` — Mỗi thực phẩm thuộc đúng một nhóm macro chính trong 6 nhóm cố định: Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác.
  - ✅ "Ức gà" nhóm Đạm → lưu được
  - ✅ "Chuối (bỏ vỏ)" nhóm Trái cây → lưu được
  - ❌ Không có nhóm → báo thiếu nhóm
  - ❌ Nhóm "Đồ uống" (ngoài 6 nhóm) → không lưu
- `BR-f04-thu-vien-thuc-pham-004` — Mỗi thực phẩm có đúng một đơn vị tính trong 5 đơn vị cố định: gram, quả, scoop, muỗng, thìa.
  - ✅ "Trứng gà" tính theo quả → lưu được
  - ✅ "Whey" tính theo scoop → lưu được
  - ❌ Không có đơn vị → báo thiếu đơn vị
  - ❌ Đơn vị "trái" (ngoài 5 đơn vị) → không lưu
- `BR-f04-thu-vien-thuc-pham-005` — Số liệu dinh dưỡng của thực phẩm tính gram là lượng trong 100g; của thực phẩm tính theo đơn vị khác là lượng trong 1 đơn vị.
  - ✅ "Ức gà bỏ da – USDA (cân sống)", gram: 120 kcal, Carb 0, Fat 2,6, Protein 22,5 → là số liệu của 100g
  - ✅ "Trứng gà (quả lớn ~50g)", quả: 72 kcal, Carb 0,4, Fat 4,8, Protein 6,3 → là số liệu của 1 quả
  - ✅ "Whey", scoop: 92 kcal, Protein 23 → là số liệu của 1 scoop
- `BR-f04-thu-vien-thuc-pham-006` — Mỗi số liệu dinh dưỡng có giá trị (kcal, Carb, Fat, Protein) là số không âm, tối đa 2 chữ số thập phân; không giới hạn giá trị tối đa.
  - ✅ Carb 0 → lưu được
  - ✅ Protein 21,13 → lưu đúng 21,13
  - ✅ kcal 654 → lưu được
  - ❌ Fat -1 → không lưu
  - ❌ Protein 23,456 → không lưu
  - ❌ Protein "abc" → không lưu
- `BR-f04-thu-vien-thuc-pham-007` — Thực phẩm có đủ cả bốn số liệu kcal, Carb, Fat, Protein, hoặc không có số liệu nào (thực phẩm không tính macro).
  - ✅ "Muối hồng", nhóm Khác, không có cả bốn số liệu → lưu được, là thực phẩm không tính macro
  - ✅ "Rau xanh tùy chọn" với đủ bốn số liệu → lưu được
  - ✅ Một thực phẩm có cả bốn số liệu bằng 0 → lưu được, là thực phẩm có số liệu (khác với không tính macro)
  - ❌ Có kcal 120 nhưng thiếu Protein → không lưu
- `BR-f04-thu-vien-thuc-pham-012` — kcal của thực phẩm là đúng số coach nhập; hệ thống không tự tính lại và không đòi kcal khớp với 4 × Carb + 9 × Fat + 4 × Protein.
  - ✅ "Dầu dừa", Fat 13,5, kcal 121 (công thức ra 121,5) → lưu đúng 121
  - ✅ "Ức gà bỏ da – USDA (cân sống)", Protein 22,5, Fat 2,6, kcal 120 (công thức ra 113,4) → lưu đúng 120
- `BR-f04-thu-vien-thuc-pham-013` — Sửa thực phẩm trong thư viện không làm đổi số liệu của thực đơn đã tạo; thực đơn giữ bản chụp số liệu tại lúc thêm món.
  - ✅ Sửa Protein "Ức gà" từ 22,5 thành 23 → thực đơn đã có món ức gà vẫn tính theo 22,5
  - ❌ Thực đơn cũ tự đổi theo số liệu mới → sai

### Ẩn, xoá
- `BR-f04-thu-vien-thuc-pham-008` — Coach ẩn và bỏ ẩn được thực phẩm; thực phẩm đang ẩn không có trong danh sách và kết quả tìm mặc định, nhưng xem được khi coach chọn xem thực phẩm đã ẩn.
  - ✅ Ẩn "Táo" → danh sách mặc định không còn "Táo"
  - ✅ Chọn xem thực phẩm đã ẩn → thấy "Táo"
  - ✅ Bỏ ẩn "Táo" → "Táo" có lại trong danh sách mặc định
- `BR-f04-thu-vien-thuc-pham-009` — Coach chỉ xoá được thực phẩm chưa có trong thực đơn nào; thực phẩm đang có trong thực đơn chỉ ẩn được.
  - ✅ Xoá "Khế" chưa dùng → "Khế" không còn trong thư viện và thêm lại được tên "Khế"
  - ❌ Xoá thực phẩm đang có trong một thực đơn → không xoá, gợi ý ẩn

### Tìm, lọc
- `BR-f04-thu-vien-thuc-pham-010` — Tìm thực phẩm theo một phần tên, không phân biệt chữ hoa/thường và dấu tiếng Việt.
  - ✅ Tìm "uc ga" → có "Ức gà (cân sống)" và "Ức gà bỏ da – USDA (cân sống)"
  - ✅ Tìm "chuoi" → có "Chuối (bỏ vỏ)"
  - ❌ Từ khoá không khớp thực phẩm nào → kết quả rỗng
- `BR-f04-thu-vien-thuc-pham-011` — Lọc theo nhóm macro và từ khoá cho kết quả thoả đồng thời mọi điều kiện đã chọn.
  - ✅ Nhóm Đạm + từ khoá "ca" → chỉ các thực phẩm nhóm Đạm có "ca" trong tên (Cá hồi nuôi, Cá rô phi, Cá tuyết, Cá ngừ hộp…), không có thực phẩm nhóm khác
  - ✅ Chỉ chọn nhóm Rau → chỉ các thực phẩm nhóm Rau

### Sửa đồng thời
- `BR-f04-thu-vien-thuc-pham-014` — Bản lưu dựa trên một phiên bản thực phẩm đã cũ (thực phẩm vừa được sửa ở nơi khác) bị từ chối.
  - ✅ Mở thực phẩm, sửa, lưu → lưu được
  - ❌ Hai nơi cùng mở một thực phẩm; nơi thứ nhất lưu xong, nơi thứ hai lưu → từ chối, báo tải lại; bản của nơi thứ nhất được giữ

## 4. Design Requirements / NFR + Compliance/Security
- `NFR-f04-thu-vien-thuc-pham-001` (Performance) — Tìm và lọc thực phẩm có p95 < 500 ms với 500 thực phẩm trong thư viện.
- `NFR-f04-thu-vien-thuc-pham-002` (Security) — Thư viện thực phẩm thuộc coach: mỗi coach chỉ truy cập được thực phẩm của mình; học viên không truy cập được thư viện.
- `NFR-f04-thu-vien-thuc-pham-003` (Data) — 95 thực phẩm trong prototype là thư viện thật của coach, giữ nguyên tên, nhóm và số liệu; đơn vị "spoon" đổi thành "muỗng"; 3 thực phẩm không có số liệu (nước cốt chanh, bột quế, muối hồng) là thực phẩm không tính macro. Thư viện của coach được nạp sẵn 95 thực phẩm này ở mọi môi trường, một lần duy nhất khi thư viện còn trống; không nạp lại (kể cả khi coach đã xoá hết), không ghi đè thực phẩm coach đã sửa.

## 5. Out of Scope
- Thực đơn theo bữa, tổng kcal/macro theo bữa và theo ngày, đổi món giữ macro chính, làm tròn lượng tới 1g, về thực đơn gốc, thực phẩm bổ sung (quy tắc 24, 25, 26, 27, 86 của PRD F04) — làm cùng F05. Macro chính dùng để quy đổi khi đổi món trong nhóm Trái cây và Rau chốt ở F05 (prototype dùng Carb).
- Import thực phẩm từ Excel (F07).
- Coach thêm nhóm macro hoặc đơn vị tính mới.
- Chặn trần số liệu theo vật lý (vd macro > 100g trên 100g).
- Tự kiểm hoặc cảnh báo kcal lệch công thức.
- Audit log thêm/sửa/ẩn/xoá thực phẩm.

## 6. Open Questions
| # | Question | Type | Blocking? | Owner | Resolution |
|---|----------|------|-----------|-------|------------|
| OQ-01 | Phạm vi F04: thư viện và thực đơn cùng lúc? | Business | ✅ | PO | Chỉ thư viện; thực đơn theo bữa và bổ sung làm cùng F05 (2026-11-29) |
| OQ-02 | Có nạp sẵn thực phẩm không (PRD ghi không seed)? | Business | ✅ | PO | Có: nạp nguyên 95 thực phẩm prototype, mọi môi trường, một lần khi trống (2026-11-29) |
| OQ-03 | 4 nhóm theo PRD hay 6 nhóm theo prototype? | Business | ✅ | PO | 6 nhóm như prototype; quy tắc 23 của PRD F04 cần cập nhật (2026-11-30) |
| OQ-04 | Chỉ tính trên 100g hay cho đơn vị khác? | Business | ✅ | PO | Cho gram, quả, scoop, muỗng, thìa; danh sách cố định (2026-11-30) |
| OQ-05 | Thực phẩm không có số liệu? | Business | ✅ | PO | Cho không có cả bốn số liệu; thiếu một phần thì từ chối (2026-11-30) |
| OQ-06 | kcal nhập tay hay tự tính? | Business | ✅ | PO | Lưu đúng số coach nhập, không cảnh báo (2026-11-30) |
| OQ-07 | Giới hạn số liệu? | Business | ✅ | PO | Chỉ ≥ 0 (2026-11-30); tối đa 2 chữ số thập phân do dev đề xuất theo dữ liệu mẫu (21,13), PO xác nhận (2026-11-30) |
| OQ-08 | Chặn trùng theo gì? | Business | ✅ | PO | Chỉ theo tên, kể cả khác đơn vị (2026-11-30) |
| OQ-09 | Có làm sạch dữ liệu 95 thực phẩm trước khi nạp không? | Business | ✅ | PO | Nạp nguyên như prototype (2026-11-30) |

## 7. Dependencies
| Dependency | Type | Status |
|------------|------|--------|
| F05 Soạn giáo án — cung cấp thông tin "thực phẩm đang được dùng" và bản chụp số liệu khi thêm vào thực đơn | feature | pending (P2) |
| PRD F04 — cập nhật quy tắc 23 (6 nhóm, đơn vị tính) và mục seed theo OQ-02, OQ-03, OQ-04 | document | done (2026-11-30) |
