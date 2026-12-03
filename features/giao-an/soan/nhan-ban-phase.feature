@api
Feature: Nhân bản phase cũ thành phase nháp cho học viên
  # spec: docs/agentic-workflow/specs/2026-12-03-f05c-nhan-ban-phase.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn tìm một phase cũ của bất kỳ học viên nào của mình và nhân bản nó thành phase nháp cho một học viên, chỉ cần nhập ngày bắt đầu mới
  Để có ngay giáo án đầy đủ buổi, bài, thực đơn và chỉ tiêu, chỉ cần cá nhân hoá phần khác biệt thay vì soạn lại từ đầu

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  @BR-f05c-nhan-ban-phase-001
  Rule: Phase tìm được để nhân bản là phase của mọi học viên thuộc coach, ở mọi trạng thái phase (kể cả Nháp và đã kết thúc)

    Scenario: Tìm thấy phase nháp của mọi học viên của coach
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Lê Minh Khoa" có phase nháp "PPL nâng cao"
      When coach tìm phase để nhân bản với từ khoá "PPL"
      Then kết quả tìm có phase "PPL + Upper" của học viên "Trần Thu Hà" và phase "PPL nâng cao" của học viên "Lê Minh Khoa"

    # Cần F06 (phát hành, kết thúc phase) để có phase đã kết thúc
    @manual
    Scenario: Tìm thấy phase đã kết thúc
      Given học viên "Lê Minh Khoa" có phase đã kết thúc "Cut 8 tuần"
      When coach tìm phase để nhân bản với từ khoá "Cut"
      Then kết quả tìm có phase "Cut 8 tuần" của học viên "Lê Minh Khoa"

  @BR-f05c-nhan-ban-phase-002
  Rule: Phase của học viên ở mọi trạng thái coaching (đang coaching, tạm dừng, đã kết thúc) đều tìm được để nhân bản

    Scenario Outline: Tìm thấy phase của học viên không còn đang coaching
      Given học viên "<hoc_vien>" có phase nháp "<phase>"
      And học viên đó <trang_thai_coaching>
      When coach tìm phase để nhân bản với từ khoá "<tu_khoa>"
      Then kết quả tìm có phase "<phase>" của học viên "<hoc_vien>"

      Examples:
        | hoc_vien       | phase            | trang_thai_coaching    | tu_khoa |
        | Đỗ Gia Huy     | Bulk 12 tuần     | đã kết thúc coaching   | Bulk    |
        | Vũ Thảo Phương | Full body 3 buổi | đang tạm dừng coaching | Phương  |

  @BR-f05c-nhan-ban-phase-003
  Rule: Một phase khớp khi tìm nếu tên phase hoặc tên học viên sở hữu phase chứa từ khoá, không phân biệt chữ hoa/thường và dấu tiếng Việt

    Scenario: Tìm theo một phần tên phase không phân biệt hoa thường
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      When coach tìm phase để nhân bản với từ khoá "upper"
      Then kết quả tìm có phase "PPL + Upper" của học viên "Trần Thu Hà"

    @web
    Scenario: Tìm theo tên học viên không cần gõ dấu
      Given học viên "Nguyễn Văn An" có phase nháp "PPL + Upper" và phase nháp "Cut 6 tuần"
      When coach tìm phase để nhân bản với từ khoá "nguyen"
      Then kết quả tìm có cả hai phase "PPL + Upper" và "Cut 6 tuần" của học viên "Nguyễn Văn An"

    Scenario: Tên buổi không được dùng để tìm phase
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với buổi "Legs"
      And không phase nào và không học viên nào có "Legs" trong tên
      When coach tìm phase để nhân bản với từ khoá "Legs"
      Then kết quả tìm không có phase nào

  @BR-f05c-nhan-ban-phase-005
  Rule: Học viên đích của nhân bản phải là học viên của coach; học viên của coach khác được xử lý như không tồn tại

    @web
    Scenario: Nhân bản phase của học viên khác cho học viên của mình
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Phạm Hoàng Quân" đang coaching
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" bắt đầu 08/12/2026

  @BR-f05c-nhan-ban-phase-006
  Rule: Học viên đích phải đang coaching hoặc đang tạm dừng

    Scenario: Nhân bản cho học viên đang tạm dừng
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Lê Minh Khoa" đang tạm dừng coaching
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Lê Minh Khoa", bắt đầu 08/12/2026
      Then học viên "Lê Minh Khoa" có phase nháp "PPL + Upper"

    Scenario: Học viên đích đã kết thúc coaching thì không nhân bản được
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Đỗ Gia Huy" đã kết thúc coaching
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Đỗ Gia Huy", bắt đầu 08/12/2026
      Then phase không được nhân bản vì học viên đã kết thúc coaching
      And học viên "Đỗ Gia Huy" không có thêm phase nào

  @BR-f05c-nhan-ban-phase-007
  Rule: Mỗi lần nhân bản tạo đúng một phase cho đúng một học viên đích

    Scenario: Nhân bản chỉ thêm một phase cho học viên đích
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Phạm Hoàng Quân" đang coaching với 1 phase
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" có 2 phase
      And học viên "Trần Thu Hà" vẫn chỉ có phase "PPL + Upper"

    Scenario: Muốn có cho hai học viên thì nhân bản hai lần
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Lê Minh Khoa", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" và học viên "Lê Minh Khoa" mỗi người có đúng một phase nháp "PPL + Upper"

  @BR-f05c-nhan-ban-phase-008
  Rule: Học viên đích được là chính học viên sở hữu phase nguồn

    Scenario: Nhân bản phase của học viên cho chính học viên đó
      Given học viên "Phạm Hoàng Quân" có phase nháp "Phase 1"
      When coach nhân bản phase "Phase 1" của học viên "Phạm Hoàng Quân" cho chính học viên đó, bắt đầu 05/01/2027
      Then học viên "Phạm Hoàng Quân" có thêm một phase nháp bắt đầu 05/01/2027
      And phase "Phase 1" vẫn còn trong chương trình của học viên đó

  @BR-f05c-nhan-ban-phase-009
  Rule: Bản nhân bản là một phase mới ở trạng thái Nháp, thuộc chương trình của học viên đích, bất kể trạng thái của phase nguồn

    # Cần F06 (phát hành, kết thúc phase) để có phase đã kết thúc
    @manual
    Scenario: Nhân bản phase đã kết thúc thì được phase nháp
      Given học viên "Trần Thu Hà" có phase đã kết thúc "Cut 8 tuần"
      When coach nhân bản phase "Cut 8 tuần" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" có phase "Cut 8 tuần" ở trạng thái Nháp

    Scenario: Học viên chưa có phase nào nhận phase nháp đầu tiên
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And học viên "Phạm Hoàng Quân" đang coaching và chưa có phase nào
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then chương trình của học viên "Phạm Hoàng Quân" có đúng 1 phase, ở trạng thái Nháp

  @BR-f05c-nhan-ban-phase-010
  Rule: Ngày bắt đầu của bản nhân bản là bắt buộc và do coach nhập khi nhân bản, kể cả ngày trong quá khứ

    Scenario: Bản nhân bản bắt đầu từ hôm qua vẫn được tạo
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu từ hôm qua
      Then học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" bắt đầu từ hôm qua

    Scenario: Không có ngày bắt đầu thì không nhân bản được
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân" mà không có ngày bắt đầu
      Then phase không được nhân bản vì thiếu ngày bắt đầu
      And học viên "Phạm Hoàng Quân" không có thêm phase nào

  @BR-f05c-nhan-ban-phase-011
  Rule: Bản nhân bản không lấy ngày bắt đầu của phase nguồn

    Scenario: Bản nhân bản bắt đầu từ ngày coach nhập, không theo phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" bắt đầu 03/11/2026
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp "PPL + Upper" của học viên "Phạm Hoàng Quân" bắt đầu 08/12/2026

  @BR-f05c-nhan-ban-phase-012
  Rule: Khoảng ngày của bản nhân bản (từ ngày bắt đầu mới, theo số tuần chép từ phase nguồn) không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong chương trình của học viên đích

    # Cần F06 (phát hành) để có phase Đã lên lịch / Đang chạy
    @manual
    Scenario: Bản nhân bản bắt đầu sau phase đã lên lịch được tạo
      Given học viên "Phạm Hoàng Quân" có phase đã lên lịch kết thúc 07/12/2026
      And học viên "Trần Thu Hà" có phase nháp "PPL + Upper" dài 4 tuần
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" bắt đầu 08/12/2026

    @manual
    Scenario: Bản nhân bản chồng ngày với phase đã lên lịch thì không được tạo
      Given học viên "Phạm Hoàng Quân" có phase đã lên lịch kết thúc 07/12/2026
      And học viên "Trần Thu Hà" có phase nháp "PPL + Upper" dài 4 tuần
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 05/12/2026
      Then phase không được nhân bản vì trùng ngày với phase đã lên lịch
      And học viên "Phạm Hoàng Quân" không có thêm phase nào

  @BR-f05c-nhan-ban-phase-013
  Rule: Khoảng ngày của bản nhân bản được phép chồng lên khoảng ngày của các phase Nháp trong chương trình của học viên đích

    Scenario: Bản nhân bản trùng ngày với phase nháp sẵn có
      Given học viên "Phạm Hoàng Quân" có phase nháp "Thử Full body" bắt đầu 08/12/2026
      And học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then học viên "Phạm Hoàng Quân" có hai phase nháp

  @BR-f05c-nhan-ban-phase-014
  Rule: Tên của bản nhân bản ban đầu là tên phase nguồn

    Scenario: Bản nhân bản mang tên phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase mới của học viên "Phạm Hoàng Quân" có tên "PPL + Upper"

    Scenario: Nhân bản cho chính học viên thì có hai phase cùng tên
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach nhân bản phase "PPL + Upper" của học viên "Phạm Hoàng Quân" cho chính học viên đó, bắt đầu 05/01/2027
      Then học viên "Phạm Hoàng Quân" có hai phase cùng tên "PPL + Upper"

  @BR-f05c-nhan-ban-phase-015
  Rule: Bản nhân bản có cùng số tuần, số buổi mỗi tuần, mục tiêu và ghi chú lịch tuần với phase nguồn

    Scenario: Bản nhân bản giữ số tuần, số buổi, mục tiêu và ghi chú lịch tuần
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" dài 4 tuần, 4 buổi mỗi tuần, mục tiêu "Recomp · giảm mỡ, tăng cơ" và ghi chú lịch tuần "Nghỉ Thứ 4 và Chủ nhật."
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp "PPL + Upper" của học viên "Phạm Hoàng Quân" dài 4 tuần, 4 buổi mỗi tuần, mục tiêu "Recomp · giảm mỡ, tăng cơ" và ghi chú lịch tuần "Nghỉ Thứ 4 và Chủ nhật."

    Scenario: Phase nguồn không có mục tiêu thì bản nhân bản cũng không có
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" không có mục tiêu
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp "PPL + Upper" của học viên "Phạm Hoàng Quân" không có mục tiêu

  @BR-f05c-nhan-ban-phase-016
  Rule: Bản nhân bản có đủ các buổi của phase nguồn, theo đúng thứ tự, mỗi buổi giữ tên, kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú

    Scenario: Bản nhân bản có đủ các buổi theo đúng thứ tự
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với các buổi "Push" (PUSH), "Pull" (PULL), "Legs" (LEGS), "Upper" (UPPER) theo thứ tự đó, mỗi buổi có nhóm cơ chính, thời lượng dự kiến và ghi chú
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" có 4 buổi "Push", "Pull", "Legs", "Upper" theo thứ tự đó với cùng kiểu buổi, nhóm cơ chính, thời lượng dự kiến và ghi chú

  @BR-f05c-nhan-ban-phase-017
  Rule: Mỗi buổi của bản nhân bản được xếp vào cùng thứ trong lịch tuần mẫu như buổi tương ứng của phase nguồn; buổi chưa xếp ngày ở phase nguồn vẫn chưa xếp ngày

    Scenario: Bản nhân bản giữ lịch tuần mẫu của phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với "Push" thứ Hai, "Pull" thứ Ba, "Legs" thứ Sáu và "Upper" chưa xếp ngày
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then lịch tuần của phase nháp của học viên "Phạm Hoàng Quân" có "Push" thứ Hai, "Pull" thứ Ba, "Legs" thứ Sáu và "Upper" chưa xếp ngày

  @BR-f05c-nhan-ban-phase-018
  Rule: Mỗi buổi của bản nhân bản có đủ các bài của buổi tương ứng ở phase nguồn, theo đúng thứ tự, mỗi bài giữ Sets, Reps, RIR/RPE, thời gian nghỉ và ghi chú

    Scenario: Bản nhân bản giữ các bài và liều của từng buổi
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với buổi "Legs" gồm "Hack Squat" 3 sets 6–8 reps RIR 1–2 nghỉ 150 giây ghi chú "Chân hẹp", rồi "Leg Curl" 3 sets 10–12 reps
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then buổi "Legs" của phase nháp của học viên "Phạm Hoàng Quân" có "Hack Squat" 3 sets 6–8 reps RIR 1–2 nghỉ 150 giây ghi chú "Chân hẹp", rồi "Leg Curl" 3 sets 10–12 reps

    Scenario: Bài xuất hiện hai lần trong buổi được chép cả hai lần
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với buổi "Legs" có bài "Squat" hai lần với liều khác nhau
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then buổi "Legs" của phase nháp của học viên "Phạm Hoàng Quân" có bài "Squat" hai lần với đúng hai liều đó

  @BR-f05c-nhan-ban-phase-019
  Rule: Mỗi bài của bản nhân bản giữ đúng bản chụp thông tin bài (tên, nhóm cơ, dụng cụ, link video) của bài tương ứng ở phase nguồn, không lấy lại từ thư viện bài tập

    Scenario: Bài đã sửa trong thư viện vẫn giữ bản chụp cũ khi nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      And sau đó coach đã sửa bài "Hack Squat" trong thư viện thành tên "Hack Squat máy" với link video mới
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then buổi "Legs" của phase nháp của học viên "Phạm Hoàng Quân" có bài "Hack Squat" với link video cũ

    Scenario: Bài đang ẩn trong thư viện vẫn có trong bản nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với bài "Sissy Squat" trong buổi "Legs"
      And bài "Sissy Squat" đang ẩn trong thư viện
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then buổi "Legs" của phase nháp của học viên "Phạm Hoàng Quân" có bài "Sissy Squat"

  @BR-f05c-nhan-ban-phase-020
  Rule: Thực đơn của bản nhân bản có đủ các bữa của phase nguồn theo đúng thứ tự, mỗi bữa giữ tên, giờ ăn và các món theo đúng thứ tự với lượng của từng món

    Scenario: Bản nhân bản có thực đơn giống phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với thực đơn 5 bữa, trong đó "Bữa sáng" ăn từ 07:00 đến 08:00 gồm "Trứng gà" 2 quả rồi "Yến mạch" 50 gram
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then thực đơn phase nháp của học viên "Phạm Hoàng Quân" có 5 bữa theo cùng thứ tự, trong đó "Bữa sáng" ăn từ 07:00 đến 08:00 gồm "Trứng gà" 2 quả rồi "Yến mạch" 50 gram

    Scenario: Phase nguồn chưa có thực đơn thì bản nhân bản cũng chưa có
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" chưa có thực đơn
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then thực đơn phase nháp của học viên "Phạm Hoàng Quân" chưa có bữa nào

  @BR-f05c-nhan-ban-phase-021
  Rule: Mỗi món của bản nhân bản giữ đúng bản chụp thông tin thực phẩm (tên, nhóm macro chính, đơn vị tính, kcal/Carb/Fat/Protein hoặc không tính macro) của món tương ứng ở phase nguồn, không lấy lại từ thư viện thực phẩm

    Scenario: Thực phẩm đã sửa trong thư viện vẫn giữ số liệu cũ khi nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram tính theo Protein 22,5
      And sau đó coach đã sửa Protein của "Ức gà" trong thư viện thành 23
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then món "Ức gà" trong phase nháp của học viên "Phạm Hoàng Quân" tính theo Protein 22,5
      And tổng kcal, Carb, Fat, Protein của ngày bằng đúng của phase nguồn

    Scenario: Thực phẩm đang ẩn trong thư viện vẫn có trong bản nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với món "Dứa" 100 gram trong bữa "Bữa phụ"
      And thực phẩm "Dứa" đang ẩn trong thư viện
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then bữa "Bữa phụ" của phase nháp của học viên "Phạm Hoàng Quân" có món "Dứa" 100 gram

  @BR-f05c-nhan-ban-phase-022
  Rule: Bản nhân bản có thực đơn gốc giống thực đơn gốc của phase nguồn (bữa, giờ ăn, món, lượng, thứ tự, bản chụp); phase nguồn chưa có thực đơn gốc thì bản nhân bản cũng chưa có

    Scenario: Bản nhân bản có thực đơn gốc của phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" đã chốt thực đơn gốc
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then thực đơn gốc của phase nháp của học viên "Phạm Hoàng Quân" giống hệt thực đơn gốc của phase "PPL + Upper" của học viên "Trần Thu Hà"

    Scenario: Phase nguồn chưa chốt thực đơn gốc thì bản nhân bản cũng chưa có
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" chưa chốt thực đơn gốc
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" chưa có thực đơn gốc

  @BR-f05c-nhan-ban-phase-023
  Rule: Các món và bữa đang được đánh dấu khác gốc ở phase nguồn cũng được đánh dấu khác gốc ở bản nhân bản, và chỉ những món, bữa đó

    Scenario: Bản nhân bản giữ đúng các đánh dấu khác gốc
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" đã chốt thực đơn gốc
      And sau khi chốt, coach đã đổi "Ức gà" sang "Cá trắng" và bỏ "Hạnh nhân" khỏi "Bữa sáng"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then trong phase nháp của học viên "Phạm Hoàng Quân" chỉ món "Cá trắng" và bữa "Bữa sáng" được đánh dấu khác gốc

  @BR-f05c-nhan-ban-phase-024
  Rule: Bản nhân bản có đủ thực phẩm bổ sung của phase nguồn theo đúng thứ tự, mỗi thực phẩm bổ sung giữ tên, liều, nhóm và thời điểm dùng

    Scenario: Bản nhân bản giữ thực phẩm bổ sung của phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với thực phẩm bổ sung "Creatine" liều "5 gram" nhóm "Pre-workout" dùng "Trước buổi tập", rồi "Omega 3" nhóm "Vi chất"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" có thực phẩm bổ sung "Creatine" liều "5 gram" nhóm "Pre-workout" dùng "Trước buổi tập", rồi "Omega 3" nhóm "Vi chất"

  @BR-f05c-nhan-ban-phase-025
  Rule: Bản nhân bản có cùng chỉ tiêu hoạt động (bước, ngủ, nước, muối, cân nặng) và cùng tập chỉ số check-in với phase nguồn, kể cả khi tập chỉ số check-in của phase nguồn rỗng

    Scenario: Bản nhân bản giữ chỉ tiêu và chỉ số check-in của phase nguồn
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với chỉ tiêu bước 10.000–12.000, ngủ từ 7 giờ, cân nặng "Giảm 0,2–0,3 kg/tuần" và chỉ số check-in "Cân nặng", "Vòng eo"
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" có chỉ tiêu bước 10.000–12.000, ngủ từ 7 giờ, cân nặng "Giảm 0,2–0,3 kg/tuần" và chỉ số check-in "Cân nặng", "Vòng eo"

    Scenario: Phase nguồn không có chỉ số check-in thì bản nhân bản không nhận chỉ số mặc định
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" không chọn chỉ số check-in nào
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" không có chỉ số check-in nào

  @BR-f05c-nhan-ban-phase-026
  Rule: Bản nhân bản lấy nội dung phase nguồn đã lưu tại thời điểm nhân bản

    # Thay đổi chưa lưu chỉ nằm trong trình soạn ở nơi khác, lane API không dựng được
    @manual
    Scenario: Thay đổi chưa lưu của phase nguồn không được chép
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" lưu lần cuối với 4 buổi
      And ở nơi khác, coach đang thêm buổi thứ 5 vào phase đó mà chưa lưu
      When coach nhân bản phase "PPL + Upper" của học viên "Trần Thu Hà" cho học viên "Phạm Hoàng Quân", bắt đầu 08/12/2026
      Then phase nháp của học viên "Phạm Hoàng Quân" có đúng 4 buổi

  @BR-f05c-nhan-ban-phase-027
  Rule: Sửa bản nhân bản không làm đổi phase nguồn hay bất kỳ bản nhân bản nào khác

    Scenario: Sửa một bản nhân bản không đổi phase nguồn và bản nhân bản khác
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với bài "Hack Squat" 3 sets trong buổi "Legs"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân", rồi nhân bản lần nữa cho học viên "Lê Minh Khoa"
      When coach đổi "Hack Squat" trong bản của học viên "Phạm Hoàng Quân" thành 4 sets
      Then "Hack Squat" trong bản của học viên "Lê Minh Khoa" và trong phase của học viên "Trần Thu Hà" vẫn là 3 sets

  @BR-f05c-nhan-ban-phase-028
  Rule: Sửa hoặc xoá phase nguồn sau khi nhân bản không làm đổi bản nhân bản

    Scenario: Sửa thực đơn phase nguồn không đổi bản nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân"
      When coach đổi món "Ức gà" trong phase của học viên "Trần Thu Hà" sang "Cá trắng"
      Then bản của học viên "Phạm Hoàng Quân" vẫn có món "Ức gà" 200 gram

    Scenario: Xoá phase nguồn không làm mất bản nhân bản
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân"
      When coach xoá phase "PPL + Upper" của học viên "Trần Thu Hà"
      Then học viên "Phạm Hoàng Quân" vẫn có phase nháp "PPL + Upper" với đủ nội dung đã nhân bản

  @BR-f05c-nhan-ban-phase-029
  Rule: Bài tập có trong bản nhân bản (kể cả khi bản nhân bản là Nháp) thì không xoá được khỏi thư viện bài tập, chỉ ẩn được

    Scenario: Bài còn trong bản nhân bản không xoá được dù phase nguồn đã bị xoá
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân", rồi xoá phase "PPL + Upper" của học viên "Trần Thu Hà"
      When coach xoá bài "Hack Squat" khỏi thư viện
      Then bài không bị xoá vì đang có trong giáo án
      And coach được gợi ý ẩn bài đó

    Scenario: Xoá cả phase nguồn và bản nhân bản thì bài xoá được
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với bài "Hack Squat" trong buổi "Legs"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân"
      And đó là hai phase duy nhất có bài "Hack Squat"
      And coach đã xoá cả hai phase đó
      When coach xoá bài "Hack Squat" khỏi thư viện
      Then thư viện không còn bài "Hack Squat"

  @BR-f05c-nhan-ban-phase-030
  Rule: Thực phẩm có trong thực đơn hoặc thực đơn gốc của bản nhân bản (kể cả khi bản nhân bản là Nháp) thì không xoá được khỏi thư viện thực phẩm, chỉ ẩn được

    Scenario: Thực phẩm còn trong thực đơn bản nhân bản không xoá được
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" với món "Cơm trắng" 250 gram trong bữa "Bữa trưa"
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân", rồi xoá phase "PPL + Upper" của học viên "Trần Thu Hà"
      When coach xoá thực phẩm "Cơm trắng" khỏi thư viện
      Then thực phẩm không bị xoá vì đang có trong thực đơn
      And coach được gợi ý ẩn thực phẩm đó

    Scenario: Thực phẩm chỉ còn trong thực đơn gốc của bản nhân bản vẫn không xoá được
      Given học viên "Trần Thu Hà" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Hạnh nhân" 20 gram
      And coach đã nhân bản phase đó cho học viên "Phạm Hoàng Quân"
      And coach đã xoá phase "PPL + Upper" của học viên "Trần Thu Hà" và bỏ món "Hạnh nhân" khỏi thực đơn của bản nhân bản
      When coach xoá thực phẩm "Hạnh nhân" khỏi thư viện
      Then thực phẩm không bị xoá vì đang có trong thực đơn
      And coach được gợi ý ẩn thực phẩm đó
