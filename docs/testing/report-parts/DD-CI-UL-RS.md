# Báo cáo phần DD · CI · UL · RS — Web Admin staging

- Thời điểm chạy: 03/12/2026 ~16:07 (giờ VN) · TS = 12030832 (dùng lại dữ liệu QA)
- Agent: Claude (Chrome tester) · Chrome, cửa sổ 1536×816 (desktop) và 390×844
- PH-1: QA Phase 1 12030832 của QA A 12030832

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-DD-01 | PASS | Đúng như mong đợi | "Chốt"/"Về thực đơn gốc" disabled; 4 nhóm "Chưa có." |
| TC-DD-02 | PASS | Đúng như mong đợi | "Đã lưu nháp lúc 16:08." |
| TC-DD-03 | PASS | Đúng như mong đợi | Banner "Nhập tên bữa."; ô tên maxlength=100 |
| TC-DD-04 | PASS | Đúng như mong đợi | |
| TC-DD-05 | PASS | Đúng như mong đợi | |
| TC-DD-06 | PASS | Đúng như mong đợi | |
| TC-DD-07 | PASS | Đúng phần BR: sau khi ẩn `QA Muối 12030832`, dropdown "Chọn món thay …" không còn món này (nhóm Khác chỉ có Bột quế, Muối hồng, Organic Lemon juice, QA Lớn) | Khác luồng plan: "+ Đạm" thêm sẵn món đầu nhóm (Cá hồi nuôi) với lượng 100 g, không phải dòng trống; chọn `QA Ức gà` (cùng đơn vị gram) → lượng tự tính 91 g, không hiện "Nhập lượng cho món mới." (câu này chỉ hiện khi đổi sang món khác đơn vị — đúng BR-022). Lúc bắt đầu `QA Muối` đang hiện → đã bấm "Ẩn" ("Đã ẩn thực phẩm "QA Muối 12030832". Xem lại ở mục Đã ẩn.") |
| TC-DD-08 | PASS | Đúng như mong đợi | `150,5` và `0` → banner "Lượng tính theo gram là số nguyên lớn hơn 0."; trống → "Nhập lượng cho mọi món trong thực đơn trước khi lưu." (Ghi chú nhỏ: khi lượng `150,5` chưa hợp lệ, tổng vẫn tính theo 150,5) |
| TC-DD-09 | PASS | Đúng như mong đợi | Dòng: 0,0 / 3,9 / 33,8 / 180,0; bữa "180,0 kcal" (hiển thị 1 chữ số thập phân); tổng ngày Protein 33,8, Calo 180,0; ô tổng không phải input |
| TC-DD-10 | PASS | Đúng như mong đợi | `1,3` → "Lượng tính theo quả là bội số của 0,5 lớn hơn 0."; `2` → 144,0 kcal (2×72); thêm Trứng lần 2 `0,5` → 36,0 kcal, lưu được. Chọn Trứng (khác đơn vị) → ô lượng trống + "Nhập lượng cho món mới." |
| TC-DD-11 | FAIL | Món không tính macro `QA Muối 12030832` (1 thìa) hiện **ô trống** ở các cột Carb/Fat/Pro/Calo (td rỗng `data-testid="item-carb"`… ), không phải "—"; tổng bữa/ngày không đổi (đúng). Dòng "Thêm món:" không có nút "+ Khác" (chỉ + Đạm / + Tinh bột / + Chất béo / + Trái cây / + Rau) — phải thêm "+ Đạm" rồi đổi món sang QA Muối | Lỗi nhỏ hiển thị (BR-015); cần bỏ ẩn `QA Muối` để chạy (đã "Bỏ ẩn") |
| TC-DD-12 | PASS | Đúng như mong đợi | Ức gà 150 g → `QA Bò 12030832`: lượng tự thành 169 g, Pro 33,8 (QA Bò tạo mới cho case này) |
| TC-DD-13 | PASS | Đúng như mong đợi | Đổi sang QA Trứng → ô lượng trống, focus, "Nhập lượng cho món mới."; đổi lại về QA Ức gà → trống, nhập 150 |
| TC-DD-14 | PASS | Đúng như mong đợi | Sau F5: thứ tự bữa QA Trưa, QA Sáng; trong QA Trưa: Trứng 0,5 rồi Trứng 2 |
| TC-DD-15 | PASS | Chốt + lưu được, không dòng nào tô hồng | Khác plan: ngay sau khi chốt "Về thực đơn gốc" vẫn **vô hiệu**; nút chỉ bật khi thực đơn khác bản gốc (đổi lượng → bật). Spec BR-023/026 không nói trạng thái nút → ghi nhận, cần PO xác nhận |
| TC-DD-16 | PASS | Đúng như mong đợi | Ức gà 200 g và món thêm "Bánh mì nguyên cám" 100 g (nút "+ Tinh bột" thêm sẵn món đầu nhóm) tô hồng (class `differs`, nền rgb(253,227,238)); nhãn "Tinh bột, món thêm"; dropdown món thêm có "✕ Bỏ món thêm này" |
| TC-DD-17 | PASS | Đúng như mong đợi | Xoá Trứng 0,5 (không hỏi xác nhận) → "Có món bị bỏ so với thực đơn gốc" |
| TC-DD-18 | PASS | Đúng như mong đợi | Về đúng bản chốt (QA Trưa: Trứng 0,5 + 2; QA Sáng 07:00–07:30: Ức gà 150); không còn tô hồng/câu "bị bỏ"; lưu 16:14 |
| TC-DD-19 | PASS | Đúng như mong đợi | Trứng 2→3 (tô hồng) → Chốt → hết tô hồng → lưu |
| TC-DD-20 | FAIL | Sau khi sửa ở thư viện `QA Ức gà 12030832` → tên `QA Ức gà sửa 12030832`, kcal 130, mở lại PH-1 tab Dinh dưỡng: dropdown món hiện **"QA Ức gà sửa 12030832"** (tên mới) thay vì tên bản chụp `QA Ức gà 12030832`. Số liệu vẫn đúng bản chụp (150 g → 180,0 kcal theo 120 cũ) | Cùng kiểu lỗi TC-LB-17 (select hiển thị tên sống từ thư viện theo foodId). Ảnh: C:\Users\Admin\AppData\Local\Temp\claude-chrome-screenshots-jNQaea\screenshot-1796289325503-0.jpg (FAIL-TC-DD-20) |
| TC-DD-21 | PASS | Đúng như mong đợi | Hộp confirm "Xoá thực phẩm "QA Ức gà sửa 12030832" khỏi thư viện? Không hoàn tác được." → OK → "Thực phẩm đang có trong thực đơn, chỉ ẩn được." (Ghi chú nhỏ: câu báo này vẫn còn hiển thị sau khi đổi tìm kiếm/bấm chip "Đã ẩn") |
| TC-DD-22 | PASS | Đúng như mong đợi | confirm "Xoá QA Trưa? Các món trong bữa cũng bị xoá." → Cancel → bữa còn |
| TC-DD-23 | PASS | Đúng như mong đợi | "Nhập tên thực phẩm bổ sung." |
| TC-DD-24 | PASS | Đúng như mong đợi | Giữ sau F5; nhãn "Chỉ ngày tập"/"Hằng ngày" đúng; 3 ô maxlength=100 |
| TC-DD-25 | PASS | Đúng như mong đợi | Sau F5: QA Omega 3, QA Vitamin D3 |
| TC-CI-01 | PASS | Đúng như mong đợi | PH-1 chưa sửa tab này: 4 ô tick sẵn, "Vòng eo (mỗi tuần)" chưa tick, 5 ô trống |
| TC-CI-02 | PASS | Đúng như mong đợi | Lưu nháp lúc 16:18 |
| TC-CI-03 | PASS | Đúng như mong đợi | Sau F5 hiện "10.000–12.000" |
| TC-CI-04 | PASS | Đúng như mong đợi | Sau F5: "Từ 7 giờ", "3 lít", "Từ 5 gram" (tự thêm đơn vị khi rời ô) |
| TC-CI-05 | PASS | Đúng như mong đợi | Dưới ô: `Chỉ tiêu bước: nhập giá trị "từ".`; banner "Sửa chỉ tiêu chưa hợp lệ trước khi lưu." |
| TC-CI-06 | PASS | Đúng như mong đợi | "Chỉ tiêu nước không được âm." |
| TC-CI-07 | PASS | Đúng như mong đợi | `Chỉ tiêu ngủ: "từ" đang lớn hơn "đến".` |
| TC-CI-08 | PASS | Đúng như mong đợi | "Chỉ tiêu bước là số nguyên." |
| TC-CI-09 | PASS | Đúng như mong đợi | "Chỉ tiêu muối tối đa 1 chữ số thập phân." |
| TC-CI-10 | PASS | Đúng như mong đợi | "Chỉ tiêu nước không hợp lệ." |
| TC-CI-11 | PASS | Đúng như mong đợi | `50000` → hiển thị "50.000", lưu được |
| TC-CI-12 | PASS | Đúng như mong đợi | Lưu "QA Giảm 0,2–0,3 kg/tuần"; ô có maxlength=200 (không dán thử 250 ký tự thật, kiểm bằng thuộc tính) |
| TC-CI-13 | PASS | Đúng như mong đợi | Bỏ "Bước" + tick "Vòng eo" → giữ sau F5; bỏ tick cả 5 → lưu được |
| TC-CI-14 | PASS | Đúng như mong đợi | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + nút "Tải lại" |
| TC-CI-15 | PASS | Đúng như mong đợi | Ở tab Tổng quan bấm Lưu nháp vẫn bị chặn; quay lại ô Bước còn "đến 12.000" + lỗi |
| TC-CI-16 | BLOCKED | — | QA C 12030832 (Đã kết thúc) không có phase ("Chưa có phase nào.") — không mở lại coaching theo chỉ dẫn |
| TC-UL-01 | PASS | Đúng như mong đợi | Không có confirm, về /dashboard |
| TC-UL-02 | PASS | Đúng như mong đợi | confirm "Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?" → Cancel → ở lại, Mục tiêu còn "QA tab1 QA UL" (confirm được giả lập qua override window.confirm) |
| TC-UL-03 | PASS | Đúng như mong đợi | Crumbs "Giáo án" → OK → rời trang; mở lại PH-1 Mục tiêu vẫn "QA tab1" |
| TC-UL-04 | PASS | Đúng như mong đợi | Sửa lượng Ức gà 160 → rail "Hồ sơ" → hỏi đúng câu; Cancel ở lại, lượng còn 160 |
| TC-UL-05 | PASS | Đúng như mong đợi | Tick "Cân nặng" → rail "Thư viện bài tập" → hỏi đúng câu |
| TC-UL-06 | BLOCKED | — | Cần hộp beforeunload native (F5) — chạy tay |
| TC-UL-07 | PASS | Đúng như mong đợi | Lưu nháp 16:22 → rail Dashboard không hỏi |
| TC-RS-01 | FAIL | Rail nền tối rgb(36,18,29), logo "duobexiuuu" Yellowtail 34px màu rgb(255,92,157), có "Khu vực coach", mục đang chọn nền rgba(255,92,157,.16) + inset 3px #FF5C9D, H1 "Học viên" Barlow Condensed 800 48px — đúng. **Nhưng** nội dung chính không giới hạn ~1160px: ở cửa sổ 1536px, khối `.head`/bảng rộng 1223px (APP-STUDENT-LIST/MAIN max-width: none) | Prototype và CLAUDE.md quy định main `max-width:1160px`; code admin không có giá trị 1160 nào (chỉ client shell có). Lỗi nhỏ, chỉ lộ ở màn ≥ ~1450px |
| TC-RS-02 | PASS | Đúng như mong đợi | Hồ sơ QA A: cột chính + cột phải (Thông tin học viên, Ghi chú nội bộ, Tài khoản…); rail có khối "Đang xem học viên" (Hồ sơ, Giáo án) |
| TC-RS-03 | BLOCKED | — | Coach đang đăng nhập, `/login` có guestGuard chuyển hướng; xem form cần đăng xuất — chạy tay |
| TC-RS-04 | PASS | Đúng như mong đợi | Không cuộn ngang (scrollWidth = clientWidth = 375); H1 38px (desktop 48px); rail chuyển lên trên, đủ 4 mục. Ghi chú: khối rail tối ở 390px chỉ rộng ~260px (max-width rail), không trải hết chiều ngang — xem lại với prototype |
| TC-RS-05 | PASS | Đúng như mong đợi | 1 cột, không tràn ngang; "Hồ sơ đã điền" xuống cuối trang |
| TC-RS-06 | PASS | Đúng như mong đợi | Chip xuống dòng, không tràn trang; bảng bài cuộn trong khung (table 617px trong khung 375px). Ghi chú: panel chi tiết nằm cuối danh sách 101 bài (~6200px phía dưới) nên khó thấy sau khi chọn bài |
| TC-RS-07 | PASS | Đúng như mong đợi | Tab Lịch và Dinh dưỡng: trang không cuộn ngang, bảng thực đơn có thanh cuộn ngang riêng; "Lưu nháp" 114×44 trong khung |
| TC-RS-08 | PASS | Đúng như mong đợi | Tab tới link rail: outline 1.6px #FF5C9D (focus-visible) rõ; link đang chọn có `aria-current="page"` |

Ghi chú cách chạy RS ở 390px: cửa sổ Chrome đang maximize nên `resize_window` không đổi được kích thước (innerWidth vẫn 1536). RS-04…07 kiểm bằng iframe cùng origin rộng 390×844 chèn tạm vào trang (media query theo bề rộng iframe; innerWidth=390). RS-01/02/08 kiểm ở 1536×730. Cửa sổ không bị đổi kích thước nên không cần khôi phục.

## Tổng kết phần DD · CI · UL · RS

- Tổng 56 case: **PASS 50 · FAIL 3 · BLOCKED 3 · SKIP 0 · NOT RUN 0**
  - DD (25): PASS 23 · FAIL 2 (TC-DD-11, TC-DD-20)
  - CI (16): PASS 15 · BLOCKED 1 (TC-CI-16)
  - UL (7): PASS 6 · BLOCKED 1 (TC-UL-06)
  - RS (8): PASS 6 · FAIL 1 (TC-RS-01) · BLOCKED 1 (TC-RS-03)

### Lỗi chính (FAIL)
1. TC-DD-20 — Sau khi đổi tên thực phẩm trong thư viện, dropdown món trong thực đơn phase hiện tên mới ("QA Ức gà sửa 12030832") thay vì tên bản chụp; số liệu vẫn theo bản chụp. Bản chụp tên có lưu (aria-label ô lượng vẫn là "Lượng QA Ức gà 12030832") → lỗi hiển thị ở select (chọn option theo foodId từ thư viện sống). Cùng gốc với TC-LB-17. BR-f05b-thuc-don-chi-tieu-010, BR-f04-thu-vien-thuc-pham-013.
2. TC-DD-11 — Món không tính macro hiện ô trống thay vì "—" ở Carb/Fat/Pro/Calo; không có nút "+ Khác" ở dòng "Thêm món:". BR-f05b-thuc-don-chi-tieu-015.
3. TC-RS-01 — Nội dung chính admin không giới hạn max-width 1160px (rộng 1223px ở cửa sổ 1536px).

### Quan sát khác (không tính FAIL)
- "+ Đạm/+ Tinh bột…" thêm sẵn món đầu nhóm với lượng 100 g (plan giả định dòng trống).
- "Về thực đơn gốc" chỉ bật khi thực đơn khác bản gốc (plan mong bật ngay sau khi chốt).
- Thư viện thực phẩm: câu "Thực phẩm đang có trong thực đơn, chỉ ẩn được." vẫn hiển thị sau khi đổi tìm kiếm/chip.
- Khi lượng gram chưa hợp lệ (150,5) tổng vẫn tính theo số đó.
- Lưu ý chạy song song: agent khác cùng soạn PH-1 ở tab khác → TC-CI-14 vẫn ra đúng câu xung đột; không gặp xung đột ngoài ý muốn ở các case khác.

### Dữ liệu QA tạo/sửa trong phần này
- Thực phẩm mới: `QA Bò 12030832` (Đạm, gram, 150 kcal / C 0 / F 5 / P 20).
- `QA Ức gà 12030832` đã đổi thành **`QA Ức gà sửa 12030832`**, kcal 130 (TC-DD-20).
- `QA Muối 12030832`: đã Ẩn (DD-07) rồi Bỏ ẩn (DD-11) → hiện đang **hiện**.
- PH-1 "QA Phase 1 12030832" (QA A): thực đơn 2 bữa QA Trưa (Trứng 0,5; Trứng 3; QA Muối 1 thìa — món thêm) và QA Sáng 07:00–07:30 (Ức gà 160 g, khác gốc); đã chốt thực đơn gốc; bổ sung Pre-workout "QA Caffeine", Vitamin "QA Omega 3", "QA Vitamin D3"; chỉ tiêu: bước 50.000, ngủ "Từ 7 giờ", cân nặng "QA Giảm 0,2–0,3 kg/tuần", nước 3 lít (có thể 2,5 lít), muối "Từ 5 gram"; check-in chỉ tick "Cân nặng".
- Không tạo học viên/phase mới. Thực phẩm QA trong thực đơn PH-1 chỉ xoá được sau khi xoá phase (TC-CL-01 → TC-CL-03).
