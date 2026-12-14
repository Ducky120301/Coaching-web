Feature: Tiến độ của học viên — chương trình, các phase, trung bình theo tuần và thay đổi giáo án
  # spec: docs/agentic-workflow/specs/2026-12-14-f13-tien-do-hoc-vien.md
  Là học viên của Duobexiuuu Coaching
  Tôi muốn thấy mình đang ở phase nào, cân nặng, bước và giấc ngủ các tuần gần đây, và giáo án đã đổi gì từ ngày nào
  Để biết mình đang ở đâu trong lộ trình và tập đúng phiên bản giáo án

  Background:
    Given học viên "Phạm Hoàng Quân" đã đăng nhập
    And hôm nay là "23/11/2026" theo giờ Việt Nam

  # ---------- Chương trình và các phase ----------

  @BR-f13-tien-do-hoc-vien-001
  Rule: Ngày bắt đầu chương trình là ngày bắt đầu sớm nhất trong các phase Đang chạy, Tạm dừng hoặc Đã kết thúc của học viên

    @api
    Scenario: Chương trình bắt đầu từ phase đầu tiên đã chạy
      Given học viên đó có phase nháp "Peak" bắt đầu "01/09/2026"
      And học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then học viên thấy "Chương trình bắt đầu 13/10/2026."

    @api
    Scenario: Chưa có phase nào đã chạy thì chưa có ngày bắt đầu chương trình
      Given học viên đó có phase "Accumulation 1" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang tiến độ
      Then chương trình của học viên chưa có ngày bắt đầu

  @BR-f13-tien-do-hoc-vien-002
  Rule: Danh sách phase của học viên gồm các phase Đã kết thúc, Đang chạy, Tạm dừng và Đã lên lịch theo ngày bắt đầu tăng dần, không có phase Nháp

    @api
    Scenario: Danh sách phase theo ngày bắt đầu, không có phase nháp
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Intensification" đã lên lịch bắt đầu "08/12/2026"
      And học viên đó có phase nháp "Peak" bắt đầu "05/01/2027"
      When học viên xem trang tiến độ
      Then danh sách phase của học viên lần lượt là "Accumulation 1", "Accumulation 2", "Intensification"
      And dữ liệu tiến độ không chứa "Peak"

  @BR-f13-tien-do-hoc-vien-003
  Rule: Số thứ tự "Phase n" là vị trí của phase trong danh sách phase của học viên theo ngày bắt đầu, không tính phase Nháp

    @api
    Scenario: Phase nháp không chiếm số thứ tự
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase nháp "Deload" bắt đầu "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then phase "Accumulation 1" là "Phase 1"
      And phase "Accumulation 2" là "Phase 2"

  @BR-f13-tien-do-hoc-vien-004
  Rule: Phase Đã kết thúc được nêu với khoảng ngày từ ngày bắt đầu tới ngày kết thúc thực tế

    @api
    Scenario: Phase kết thúc sớm nêu ngày kết thúc thực tế
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "05/11/2026"
      When học viên xem trang tiến độ
      Then phase "Accumulation 1" được nêu là "13/10–05/11", "Đã kết thúc"

  @BR-f13-tien-do-hoc-vien-005
  Rule: Phase Đang chạy chưa qua ngày kết thúc dự kiến được nêu với khoảng ngày tới ngày kết thúc dự kiến và tuần hiện tại trên tổng số tuần

    @ignore @chua-lam-f13
    @web
    Scenario: Phase đang chạy nêu tuần hiện tại
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then phase "Accumulation 2" được nêu là "10/11–07/12", "Đang chạy, tuần 2/4"

    @api
    Scenario Outline: Tuần hiện tại đổi đúng lúc nửa đêm giờ Việt Nam
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And bây giờ là "<thoi_diem>" theo giờ Việt Nam
      When học viên xem trang tiến độ
      Then phase "Accumulation 2" được nêu là "10/11–07/12", "<trang_thai>"

      Examples:
        | thoi_diem        | trang_thai          |
        | 23/11/2026 23:59 | Đang chạy, tuần 2/4 |
        | 24/11/2026 00:00 | Đang chạy, tuần 3/4 |
        | 07/12/2026 12:00 | Đang chạy, tuần 4/4 |

    @api
    Scenario: Ngày kết thúc dự kiến lùi theo số ngày đã tạm dừng
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Accumulation 2" đã tạm dừng từ "12/11/2026" và tiếp tục ngày "15/11/2026"
      When học viên xem trang tiến độ
      Then phase "Accumulation 2" được nêu là "10/11–10/12", "Đang chạy, tuần 2/4"

  @BR-f13-tien-do-hoc-vien-006
  Rule: Phase Đang chạy đã qua ngày kết thúc dự kiến được nêu với số ngày đã quá hạn

    @api
    Scenario: Phase quá hạn nêu số ngày quá hạn
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then phase "Accumulation 2" được nêu là "10/11–07/12", "Đang chạy, quá hạn 2 ngày"

  @BR-f13-tien-do-hoc-vien-007
  Rule: Phase Tạm dừng được nêu với ngày bắt đầu tạm dừng

    @api
    Scenario: Phase tạm dừng nêu ngày bắt đầu tạm dừng
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Accumulation 2" đã tạm dừng từ "20/11/2026"
      When học viên xem trang tiến độ
      Then phase "Accumulation 2" được nêu là "Tạm dừng từ 20/11"

  @BR-f13-tien-do-hoc-vien-008
  Rule: Phase Đã lên lịch được nêu với tên và ngày hẹn; khi đã tới ngày hẹn mà còn phase Đang chạy hoặc Tạm dừng thì phase đó bắt đầu khi phase hiện tại kết thúc

    @ignore @chua-lam-f13
    @web
    Scenario: Phase sắp tới nêu tên và ngày hẹn
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Intensification" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang tiến độ
      Then phase "Intensification" được nêu là "Phase 2, từ 08/12"

    @api
    Scenario: Phase sắp tới chờ phase hiện tại kết thúc
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Intensification" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang tiến độ
      Then phase "Intensification" được nêu là "Phase 3, khi phase 2 kết thúc"


  @BR-f13-tien-do-hoc-vien-009
  Rule: Học viên không có phase nào ngoài phase Nháp thì danh sách phase trống và học viên biết coach đang chuẩn bị giáo án

    @ignore @chua-lam-f13
    @web
    Scenario Outline: Học viên chưa có phase nào được phát hành
      Given <tinh_huong>
      When học viên xem trang tiến độ
      Then danh sách phase của học viên trống và học viên thấy "Coach đang chuẩn bị giáo án."

      Examples:
        | tinh_huong                                     |
        | học viên đó chỉ có phase nháp "Accumulation 1" |
        | học viên đó chưa có phase nào                  |

  # ---------- Trung bình theo tuần ----------

  @BR-f13-tien-do-hoc-vien-010
  Rule: Biểu đồ trung bình theo tuần gồm tối đa 6 tuần đã bắt đầu gần nhất của các phase Đang chạy, Tạm dừng hoặc Đã kết thúc, kể cả tuần đang diễn ra và tuần quá hạn

    @api
    Scenario: Biểu đồ lấy 6 tuần gần nhất qua hai phase
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Intensification" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang tiến độ
      Then biểu đồ trung bình theo tuần lần lượt có "P1 T1", "P1 T2", "P1 T3", "P1 T4", "P2 T1", "P2 T2"

    @ignore @chua-lam-f13
    @web
    Scenario: Biểu đồ chỉ giữ 6 tuần gần nhất
      Given học viên đó có phase "Accumulation 2" đang chạy từ "06/10/2026", 8 tuần
      When học viên xem trang tiến độ
      Then biểu đồ trung bình theo tuần lần lượt có "P1 T2", "P1 T3", "P1 T4", "P1 T5", "P1 T6", "P1 T7"

    @api
    Scenario: Học viên mới chỉ có các tuần đã bắt đầu
      Given học viên đó có phase "Accumulation 1" đang chạy từ "16/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then biểu đồ trung bình theo tuần lần lượt có "P1 T1", "P1 T2"

    @api
    Scenario: Tuần quá hạn của phase đang chạy có trong biểu đồ, phase đang chờ thì không
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Intensification" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang tiến độ
      Then biểu đồ trung bình theo tuần lần lượt có "P1 T1", "P1 T2", "P1 T3", "P1 T4", "P1 T5"

  @BR-f13-tien-do-hoc-vien-011
  Rule: Giá trị một tuần của cân nặng, bước và giấc ngủ là trung bình trên các ngày có giá trị trong phần đã qua của tuần, tuần của phase kết thúc giữa tuần chỉ tính tới ngày kết thúc

    @api
    Scenario: Trung bình chỉ tính các ngày có nhập
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng
      And học viên đã check-in cân nặng ở tuần 2 của phase "Accumulation 2":
        | ngay       | can_nang |
        | 17/11/2026 | 72,6     |
        | 18/11/2026 | 72,4     |
        | 20/11/2026 | 72,3     |
        | 21/11/2026 | 72,5     |
        | 23/11/2026 | 72,2     |
      When học viên xem trang tiến độ
      Then cân nặng tuần "P1 T2" trên biểu đồ là 72,4

    @api
    Scenario: Tuần đang diễn ra tính trên các ngày đã qua
      Given hôm nay là "26/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng
      And học viên đã check-in cân nặng ngày "24/11/2026" là 72,3 kg
      And học viên đã check-in cân nặng ngày "25/11/2026" là 72,1 kg
      And học viên đã check-in cân nặng ngày "26/11/2026" là 71,9 kg
      When học viên xem trang tiến độ
      Then cân nặng tuần "P1 T3" trên biểu đồ là 72,1

    @api
    Scenario: Phase kết thúc giữa tuần thì tuần cuối dừng ở ngày kết thúc
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" bắt đầu "10/11/2026", 4 tuần, theo dõi cân nặng, đã kết thúc ngày "25/11/2026"
      And học viên đã check-in cân nặng ngày "24/11/2026" là 72,0 kg
      And học viên đã check-in cân nặng ngày "25/11/2026" là 71,8 kg
      When học viên xem trang tiến độ
      Then tuần cuối của biểu đồ là "P1 T3" với cân nặng 71,9

  @BR-f13-tien-do-hoc-vien-012
  Rule: Tuần không có ngày nào có giá trị của một chỉ số, hoặc thuộc phase không theo dõi chỉ số đó, vẫn có mặt trong biểu đồ của chỉ số nhưng không có giá trị

    @api
    Scenario: Phase không theo dõi giấc ngủ vẫn giữ chỗ trong biểu đồ giấc ngủ
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, theo dõi cân nặng, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng và giấc ngủ
      When học viên xem trang tiến độ
      Then biểu đồ giấc ngủ có tuần "P1 T1", "P1 T2", "P1 T3", "P1 T4" không có giá trị

    @api
    Scenario: Tuần không nhập cân không có giá trị
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng
      And học viên đã check-in cân nặng ngày "18/11/2026" là 72,4 kg
      When học viên xem trang tiến độ
      Then biểu đồ cân nặng có tuần "P1 T1" không có giá trị và tuần "P1 T2" là "72,4"

  @BR-f13-tien-do-hoc-vien-013
  Rule: Mỗi tuần trong biểu đồ được gọi bằng số thứ tự phase và số tuần trong phase

    @api
    Scenario: Tuần mang số phase và số tuần
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then tuần 2 của phase "Accumulation 2" trên biểu đồ là "P2 T2"

  @BR-f13-tien-do-hoc-vien-014
  Rule: Nhận xét của biểu đồ nêu mức tăng hoặc giảm giữa tuần sớm nhất và tuần muộn nhất có giá trị kèm số tuần cách nhau, không đánh giá, và không có khi ít hơn hai tuần có giá trị

    @api
    Scenario Outline: Nhận xét nêu mức thay đổi giữa tuần đầu và tuần cuối có giá trị
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, theo dõi cân nặng, bước và giấc ngủ, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng, bước và giấc ngủ
      And học viên đã check-in <chi_so> ngày "<ngay_dau>" là <dau>
      And học viên đã check-in <chi_so> ngày "23/11/2026" là <cuoi>
      When học viên xem trang tiến độ
      Then nhận xét biểu đồ <chi_so> là "<nhan_xet>"

      Examples:
        | chi_so   | ngay_dau   | dau   | cuoi   | nhan_xet                             |
        | cân nặng | 13/10/2026 | 73,8  | 72,4   | Giảm 1,4 kg so với 5 tuần trước.     |
        | bước     | 13/10/2026 | 8.900 | 10.840 | Tăng 1.940 bước so với 5 tuần trước. |
        | giấc ngủ | 27/10/2026 | 7,0   | 7,0    | Không đổi so với 3 tuần trước.       |

    @api
    Scenario: Chỉ một tuần có giá trị thì không có nhận xét
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng
      And học viên đã check-in cân nặng ngày "18/11/2026" là 72,4 kg
      When học viên xem trang tiến độ
      Then biểu đồ cân nặng không có nhận xét

  @BR-f13-tien-do-hoc-vien-015
  Rule: Cân nặng và giấc ngủ làm tròn một chữ số thập phân, bước làm tròn tới số nguyên, số 5 làm tròn ra xa số 0

    @api
    Scenario Outline: Làm tròn giá trị tuần
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng, bước và giấc ngủ
      And học viên đã check-in <chi_so> ở tuần 2 lần lượt là <cac_gia_tri>
      When học viên xem trang tiến độ
      Then <chi_so> tuần "P1 T2" trên biểu đồ là "<gia_tri_hien>"

      Examples:
        | chi_so   | cac_gia_tri                       | gia_tri_hien |
        | cân nặng | 73,8; 73,88                       | 73,8         |
        | bước     | 9.296; 9.297; 9.297; 9.296; 9.297 | 9.297        |
        | giấc ngủ | 6,9; 7,0                          | 7,0          |

  # ---------- Thay đổi giáo án ----------

  @BR-f13-tien-do-hoc-vien-016
  Rule: Ngoài mốc phát hành, mốc thay đổi giáo án gồm các phiên bản sau phiên bản đầu tiên đang chờ, đang áp dụng hoặc đã được thay của các phase Đang chạy, Tạm dừng hoặc Đã kết thúc; phiên bản đã huỷ hoặc không được áp dụng không là mốc

    @ignore @chua-lam-f13
    @web
    Scenario: Phiên bản đang chờ có mốc hiệu lực
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      When học viên xem trang tiến độ
      Then thay đổi giáo án có mốc "Hiệu lực từ 24/11" với "Machine shoulder press: 3 → 4 set"

    @api
    Scenario: Phiên bản đã được thay vẫn là mốc
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "27/11/2026" hiệu lực từ "28/11/2026", đổi "Incline dumbbell press" từ 3 lên 4 set
      When học viên xem trang tiến độ
      Then các mốc thay đổi giáo án lần lượt hiệu lực từ "28/11", "24/11", "10/11"

    @api
    Scenario: Phiên bản đã huỷ không là mốc
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "26/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      And coach đã huỷ phiên bản đó
      When học viên xem trang tiến độ
      Then thay đổi giáo án chỉ có mốc phát hành phase "Accumulation 2"

    @api
    Scenario: Phiên bản chờ của phase đã kết thúc trước ngày hiệu lực không là mốc
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "28/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      And phase "Accumulation 2" đã kết thúc ngày "25/11/2026"
      When học viên xem trang tiến độ
      Then thay đổi giáo án chỉ có mốc phát hành phase "Accumulation 2"

  @BR-f13-tien-do-hoc-vien-017
  Rule: Các mốc thay đổi giáo án xếp theo ngày hiệu lực hiện tại mới nhất trước

    @api
    Scenario: Mốc mới nhất đứng trước, qua nhiều phase
      Given học viên đó có phase "Accumulation 1" bắt đầu "13/10/2026", 4 tuần, đã kết thúc ngày "09/11/2026"
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      When học viên xem trang tiến độ
      Then các mốc thay đổi giáo án lần lượt hiệu lực từ "24/11", "10/11", "13/10"


    @api
    Scenario: Phiên bản chờ lùi ngày hiệu lực theo tạm dừng
      Given hôm nay là "27/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "26/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set
      And phase "Accumulation 2" đã tạm dừng từ "24/11/2026" và tiếp tục ngày "26/11/2026"
      When học viên xem trang tiến độ
      Then thay đổi giáo án có mốc "Hiệu lực từ 28/11" với "Machine shoulder press: 3 → 4 set"

  @BR-f13-tien-do-hoc-vien-018
  Rule: Mỗi phase Đang chạy, Tạm dừng hoặc Đã kết thúc có một mốc phát hành hiệu lực từ ngày bắt đầu phase, kể cả khi chưa có phiên bản nào được ghi nhận

    @ignore @chua-lam-f13
    @web
    Scenario: Mốc phát hành của phase
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then thay đổi giáo án có mốc "Hiệu lực từ 10/11" với "Phát hành phase 1: Accumulation 2."
      And mốc phát hành không nêu ngày coach phát hành


  @BR-f13-tien-do-hoc-vien-019
  Rule: Mốc của phiên bản sau phiên bản đầu tiên nêu ngày hiệu lực, tóm tắt thay đổi và ngày coach tạo phiên bản, không nêu lý do, người sửa, số phiên bản hay thay đổi về thực đơn gốc

    @api
    Scenario: Mốc nêu ngày coach sửa, không nêu lý do
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set, lý do "vai trái mỏi ở set cuối"
      When học viên xem trang tiến độ
      Then mốc "Hiệu lực từ 24/11" nêu "Machine shoulder press: 3 → 4 set" và "Coach sửa 23/11."
      And học viên không thấy lý do "vai trái mỏi ở set cuối", tên coach hay số phiên bản

    @api
    Scenario: Phiên bản chỉ chốt lại thực đơn gốc
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", chỉ chốt lại thực đơn gốc
      When học viên xem trang tiến độ
      Then mốc "Hiệu lực từ 24/11" nêu "Cập nhật giáo án." và "Coach sửa 23/11."

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f13-tien-do-hoc-vien-001
  Rule: Học viên chỉ xem được tiến độ của chính mình; tài khoản coach không dùng được chức năng này

    @api
    Scenario: Học viên không thấy phase của học viên khác
      Given học viên "Hoàng Minh Đức" có phase "Strength 1" đang chạy từ "10/11/2026", 4 tuần
      And học viên "Phạm Hoàng Quân" có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên xem trang tiến độ
      Then danh sách phase của học viên chỉ có "Accumulation 2"

    @api
    Scenario: Coach không xem được tiến độ phía học viên
      Given coach "Duobexiuuu" đã đăng nhập
      When coach gọi chức năng tiến độ của học viên
      Then coach bị từ chối vì không phải học viên

  @NFR-f13-tien-do-hoc-vien-002
  Rule: Dữ liệu tiến độ trả cho học viên không chứa thông tin nội bộ của coach hay của phase Nháp

    @api
    Scenario: Dữ liệu tiến độ không lộ thông tin nội bộ
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, mục tiêu phase tiếp theo "Tăng volume thân trên"
      And coach đã tạo phiên bản giáo án của phase "Accumulation 2" ngày "23/11/2026" hiệu lực từ "24/11/2026", đổi "Machine shoulder press" từ 3 lên 4 set, lý do "vai trái mỏi ở set cuối"
      And học viên đó có phase nháp "Peak" bắt đầu "08/12/2026"
      And hồ sơ học viên đó có ghi chú nội bộ "Hay bỏ buổi thứ Bảy"
      When học viên xem trang tiến độ
      Then dữ liệu tiến độ không chứa "vai trái mỏi ở set cuối", "Tăng volume thân trên", "Peak", "Hay bỏ buổi thứ Bảy" hay tên coach

  @NFR-f13-tien-do-hoc-vien-003
  Rule: Trung bình tuần của học viên trùng con số coach thấy ở tab tiến độ

    @api
    Scenario: Cùng tuần cùng chỉ số thì học viên và coach thấy cùng con số
      Given học viên đó có phase "Accumulation 2" đang chạy từ "10/11/2026", 4 tuần, theo dõi cân nặng
      And học viên đã check-in cân nặng ngày "17/11/2026" là 72,6 kg
      And học viên đã check-in cân nặng ngày "19/11/2026" là 72,2 kg
      When học viên xem trang tiến độ
      Then cân nặng tuần "P1 T2" trên biểu đồ là 72,4, bằng trung bình cân nặng tuần 2 coach thấy ở tab tiến độ của phase "Accumulation 2"
