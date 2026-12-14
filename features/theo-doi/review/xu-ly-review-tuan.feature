Feature: Coach xử lý review tuần của học viên
  # spec: docs/agentic-workflow/specs/2026-12-14-f09-review-tuan.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn xem số liệu tuần chụp lúc học viên nộp, so với chỉ tiêu và tuần trước, rồi phản hồi theo tuần, theo bài hoặc yêu cầu bổ sung
  Để đánh giá đúng thứ học viên đã báo cáo và học viên biết cần làm gì tiếp

  Background:
    Given coach "Duobexiuuu" đã đăng nhập
    And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, thứ Ba tập "Pull", thứ Tư tập "Push", thứ Năm tập "Posterior", thứ Bảy tập "Pull 2", Chủ nhật tập "Push 2"
    And hôm nay là "23/11/2026" theo giờ Việt Nam

  # ---------- Số liệu tuần ----------

  @BR-f09-review-tuan-028
  Rule: Số liệu buổi tập của tuần là số buổi Hoàn thành trên số buổi dự kiến, kèm tên và trạng thái các buổi dự kiến chưa Hoàn thành

    @ignore @chua-lam-f09
    @api
    Scenario: Số buổi hoàn thành kèm buổi chưa hoàn thành
      Given học viên đó đã hoàn thành các buổi "Pull", "Push", "Posterior", "Pull 2" của tuần 2
      And nhật ký buổi "Push 2" ngày "22/11/2026" đang lưu dở
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có buổi tập "4/5" kèm "Push 2 lưu dở"

    @ignore @chua-lam-f09
    @api
    Scenario: Buổi bỏ vẫn là buổi dự kiến
      Given học viên đó đã hoàn thành các buổi "Pull", "Push", "Pull 2", "Push 2" của tuần 2
      And học viên đó đã bỏ buổi "Posterior" ngày "19/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có buổi tập "4/5" kèm "Posterior bỏ buổi"

  @BR-f09-review-tuan-029
  Rule: Mỗi chỉ số check-in phase theo dõi (cân nặng, bước, giấc ngủ, tuân thủ tập, tuân thủ ăn) có trung bình tuần chỉ tính trên các ngày có giá trị, kèm số ngày có giá trị trên số ngày của tuần

    @ignore @chua-lam-f09
    @api
    Scenario: Trung bình chỉ tính ngày có giá trị
      Given học viên đó có check-in tuần 2 với bước "11.200, 10.450, 12.100, chưa nhập, 9.800, 10.900, 10.590"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có bước trung bình "10.840" trên 6/7 ngày

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Trung bình tuần của từng chỉ số kèm số ngày có giá trị
      Given học viên đó có <chi_so> trung bình "<trung_binh>" trên <so_ngay> ngày của tuần 2
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có <chi_so> "<hien_thi>"

      Examples:
        | chi_so        | trung_binh | so_ngay | hien_thi           |
        | cân nặng      | 72,4       | 7       | 72,4 kg, 7/7 ngày  |
        | giấc ngủ      | 7,1        | 6       | 7,1 giờ, 6/7 ngày  |
        | tuân thủ tập  | 8,6        | 7       | 8,6/10, 7/7 ngày   |
        | tuân thủ ăn   | 7,9        | 7       | 7,9/10, 7/7 ngày   |

    @ignore @chua-lam-f09
    @api
    Scenario: Chỉ số không có ngày nào có giá trị thì không có trung bình
      Given học viên đó có check-in mọi ngày tuần 2 nhưng không nhập giấc ngủ
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 không có trung bình giấc ngủ, 0/7 ngày

  @BR-f09-review-tuan-030
  Rule: Volume tuần của một bài là tổng kg × reps của các set có đủ kg và reps trong các nhật ký của tuần

    @ignore @chua-lam-f09
    @api
    Scenario: Volume tuần của một bài
      Given học viên đó đã ghi bài "Incline dumbbell press" ngày "22/11/2026" là 26 kg × 9, 26 kg × 8, 26 kg × 8
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then volume tuần 2 của bài "Incline dumbbell press" là "650" kg

  @BR-f09-review-tuan-031
  Rule: Chỉ tiêu trong số liệu tuần lấy từ phiên bản giáo án hiệu lực trong tuần đó

    @ignore @chua-lam-f09
    @api
    Scenario: Chỉ tiêu theo phiên bản hiệu lực trong tuần
      Given phiên bản giáo án hiệu lực ngày "23/11/2026" đặt chỉ tiêu bước "10.000–12.000" và chỉ tiêu cân nặng "Giảm 0,2–0,4 kg/tuần"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then chỉ tiêu tuần 2 có bước "10.000–12.000" và cân nặng "Giảm 0,2–0,4 kg/tuần"

  @BR-f09-review-tuan-032
  Rule: Số liệu tuần của review tính trên đủ các ngày của tuần, kể cả ngày cuối tuần khi nộp ngay trong ngày đó

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp sáng ngày cuối tuần vẫn tính buổi của ngày cuối
      Given buổi "Push 2" Chủ nhật "22/11/2026" đã được dời sang thứ Hai "23/11/2026"
      And học viên đó đã hoàn thành các buổi "Pull", "Push", "Posterior", "Pull 2" của tuần 2
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có buổi tập "4/5" kèm "Push 2 chưa ghi"

    @ignore @chua-lam-f09
    @api
    Scenario: Ngày cuối chưa check-in vẫn được tính vào số ngày của tuần
      Given học viên đó có check-in cân nặng từ "17/11/2026" tới "22/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then số liệu tuần 2 có cân nặng trung bình trên 6/7 ngày

  @BR-f09-review-tuan-033
  Rule: Số liệu tuần n được so với tuần n−1 của cùng phase; tuần 1 không có phần so sánh

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần 2 so với tuần 1
      Given học viên đó có cân nặng trung bình tuần 1 là "72,7" kg và tuần 2 là "72,4" kg
      And học viên đó có volume bài "Incline dumbbell press" tuần 1 là "648" kg và tuần 2 là "650" kg
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 có cân nặng "72,4" kg so với tuần 1 "72,7" kg, thay đổi "−0,3" kg
      And review tuần 2 có volume bài "Incline dumbbell press" "648 → 650" kg, thay đổi "+0,3%"

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần 1 không so với phase trước
      Given học viên đó có phase "Phase 1" đã kết thúc ngày "09/11/2026"
      And học viên đó đã nộp review tuần 1 lúc "16/11/2026 20:00"
      When coach xem review tuần 1 của học viên "Hoàng Minh Đức"
      Then review tuần 1 không có phần so sánh

  @BR-f09-review-tuan-034
  Rule: Stress của tuần n−1 trong phần so sánh lấy từ bản nộp mới nhất của review tuần n−1; tuần n−1 chưa nộp thì không có stress so sánh

    @ignore @chua-lam-f09
    @api
    Scenario: Stress tuần trước lấy từ bản mới nhất của tuần trước
      Given học viên đó đã nộp review tuần 1 với stress 6 rồi nộp lại với stress 5
      And học viên đó đã nộp review tuần 2 với stress 4
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 có stress "4/10" so với tuần 1 "5/10"

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần trước chưa nộp thì không có stress so sánh
      Given học viên đó đã nộp review tuần 2 với stress 4
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 có stress "4/10" và không có stress tuần 1

  @BR-f09-review-tuan-035
  Rule: Mỗi bản nộp lưu bản chụp số liệu tuần, phần so sánh và chỉ tiêu tại thời điểm nộp; thay đổi nhật ký, check-in hay giáo án sau đó không đổi bản đã nộp

    @ignore @chua-lam-f09
    @api
    Scenario: Bản nộp lại chụp số mới, bản cũ giữ số cũ
      Given học viên đó đã check-in ngày "20/11/2026" với cân nặng "72,4" kg
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó sửa check-in ngày "20/11/2026" thành cân nặng "71,9" kg
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then ngày "20/11/2026" có cân nặng "71,9" kg trong bản 2 và "72,4" kg trong bản 1

    @ignore @chua-lam-f09
    @api
    Scenario: Sửa check-in tuần trước sau khi nộp không đổi phần so sánh đã chụp
      Given học viên đó có cân nặng trung bình tuần 1 là "72,7" kg
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó sửa mọi check-in tuần 1 thành cân nặng "73,0" kg
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 so với tuần 1 có cân nặng tuần 1 "72,7" kg

    @ignore @chua-lam-f09
    @api
    Scenario: Phiên bản giáo án mới sau khi nộp không đổi chỉ tiêu đã chụp
      Given phiên bản giáo án hiệu lực ngày "23/11/2026" đặt chỉ tiêu bước "10.000–12.000"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã phát hành phiên bản mới hiệu lực từ "23/11/2026" đặt chỉ tiêu bước "8.000–10.000"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then chỉ tiêu tuần 2 có bước "10.000–12.000"

  @BR-f09-review-tuan-036
  Rule: Bản chụp gồm từng ngày của tuần với buổi tập thực tế (tên buổi, trạng thái nhật ký, tiến độ ghi) và các chỉ số check-in của ngày đó

    @ignore @chua-lam-f09
    @api
    Scenario: Ngày có buổi lưu dở và ngày nghỉ
      Given học viên đó đã ghi set cho 3 trong 5 bài của buổi "Push 2" ngày "22/11/2026"
      And học viên đó đã check-in ngày "22/11/2026" với cân nặng "72,2" kg và bước "10.900"
      And học viên đó đã check-in ngày "20/11/2026" với cân nặng "72,4" kg
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then ngày "22/11/2026" có buổi "Push 2, 3/5 bài", cân nặng "72,2" kg, bước "10.900"
      And ngày "20/11/2026" có buổi "Nghỉ", bước và giấc ngủ chưa nhập

  @BR-f09-review-tuan-037
  Rule: Bản chụp gồm, cho mỗi bài có set trong tuần n hoặc tuần n−1, các set của lần tập gần nhất trong mỗi tuần và volume mỗi tuần

    @ignore @chua-lam-f09
    @api
    Scenario: Set của lần tập gần nhất trong mỗi tuần
      Given học viên đó đã ghi bài "Incline dumbbell press" ngày "15/11/2026" là 24 kg × 10, 24 kg × 9, 24 kg × 8
      And học viên đó đã ghi bài "Incline dumbbell press" ngày "18/11/2026" là 25 kg × 8
      And học viên đó đã ghi bài "Incline dumbbell press" ngày "22/11/2026" là 26 kg × 9, 26 kg × 8, 26 kg × 8
      And học viên đó đã ghi bài "Lat pulldown" ngày "21/11/2026" là 60 kg × 10
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then bài "Incline dumbbell press" có tuần 1 "24 kg × 10, 9, 8" và tuần 2 "26 kg × 9, 8, 8"
      And bài "Lat pulldown" có tuần 1 trống và không có thay đổi volume

  # ---------- Coach mở review ----------

  @BR-f09-review-tuan-039
  Rule: Coach mở bản mới nhất của review Đã nộp thì review chuyển sang Đã xem

    @ignore @chua-lam-f09
    @api
    Scenario: Mở review vừa nộp chuyển sang Đã xem
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach mở review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 ở trạng thái "Đã xem"
      And học viên "Hoàng Minh Đức" không thuộc nhóm "Review chờ xem"

    @ignore @chua-lam-f09
    @api
    Scenario: Mở bản mới nộp lại chuyển sang Đã xem
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 20:00"
      When coach mở review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 ở trạng thái "Đã xem"

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên mở review của mình không đổi trạng thái
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When học viên "Hoàng Minh Đức" xem review tuần 2
      Then review tuần 2 ở trạng thái "Đã nộp"

    @ignore @chua-lam-f09
    @api
    Scenario: Mở bản cũ khi đã có bản mới không đổi trạng thái
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 20:00"
      When coach mở bản 1 review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 ở trạng thái "Đã nộp"

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Mở review đã xử lý không đổi trạng thái
      Given review tuần 2 của học viên đó ở trạng thái "<trang_thai>"
      When coach mở review tuần 2 của học viên "Hoàng Minh Đức"
      Then review tuần 2 ở trạng thái "<trang_thai>"

      Examples:
        | trang_thai   |
        | Cần bổ sung  |
        | Đã phản hồi  |

  # ---------- Phản hồi ----------

  @BR-f09-review-tuan-040
  Rule: Phản hồi của coach phải có ít nhất một nhận xét không trống, theo tuần hoặc theo bài; ghi chú nội bộ không tính là nhận xét

    @ignore @chua-lam-f09
    @api
    Scenario: Phản hồi có nhận xét tuần và nhận xét bài
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach phản hồi review tuần 2 với nhận xét tuần "Tuần tốt." và nhận xét bài "Machine shoulder press" là "Hạ ghế 1 nấc."
      Then review tuần 2 ở trạng thái "Đã phản hồi"

    @ignore @chua-lam-f09
    @api
    Scenario: Chỉ một nhận xét theo bài là đủ
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach phản hồi review tuần 2 chỉ với nhận xét bài "Machine shoulder press" là "Hạ ghế 1 nấc."
      Then review tuần 2 ở trạng thái "Đã phản hồi"

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Phản hồi không có nhận xét bị từ chối
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach phản hồi review tuần 2 với <noi_dung>
      Then coach bị từ chối vì phản hồi cần ít nhất một nhận xét
      And review tuần 2 ở trạng thái "Đã nộp"

      Examples:
        | noi_dung                                                       |
        | không có nhận xét nào                                          |
        | chỉ ghi chú nội bộ "Theo dõi vai trái thêm 2 tuần"             |

  @BR-f09-review-tuan-041
  Rule: Nhận xét tuần, mỗi nhận xét theo bài và ghi chú nội bộ dài tối đa 2000 ký tự

    @ignore @chua-lam-f09
    @api
    Scenario: Nhận xét tuần dài được lưu nguyên văn
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach phản hồi review tuần 2 với nhận xét tuần dài 500 ký tự
      Then học viên "Hoàng Minh Đức" thấy nhận xét tuần dài 500 ký tự

  @BR-f09-review-tuan-042
  Rule: Nhận xét theo bài chỉ cho bài có trong các buổi dự kiến của tuần đó

    @ignore @chua-lam-f09
    @api
    Scenario: Bài nhận xét được là các bài của tuần
      Given buổi "Push" của phase đó có bài "Machine shoulder press"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then bài nhận xét được của tuần 2 có "Machine shoulder press"
      And bài nhận xét được của tuần 2 không có "Squat"

  @BR-f09-review-tuan-060
  Rule: Mỗi bài có tối đa một nhận xét trong một phản hồi

    @ignore @chua-lam-f09
    @api
    Scenario: Mỗi bài một nhận xét
      Given buổi "Push" của phase đó có bài "Machine shoulder press"
      And buổi "Pull 2" của phase đó có bài "Lat pulldown"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach phản hồi review tuần 2 với một nhận xét cho mỗi bài "Machine shoulder press", "Lat pulldown"
      Then học viên "Hoàng Minh Đức" thấy nhận xét bài "Machine shoulder press" và bài "Lat pulldown"

  @BR-f09-review-tuan-043
  Rule: Coach phản hồi được review đang Đã nộp, Đã xem hoặc Cần bổ sung; phản hồi chuyển review sang Đã phản hồi

    @ignore @chua-lam-f09
    @web
    Scenario: Coach phản hồi review đã xem
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã mở review tuần 2 của học viên "Hoàng Minh Đức"
      When coach phản hồi review tuần 2 với nhận xét tuần "Tuần tốt, cân giảm đúng nhịp."
      Then review tuần 2 ở trạng thái "Đã phản hồi"

    @ignore @chua-lam-f09
    @api
    Scenario: Coach chốt review đang cần bổ sung
      Given review tuần 2 của học viên đó ở trạng thái "Cần bổ sung"
      When coach phản hồi review tuần 2 với nhận xét tuần "Chốt tuần 2."
      Then review tuần 2 ở trạng thái "Đã phản hồi"

    @ignore @chua-lam-f09
    @api
    Scenario: Coach vẫn phản hồi review của học viên đã kết thúc coaching
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó có trạng thái coaching Đã kết thúc
      When coach phản hồi review tuần 2 với nhận xét tuần "Chúc mừng hoàn thành."
      Then review tuần 2 ở trạng thái "Đã phản hồi"

    @ignore @chua-lam-f09
    @api
    Scenario: Review đã phản hồi không phản hồi thêm được
      Given review tuần 2 của học viên đó ở trạng thái "Đã phản hồi"
      When coach phản hồi review tuần 2 với nhận xét tuần "Bổ sung thêm."
      Then coach bị từ chối vì review tuần 2 đã được phản hồi

  # ---------- Yêu cầu bổ sung ----------

  @BR-f09-review-tuan-044
  Rule: Yêu cầu bổ sung phải có ít nhất một mục

    @ignore @chua-lam-f09
    @api
    Scenario: Mục coach tự viết không có trong gợi ý vẫn được gửi
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach yêu cầu bổ sung review tuần 2 với mục "Quay lại video góc nghiêng"
      Then học viên "Hoàng Minh Đức" thấy review tuần 2 cần bổ sung "Quay lại video góc nghiêng"

    @ignore @chua-lam-f09
    @api
    Scenario: Yêu cầu bổ sung không có mục nào bị từ chối
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach yêu cầu bổ sung review tuần 2 mà không có mục nào
      Then coach bị từ chối vì cần ít nhất một mục bổ sung
      And review tuần 2 ở trạng thái "Đã nộp"

  @BR-f09-review-tuan-045
  Rule: Yêu cầu bổ sung có tối đa 10 mục

    @ignore @chua-lam-f09
    @api
    Scenario: 10 mục được gửi
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach yêu cầu bổ sung review tuần 2 với 10 mục
      Then review tuần 2 ở trạng thái "Cần bổ sung"

    @ignore @chua-lam-f09
    @api
    Scenario: Quá 10 mục bị từ chối
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach yêu cầu bổ sung review tuần 2 với 11 mục
      Then coach bị từ chối vì tối đa 10 mục bổ sung
      And review tuần 2 ở trạng thái "Đã nộp"

  @BR-f09-review-tuan-046
  Rule: Mỗi mục cần bổ sung không trống và dài tối đa 200 ký tự

    @ignore @chua-lam-f09
    @api
    Scenario: Mục bổ sung dài được gửi nguyên văn
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach yêu cầu bổ sung review tuần 2 với một mục dài 120 ký tự
      Then học viên "Hoàng Minh Đức" thấy review tuần 2 cần bổ sung mục dài 120 ký tự

  @BR-f09-review-tuan-047
  Rule: Coach yêu cầu bổ sung được review đang Đã nộp hoặc Đã xem; yêu cầu chuyển review sang Cần bổ sung

    @ignore @chua-lam-f09
    @web
    Scenario: Yêu cầu bổ sung chuyển review sang Cần bổ sung
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã mở review tuần 2 của học viên "Hoàng Minh Đức"
      When coach yêu cầu bổ sung review tuần 2 với mục "Cấp quyền xem video form"
      Then review tuần 2 ở trạng thái "Cần bổ sung"

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Review đã xử lý không yêu cầu bổ sung được
      Given review tuần 2 của học viên đó ở trạng thái "<trang_thai>"
      When coach yêu cầu bổ sung review tuần 2 với mục "Cấp quyền xem video form"
      Then coach bị từ chối vì review tuần 2 không còn chờ xử lý
      And review tuần 2 ở trạng thái "<trang_thai>"

      Examples:
        | trang_thai   |
        | Đã phản hồi  |
        | Cần bổ sung  |

  # ---------- Gợi ý mục bổ sung ----------

  @BR-f09-review-tuan-048
  Rule: Gợi ý bổ sung theo dữ liệu hiện tại có một mục thêm check-in cho mỗi ngày của tuần không tạm dừng, không sau hôm nay và chưa có check-in, khi phase theo dõi ít nhất một chỉ số check-in hằng ngày

    @ignore @chua-lam-f09
    @api
    Scenario: Ngày thiếu check-in được gợi ý
      Given học viên đó có check-in mọi ngày tuần 2 trừ thứ Sáu "20/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung có "Thêm check-in thứ Sáu 20/11"

    @ignore @chua-lam-f09
    @api
    Scenario: Check-in đã bổ sung sau khi nộp không còn được gợi ý
      Given học viên đó có check-in mọi ngày tuần 2 trừ thứ Sáu "20/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó đã check-in ngày "20/11/2026" với cân nặng "72,4" kg
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung không có mục check-in nào

    @ignore @chua-lam-f09
    @api
    Scenario: Phase không theo dõi chỉ số check-in hằng ngày thì không gợi ý check-in
      Given phase "Phase 2" không theo dõi chỉ số check-in hằng ngày nào
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung không có mục check-in nào

    @ignore @chua-lam-f09
    @api
    Scenario: Ngày tạm dừng không được gợi ý check-in
      Given phase "Phase 2" đã tạm dừng từ "19/11/2026" và tiếp tục ngày "20/11/2026"
      And học viên đó có check-in mọi ngày tuần 2 trừ thứ Năm "19/11/2026"
      And hôm nay là "24/11/2026" theo giờ Việt Nam
      And học viên đó đã nộp review tuần 2 lúc "24/11/2026 07:30"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung không có mục check-in nào

  @BR-f09-review-tuan-049
  Rule: Gợi ý bổ sung theo dữ liệu hiện tại có một mục ghi nhật ký cho mỗi buổi dự kiến của tuần chưa có nhật ký

    @ignore @chua-lam-f09
    @api
    Scenario: Buổi chưa có nhật ký được gợi ý, buổi bỏ thì không
      Given học viên đó đã hoàn thành các buổi "Pull", "Push", "Push 2" của tuần 2
      And học viên đó đã bỏ buổi "Posterior" ngày "19/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung có "Ghi nhật ký buổi Pull 2 thứ Bảy 21/11"
      And gợi ý bổ sung không có mục nào về buổi "Posterior"

  @BR-f09-review-tuan-050
  Rule: Gợi ý bổ sung theo dữ liệu hiện tại có một mục ghi nốt cho mỗi buổi Lưu dở của tuần còn bài chưa có set

    @ignore @chua-lam-f09
    @api
    Scenario: Buổi lưu dở còn bài được gợi ý ghi nốt, buổi hoàn thành thì không
      Given học viên đó đã hoàn thành các buổi "Push", "Posterior", "Pull 2" của tuần 2
      And học viên đó đã hoàn thành buổi "Pull" ngày "17/11/2026" với 4 trong 5 bài
      And học viên đó đã ghi set cho 3 trong 5 bài của buổi "Push 2" ngày "22/11/2026"
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung có "Ghi nốt 2 bài Push 2"
      And gợi ý bổ sung không có mục nào về buổi "Pull"

  @BR-f09-review-tuan-051
  Rule: Gợi ý bổ sung có một mục cấp quyền cho mỗi link của bản mới nhất đang đánh dấu Chưa cấp quyền

    @ignore @chua-lam-f09
    @api
    Scenario: Link chưa cấp quyền được gợi ý, link mở được thì không
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc và video form bài "Incline dumbbell press"
      And coach đã đánh dấu link ảnh bốn góc của review tuần 2 là "Mở được"
      And coach đã đánh dấu video form bài "Incline dumbbell press" của review tuần 2 là "Chưa cấp quyền"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung có "Cấp quyền xem video form Incline dumbbell press"
      And gợi ý bổ sung không có "Cấp quyền xem ảnh bốn góc"

    @ignore @chua-lam-f09
    @api
    Scenario: Ảnh bốn góc chưa cấp quyền được gợi ý
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc
      And coach đã đánh dấu link ảnh bốn góc của review tuần 2 là "Chưa cấp quyền"
      When coach xem gợi ý bổ sung của review tuần 2
      Then gợi ý bổ sung có "Cấp quyền xem ảnh bốn góc"

  # ---------- Đánh dấu link ----------

  @BR-f09-review-tuan-052
  Rule: Coach chỉ đánh dấu được link của bản mới nhất, mỗi link là Mở được hoặc Chưa cấp quyền, ở mọi trạng thái của review

    @ignore @chua-lam-f09
    @api
    Scenario: Đổi dấu link của review đã phản hồi
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc và video form bài "Incline dumbbell press"
      And coach đã đánh dấu video form bài "Incline dumbbell press" của review tuần 2 là "Chưa cấp quyền"
      And coach đã phản hồi review tuần 2 với nhận xét tuần "Tuần tốt."
      When coach đánh dấu video form bài "Incline dumbbell press" của review tuần 2 là "Mở được"
      Then video form bài "Incline dumbbell press" của bản 1 review tuần 2 là "Mở được"

    @ignore @chua-lam-f09
    @api
    Scenario: Không đánh dấu được link của bản cũ
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc và video form bài "Incline dumbbell press"
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 20:00"
      When coach đánh dấu link ảnh bốn góc của bản 1 review tuần 2 là "Mở được"
      Then coach bị từ chối vì bản 1 không còn là bản mới nhất
      And link ảnh bốn góc của bản 1 review tuần 2 là "Chưa kiểm tra"

  @BR-f09-review-tuan-053
  Rule: Link của một bản mới nộp ở trạng thái Chưa kiểm tra; dấu đã đặt cho bản cũ giữ nguyên

    @ignore @chua-lam-f09
    @api
    Scenario: Bản mới có link chưa kiểm tra, bản cũ giữ dấu
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc và video form bài "Incline dumbbell press"
      And coach đã đánh dấu video form bài "Incline dumbbell press" của review tuần 2 là "Chưa cấp quyền"
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 20:00" với cùng các link
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then video form bài "Incline dumbbell press" của bản 2 là "Chưa kiểm tra" và của bản 1 là "Chưa cấp quyền"

  @BR-f09-review-tuan-054
  Rule: Coach không sửa được set, nhật ký, check-in học viên đã ghi hay số liệu trong bản chụp review

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Coach không sửa được số liệu học viên đã ghi
      Given học viên đó đã ghi bài "Incline dumbbell press" ngày "22/11/2026" là 26 kg × 9
      And học viên đó đã check-in ngày "20/11/2026" với cân nặng "72,4" kg
      When coach sửa <so_lieu> của học viên "Hoàng Minh Đức"
      Then coach bị từ chối
      And <so_lieu> của học viên đó giữ nguyên

      Examples:
        | so_lieu                                         |
        | kg set 1 bài "Incline dumbbell press" 22/11     |
        | cân nặng check-in 20/11                         |

  # ---------- Hạn riêng ----------

  @BR-f09-review-tuan-055
  Rule: Hạn riêng của học viên gồm số ngày sau ngày cuối tuần từ 0 đến 6 và một giờ phút trong ngày

    @ignore @chua-lam-f09
    @web
    Scenario: Coach đặt hạn riêng cho học viên
      When coach đặt hạn review riêng "1 ngày sau, 23:59" cho học viên "Hoàng Minh Đức"
      Then học viên "Hoàng Minh Đức" có hạn review riêng "1 ngày sau, 23:59"

    @ignore @chua-lam-f09
    @api
    Scenario: Hạn riêng cùng ngày cuối tuần vào giờ sớm hơn
      When coach đặt hạn review riêng "0 ngày sau, 20:00" cho học viên "Hoàng Minh Đức"
      Then học viên "Hoàng Minh Đức" có hạn review riêng "0 ngày sau, 20:00"

  @BR-f09-review-tuan-056
  Rule: Học viên không có hạn riêng (hoặc coach đã bỏ hạn riêng) theo hạn mặc định

    @ignore @chua-lam-f09
    @api
    Scenario: Bỏ hạn riêng thì về hạn mặc định
      Given học viên "Hoàng Minh Đức" có hạn review riêng "1 ngày sau, 23:59"
      And hôm nay là "30/11/2026" theo giờ Việt Nam
      When coach bỏ hạn review riêng của học viên "Hoàng Minh Đức"
      Then review tuần 3 của học viên đó có hạn "30/11/2026 23:59:59"

  # ---------- Dashboard và hoạt động ----------

  @BR-f09-review-tuan-057
  Rule: Review chờ xem của học viên được đếm theo từng phase và tuần, không gộp hai tuần cùng số của hai phase

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần cùng số ở hai phase là hai review chờ xem
      Given học viên đó có phase "Phase 1" đã kết thúc ngày "09/11/2026"
      And học viên đó có review tuần 2 của phase "Phase 1" và review tuần 2 của phase "Phase 2" cùng Đã nộp
      When coach xem việc cần xử lý
      Then việc của học viên "Hoàng Minh Đức" có 2 review chờ xem

    @ignore @chua-lam-f09
    @api
    Scenario: Hai tuần cùng phase cùng chờ xem
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên đó đã nộp review tuần 3 lúc "30/11/2026 08:00"
      When coach xem việc cần xử lý
      Then việc của học viên "Hoàng Minh Đức" có "2 review chờ xem (tuần 2, 3)"

  @BR-f09-review-tuan-058
  Rule: Việc "Review chờ xem" của học viên đưa coach tới review Đã nộp có bản mới nhất nộp sớm nhất

    @ignore @chua-lam-f09
    @web
    Scenario: Mở review từ việc cần xử lý tới review nộp sớm nhất
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đó đã nộp review tuần 3 lúc "30/11/2026 08:00"
      When coach mở review từ việc cần xử lý của học viên "Hoàng Minh Đức"
      Then coach đang xem review tuần 2 của học viên "Hoàng Minh Đức"

  @BR-f09-review-tuan-059
  Rule: Hoạt động gần đây của học viên có một hoạt động cho mỗi bản nộp, mỗi lần coach phản hồi và mỗi lần coach yêu cầu bổ sung; lưu nháp không là hoạt động

    @ignore @chua-lam-f09
    @api
    Scenario: Mỗi bản nộp và mỗi hành động của coach là một hoạt động
      Given hôm nay là "26/11/2026" theo giờ Việt Nam
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã yêu cầu bổ sung review tuần 2 lúc "24/11/2026 09:00"
      And học viên đó đã nộp lại review tuần 2 lúc "25/11/2026 20:00"
      And coach đã phản hồi review tuần 2 lúc "26/11/2026 08:00"
      When coach xem hoạt động gần đây của học viên "Hoàng Minh Đức"
      Then hoạt động gần đây lần lượt là "Coach phản hồi review tuần 2", "Nộp review tuần 2", "Coach yêu cầu bổ sung review tuần 2", "Nộp review tuần 2"

    @ignore @chua-lam-f09
    @api
    Scenario: Lưu nháp không là hoạt động
      Given học viên đó đã nộp review tuần 1 lúc "17/11/2026 08:00"
      And học viên đó đã lưu nháp review tuần 2 lúc "23/11/2026 07:00"
      When coach xem hoạt động gần đây của học viên "Hoàng Minh Đức"
      Then hoạt động gần đây mới nhất là "Nộp review tuần 1"

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f09-review-tuan-003
  Rule: Bản chụp của mỗi bản nộp đủ để hiển thị lại toàn bộ số liệu tuần, phần so sánh, theo ngày và theo bài mà không đọc dữ liệu gốc

    @ignore @chua-lam-f09
    @api
    Scenario: Bản chụp hiển thị lại khi dữ liệu gốc đã đổi
      Given học viên đó đã ghi bài "Incline dumbbell press" ngày "22/11/2026" là 26 kg × 9, 26 kg × 8, 26 kg × 8
      And học viên đó đã nộp review tuần 2 lúc "23/11/2026 20:00"
      And học viên đó xoá các set bài "Incline dumbbell press" ngày "22/11/2026"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then bài "Incline dumbbell press" có tuần 2 "26 kg × 9, 8, 8" và volume "650" kg

  @NFR-f09-review-tuan-004
  Rule: Hai lần nộp đồng thời cho cùng một tuần không tạo hai review; lệnh nộp lại, phản hồi, yêu cầu bổ sung hay đánh dấu link dựa trên một bản không còn là bản mới nhất bị từ chối

    @ignore @chua-lam-f09
    @api
    Scenario: Hai thiết bị cùng nộp lần đầu chỉ tạo một review
      When học viên "Hoàng Minh Đức" cùng lúc nộp review tuần 2 từ điện thoại và máy tính
      Then phase "Phase 2" có đúng một review tuần 2

    @ignore @chua-lam-f09
    @api
    Scenario: Phản hồi dựa trên bản cũ bị từ chối
      Given học viên đó đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đang xem bản 1 review tuần 2
      And học viên đó đã nộp lại review tuần 2 lúc "23/11/2026 08:00"
      When coach phản hồi bản 1 review tuần 2 với nhận xét tuần "Tuần tốt."
      Then coach bị từ chối vì review tuần 2 đã có bản mới
      And review tuần 2 ở trạng thái "Đã nộp"
