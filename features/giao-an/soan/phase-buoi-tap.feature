@api
Feature: Soạn phase và buổi tập cho học viên
  # spec: docs/agentic-workflow/specs/2026-12-01-f05a-phase-buoi-tap.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn soạn phase nháp cho từng học viên với lịch tuần mẫu, buổi tập và bài tập lấy từ thư viện
  Để chuẩn bị giáo án nhanh mà không ảnh hưởng tới thư viện hay học viên khác

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  @BR-f05a-phase-buoi-tap-001
  Rule: Mỗi học viên có đúng một chương trình; mọi phase của học viên thuộc chương trình đó

    Scenario: Phase mới của học viên nằm chung chương trình với phase đã có
      Given học viên "Phạm Hoàng Quân" đã có phase nháp "PPL + Upper"
      When coach tạo phase "Thử Full body" cho học viên đó
      Then học viên "Phạm Hoàng Quân" có một chương trình gồm hai phase "PPL + Upper" và "Thử Full body"

  @BR-f05a-phase-buoi-tap-002
  Rule: Phase mới tạo luôn ở trạng thái Nháp, và một chương trình có thể có nhiều phase Nháp cùng lúc

    Scenario: Phase mới tạo là Nháp
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" cho học viên đó
      Then phase "PPL + Upper" ở trạng thái Nháp

    Scenario: Học viên có nhiều phase nháp cùng lúc
      Given học viên "Phạm Hoàng Quân" đang có phase nháp "PPL + Upper"
      When coach tạo thêm phase "Thử Full body" cho học viên đó
      Then học viên "Phạm Hoàng Quân" có hai phase nháp

  @BR-f05a-phase-buoi-tap-003
  Rule: Tên phase là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối

    Scenario: Phase có tên hợp lệ được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" cho học viên đó
      Then học viên "Phạm Hoàng Quân" có phase "PPL + Upper"

    Scenario: Phase không có tên thì không được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase với tên trống cho học viên đó
      Then phase không được lưu vì thiếu tên phase

    Scenario: Tên phase dài hơn 100 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase có tên dài 101 ký tự cho học viên đó
      Then phase không được lưu vì tên phase quá 100 ký tự

  @BR-f05a-phase-buoi-tap-004
  Rule: Ngày bắt đầu phase là bắt buộc, kể cả ngày trong quá khứ

    Scenario: Phase nháp có ngày bắt đầu trong quá khứ vẫn được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" cho học viên đó bắt đầu từ hôm qua
      Then phase "PPL + Upper" được lưu với ngày bắt đầu là hôm qua

    Scenario: Phase không có ngày bắt đầu thì không được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" cho học viên đó mà không có ngày bắt đầu
      Then phase không được lưu vì thiếu ngày bắt đầu

  @BR-f05a-phase-buoi-tap-005
  Rule: Số tuần của phase là số nguyên từ 1 đến 52

    Scenario Outline: Số tuần trong khoảng cho phép được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" dài <so_tuan> tuần cho học viên đó
      Then phase "PPL + Upper" có <so_tuan> tuần

      Examples:
        | so_tuan |
        | 1       |
        | 52      |

    Scenario Outline: Số tuần ngoài khoảng cho phép thì không được lưu
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" dài <so_tuan> tuần cho học viên đó
      Then phase không được lưu vì số tuần phải từ 1 đến 52

      Examples:
        | so_tuan |
        | 0       |
        | 53      |

  @BR-f05a-phase-buoi-tap-006
  Rule: Tuần thứ n của phase là khối 7 ngày bắt đầu từ ngày (ngày bắt đầu phase + 7×(n−1)), tính theo giờ Việt Nam

    Scenario: Tuần của phase tính từ ngày bắt đầu, không theo thứ Hai
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" bắt đầu thứ Ba 10/11/2026, dài 4 tuần
      When coach xem các tuần của phase "PPL + Upper"
      Then tuần 1 là 10/11–16/11 và tuần 2 là 17/11–23/11

  @BR-f05a-phase-buoi-tap-007
  Rule: Ngày kết thúc của phase là ngày bắt đầu + 7×số tuần − 1

    Scenario Outline: Ngày kết thúc phase tính từ ngày bắt đầu và số tuần
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" bắt đầu <ngay_bat_dau>, dài <so_tuan> tuần cho học viên đó
      Then phase "PPL + Upper" kết thúc ngày <ngay_ket_thuc>

      Examples:
        | ngay_bat_dau | so_tuan | ngay_ket_thuc |
        | 10/11/2026   | 4       | 07/12/2026    |
        | 29/12/2026   | 2       | 11/01/2027    |

  @BR-f05a-phase-buoi-tap-008
  Rule: Khoảng ngày của một phase không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong cùng chương trình

    # Cần F06 (phát hành) để có phase Đã lên lịch / Đang chạy
    @manual
    Scenario: Phase nháp bắt đầu sau phase đã lên lịch được lưu
      Given học viên "Phạm Hoàng Quân" có phase đã lên lịch kết thúc 07/12/2026
      When coach tạo phase nháp "Phase 3" bắt đầu 08/12/2026 cho học viên đó
      Then học viên "Phạm Hoàng Quân" có phase nháp "Phase 3"

    @manual
    Scenario: Phase nháp chồng ngày với phase đã lên lịch thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase đã lên lịch kết thúc 07/12/2026
      When coach tạo phase nháp "Phase 3" bắt đầu 05/12/2026 cho học viên đó
      Then phase không được lưu vì trùng ngày với phase đã lên lịch

  @BR-f05a-phase-buoi-tap-009
  Rule: Khoảng ngày của các phase Nháp được phép chồng lên nhau

    Scenario: Hai phase nháp cùng ngày bắt đầu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" bắt đầu 08/12/2026
      When coach tạo phase nháp "Thử Full body" bắt đầu 08/12/2026 cho học viên đó
      Then học viên "Phạm Hoàng Quân" có hai phase nháp

  @BR-f05a-phase-buoi-tap-010
  Rule: Mục tiêu phase không bắt buộc và dài tối đa 200 ký tự

    Scenario: Mục tiêu phase được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt mục tiêu "Recomp · giảm mỡ, tăng cơ" cho phase đó
      Then phase "PPL + Upper" có mục tiêu "Recomp · giảm mỡ, tăng cơ"

    Scenario: Mục tiêu dài hơn 200 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt mục tiêu dài 201 ký tự cho phase đó
      Then phase không được lưu vì mục tiêu quá 200 ký tự

  @BR-f05a-phase-buoi-tap-011
  Rule: Ghi chú lịch tuần không bắt buộc và dài tối đa 2000 ký tự

    Scenario: Ghi chú lịch tuần được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach ghi chú lịch tuần "Nghỉ Thứ 4 và Chủ nhật. Lệch lịch thì giữ đúng thứ tự Push → Pull → Legs → Upper." cho phase đó
      Then phase "PPL + Upper" có ghi chú lịch tuần đó

    Scenario: Ghi chú lịch tuần dài hơn 2000 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach ghi chú lịch tuần dài 2001 ký tự cho phase đó
      Then phase không được lưu vì ghi chú lịch tuần quá 2000 ký tự

  @BR-f05a-phase-buoi-tap-031
  Rule: Coach chỉ tạo và sửa phase cho học viên đang coaching hoặc đang tạm dừng

    Scenario: Học viên đang tạm dừng vẫn được chuẩn bị phase
      Given học viên "Phạm Hoàng Quân" đang tạm dừng coaching
      When coach tạo phase "PPL + Upper" cho học viên đó
      Then học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"

    Scenario: Học viên đã kết thúc coaching thì không tạo được phase
      Given học viên "Phạm Hoàng Quân" đã kết thúc coaching
      When coach tạo phase "PPL + Upper" cho học viên đó
      Then phase không được tạo vì học viên đã kết thúc coaching

    Scenario: Phase nháp cũ của học viên đã kết thúc coaching không sửa được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      And học viên đó đã kết thúc coaching
      When coach đổi tên phase "PPL + Upper" thành "PPL"
      Then phase không được lưu vì học viên đã kết thúc coaching

  @BR-f05a-phase-buoi-tap-012
  Rule: Số buổi mỗi tuần của phase là số nguyên từ 1 đến 7

    Scenario: Số buổi mỗi tuần hợp lệ được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt số buổi mỗi tuần của phase đó là 4
      Then phase "PPL + Upper" có 4 buổi mỗi tuần

    Scenario Outline: Số buổi mỗi tuần ngoài khoảng cho phép thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt số buổi mỗi tuần của phase đó là <so_buoi>
      Then phase không được lưu vì số buổi mỗi tuần phải từ 1 đến 7

      Examples:
        | so_buoi |
        | 0       |
        | 8       |

  @BR-f05a-phase-buoi-tap-013
  Rule: Phase có một lịch tuần mẫu áp dụng y hệt cho mọi tuần của phase

    Scenario: Lịch tuần mẫu lặp lại ở mọi tuần
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" dài 4 tuần
      And lịch tuần của phase đó có buổi "Push" thứ Hai và buổi "Pull" thứ Ba
      When coach xem lịch tập 4 tuần của phase "PPL + Upper"
      Then tuần nào cũng có "Push" vào thứ Hai và "Pull" vào thứ Ba

  @BR-f05a-phase-buoi-tap-014
  Rule: Mỗi thứ trong lịch tuần mẫu có tối đa một buổi

    Scenario: Một thứ có một buổi
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs"
      When coach xếp buổi "Legs" vào thứ Sáu
      Then thứ Sáu của phase "PPL + Upper" là buổi "Legs"

    Scenario: Hai buổi cùng một thứ thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Push" và buổi "Pull"
      When coach lưu lịch tuần có cả "Push" và "Pull" vào thứ Hai
      Then phase không được lưu vì mỗi thứ chỉ có một buổi

  @BR-f05a-phase-buoi-tap-015
  Rule: Mỗi buổi được xếp vào tối đa một thứ; xếp buổi sang thứ khác thì thứ cũ trở thành ngày nghỉ

    @web
    Scenario: Chuyển buổi sang thứ khác
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Push" vào thứ Hai
      When coach xếp buổi "Push" sang thứ Năm
      Then thứ Năm của phase "PPL + Upper" là buổi "Push"
      And thứ Hai của phase "PPL + Upper" là ngày nghỉ

    Scenario: Một buổi ở hai thứ thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Push"
      When coach lưu lịch tuần có buổi "Push" vào cả thứ Hai và thứ Năm
      Then phase không được lưu vì mỗi buổi chỉ xếp vào một thứ

  @BR-f05a-phase-buoi-tap-016
  Rule: Phase nháp lưu được khi số buổi đã xếp ngày khác số buổi mỗi tuần, khi có buổi chưa xếp ngày, hoặc khi có buổi chưa có bài

    Scenario: Phase nháp còn buổi chưa xếp ngày vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" 4 buổi mỗi tuần với các buổi "Push", "Pull", "Legs", "Upper"
      When coach lưu lịch tuần chỉ xếp "Push", "Pull", "Legs"
      Then phase "PPL + Upper" được lưu
      And buổi "Upper" là buổi chưa xếp ngày

    Scenario: Phase nháp có buổi chưa có bài vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm buổi "Upper" chưa có bài vào phase đó
      Then phase "PPL + Upper" được lưu với buổi "Upper" chưa có bài

  @BR-f05a-phase-buoi-tap-017
  Rule: Tên buổi là bắt buộc và dài tối đa 100 ký tự

    Scenario: Buổi có tên được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm buổi "Legs" vào phase đó
      Then phase "PPL + Upper" có buổi "Legs"

    Scenario: Buổi không có tên thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm một buổi không có tên vào phase đó
      Then phase không được lưu vì thiếu tên buổi

  @BR-f05a-phase-buoi-tap-018
  Rule: Kiểu buổi không bắt buộc; nếu có thì thuộc một trong PUSH, PULL, LEGS, UPPER, LOWER, FULL BODY, POS, ANT, ARMS, CHEST + BACK, SHOULDERS + ARMS, GLUTES, QUADS

    Scenario: Buổi có kiểu trong danh sách được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm buổi "Legs" kiểu "LEGS" vào phase đó
      Then buổi "Legs" có kiểu "LEGS"

  @BR-f05a-phase-buoi-tap-019
  Rule: Xoá một buổi thì bỏ buổi đó cùng các bài trong buổi, và thứ đang xếp buổi đó trở thành ngày nghỉ

    Scenario: Xoá buổi đang xếp vào thứ Sáu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs" vào thứ Sáu có 3 bài
      When coach xoá buổi "Legs"
      Then phase "PPL + Upper" không còn buổi "Legs"
      And thứ Sáu của phase "PPL + Upper" là ngày nghỉ

  @BR-f05a-phase-buoi-tap-020
  Rule: Bài tập thêm vào buổi phải là bài đang không ẩn trong thư viện bài tập của coach

    Scenario: Thêm bài đang hiện trong thư viện
      Given thư viện có bài "Hack Squat" đang hiện
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs"
      When coach thêm bài "Hack Squat" vào buổi "Legs"
      Then buổi "Legs" có bài "Hack Squat"

    Scenario: Bài đang ẩn thì không thêm được vào buổi
      Given thư viện có bài "Hack Squat" đang ẩn
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs"
      When coach thêm bài "Hack Squat" vào buổi "Legs"
      Then bài không được thêm vì bài đang ẩn trong thư viện

  @BR-f05a-phase-buoi-tap-021
  Rule: Một bài tập được xuất hiện nhiều lần trong cùng một buổi, mỗi lần với liều và ghi chú riêng

    Scenario: Cùng một bài hai lần trong buổi với liều khác nhau
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs" có "Barbell Back Squat" 3 sets 6–8
      When coach thêm "Barbell Back Squat" 2 sets 10–12 vào buổi "Legs"
      Then buổi "Legs" có hai dòng "Barbell Back Squat": 3 sets 6–8 và 2 sets 10–12

  @BR-f05a-phase-buoi-tap-022
  Rule: Các bài trong buổi có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu

    Scenario: Đổi thứ tự bài trong buổi
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Push" gồm "Incline Chest Press", "Chest Press", "45° Incline Chest Fly"
      When coach lưu phase với "45° Incline Chest Fly" ở vị trí thứ 2 của buổi "Push"
      Then khi mở lại phase, buổi "Push" có thứ tự "Incline Chest Press", "45° Incline Chest Fly", "Chest Press"

  @BR-f05a-phase-buoi-tap-023
  Rule: Sets của bài trong giáo án là một trong 1, 2, 3, 4, 5, 6

    Scenario: Sets trong danh sách được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach đặt Sets của "Hack Squat" là 3
      Then "Hack Squat" trong buổi "Legs" có 3 sets

  @BR-f05a-phase-buoi-tap-024
  Rule: Reps của bài trong giáo án là một trong 5–6, 6–8, 8–10, 8–12, 8–20, 10–12, 10–15, 12–15, 15–20, 20–30, AMRAP

    Scenario Outline: Reps trong danh sách được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach đặt Reps của "Hack Squat" là "<reps>"
      Then "Hack Squat" trong buổi "Legs" có Reps "<reps>"

      Examples:
        | reps  |
        | 8–10  |
        | AMRAP |

  @BR-f05a-phase-buoi-tap-025
  Rule: RIR của bài trong giáo án là một trong 0, 1, 2, 3, 4, 0–1, 1–2, 2–3

    Scenario: RIR trong danh sách được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach đặt RIR của "Hack Squat" là "1–2"
      Then "Hack Squat" trong buổi "Legs" có RIR "1–2"

  @BR-f05a-phase-buoi-tap-026
  Rule: RPE của bài luôn bằng 10 − RIR, áp dụng cho từng đầu của khoảng; nhập một chỉ số thì chỉ số còn lại tự tính

    @web
    Scenario Outline: Nhập một chỉ số, chỉ số còn lại tự tính
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach đặt <chi_so_nhap> của "Hack Squat" là "<gia_tri_nhap>"
      Then "Hack Squat" có RIR "<rir>" và RPE "<rpe>"

      Examples:
        | chi_so_nhap | gia_tri_nhap | rir | rpe  |
        | RIR         | 2            | 2   | 8    |
        | RIR         | 1–2          | 1–2 | 8–9  |
        | RPE         | 9–10         | 0–1 | 9–10 |

  @BR-f05a-phase-buoi-tap-027
  Rule: Thời gian nghỉ của bài trong giáo án là một trong 45, 60, 90, 120, 150, 180, 240 giây

    Scenario: Thời gian nghỉ trong danh sách được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach đặt thời gian nghỉ của "Hack Squat" là 90 giây
      Then "Hack Squat" trong buổi "Legs" nghỉ 90 giây

  @BR-f05a-phase-buoi-tap-028
  Rule: Ghi chú của bài trong buổi không bắt buộc và dài tối đa 500 ký tự

    Scenario: Ghi chú của bài được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Incline Chest Press" trong buổi "Push"
      When coach ghi chú "Ghế dốc lên 30°" cho "Incline Chest Press"
      Then "Incline Chest Press" trong buổi "Push" có ghi chú "Ghế dốc lên 30°"

  @BR-f05a-phase-buoi-tap-034
  Rule: Bài mới thêm vào buổi nhận liều mặc định của bài trong thư viện theo từng giá trị Sets/Reps/RIR/nghỉ nếu giá trị đó thuộc danh sách của giáo án; giá trị còn lại lấy mặc định 3 sets, 8–10 reps, RIR 1–2, nghỉ 120 giây

    Scenario Outline: Liều của bài mới lấy từ thư viện khi hợp lệ
      Given thư viện có bài "Leg Extension" với liều mặc định "<lieu_thu_vien>"
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với buổi "Legs"
      When coach thêm bài "Leg Extension" vào buổi "Legs"
      Then "Leg Extension" trong buổi "Legs" có <sets> sets, Reps "<reps>", RIR "<rir>", nghỉ <nghi> giây

      Examples:
        | lieu_thu_vien                       | sets | reps  | rir | nghi |
        | 3 sets, 10–12 reps, RIR 1–2, 90s    | 3    | 10–12 | 1–2 | 90   |
        | 8 sets, 10–14 reps, RIR 1, 100s     | 3    | 8–10  | 1   | 120  |
        | chưa có liều                        | 3    | 8–10  | 1–2 | 120  |

  @BR-f05a-phase-buoi-tap-029
  Rule: Bản lưu dựa trên một phiên bản phase đã cũ (phase vừa được lưu ở nơi khác) bị từ chối

    Scenario: Lưu dựa trên bản cũ bị từ chối
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      And coach mở phase "PPL + Upper" ở hai nơi
      And nơi thứ nhất đã lưu phase với mục tiêu "Giảm mỡ"
      When nơi thứ hai lưu phase với mục tiêu "Tăng cơ"
      Then thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác
      And phase "PPL + Upper" có mục tiêu "Giảm mỡ"

  @BR-f05a-phase-buoi-tap-030
  Rule: Coach xoá được phase Nháp; phase đã xoá không còn trong chương trình của học viên

    Scenario: Xoá phase nháp
      Given học viên "Phạm Hoàng Quân" có phase nháp "Thử PPL"
      When coach xoá phase "Thử PPL"
      Then chương trình của học viên "Phạm Hoàng Quân" không còn phase "Thử PPL"

  @BR-f05a-phase-buoi-tap-032
  Rule: Bài trong buổi giữ bản chụp thông tin bài lúc thêm (tên, nhóm cơ, dụng cụ, link video); sửa, đổi tên hay ẩn bài trong thư viện không làm đổi giáo án

    Scenario: Sửa bài trong thư viện không đổi giáo án
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach sửa bài "Hack Squat" trong thư viện thành tên "Hack Squat Machine" với link video mới
      Then bài trong buổi "Legs" vẫn là "Hack Squat" với link video cũ

    Scenario: Ẩn bài trong thư viện không làm mất bài khỏi giáo án
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach ẩn bài "Hack Squat" trong thư viện
      Then buổi "Legs" vẫn có bài "Hack Squat"

  @BR-f05a-phase-buoi-tap-033
  Rule: Bài tập đang có trong ít nhất một phase của coach (kể cả phase Nháp) thì không xoá được khỏi thư viện, chỉ ẩn được

    Scenario: Bài đang có trong phase nháp không xoá được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      When coach xoá bài "Hack Squat" khỏi thư viện
      Then bài không bị xoá vì đang có trong giáo án
      And coach được gợi ý ẩn bài đó

    Scenario: Xoá phase nháp thì bài trong đó xoá được khỏi thư viện
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      And đó là phase duy nhất có bài "Hack Squat"
      And coach đã xoá phase "PPL + Upper"
      When coach xoá bài "Hack Squat" khỏi thư viện
      Then thư viện không còn bài "Hack Squat"
