Feature: Nhật ký buổi tập và check-in ngày của học viên
  # spec: docs/agentic-workflow/specs/2026-12-14-f12-nhat-ky-checkin.md
  Là học viên của Duobexiuuu Coaching
  Tôi muốn ghi từng set, RIR thực tế, trạng thái buổi và check-in mỗi ngày, được lưu ngay lên máy chủ
  Để đổi thiết bị không mất số liệu, biết lần trước tập bao nhiêu và coach theo dõi đúng tiến độ

  Background:
    Given học viên "Phạm Hoàng Quân" đã đăng nhập
    And hôm nay là "23/11/2026" theo giờ Việt Nam
    And học viên đó có phase "Phase 1" đang chạy từ "16/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull", thứ Năm tập "Legs", thứ Bảy tập "Upper"
    And buổi "Push" của phase đó có 5 bài, bài đầu là "Incline dumbbell press" 3 set 8–10 reps

  # ---------- Buổi và ngày ghi được nhật ký ----------

  @BR-f12-nhat-ky-checkin-001
  Rule: Nhật ký chỉ ghi cho buổi dự kiến của một ngày trong lịch của học viên, kể cả buổi đã dời tới ngày đó

    @api
    Scenario: Ghi nhật ký cho buổi dự kiến của ngày
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "16/11/2026" có set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Buổi đã dời được ghi vào ngày mới
      Given buổi "Push" thứ Hai "23/11/2026" đã được dời sang thứ Tư "25/11/2026"
      And hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "25/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "25/11/2026" có set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Ngày nghỉ không ghi được nhật ký tập bù
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "18/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì ngày "18/11/2026" không có buổi tập
      And ngày "18/11/2026" không có nhật ký

    @api
    Scenario: Ngày gốc của buổi đã dời không ghi được nhật ký
      Given buổi "Push" thứ Hai "23/11/2026" đã được dời sang thứ Tư "25/11/2026"
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì ngày "23/11/2026" không có buổi tập
      And ngày "23/11/2026" không có nhật ký

  @BR-f12-nhat-ky-checkin-002
  Rule: Không ghi nhật ký cho buổi có ngày sau hôm nay theo giờ Việt Nam

    @api
    Scenario: Ghi bù nhật ký cho buổi đã qua
      Given hôm nay là "17/11/2026" theo giờ Việt Nam
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "16/11/2026" có set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Vừa qua nửa đêm giờ Việt Nam thì ghi được buổi của ngày mới
      Given bây giờ là "23/11/2026 00:05" theo giờ Việt Nam
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có 1 set

    @api
    Scenario: Trước nửa đêm giờ Việt Nam chưa ghi được buổi của ngày mai
      Given bây giờ là "22/11/2026 23:59" theo giờ Việt Nam
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì ngày "23/11/2026" chưa tới
      And ngày "23/11/2026" không có nhật ký

    @api
    Scenario: Không ghi nhật ký cho buổi ngày mai
      Given buổi "Pull" của phase đó có bài "Lat pulldown"
      When học viên ghi set 1 của bài "Lat pulldown" ngày "24/11/2026" là 50 kg × 10 reps
      Then học viên bị từ chối vì ngày "24/11/2026" chưa tới
      And ngày "24/11/2026" không có nhật ký

  @BR-f12-nhat-ky-checkin-003
  Rule: Nhật ký mới chỉ tạo được cho buổi của phase Đang chạy

    @api
    Scenario: Phase đang chạy thì tạo được nhật ký mới
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then buổi "Push" ngày "23/11/2026" có nhật ký

    @api
    Scenario Outline: Phase không đang chạy thì không ghi được set cho buổi chưa có nhật ký
      Given <trang_thai_phase>
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì phase không đang chạy
      And ngày "16/11/2026" không có nhật ký

      # F14: phase Đã kết thúc từ chối với lý do riêng — dòng "đã kết thúc" chuyển sang Rule @BR-f14-chinh-hanh-vi-nho-002
      Examples:
        | trang_thai_phase                               |
        | phase "Phase 1" đã tạm dừng từ "20/11/2026"    |

    @api
    Scenario: Phase tạm dừng thì không bỏ buổi được buổi chưa có nhật ký
      Given phase "Phase 1" đã tạm dừng từ "20/11/2026"
      When học viên bỏ buổi "Push" ngày "16/11/2026"
      Then học viên bị từ chối vì phase không đang chạy
      And ngày "16/11/2026" không có nhật ký

    @api
    Scenario: Phase tạm dừng thì không lưu dở được buổi chưa có nhật ký
      Given phase "Phase 1" đã tạm dừng từ "20/11/2026"
      When học viên lưu dở buổi "Push" ngày "16/11/2026"
      Then học viên bị từ chối vì phase không đang chạy
      And ngày "16/11/2026" không có nhật ký

  @BR-f12-nhat-ky-checkin-004
  Rule: Phase ở trạng thái Tạm dừng hoặc Đã kết thúc không chặn việc sửa nhật ký đã có của phase đó

    @api
    Scenario Outline: Sửa nhật ký đã có khi phase không còn chạy
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Lưu dở" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      And <trang_thai_phase>
      When học viên ghi set 2 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 9 reps
      Then nhật ký buổi "Push" ngày "16/11/2026" có 2 set

      Examples:
        | trang_thai_phase                               |
        | phase "Phase 1" đã tạm dừng từ "20/11/2026"    |
        | phase "Phase 1" đã kết thúc ngày "21/11/2026"  |

  @BR-f12-nhat-ky-checkin-005
  Rule: Học viên có trạng thái coaching Đã kết thúc không ghi và không sửa nhật ký, vẫn xem được nhật ký đã có

    @api
    Scenario: Học viên tạm dừng coaching vẫn ghi được nhật ký
      Given học viên đó có trạng thái coaching Tạm dừng
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có 1 set

    @api
    Scenario: Học viên đã kết thúc coaching không sửa được nhật ký
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      And học viên đó có trạng thái coaching Đã kết thúc
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 28 kg × 10 reps
      Then học viên bị từ chối vì đã kết thúc coaching
      And nhật ký buổi "Push" ngày "16/11/2026" có set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Học viên đã kết thúc coaching vẫn xem lại được nhật ký
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      And học viên đó có trạng thái coaching Đã kết thúc
      When học viên xem nhật ký buổi "Push" ngày "16/11/2026"
      Then học viên thấy set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

  @BR-f12-nhat-ky-checkin-006
  Rule: Học viên có trạng thái coaching Đã kết thúc không ghi và không sửa check-in, vẫn xem được check-in đã có

    @api
    Scenario: Học viên tạm dừng coaching vẫn check-in được
      Given học viên đó có trạng thái coaching Tạm dừng
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg

    @api
    Scenario: Học viên đã kết thúc coaching không check-in được
      Given học viên đó có trạng thái coaching Đã kết thúc
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then học viên bị từ chối vì đã kết thúc coaching
      And ngày "23/11/2026" không có check-in

  @BR-f12-nhat-ky-checkin-007
  Rule: Nhật ký giữ chỉ tiêu buổi theo phiên bản giáo án có hiệu lực ở ngày gốc của buổi tại thời điểm nhật ký được tạo; phiên bản phát hành sau đó không đổi chỉ tiêu của nhật ký đã có

    @api
    Scenario: Phiên bản phát hành sau khi ghi không đổi chỉ tiêu của nhật ký
      Given bây giờ là "23/11/2026 08:00" theo giờ Việt Nam
      And học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      And bây giờ là "23/11/2026 10:00" theo giờ Việt Nam
      And coach phát hành bản mới của phase "Phase 1" hiệu lực từ "23/11/2026" đổi bài "Incline dumbbell press" thành 5 set 6 reps
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then chỉ tiêu bài "Incline dumbbell press" trong nhật ký là 3 set 8–10 reps

    @api
    Scenario: Phiên bản mới bỏ bài không làm mất bài trong nhật ký đã có
      Given buổi "Push" của phase đó có bài thứ 4 là "Pec deck"
      And học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      And coach phát hành bản mới của phase "Phase 1" hiệu lực từ "23/11/2026" bỏ bài "Pec deck" khỏi buổi "Push"
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then chỉ tiêu trong nhật ký vẫn có bài "Pec deck"

    @api
    Scenario: Nhật ký tạo sau khi phiên bản mới có hiệu lực theo phiên bản mới
      Given coach đã phát hành bản mới của phase "Phase 1" hiệu lực từ "23/11/2026" đổi bài "Incline dumbbell press" thành 5 set 6 reps
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 30 kg × 6 reps
      Then chỉ tiêu bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" là 5 set 6 reps

    @api
    Scenario: Buổi dời giữ chỉ tiêu của phiên bản ở ngày gốc
      Given buổi "Push" thứ Hai "23/11/2026" đã được dời sang thứ Tư "25/11/2026"
      And coach đã phát hành bản mới của phase "Phase 1" hiệu lực từ "24/11/2026" đổi bài "Incline dumbbell press" thành 5 set 6 reps
      And hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "25/11/2026" là 26 kg × 10 reps
      Then chỉ tiêu bài "Incline dumbbell press" trong nhật ký ngày "25/11/2026" là 3 set 8–10 reps

  # ---------- Ghi set ----------

  @BR-f12-nhat-ky-checkin-008
  Rule: Kg của set là số từ 0 đến 500, tối đa 2 chữ số thập phân

    @api
    Scenario Outline: Kg hợp lệ được lưu
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là <kg> kg × 10 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có set 1 của bài "Incline dumbbell press" là <kg> kg × 10 reps

      Examples:
        | kg   |
        | 26   |
        | 22,5 |
        | 0    |

    @api
    Scenario Outline: Kg ngoài khoảng bị từ chối
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là <kg> kg × 10 reps
      Then học viên bị từ chối vì kg không hợp lệ
      And ngày "23/11/2026" không có nhật ký

      Examples:
        | kg     |
        | -5     |
        | 501    |
        | 22,555 |

  @BR-f12-nhat-ky-checkin-009
  Rule: Reps của set là số nguyên từ 0 đến 100

    @api
    Scenario Outline: Reps hợp lệ được lưu
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × <reps> reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có set 1 của bài "Incline dumbbell press" là 26 kg × <reps> reps

      Examples:
        | reps |
        | 10   |
        | 0    |

    @api
    Scenario Outline: Reps không hợp lệ bị từ chối
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × <reps> reps
      Then học viên bị từ chối vì reps không hợp lệ
      And ngày "23/11/2026" không có nhật ký

      Examples:
        | reps |
        | -1   |
        | 8,5  |
        | 101  |

  @BR-f12-nhat-ky-checkin-010
  Rule: Set ghi phải có reps; kg được để trống cho bài không dùng tạ

    @api
    Scenario: Set không có kg vẫn được lưu cho bài không dùng tạ
      Given buổi "Push" của phase đó có bài "Chống đẩy"
      When học viên ghi set 1 của bài "Chống đẩy" ngày "23/11/2026" là 15 reps không có kg
      Then nhật ký buổi "Push" ngày "23/11/2026" có set 1 của bài "Chống đẩy" là 15 reps không có kg

    @api
    Scenario: Set không có reps bị từ chối
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg không có reps
      Then học viên bị từ chối vì set phải có reps
      And ngày "23/11/2026" không có nhật ký

  @BR-f12-nhat-ky-checkin-011
  Rule: Mỗi set được lưu lên máy chủ ngay khi học viên ghi, không chờ hoàn thành buổi; thiết bị khác của học viên thấy đúng các set đã lưu

    @api
    Scenario: Set đã ghi có ngay trên máy chủ khi buổi còn dở
      Given học viên đã ghi set cho 3 trong 5 bài của buổi "Push" ngày "23/11/2026"
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026" trên một thiết bị khác
      Then học viên thấy đủ các set của 3 bài đã ghi
      And nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở"

    @web
    Scenario: Học viên ghi set trên điện thoại rồi mở máy tính vẫn thấy
      Given học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps trên điện thoại
      When học viên mở nhật ký buổi "Push" hôm nay trên máy tính
      Then học viên thấy set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Lần lưu sau của cùng một set thắng
      Given điện thoại đã lưu set 3 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 9 reps
      When máy tính lưu set 3 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 8 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có set 3 của bài "Incline dumbbell press" là 26 kg × 8 reps

  @BR-f12-nhat-ky-checkin-012
  Rule: Mỗi bài ghi được tối đa 10 set, không phụ thuộc số set chỉ tiêu

    @api
    Scenario: Ghi nhiều set hơn chỉ tiêu
      Given học viên đã ghi 3 set của bài "Incline dumbbell press" ngày "23/11/2026"
      When học viên ghi set 4 của bài "Incline dumbbell press" ngày "23/11/2026" là 24 kg × 8 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có 4 set của bài "Incline dumbbell press"

    @api
    Scenario: Ghi ít set hơn chỉ tiêu
      Given học viên đã ghi 2 set của bài "Incline dumbbell press" ngày "23/11/2026"
      When học viên hoàn thành buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" có 2 set của bài "Incline dumbbell press"

    @api
    Scenario: Không ghi được set thứ 11 của một bài
      Given học viên đã ghi 10 set của bài "Incline dumbbell press" ngày "23/11/2026"
      When học viên ghi set 11 của bài "Incline dumbbell press" ngày "23/11/2026" là 20 kg × 8 reps
      Then học viên bị từ chối vì mỗi bài tối đa 10 set
      And nhật ký buổi "Push" ngày "23/11/2026" có 10 set của bài "Incline dumbbell press"

  @BR-f12-nhat-ky-checkin-013
  Rule: Học viên xoá được set đã ghi; set đã xoá không còn trong nhật ký

    @api
    Scenario: Xoá một set đã ghi
      Given học viên đã ghi bài "Incline dumbbell press" ngày "23/11/2026" gồm 26 kg × 10, 26 kg × 9, 26 kg × 8
      When học viên xoá set 2 của bài "Incline dumbbell press" ngày "23/11/2026"
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" còn set 1 và set 3
      And volume bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" là "468 kg"

  @BR-f12-nhat-ky-checkin-014
  Rule: Chỉ ghi được set cho bài có trong chỉ tiêu của nhật ký

    @api
    Scenario: Ghi set cho bài thứ tư của buổi
      Given buổi "Push" của phase đó có bài thứ 4 là "Pec deck"
      When học viên ghi set 1 của bài "Pec deck" ngày "23/11/2026" là 55 kg × 15 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" có set 1 của bài "Pec deck" là 55 kg × 15 reps

    @api
    Scenario: Không ghi được bài ngoài buổi
      When học viên ghi set 1 của bài "Barbell squat" ngày "23/11/2026" là 80 kg × 5 reps
      Then học viên bị từ chối vì bài không có trong buổi
      And ngày "23/11/2026" không có nhật ký

  # ---------- RIR thực tế và ghi chú ----------

  @BR-f12-nhat-ky-checkin-015
  Rule: RIR thực tế ghi theo bài, nhận một trong các giá trị 0, 1, 2, 3, 4+ và được để trống

    @api
    Scenario: Ghi RIR thực tế cho một bài
      Given học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      When học viên ghi RIR thực tế "1" cho bài "Incline dumbbell press" ngày "23/11/2026"
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" có RIR thực tế "1"

    @api
    Scenario: Bài không có RIR thực tế vẫn được ghi
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" chưa có RIR thực tế

  @BR-f12-nhat-ky-checkin-016
  Rule: Ghi chú của nhật ký ghi theo bài và được để trống; nhật ký không có ghi chú chung cho cả buổi

    @api
    Scenario: Ghi chú gắn với đúng bài
      Given học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      When học viên ghi chú "vai hơi đau" cho bài "Incline dumbbell press" ngày "23/11/2026"
      Then ghi chú "vai hơi đau" gắn với bài "Incline dumbbell press" và các bài khác của buổi không có ghi chú

    @api
    Scenario: Bài không có ghi chú vẫn được ghi
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" không có ghi chú

  # ---------- Trạng thái buổi ----------

  @BR-f12-nhat-ky-checkin-017
  Rule: Mỗi nhật ký có đúng một trạng thái Lưu dở, Hoàn thành hoặc Bỏ buổi; buổi dự kiến chưa có nhật ký ở trạng thái Chưa ghi

    @api
    Scenario: Buổi chưa ghi gì ở trạng thái Chưa ghi
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then buổi "Push" ngày "23/11/2026" ở trạng thái "Chưa ghi"

    @api
    Scenario: Buổi đã hoàn thành chỉ ở trạng thái Hoàn thành
      Given học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      When học viên hoàn thành buổi "Push" ngày "23/11/2026"
      Then buổi "Push" ngày "23/11/2026" chỉ ở trạng thái "Hoàn thành"

  @BR-f12-nhat-ky-checkin-018
  Rule: Ghi set đầu tiên cho buổi Chưa ghi tạo nhật ký ở trạng thái Lưu dở

    @api
    Scenario: Set đầu tiên tạo nhật ký Lưu dở
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở" với tiến độ "1/5 bài"

  @BR-f12-nhat-ky-checkin-019
  Rule: Buổi chỉ chuyển sang Hoàn thành khi có ít nhất một set đã ghi; được hoàn thành khi chưa ghi đủ mọi bài

    @api
    Scenario: Hoàn thành buổi khi mới ghi 3 trong 5 bài
      Given học viên đã ghi set cho 3 trong 5 bài của buổi "Push" ngày "23/11/2026"
      When học viên hoàn thành buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Hoàn thành"

    @api
    Scenario: Không hoàn thành được buổi chưa có set nào
      Given nhật ký buổi "Push" ngày "23/11/2026" đang "Lưu dở" chưa có set
      When học viên hoàn thành buổi "Push" ngày "23/11/2026"
      Then học viên bị từ chối vì buổi chưa có set nào
      And nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở"

  @BR-f12-nhat-ky-checkin-020
  Rule: Bỏ buổi xoá mọi set và RIR thực tế đã ghi của buổi, giữ ghi chú theo bài

    @api
    Scenario: Bỏ buổi đã có set
      Given học viên đã ghi bài "Incline dumbbell press" ngày "23/11/2026" gồm 26 kg × 10, 26 kg × 9, 26 kg × 8
      And bài "Incline dumbbell press" ngày "23/11/2026" có RIR thực tế "1" và ghi chú "đau gối"
      When học viên bỏ buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Bỏ buổi" và không còn set nào
      And bài "Incline dumbbell press" ngày "23/11/2026" chưa có RIR thực tế nhưng vẫn có ghi chú "đau gối"
      And volume bài "Incline dumbbell press" tuần 2 trong tiến độ phase của coach là "0 kg"

    @api
    Scenario: Bỏ buổi chưa ghi
      When học viên bỏ buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Bỏ buổi"

  @BR-f12-nhat-ky-checkin-021
  Rule: Ghi set vào buổi đang ở trạng thái Bỏ buổi chuyển buổi về Lưu dở

    @api
    Scenario: Ghi set vào buổi đã bỏ
      Given nhật ký buổi "Push" ngày "23/11/2026" đang "Bỏ buổi"
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở"

  @BR-f12-nhat-ky-checkin-022
  Rule: Thêm, sửa hoặc xoá set của buổi Hoàn thành giữ trạng thái Hoàn thành khi buổi vẫn còn ít nhất một set

    @api
    Scenario: Sửa kg của buổi đã hoàn thành
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 28 kg × 10 reps
      Then nhật ký buổi "Push" ngày "16/11/2026" ở trạng thái "Hoàn thành"

    @api
    Scenario: Xoá một trong nhiều set của buổi đã hoàn thành
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với 6 set, trong đó bài "Incline dumbbell press" có 3 set
      When học viên xoá set 1 của bài "Incline dumbbell press" ngày "16/11/2026"
      Then nhật ký buổi "Push" ngày "16/11/2026" ở trạng thái "Hoàn thành"

  @BR-f12-nhat-ky-checkin-023
  Rule: Buổi Hoàn thành không còn set nào chuyển về Lưu dở

    @api
    Scenario: Xoá set duy nhất của buổi đã hoàn thành
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      When học viên xoá set 1 của bài "Incline dumbbell press" ngày "16/11/2026"
      Then nhật ký buổi "Push" ngày "16/11/2026" ở trạng thái "Lưu dở"

  @BR-f12-nhat-ky-checkin-024
  Rule: Học viên đặt được trạng thái Lưu dở cho buổi đang Chưa ghi, Hoàn thành hoặc Bỏ buổi

    @api
    Scenario: Mở lại buổi đã hoàn thành
      Given nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps
      When học viên lưu dở buổi "Push" ngày "16/11/2026"
      Then nhật ký buổi "Push" ngày "16/11/2026" ở trạng thái "Lưu dở" với set 1 của bài "Incline dumbbell press" là 26 kg × 10 reps

    @api
    Scenario: Lưu dở buổi chưa ghi
      When học viên lưu dở buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở" và chưa có set

    @api
    Scenario: Mở lại buổi đã bỏ
      Given nhật ký buổi "Push" ngày "23/11/2026" đang "Bỏ buổi"
      When học viên lưu dở buổi "Push" ngày "23/11/2026"
      Then nhật ký buổi "Push" ngày "23/11/2026" ở trạng thái "Lưu dở"

  # ---------- Lần tập trước và volume ----------

  @BR-f12-nhat-ky-checkin-025
  Rule: Lần tập trước của một bài là các set của cùng bài trong thư viện ở nhật ký gần nhất có ngày trước ngày của buổi đang ghi và có ít nhất một set của bài đó, xét mọi phase của học viên

    @api
    Scenario: Lần trước là buổi gần nhất có set của bài
      Given buổi "Push" của phase đó có bài thứ 4 là "Pec deck"
      And học viên đã ghi bài "Pec deck" ngày "16/11/2026" gồm 55 kg × 14, 55 kg × 13
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then lần trước của bài "Pec deck" là ngày "16/11/2026": 55 kg × 14, 55 kg × 13

    @api
    Scenario: Bỏ qua buổi gần hơn không có set của bài
      Given buổi "Push" của phase đó có bài thứ 4 là "Pec deck"
      And hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đã ghi bài "Pec deck" ngày "16/11/2026" gồm 55 kg × 14, 55 kg × 13
      And học viên đã ghi buổi "Push" ngày "23/11/2026" không có set bài "Pec deck"
      When học viên xem nhật ký buổi "Push" ngày "30/11/2026"
      Then lần trước của bài "Pec deck" là ngày "16/11/2026": 55 kg × 14, 55 kg × 13

    @api
    Scenario: Lần trước lấy từ phase trước
      Given học viên đã ghi bài "Incline dumbbell press" ngày "16/11/2026" gồm 26 kg × 10
      And phase "Phase 1" đã kết thúc ngày "21/11/2026"
      And học viên đó có phase "Phase 2" đang chạy từ "23/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" của phase đó có 5 bài, bài đầu là "Incline dumbbell press" 3 set 8–10 reps
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then lần trước của bài "Incline dumbbell press" là ngày "16/11/2026": 26 kg × 10

    @api
    Scenario: Bài chưa ghi trước ngày đang ghi không có lần trước, kể cả khi đã ghi ở ngày sau
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đã ghi bài "Incline dumbbell press" ngày "30/11/2026" gồm 28 kg × 10
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then bài "Incline dumbbell press" không có lần trước

  @BR-f12-nhat-ky-checkin-026
  Rule: Volume của một bài trong buổi bằng tổng kg × reps của các set có đủ cả kg và reps

    @api
    Scenario: Volume bài là tổng kg × reps
      Given học viên đã ghi bài "Incline dumbbell press" ngày "23/11/2026" gồm 26 kg × 9, 26 kg × 8, 26 kg × 8
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then volume bài "Incline dumbbell press" là "650 kg"

    @api
    Scenario: Set không có kg không tính volume
      Given buổi "Push" của phase đó có bài "Chống đẩy"
      And học viên đã ghi bài "Chống đẩy" ngày "23/11/2026" gồm 15 reps không có kg
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then volume bài "Chống đẩy" là "0 kg"

  @BR-f12-nhat-ky-checkin-027
  Rule: Tiến độ ghi của buổi là số bài có ít nhất một set đã ghi trên tổng số bài trong chỉ tiêu của nhật ký

    @api
    Scenario Outline: Tiến độ ghi theo số bài đã có set
      Given <da_ghi>
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then tiến độ ghi của buổi "Push" ngày "23/11/2026" là "<tien_do>"

      Examples:
        | da_ghi                                                                     | tien_do |
        | học viên đã ghi set cho 3 trong 5 bài của buổi "Push" ngày "23/11/2026"    | 3/5 bài |
        | học viên chưa ghi gì cho buổi "Push" ngày "23/11/2026"                     | 0/5 bài |

  # ---------- Check-in ngày ----------

  @BR-f12-nhat-ky-checkin-028
  Rule: Không check-in cho ngày sau hôm nay theo giờ Việt Nam

    @api
    Scenario: Check-in lúc 23:59 cho chính ngày đó
      Given bây giờ là "23/11/2026 23:59" theo giờ Việt Nam
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg

    @api
    Scenario: Không check-in cho ngày tương lai
      When học viên check-in ngày "25/11/2026" với cân nặng "72,2" kg
      Then học viên bị từ chối vì ngày "25/11/2026" chưa tới
      And ngày "25/11/2026" không có check-in

  @BR-f12-nhat-ky-checkin-029
  Rule: Mỗi học viên có tối đa một check-in cho mỗi ngày; lưu lại check-in của ngày đã có thay toàn bộ giá trị cũ bằng giá trị của lần lưu mới, chỉ số để trống ở lần lưu mới thành chưa nhập

    @api
    Scenario: Lưu lại check-in cùng ngày cập nhật bản đã có
      Given học viên đã check-in ngày "23/11/2026" với cân nặng "72,2" kg và "4.210" bước
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg và "10.900" bước
      Then học viên có đúng một check-in ngày "23/11/2026" với "10.900" bước

    @api
    Scenario: Chỉ số để trống khi lưu lại thành chưa nhập
      Given học viên đã check-in ngày "23/11/2026" với cân nặng "72,2" kg và ngủ "7" giờ
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg và chưa nhập giờ ngủ

    @web
    Scenario: Học viên check-in hôm nay rồi sửa cân nặng
      Given học viên đã check-in hôm nay với cân nặng "72,2" kg
      When học viên sửa cân nặng check-in hôm nay thành "72,0" kg
      Then học viên có đúng một check-in hôm nay với cân nặng "72,0" kg

  @BR-f12-nhat-ky-checkin-030
  Rule: Điểm tuân thủ tập và điểm tuân thủ ăn là số nguyên từ 1 đến 10

    @api
    Scenario Outline: Điểm tuân thủ hợp lệ được lưu
      When học viên check-in ngày "23/11/2026" với tuân thủ tập "<diem>"
      Then check-in ngày "23/11/2026" có tuân thủ tập "<diem>"

      Examples:
        | diem |
        | 1    |
        | 8    |
        | 10   |

  @BR-f12-nhat-ky-checkin-031
  Rule: Cân nặng check-in là số từ 20 đến 300 kg, tối đa 2 chữ số thập phân

    @api
    Scenario: Cân nặng hợp lệ được lưu
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg

    @api
    Scenario Outline: Cân nặng ngoài khoảng bị từ chối
      When học viên check-in ngày "23/11/2026" với cân nặng "<can>" kg
      Then học viên bị từ chối vì cân nặng không hợp lệ
      And ngày "23/11/2026" không có check-in

      Examples:
        | can |
        | 0   |
        | 301 |

  @BR-f12-nhat-ky-checkin-032
  Rule: Số giờ ngủ check-in là số từ 0 đến 24, tối đa 2 chữ số thập phân

    @api
    Scenario Outline: Giờ ngủ hợp lệ được lưu
      When học viên check-in ngày "23/11/2026" với ngủ "<gio>" giờ
      Then check-in ngày "23/11/2026" có ngủ "<gio>" giờ

      Examples:
        | gio |
        | 7,5 |
        | 0   |

    @api
    Scenario: Giờ ngủ quá 24 bị từ chối
      When học viên check-in ngày "23/11/2026" với ngủ "25" giờ
      Then học viên bị từ chối vì giờ ngủ không hợp lệ
      And ngày "23/11/2026" không có check-in

  @BR-f12-nhat-ky-checkin-033
  Rule: Số bước check-in là số nguyên từ 0 đến 100.000

    @api
    Scenario: Số bước hợp lệ được lưu
      When học viên check-in ngày "23/11/2026" với "4.210" bước
      Then check-in ngày "23/11/2026" có "4.210" bước

    @api
    Scenario Outline: Số bước không hợp lệ bị từ chối
      When học viên check-in ngày "23/11/2026" với "<buoc>" bước
      Then học viên bị từ chối vì số bước không hợp lệ
      And ngày "23/11/2026" không có check-in

      Examples:
        | buoc    |
        | 3.150,5 |
        | 100.001 |

  @BR-f12-nhat-ky-checkin-034
  Rule: Vòng eo check-in là số từ 30 đến 300 cm, tối đa 2 chữ số thập phân

    @api
    Scenario: Vòng eo hợp lệ được lưu
      When học viên check-in ngày "23/11/2026" với vòng eo "78,5" cm
      Then check-in ngày "23/11/2026" có vòng eo "78,5" cm

    @api
    Scenario: Vòng eo quá nhỏ bị từ chối
      When học viên check-in ngày "23/11/2026" với vòng eo "10" cm
      Then học viên bị từ chối vì vòng eo không hợp lệ
      And ngày "23/11/2026" không có check-in

  @BR-f12-nhat-ky-checkin-035
  Rule: Check-in phải có ít nhất một trong các chỉ số cân nặng, bước, giờ ngủ, tuân thủ tập, tuân thủ ăn, vòng eo; từng chỉ số đều được để trống

    @api
    Scenario Outline: Check-in chỉ với một chỉ số
      When học viên check-in ngày "23/11/2026" với <chi_so> "<gia_tri>"
      Then check-in ngày "23/11/2026" có <chi_so> "<gia_tri>" và các chỉ số khác chưa nhập

      Examples:
        | chi_so      | gia_tri |
        | cân nặng    | 72,2    |
        | tuân thủ ăn | 8       |

    @api
    Scenario Outline: Check-in không có chỉ số nào bị từ chối
      When học viên check-in ngày "23/11/2026" <noi_dung>
      Then học viên bị từ chối vì check-in chưa có chỉ số nào
      And ngày "23/11/2026" không có check-in

      Examples:
        | noi_dung                             |
        | chỉ với ghi chú "ăn ngoài"           |
        | không có chỉ số và không có ghi chú  |

  @BR-f12-nhat-ky-checkin-036
  Rule: Check-in của ngày đã có nhật ký cho biết buổi tập thực tế là tên buổi và trạng thái của nhật ký cùng ngày

    @api
    Scenario Outline: Buổi thực tế lấy từ nhật ký cùng ngày
      Given nhật ký buổi "Push" ngày "23/11/2026" đang "<trang_thai>"
      When học viên xem check-in ngày "23/11/2026"
      Then buổi tập thực tế của ngày "23/11/2026" là "<buoi_thuc_te>"

      Examples:
        | trang_thai | buoi_thuc_te   |
        | Hoàn thành | Push, hoàn thành |
        | Lưu dở     | Push, lưu dở     |
        | Bỏ buổi    | Push, bỏ buổi    |

  @BR-f12-nhat-ky-checkin-044
  Rule: Check-in của ngày chưa có nhật ký cho biết buổi dự kiến theo lịch kèm "chưa ghi nhật ký", hoặc ngày nghỉ khi ngày đó không có buổi dự kiến

    @api
    Scenario Outline: Buổi thực tế theo lịch khi chưa có nhật ký
      Given hôm nay là "<ngay>" theo giờ Việt Nam
      When học viên xem check-in ngày "<ngay>"
      Then buổi tập thực tế của ngày "<ngay>" là "<buoi_thuc_te>"

      Examples:
        | ngay       | buoi_thuc_te             |
        | 23/11/2026 | Push, chưa ghi nhật ký   |
        | 25/11/2026 | ngày nghỉ                |

  @BR-f12-nhat-ky-checkin-037
  Rule: Việc học viên chưa có phase, hoặc phase của học viên đang ở bất kỳ trạng thái nào, không chặn check-in

    @api
    Scenario Outline: Check-in khi phase không đang chạy
      Given <trang_thai_phase>
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg

      Examples:
        | trang_thai_phase                               |
        | phase "Phase 1" đã tạm dừng từ "20/11/2026"    |
        | phase "Phase 1" đã kết thúc ngày "21/11/2026"  |

    @api
    Scenario: Học viên chưa có phase nào vẫn check-in được
      Given học viên "Lê Thu Hà" chưa có phase nào được phát hành
      When học viên "Lê Thu Hà" check-in ngày "23/11/2026" với cân nặng "58,0" kg
      Then học viên "Lê Thu Hà" có check-in ngày "23/11/2026" với cân nặng "58,0" kg

    @api
    Scenario: Ngày giữa hai phase vẫn check-in được
      Given phase "Phase 1" đã kết thúc ngày "21/11/2026"
      And học viên đó có phase "Phase 2" đã lên lịch bắt đầu "30/11/2026"
      When học viên check-in ngày "23/11/2026" với cân nặng "72,2" kg
      Then check-in ngày "23/11/2026" có cân nặng "72,2" kg

  # ---------- Sửa ngày đã qua ----------

  @BR-f12-nhat-ky-checkin-038
  Rule: Thời gian đã trôi qua không chặn việc sửa nhật ký của ngày đã qua; tiến độ phase coach xem tính lại theo số mới

    @api
    Scenario: Sửa kg set tuần trước làm đổi volume coach thấy
      Given học viên đã ghi bài "Incline dumbbell press" ngày "16/11/2026" gồm 26 kg × 10
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 28 kg × 10 reps
      Then volume bài "Incline dumbbell press" tuần 1 trong tiến độ phase của coach là "280 kg"

  @BR-f12-nhat-ky-checkin-039
  Rule: Thời gian đã trôi qua không chặn việc ghi mới hoặc sửa check-in của ngày đã qua

    @api
    Scenario: Ghi bù check-in ngày đã qua
      When học viên check-in ngày "20/11/2026" với cân nặng "72,4" kg
      Then check-in ngày "20/11/2026" có cân nặng "72,4" kg

    @api
    Scenario: Sửa check-in cũ làm đổi trung bình coach thấy
      Given học viên đã check-in cân nặng "72,0" kg ngày "17/11/2026" và "72,0" kg ngày "18/11/2026"
      When học viên check-in ngày "18/11/2026" với cân nặng "73,0" kg
      Then cân nặng trung bình tuần 1 trong tiến độ phase của coach là "72,5 kg"

  # ---------- Việc còn thiếu hôm nay và trạng thái tập theo ngày ----------

  @BR-f12-nhat-ky-checkin-040
  Rule: Việc còn thiếu hôm nay có nhật ký buổi hôm nay khi hôm nay có buổi dự kiến và nhật ký buổi đó đang Chưa ghi hoặc Lưu dở, kèm tiến độ ghi

    @api
    Scenario Outline: Nhật ký hôm nay còn thiếu
      Given <da_ghi>
      When học viên xem việc còn thiếu hôm nay
      Then việc còn thiếu có nhật ký buổi "Push" với tiến độ "<tien_do>"

      Examples:
        | da_ghi                                                                  | tien_do |
        | học viên chưa ghi gì cho buổi "Push" ngày "23/11/2026"                  | 0/5 bài |
        | học viên đã ghi set cho 3 trong 5 bài của buổi "Push" ngày "23/11/2026" | 3/5 bài |

    @api
    Scenario Outline: Nhật ký hôm nay đã xong thì không còn thiếu
      Given nhật ký buổi "Push" ngày "23/11/2026" đang "<trang_thai>"
      When học viên xem việc còn thiếu hôm nay
      Then việc còn thiếu không có nhật ký buổi

      Examples:
        | trang_thai |
        | Hoàn thành |
        | Bỏ buổi    |

    @api
    Scenario: Ngày nghỉ không có việc nhật ký
      Given hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên xem việc còn thiếu hôm nay
      Then việc còn thiếu không có nhật ký buổi

  @BR-f12-nhat-ky-checkin-041
  Rule: Việc còn thiếu hôm nay có check-in hôm nay khi học viên chưa check-in ngày hôm nay

    @api
    Scenario: Chưa check-in hôm nay
      Given hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên xem việc còn thiếu hôm nay
      Then việc còn thiếu có check-in hôm nay

    @api
    Scenario: Đã check-in một phần thì không còn thiếu
      Given học viên đã check-in ngày "23/11/2026" với cân nặng "72,2" kg
      When học viên xem việc còn thiếu hôm nay
      Then việc còn thiếu không có check-in hôm nay

    @web
    Scenario: Học viên thấy việc còn thiếu rồi check-in
      Given học viên chưa check-in hôm nay
      When học viên check-in hôm nay với cân nặng "72,2" kg
      Then việc còn thiếu hôm nay không có check-in hôm nay

  @BR-f12-nhat-ky-checkin-042
  Rule: Bước chân hôm nay là số bước trong check-in hôm nay, so với chỉ tiêu bước tối thiểu của ngày: còn lại bằng chỉ tiêu tối thiểu trừ số bước (không nhỏ hơn 0), tỉ lệ đạt bằng số bước chia chỉ tiêu tối thiểu (tối đa 100%)

    @api
    Scenario Outline: Bước chân hôm nay so với chỉ tiêu
      Given phase "Phase 1" có chỉ tiêu bước "8.000" đến "10.000"
      And <check_in>
      When học viên xem bước chân hôm nay
      Then bước chân hôm nay là "<buoc>", còn "<con_lai>", đạt "<ti_le>"

      Examples:
        | check_in                                                        | buoc  | con_lai | ti_le |
        | học viên đã check-in ngày "23/11/2026" với "3.150" bước         | 3.150 | 4.850   | 39%   |
        | học viên đã check-in ngày "23/11/2026" với "9.000" bước         | 9.000 | 0       | 100%  |
        | học viên chưa check-in hôm nay                                  | 0     | 8.000   | 0%    |

    @api
    Scenario: Phase không có chỉ tiêu bước
      Given phase "Phase 1" không có chỉ tiêu bước
      And học viên đã check-in ngày "23/11/2026" với "5.000" bước
      When học viên xem bước chân hôm nay
      Then bước chân hôm nay là "5.000" và không có số bước còn lại

  @BR-f12-nhat-ky-checkin-043
  Rule: Mỗi ngày có buổi dự kiến trong lịch của học viên mang trạng thái tập theo nhật ký của ngày đó: Đã tập, Lưu dở, Bỏ buổi hoặc Chưa tập

    @api
    Scenario: Trạng thái tập từng ngày của tuần
      Given hôm nay là "22/11/2026" theo giờ Việt Nam
      And nhật ký buổi "Push" ngày "16/11/2026" đang "Hoàn thành"
      And nhật ký buổi "Pull" ngày "17/11/2026" đang "Lưu dở"
      And nhật ký buổi "Legs" ngày "19/11/2026" đang "Bỏ buổi"
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then trạng thái tập của các ngày là:
        | ngay       | trang_thai |
        | 16/11/2026 | Đã tập     |
        | 17/11/2026 | Lưu dở     |
        | 19/11/2026 | Bỏ buổi    |
        | 21/11/2026 | Chưa tập   |

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f12-nhat-ky-checkin-001
  Rule: Học viên chỉ ghi, sửa và xem nhật ký, check-in của chính mình; tài khoản coach không dùng được chức năng ghi nhật ký, check-in dành cho học viên

    @api
    Scenario: Học viên không xem được nhật ký của học viên khác
      Given học viên "Lê Thu Hà" có phase "Phase 1" đang chạy từ "16/11/2026", 4 tuần, thứ Tư tập "Push"
      And học viên "Lê Thu Hà" đã ghi nhật ký buổi "Push" ngày "18/11/2026"
      When học viên "Phạm Hoàng Quân" xem nhật ký ngày "18/11/2026"
      Then học viên "Phạm Hoàng Quân" không thấy nhật ký nào ngày "18/11/2026"

    @api
    Scenario: Học viên không ghi được set vào buổi của học viên khác
      Given học viên "Lê Thu Hà" có phase "Phase 1" đang chạy từ "16/11/2026", 4 tuần, thứ Tư tập "Push"
      When học viên "Phạm Hoàng Quân" ghi set 1 của bài "Incline dumbbell press" ngày "18/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì ngày "18/11/2026" không có buổi tập
      And học viên "Lê Thu Hà" không có nhật ký ngày "18/11/2026"

    @api
    Scenario: Học viên không xem được check-in của học viên khác
      Given học viên "Lê Thu Hà" đã check-in ngày "23/11/2026" với cân nặng "58,0" kg
      When học viên "Phạm Hoàng Quân" xem check-in ngày "23/11/2026"
      Then học viên "Phạm Hoàng Quân" không thấy cân nặng "58,0" kg

    @api
    Scenario: Tài khoản coach không check-in được
      Given coach "Duobexiuuu" đã đăng nhập
      When coach check-in ngày "23/11/2026" với cân nặng "72,2" kg bằng chức năng của học viên
      Then coach bị từ chối

  @NFR-f12-nhat-ky-checkin-002
  Rule: Dữ liệu trả cho học viên trong nhật ký và check-in không chứa ghi chú nội bộ của coach

    @api
    Scenario: Nhật ký học viên nhận không có ghi chú nội bộ
      Given học viên đó có ghi chú hồ sơ nội bộ "Hay bỏ buổi chân"
      And phase "Phase 1" có Bản 2 với lý do sửa "Học viên kêu đau vai"
      When học viên xem nhật ký buổi "Push" ngày "23/11/2026"
      Then dữ liệu học viên nhận không chứa "Hay bỏ buổi chân", "Học viên kêu đau vai" hay người sửa phiên bản

  @NFR-f12-nhat-ky-checkin-003
  Rule: Lưu một set phản hồi dưới 300 ms ở p95; các API khác phía học viên p95 dưới 500 ms

    @ignore @chua-lam-f12
    @manual
    Scenario: Lưu set nhanh giữa các set
      Given học viên đang ghi buổi "Push" hôm nay trên điện thoại qua mạng 4G
      When học viên lưu liên tiếp 50 set
      Then 95% lần lưu phản hồi dưới 300 ms

  @NFR-f12-nhat-ky-checkin-004
  Rule: Hai thiết bị cùng ghi một buổi không bao giờ tạo hai nhật ký cho một buổi; hai lần lưu cùng một set thì lần lưu sau thắng; các set khác nhau ghi từ hai thiết bị đều được giữ

    @api
    Scenario: Hai thiết bị cùng ghi set đầu tiên của một buổi
      When học viên cùng lúc ghi set 1 của bài "Incline dumbbell press" từ điện thoại và set 2 từ máy tính cho buổi "Push" ngày "23/11/2026"
      Then buổi "Push" ngày "23/11/2026" có đúng một nhật ký với cả set 1 và set 2

  # ---------- F14 — chỉnh hành vi nhỏ sau chạy thử (spec: docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md) ----------

  @BR-f14-chinh-hanh-vi-nho-001
  Rule: Ghi chú theo bài chưa lưu được tự gửi lại ngay khi một lần ghi kế tiếp bất kỳ của nhật ký đó thành công, mang ghi chú mới nhất và RIR mới nhất máy chủ đã nhận

    @ignore @chua-lam-f14
    @manual
    Scenario: Ghi chú lưu lỗi được lưu ở lần ghi set kế tiếp
      Given học viên đã ghi set 1 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 10 reps
      And ghi chú "vai hơi đau" của bài "Incline dumbbell press" ngày "23/11/2026" lưu không thành công vì mất mạng
      When học viên ghi set 2 của bài "Incline dumbbell press" ngày "23/11/2026" là 26 kg × 9 reps
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" có ghi chú "vai hơi đau"

    @ignore @chua-lam-f14
    @manual
    Scenario: Gửi lại ghi chú không ghi đè RIR mới
      Given ghi chú "vai hơi đau" của bài "Incline dumbbell press" ngày "23/11/2026" lưu không thành công vì mất mạng
      When học viên ghi RIR thực tế "2" cho bài "Incline dumbbell press" ngày "23/11/2026"
      Then bài "Incline dumbbell press" trong nhật ký ngày "23/11/2026" có RIR thực tế "2" và ghi chú "vai hơi đau"

    @ignore @chua-lam-f14
    @manual
    Scenario: Lần ghi kế tiếp cũng lỗi thì ghi chú vẫn chờ
      Given ghi chú "vai hơi đau" của bài "Incline dumbbell press" ngày "23/11/2026" lưu không thành công vì mất mạng
      When lần ghi set kế tiếp của học viên cũng không thành công
      Then ghi chú "vai hơi đau" vẫn chưa được lưu và được gửi lại ở lần ghi thành công sau

  @BR-f14-chinh-hanh-vi-nho-002
  Rule: Ghi mới cho buổi chưa có nhật ký của phase Đã kết thúc bị từ chối với lý do riêng "Phase đã kết thúc, không ghi được buổi mới."

    @ignore @chua-lam-f14
    @api
    Scenario: Phase đã kết thúc thì không ghi được buổi mới, lý do là phase đã kết thúc
      Given phase "Phase 1" đã kết thúc ngày "21/11/2026"
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì phase đã kết thúc
      And ngày "16/11/2026" không có nhật ký

    @ignore @chua-lam-f14
    @api
    Scenario: Học viên đã kết thúc coaching thì lý do là đã kết thúc coaching
      Given phase "Phase 1" đã kết thúc ngày "21/11/2026"
      And học viên đó có trạng thái coaching Đã kết thúc
      When học viên ghi set 1 của bài "Incline dumbbell press" ngày "16/11/2026" là 26 kg × 10 reps
      Then học viên bị từ chối vì đã kết thúc coaching

    @ignore @chua-lam-f14
    @web
    Scenario: Học viên biết phase đã kết thúc khi mở buổi chưa ghi
      Given học viên có phase đã kết thúc hôm qua với một buổi chưa có nhật ký trước đó
      When học viên mở nhật ký của buổi đó
      Then học viên thấy "Phase đã kết thúc, không ghi được buổi mới."
