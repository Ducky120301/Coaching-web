# Báo cáo §10–12 (GA, SP, TB, LB) — staging

- Thời điểm chạy: 03/12/2026 (giờ VN) · TS = 12030832 (dùng lại dữ liệu QA của HV/BT)
- Agent: Claude (Chrome tester) · Chrome, cửa sổ 1536×730

| ID | Kết quả | Thực tế | Ghi chú/ảnh |
|---|---|---|---|
| TC-GA-01 | PASS | Đúng như mong đợi: URL /hoc-vien/01a23b0a-…/giao-an, H1 "Giáo án", "Giáo án của QA A 12030832.", "Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.", rail "Giáo án" aria-current | |
| TC-GA-02 | PASS | "Nhập tên phase." | |
| TC-GA-03 | PASS | "Chọn ngày bắt đầu phase." | |
| TC-GA-04 | PASS | Gõ 120 ký tự → value dài 100 (maxlength=100) | |
| TC-GA-05 | PASS | Số tuần 1–52 "tuần", số buổi 1–7 "buổi" (mặc định 4 tuần, 4 buổi; ngày mặc định hôm nay 03/12/2026) | |
| TC-GA-06 | PASS | → /hoc-vien/…/giao-an/01a23b1b-86fc-7277-a3b4-db441bfc55e9, H1 "Soạn QA Phase 1 12030832", badge "Nháp" | Sau khi tạo, màn soạn mở sẵn tab "Lịch và buổi tập" |
| TC-GA-07 | PASS | "QA Phase 1 12030832 · 03/12–27/01 · 8 tuần · Nháp" | |
| TC-GA-08 | PASS | "QA Phase 2 12030832" 03/11–30/11 · 4 tuần tạo được (ngày quá khứ); danh sách 2 phase Nháp | |
| TC-GA-09 | PASS | "Huỷ" → form đóng, không tạo phase | |
| TC-GA-10 | PASS | confirm `Xoá phase nháp "QA Phase 2 12030832"? Không hoàn tác được.` → OK → "Đã xoá phase QA Phase 2 12030832."; dòng biến mất | window.confirm giả (trả OK). Câu thông báo hiện ~1 giây trước khi dòng biến khỏi danh sách |
| TC-GA-11 | PASS | confirm giả trả Cancel → phase còn nguyên | |
| TC-GA-13 | PASS | HV-C: "Học viên đã kết thúc coaching. Chỉ xem được giáo án, không tạo, sửa hay xoá phase.", không có "Tạo phase mới", "Chưa có phase nào." | |
| TC-SP-01 | PASS | Tên "QA Phase 1 12030832", Ngày bắt đầu 03/12/2026, Thời lượng "8 tuần", Mục tiêu trống | |
| TC-SP-02 | PASS | "Đã lưu nháp lúc 15:54." (đúng giờ VN); F5 → mục tiêu "QA giảm 2 kg, giữ sức mạnh" còn | Sau F5 màn soạn mở tab "Lịch và buổi tập" mặc định |
| TC-SP-03 | PASS | Gõ 250 ký tự → value dài 200 | |
| TC-SP-04 | PASS | Banner "Nhập tên phase.", không lưu | |
| TC-SP-05 | PASS | 4 tuần → card "03/12 đến 30/12, 4 tuần, 4 buổi mỗi tuần"; đổi lại 8 tuần → "Lưu nháp" → "Đã lưu nháp lúc 15:55.", card "03/12 đến 27/01, 8 tuần, 4 buổi mỗi tuần" | Quan sát: banner lỗi "Chọn ngày bắt đầu phase." (từ SP-07) vẫn hiện sau khi đã chọn lại ngày, tới lần lưu kế tiếp mới mất |
| TC-SP-06 | PASS | Tab 2: "Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất." + "Tải lại" → Mục tiêu "QA tab1" | Tải lại không hỏi xác nhận |
| TC-SP-07 | PASS | "Chọn ngày bắt đầu phase.", không lưu; khôi phục 03/12/2026 | Chạy trước SP-05 |
| TC-TB-01 | PASS | "Phase chưa có buổi tập." + "+ Thêm buổi"; card "03/12 đến 27/01, 8 tuần, 4 buổi mỗi tuần" | |
| TC-TB-02 | PASS | Dưới ô Tên buổi: "Nhập tên buổi.", không thêm | |
| TC-TB-03 | PASS | Bỏ chọn ngày → "Chưa chọn ngày. Buổi mới sẽ nằm ở mục chưa xếp ngày."; chọn T2 (Nghỉ) → "Ngày đang nghỉ, có thể thêm buổi."; bấm lại T2 → bỏ chọn | Khác plan: màn mở ra đã **chọn sẵn ngày nghỉ đầu tiên** (T2, sau đó T3) chứ không phải "chưa chọn ngày" |
| TC-TB-04 | PASS | Dropdown aria "Bài tập từ thư viện", nhóm Ngực có "QA Bench 12030832", Lưng có "QA Row 12030832"; danh sách "1 QA Bench 12030832 4 × 10–12", "2 QA Row 12030832 3 × 8–10" | |
| TC-TB-05 | PASS | ✕ ở QA Row → bài bị bỏ | |
| TC-TB-06 | PASS | "Đã thêm buổi QA Push A vào thứ Hai." + "Quay lại soạn giáo án"; cột phải T2 = QA Push A | Sau khi thêm, form trống lại và chọn sẵn T3 |
| TC-TB-07 | PASS | T2: "Ngày này đã có QA Push A. Thêm buổi sẽ đưa QA Push A về mục chưa xếp ngày." + tag "Thay QA Push A"; T4 → "Ngày đang nghỉ, có thể thêm buổi." → "Đã thêm buổi QA Pull A vào thứ Tư." | |
| TC-TB-08 | PASS | "Đã thêm buổi QA Legs A, chưa xếp ngày." | |
| TC-TB-09 | PASS | "Huỷ" → confirm `Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?`; Cancel → ở lại (tên còn "QA bỏ dở"); OK → về màn soạn, không có buổi "QA bỏ dở" | window.confirm giả |
| TC-LB-01 | PASS | Thứ 2 = Buổi 1, Thứ 4 = Buổi 2, còn lại OFF; "Chưa xếp ngày cho: Buổi 3 (Chưa chọn)"; 3 chip "Buổi n: Chưa chọn" | Ô ngày chỉ ghi "Buổi n" (không kèm tên buổi) |
| TC-LB-02 | PASS | Thứ 6 chọn Buổi 1 → Thứ 6 = Buổi 1, Thứ 2 tự về OFF | |
| TC-LB-03 | PASS | Thứ 6 chọn Buổi 2 → Thứ 4 về OFF; "Chưa xếp ngày cho: Buổi 1 (Chưa chọn), Buổi 3 (Chưa chọn)". Xếp lại Buổi 1→T2, Buổi 2→T4, Buổi 3→T6 | |
| TC-LB-04 | PASS | "QA nghỉ Thứ 3, Thứ 5" còn sau F5; ô có maxlength=2000 | Kiểm giới hạn bằng thuộc tính maxlength (không dán 2100 ký tự) |
| TC-LB-05 | PASS | 3 buổi đã xếp / 4 buổi mỗi tuần → "Đã lưu nháp lúc 15:59." | |
| TC-LB-06 | PASS | "Chọn kiểu buổi" + đúng 13 kiểu như plan; chọn LEGS → Nhóm cơ "Đùi trước + Đùi sau + Mông + Bắp chân", chip "Buổi 3: LEGS" | Ô ngày Thứ 6 cũng đổi nhãn thành "LEGS" |
| TC-LB-07 | PASS | Tên buổi trống → banner "Nhập tên buổi.", không lưu; khôi phục tên | Banner lỗi cũ còn hiện tới lần lưu kế tiếp (như SP-05) |
| TC-LB-08 | PASS | "Buổi này chưa có bài. Bấm Thêm bài để bắt đầu." → "+ Thêm bài" → chọn QA Row → 3 / 8–10 / 1–2 / 8–9 / 120s | |
| TC-LB-09 | PASS | "Chọn bài tập cho mọi dòng của Buổi 3 trước khi lưu." | |
| TC-LB-10 | PASS | Dòng B = QA Row, Sets 4, Reps 12–15; 2 dòng cùng bài, lưu được ("Đã lưu nháp lúc 16:01.") | |
| TC-LB-11 | PASS | Sets 1–6; Reps 5–6,6–8,8–10,8–12,10–12,12–15,15–20,20–30,AMRAP; RIR 0,1,2,3,4,0–1,1–2,2–3; Nghỉ 45s…240s (7 mức) | RPE: 6,7,8,9,10,7–8,8–9,9–10 |
| TC-LB-12 | PASS | RIR 2 → RPE 8; RPE 9–10 → RIR 0–1 | Chọn qua JS (đặt value + sự kiện change) |
| TC-LB-13 | PASS | Ghi chú dòng A "QA siết core" lưu, còn sau F5; ô ghi chú maxlength=500 | Giới hạn kiểm qua thuộc tính |
| TC-LB-14 | PASS | ↑ ở dòng B → đảo thứ tự, giữ sau F5; "Đưa bài lên" dòng đầu và "Đưa bài xuống" dòng cuối disabled | |
| TC-LB-15 | PASS | ✕ "Xoá bài" → Lưu nháp ("16:02") → còn 1 dòng | |
| TC-LB-21 | PASS | Chip "Buổi 2: …" → card Tên buổi "QA Pull A" | |
| TC-LB-16 | PASS | QA Row ẩn → PH-1, Buổi 1 (QA Push A) "+ Thêm bài" → dropdown dòng mới không có "QA Row 12030832" (có QA Bench). Sau đó "Bỏ ẩn" → `Đã bỏ ẩn bài "QA Row 12030832".` | |
| TC-LB-17 | FAIL | Đổi tên BT-1 thành "QA Bench sửa 12030832" trong thư viện → mở lại PH-1, Buổi 1: ô Bài tập dòng A hiện **"QA Bench sửa 12030832"** (tên mới của thư viện) thay vì tên chụp "QA Bench 12030832" | BR-f05a-phase-buoi-tap-032 / BR-f03-…-021. Nguyên nhân (đọc code `frontend/projects/admin/src/app/plans/phase-editor.component.html` dòng 155–166): option lấy `o.name` từ thư viện khi bài còn hiện; tên chụp `e.name` chỉ dùng ở nhóm "Khác" khi bài không còn trong thư viện. Chưa xác minh bản chụp phía server. Đã đổi tên BT-1 lại "QA Bench 12030832" |
| TC-LB-18 | PASS | QA Row ẩn → Buổi 3 (QA Legs A) dòng A vẫn "QA Row 12030832", nằm trong optgroup "Khác". Đã bỏ ẩn | |
| TC-LB-19 | PASS | Xoá QA Bench → confirm `Xoá bài "QA Bench 12030832" (Barbell) khỏi thư viện? Không hoàn tác được.` → OK → "Bài đang có trong giáo án, chỉ ẩn được."; bài còn | window.confirm giả |
| TC-LB-20 | PASS | Chip "Buổi 3: LEGS" → "Xoá buổi" → confirm `Xoá Buổi 3: LEGS? Các bài trong buổi cũng bị xoá.` → OK → Lưu nháp ("16:05"); còn 2 chip, Thứ 6 = OFF | |
| TC-GA-12 | PASS | HV-B "Tạm dừng" (lý do "QA test phase") → tạo "QA Phase B 12030832" (1 tuần, 1 buổi) được: 03/12 đến 09/12. Sau đó "Tiếp tục coaching" (lý do "QA xong test phase") → "Đang coaching" | Tạo thêm phase nháp trên HV-B |
| TC-GA-14 | BLOCKED | — | Bước "Tiếp tục coaching" cho HV-C (đang Đã kết thúc) bị bộ lọc an toàn của agent chặn; HV-C giữ nguyên "Đã kết thúc". Chạy tay |
| TC-GA-15 | SKIP | — | Chưa có Phát hành trên UI (theo plan) |

## Quan sát phụ (không gắn case)

- Banner lỗi kiểm tra (vd "Chọn ngày bắt đầu phase.", "Nhập tên buổi.") không tự mất khi đã sửa ô; chỉ mất ở lần "Lưu nháp" kế tiếp. Mức độ thấp.
- Màn Thêm buổi luôn chọn sẵn ngày nghỉ đầu tiên (T2, sau khi thêm thì T3…), plan ngầm hiểu mặc định là chưa chọn ngày.
- Ô "Xếp buổi vào ngày" ghi "Buổi n" khi buổi chưa có kiểu, đổi thành tên kiểu (vd "LEGS") khi đã chọn kiểu; không hiện tên buổi.
- Trong lúc chạy có một tab khác (tester khác) mở cùng PH-1; không gặp xung đột lưu.

## Tổng kết

- Tổng 52 case (GA 15, SP 7, TB 9, LB 21 — đã chạy cả P1 và P2): PASS 49 · FAIL 1 · BLOCKED 1 · SKIP 1 · NOT RUN 0
- FAIL: TC-LB-17 — dòng bài trong buổi hiện tên hiện tại trong thư viện, không phải tên chụp lúc thêm.

## Dữ liệu QA đã tạo / để lại

| Loại | Tên | URL / trạng thái |
|---|---|---|
| Phase (PH-1) | QA Phase 1 12030832 (HV-A) — Nháp, 03/12–27/01, 8 tuần, 4 buổi/tuần, mục tiêu "QA tab1", ghi chú lịch "QA nghỉ Thứ 3, Thứ 5" | https://coaching-admin-xu4q.onrender.com/hoc-vien/01a23b0a-c8bf-743b-9b5f-89183193d927/giao-an/01a23b1b-86fc-7277-a3b4-db441bfc55e9 — **để lại cho tester Dinh dưỡng / Check-in**. Buổi 1 "QA Push A" (Thứ 2, Ngực, ghi chú "QA khởi động kỹ") có QA Bench 12030832 4 × 10–12, RIR 1–2, 120s; Buổi 2 "QA Pull A" (Thứ 4, chưa có bài) |
| Phase | QA Phase 2 12030832 (HV-A) | Đã xoá (TC-GA-10) |
| Phase | QA Phase B 12030832 (HV-B) — Nháp, 1 tuần, 1 buổi | /hoc-vien/01a23b09-af99-790b-9918-64de63f137d5/giao-an/01a23b27-8789-7827-a208-dea18a8a8834 — để lại (xoá được bằng "Xoá phase") |
| Học viên | QA B 12030832 | Tạm dừng rồi Tiếp tục → cuối cùng "Đang coaching" |
| Bài tập | QA Bench 12030832 | Đổi tên thành "QA Bench sửa…" rồi đổi lại tên cũ; vẫn hiện |
| Bài tập | QA Row 12030832 | Ẩn rồi bỏ ẩn; vẫn hiện |
