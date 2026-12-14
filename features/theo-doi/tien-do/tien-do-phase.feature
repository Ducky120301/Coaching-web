@api
Feature: Tiến độ phase của học viên
  # spec: docs/agentic-workflow/specs/2026-12-07-f08-dashboard-tien-do.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn xem chỉ tiêu so với thực tế theo từng tuần, so sánh với phase trước và các hoạt động gần đây của học viên
  Để quyết định có chỉnh giáo án không và biết học viên còn theo chương trình

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  # ---------- Buổi tập ----------

  @BR-f08-dashboard-tien-do-018
  Rule: Số buổi hoàn thành chỉ đếm buổi có nhật ký Hoàn thành

    Scenario: Buổi lưu dở và buổi bỏ không được tính là hoàn thành
      Given học viên "Hoàng Minh Đức" có tuần 1 của phase "Phase 2" đã xong với 3 buổi Hoàn thành, 1 buổi Lưu dở và 1 buổi Bỏ buổi
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then tuần 1 có 3 buổi hoàn thành

  @BR-f08-dashboard-tien-do-019
  Rule: Số buổi dự kiến là số buổi theo lịch tuần của phiên bản giáo án có hiệu lực từng ngày, tính tới hôm qua hoặc tới hết khoảng nếu khoảng đã qua; buổi đã dời vẫn là một buổi và buổi bỏ vẫn được đếm

    Scenario: Phase đang chạy đếm buổi dự kiến tới hôm qua
      Given hôm nay là "24/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 5 buổi mỗi tuần, đã hoàn thành 9 buổi trong 2 tuần đầu
      And phase đó có buổi dự kiến hôm nay
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then buổi hoàn thành của phase là "9/10"

    Scenario: Phiên bản mới bỏ một buổi thì tuần đó ít buổi dự kiến hơn
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 5 buổi mỗi tuần, có buổi thứ Sáu
      And Bản 2 của phase đó hiệu lực từ thứ Tư "18/11/2026" bỏ buổi thứ Sáu
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then tuần 2 có 4 buổi dự kiến

    Scenario: Buổi đã dời vẫn là một buổi dự kiến
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" 5 buổi mỗi tuần
      And buổi thứ Hai của tuần 1 được dời sang thứ Ba
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then tuần 1 có 5 buổi dự kiến

    Scenario: Phase đã kết thúc đếm đủ mọi tuần
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc, 4 tuần, 5 buổi mỗi tuần, đã hoàn thành 19 buổi
      When coach xem tiến độ phase "Phase 1" của học viên "Hoàng Minh Đức"
      Then buổi hoàn thành của phase là "19/20"

  # ---------- Check-in và volume ----------

  @BR-f08-dashboard-tien-do-020
  Rule: Trung bình của mỗi chỉ số check-in chỉ tính trên các ngày có giá trị, kèm số ngày có giá trị trên số ngày đã qua; khoảng không có ngày nào có giá trị thì không có trung bình

    Scenario: Tuần đã xong chỉ tính các ngày có nhập
      Given học viên "Hoàng Minh Đức" có tuần 1 đã xong, nhập cân nặng 72,5 / 72,8 / 72,6 / 72,9 / 72,7 kg ở 5 ngày, 2 ngày không nhập
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then cân nặng trung bình tuần 1 là "72,7 kg" trên "5/7 ngày"

    Scenario: Tuần đang chạy tính trên số ngày đã qua
      Given hôm nay là ngày thứ 3 của tuần 2
      And học viên "Hoàng Minh Đức" đã nhập cân nặng 2 ngày trong tuần 2
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then cân nặng trung bình tuần 2 tính trên "2/3 ngày"

    Scenario: Bước nhập 0 vẫn là một ngày có giá trị
      Given học viên "Hoàng Minh Đức" có tuần 1 đã xong, nhập bước 10.000 ở 2 ngày và 0 ở 1 ngày
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then bước trung bình tuần 1 là "6.667" trên "3/7 ngày"

    Scenario: Tuần không có ngày nào nhập thì không có trung bình
      Given học viên "Hoàng Minh Đức" có tuần 1 đã xong, không nhập ngủ ngày nào
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then ngủ trung bình tuần 1 là "—"

  @BR-f08-dashboard-tien-do-021
  Rule: Volume là tổng kg × reps của các set có đủ cả kg và reps, ở mọi buổi đã có nhật ký

    Scenario: Chỉ set có đủ kg và reps được tính
      Given học viên "Hoàng Minh Đức" ghi bài "Incline DB press" trong tuần 1 gồm 3 set 26 kg × 10 reps, 1 set 0 kg × 12 reps và 1 set 26 kg chưa có reps
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then volume bài "Incline DB press" tuần 1 là "780 kg"

    Scenario: Buổi lưu dở vẫn góp vào volume
      Given học viên "Hoàng Minh Đức" có buổi Lưu dở trong tuần 1 ghi bài "Lat pulldown" 2 set 20 kg × 10 reps
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then volume bài "Lat pulldown" tuần 1 là "400 kg"

  @BR-f08-dashboard-tien-do-022
  Rule: Thay đổi tiến triển của một bài chỉ được tính giữa các lần tập cùng một bài trong thư viện, khi cả hai bên đều có volume lớn hơn 0

    Scenario: Cùng một bài ở hai phase thì có thay đổi
      Given bài "Incline DB press" có volume mỗi tuần 620 kg ở phase "Phase 1" và 649 kg ở phase "Phase 2"
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then thay đổi volume bài "Incline DB press" là "+4,7%"

    Scenario Outline: Không có thay đổi khi không cùng bài hoặc một bên không có volume
      Given <tinh_huong>
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then bài "<bai>" không có thay đổi volume

      Examples:
        | tinh_huong                                                                     | bai              |
        | phase 1 tập "Incline DB press", phase 2 tập "Smith incline" (bài khác)          | Smith incline    |
        | bài "Cable fly" chỉ có ở phase 2                                                | Cable fly        |
        | bài "Push up" ở phase 1 chỉ có set 0 kg                                         | Push up          |

  # ---------- Chỉ tiêu và thực tế ----------

  @BR-f08-dashboard-tien-do-023
  Rule: Chỉ tiêu và thực tế của phase gồm mỗi tuần đã bắt đầu của phase, với chỉ tiêu lấy từ phiên bản giáo án có hiệu lực trong tuần đó

    Scenario: Phase đang chạy có các tuần đã bắt đầu
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" 8 tuần, đang ở ngày thứ 2 của tuần 3, đã nhập cân nặng 1 ngày trong tuần 3
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế có tuần 1, 2, 3, chưa có tuần 4 trở đi
      And cân nặng tuần 3 tính trên "1/2 ngày"

    Scenario: Chỉ tiêu buổi tập là số buổi dự kiến của tuần
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" 5 buổi mỗi tuần, tuần 1 đã xong
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu buổi tập của tuần 1 là 5 buổi

    Scenario: Phase đã kết thúc có mọi tuần
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" 4 tuần đã kết thúc
      When coach xem tiến độ phase "Phase 1" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế có tuần 1, 2, 3, 4

    Scenario: Chỉ tiêu theo phiên bản của từng tuần
      Given phase "Phase 2" của học viên "Hoàng Minh Đức" có chỉ tiêu bước 8.000–10.000
      And Bản 2 đổi chỉ tiêu bước thành 10.000–12.000 từ ngày đầu tuần 2
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu bước tuần 1 là "8.000–10.000" và tuần 2 là "10.000–12.000"

  @BR-f08-dashboard-tien-do-024
  Rule: Chỉ tiêu cân nặng được nêu nguyên văn như coach ghi và chỉ số tuân thủ không có chỉ tiêu; hai chỉ số này không được đánh giá đạt hay không đạt

    Scenario: Cân nặng và tuân thủ không được đánh giá
      Given phase "Phase 2" có chỉ tiêu cân nặng "Giảm 0,2–0,4 kg/tuần" và chỉ tiêu bước 10.000–12.000
      And tuần 1 học viên "Hoàng Minh Đức" có cân nặng trung bình 72,7 kg, bước trung bình 9.620, tuân thủ ăn trung bình 8,2
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế tuần 1 là:
        | chi_so      | chi_tieu               | thuc_te  |
        | Cân nặng TB | Giảm 0,2–0,4 kg/tuần   | 72,7 kg  |
        | Bước TB     | 10.000–12.000          | 9.620    |
        | Tuân thủ ăn | —                      | 8,2      |
      And cân nặng và tuân thủ ăn không có đánh giá đạt hay không đạt

  @BR-f08-dashboard-tien-do-025
  Rule: Chỉ số check-in mà phase không theo dõi không có trong chỉ tiêu và thực tế của phase đó

    Scenario: Phase không theo dõi vòng eo
      Given phase "Phase 2" của học viên "Hoàng Minh Đức" theo dõi cân nặng, bước, ngủ, tuân thủ, không theo dõi vòng eo
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế có cân nặng, bước, ngủ, tuân thủ
      And chỉ tiêu và thực tế không có vòng eo

  # ---------- So sánh phase ----------

  @BR-f08-dashboard-tien-do-026
  Rule: Phase được so sánh với phase liền trước của cùng học viên; trung bình phase tính trên mọi ngày có giá trị trong phase
  # F14 thay vế "trung bình phase": tính trên các ngày có giá trị thuộc những tuần theo dõi chỉ số — Rule @BR-f14-chinh-hanh-vi-nho-019, -020, -021.
  # Các scenario dưới đây vẫn đúng (mọi tuần đều theo dõi chỉ số); câu rule giữ để truy vết spec F08.

    Scenario: So sánh với phase kết thúc gần nhất trước nó
      Given học viên "Hoàng Minh Đức" có "Phase 1" và "Phase 2" đã kết thúc, "Phase 3" đang chạy
      When coach xem tiến độ phase "Phase 3" của học viên "Hoàng Minh Đức"
      Then phase "Phase 3" được so sánh với phase "Phase 2"

    Scenario: Trung bình phase tính trên mọi ngày có giá trị
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" có tuần 1 nhập cân 7 ngày đều 74 kg và tuần 2 nhập 1 ngày 70 kg
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then cân nặng trung bình của phase "Phase 1" là "73,5 kg"

    Scenario: Phase đầu tiên không có phase để so sánh
      Given học viên "Hoàng Minh Đức" chỉ có phase "Phase 1" đang chạy
      When coach xem tiến độ phase "Phase 1" của học viên "Hoàng Minh Đức"
      Then phase "Phase 1" không có phase để so sánh

  @BR-f08-dashboard-tien-do-027
  Rule: Thay đổi giữa hai phase nêu chênh lệch tuyệt đối kèm đơn vị cho chỉ số check-in, phần trăm cho volume theo bài, và hai tỉ lệ cho buổi hoàn thành; không kèm nhãn đánh giá

    Scenario: Thay đổi giữa phase 1 và phase 2
      Given phase "Phase 1" và "Phase 2" của học viên "Hoàng Minh Đức" có số liệu:
        | chi_so                      | phase_1   | phase_2   |
        | Cân nặng TB                 | 73,4 kg   | 72,6 kg   |
        | Bước TB                     | 9.400     | 10.230    |
        | Volume Lat pulldown / tuần  | 1.480 kg  | 1.638 kg  |
        | Buổi hoàn thành             | 19/20     | 9/10      |
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then thay đổi giữa hai phase là:
        | chi_so                      | thay_doi          |
        | Cân nặng TB                 | −0,8 kg           |
        | Bước TB                     | +830              |
        | Volume Lat pulldown / tuần  | +10,7%            |
        | Buổi hoàn thành             | 19/20 → 9/10      |
      And các thay đổi không kèm nhãn đánh giá

    Scenario: Một bên không có trung bình thì không có thay đổi
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" không có ngày nào nhập ngủ, phase "Phase 2" có ngủ trung bình 7,0 giờ
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then ngủ trung bình không có thay đổi giữa hai phase

  # ---------- Hoạt động gần đây ----------

  @BR-f08-dashboard-tien-do-028
  Rule: Hoạt động gần đây của học viên gồm hành động của học viên, của coach và của hệ thống, mới nhất trước

    Scenario: Hoạt động của học viên, coach và hệ thống theo thứ tự mới nhất trước
      Given phase "Phase 2" của học viên "Hoàng Minh Đức" bắt đầu chạy lúc "10/11/2026 00:00"
      And coach phản hồi review tuần 1 lúc "17/11/2026 20:15"
      And học viên đó nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem hoạt động gần đây của học viên "Hoàng Minh Đức"
      Then hoạt động gần đây lần lượt là "Nộp review tuần 2", "Coach phản hồi review tuần 1", "Phase 2 bắt đầu chạy"

  # ---------- Phase quá hạn ----------

  @BR-f08-dashboard-tien-do-029
  Rule: Phase đang chạy đã quá ngày kết thúc dự kiến vẫn tính các ngày quá hạn vào phase khi tính buổi dự kiến, trung bình check-in và thiếu log/check-in

    # Rule cắt ngang hai nơi: scenario này kiểm qua việc cần xử lý, hai scenario sau qua tiến độ phase.
    Scenario: Ngày quá hạn vẫn được xét thiếu check-in
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng hằng ngày, chưa kết thúc
      And học viên đó không có check-in ngày "08/12/2026" và "09/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Thiếu log, check-in" với việc "Thiếu check-in 2 ngày"

    Scenario: Phase quá hạn sang tuần 5 có tuần 5 trong tiến độ
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, chưa kết thúc, cân nặng ngày "08/12/2026" là 72 kg
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế có tuần 5
      And cân nặng tuần 5 có "72 kg"
      And cân nặng trung bình của phase "Phase 2" có tính ngày "08/12/2026"

    Scenario: Phase đã kết thúc thì ngày sau đó không thuộc phase
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" từ "10/11/2026", 4 tuần, đã được coach kết thúc ngày "07/12/2026"
      And học viên đó check-in cân nặng 72 kg ngày "08/12/2026"
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then chỉ tiêu và thực tế không có tuần 5

  # ---------- F14 — chỉnh hành vi nhỏ sau chạy thử (spec: docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md) ----------

  @BR-f14-chinh-hanh-vi-nho-017
  Rule: Tiến độ phase coach đang xem luôn được gọi bằng tên phase coach vừa chọn, kể cả khi số liệu của phase đó chưa tải xong hoặc tải lỗi

    @ignore @chua-lam-f14
    @manual
    Scenario: Đổi phase khi số liệu chưa về
      Given coach đang xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      When coach chọn phase "Phase 1" và số liệu tải không thành công
      Then tiến độ đang xem được gọi là "Chỉ tiêu và thực tế phase 1"

  @BR-f14-chinh-hanh-vi-nho-018
  Rule: Giá trị trung bình cân nặng, ngủ, tuân thủ tập, tuân thủ ăn, vòng eo và số buổi hoàn thành trung bình mỗi tuần luôn có đúng một chữ số thập phân viết bằng dấu phẩy; bước là số nguyên phân nghìn bằng dấu chấm; không có giá trị thì "—"

    @ignore @chua-lam-f14
    @web
    Scenario: Giá trị tròn vẫn có một chữ số thập phân
      Given học viên "Hoàng Minh Đức" có phase đang chạy theo dõi tuân thủ ăn và ngủ, tuần 1 check-in tuân thủ ăn 8 và ngủ 7 giờ mỗi ngày đã qua
      When coach xem tiến độ phase đó trên hồ sơ học viên
      Then tuần 1 có tuân thủ ăn "8,0" và ngủ "7,0 giờ"

  @BR-f14-chinh-hanh-vi-nho-019
  Rule: Một chỉ số check-in có trong trung bình phase và so sánh phase khi ít nhất một tuần đã bắt đầu của phase theo dõi chỉ số đó (bộ chỉ số của tuần theo phiên bản có hiệu lực vào ngày cuối được tính của tuần)

    @ignore @chua-lam-f14
    @api
    Scenario: Chỉ số bị bỏ giữa phase vẫn có trong trung bình phase
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" theo dõi vòng eo ở tuần 1 và 2, phiên bản từ tuần 3 không theo dõi vòng eo
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then trung bình của phase "Phase 1" có vòng eo

    @ignore @chua-lam-f14
    @api
    Scenario: Chỉ số chưa tuần nào theo dõi không có trong trung bình phase
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" không tuần nào theo dõi vòng eo
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then trung bình của phase "Phase 1" không có vòng eo

  @BR-f14-chinh-hanh-vi-nho-020
  Rule: Trung bình phase của một chỉ số check-in tính trên các ngày có giá trị thuộc những tuần đã bắt đầu theo dõi chỉ số đó

    @ignore @chua-lam-f14
    @api
    Scenario: Ngày của tuần không theo dõi không vào trung bình phase
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" theo dõi vòng eo ở tuần 1 và 2, phiên bản từ tuần 3 không theo dõi vòng eo
      And học viên đó check-in vòng eo đều 80 cm ở tuần 1, đều 79 cm ở tuần 2 và đều 70 cm ở tuần 3
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then vòng eo trung bình của phase "Phase 1" là "79,5 cm"

    @ignore @chua-lam-f14
    @api
    Scenario: Phiên bản bỏ chỉ số giữa tuần thì cả tuần đó không tính chỉ số
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" theo dõi vòng eo, phiên bản bỏ vòng eo có hiệu lực thứ Tư của tuần 2
      And học viên đó check-in vòng eo đều 80 cm ở tuần 1 và 76 cm ở thứ Hai, thứ Ba tuần 2
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then vòng eo trung bình của phase "Phase 1" là "80,0 cm"

  @BR-f14-chinh-hanh-vi-nho-021
  Rule: Chỉ tiêu đi kèm trung bình phase của một chỉ số là chỉ tiêu của tuần cuối cùng theo dõi chỉ số đó

    @ignore @chua-lam-f14
    @api
    Scenario: Chỉ tiêu của chỉ số bị bỏ lấy từ tuần cuối còn theo dõi
      Given phase "Phase 1" của học viên "Hoàng Minh Đức" theo dõi ngủ với chỉ tiêu "từ 7 giờ" ở tuần 1 đến 3, phiên bản từ tuần 4 không theo dõi ngủ
      When coach xem tiến độ phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then ngủ trung bình của phase "Phase 1" đi kèm chỉ tiêu "từ 7 giờ"
