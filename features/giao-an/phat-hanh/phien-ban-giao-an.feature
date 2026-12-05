@api
Feature: Phiên bản giáo án của phase đang chạy
  # spec: docs/agentic-workflow/specs/2026-12-05-f06b-phien-ban-giao-an.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn chỉnh giáo án của phase đang chạy bằng phiên bản mới có ngày hiệu lực và lý do
  Để học viên tập theo nội dung mới từ đúng ngày đó, phần đã tập không bị đổi, và mọi lần chỉnh đều có vết

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập
    And hôm nay là "23/11/2026" theo giờ Việt Nam

  # ---------- Tạo phiên bản ----------

  @BR-f06b-phien-ban-giao-an-001
  Rule: Nội dung của phase Đang chạy thay đổi được bằng cách tạo một phiên bản mới

    @ignore @chua-lam-f06b
    Scenario: Tạo phiên bản đổi liều một bài
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" đang chờ
      And Bản 2 của phase "Phase 2" có bài "Machine shoulder press" 4 set

    @ignore @chua-lam-f06b
    Scenario Outline: Mọi loại nội dung đều đổi được qua phiên bản
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với <thay_doi>, hiệu lực "24/11/2026", lý do "điều chỉnh"
      Then phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" đang chờ
      And Bản 2 của phase "Phase 2" có <thay_doi>

      Examples:
        | thay_doi                                  |
        | thực đơn ngày tập thêm món "Ức gà 150 g"  |
        | chỉ tiêu bước mỗi ngày 10.000 bước        |

  @BR-f06b-phien-ban-giao-an-002
  Rule: Tên phase, mục tiêu và ghi chú lịch tuần của phase Đang chạy thay đổi được qua phiên bản

    @ignore @chua-lam-f06b
    Scenario: Đổi tên và mục tiêu phase qua phiên bản
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với tên "Phase 2 — giảm tải", mục tiêu "Giữ sức, giảm tải vai" và ghi chú lịch tuần "Tuần 3 nghỉ vai", hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then Bản 2 của phase "Phase 2" có tên "Phase 2 — giảm tải", mục tiêu "Giữ sức, giảm tải vai" và ghi chú lịch tuần "Tuần 3 nghỉ vai"

  @BR-f06b-phien-ban-giao-an-003
  Rule: Phiên bản không đổi được ngày bắt đầu và số tuần của phase

    @ignore @chua-lam-f06b
    Scenario Outline: Phiên bản đổi ngày bắt đầu hoặc số tuần bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với <thay_doi>, hiệu lực "24/11/2026", lý do "đổi lịch"
      Then việc tạo phiên bản bị từ chối vì phiên bản không đổi được ngày bắt đầu và số tuần
      And phase "Phase 2" chỉ có Bản 1

      Examples:
        | thay_doi                     |
        | số tuần 6                    |
        | ngày bắt đầu "12/11/2026"    |

  @BR-f06b-phien-ban-giao-an-004
  Rule: Chỉ phase Đang chạy tạo được phiên bản

    @ignore @chua-lam-f06b
    Scenario Outline: Không tạo được phiên bản cho phase không đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach tạo phiên bản cho phase "Phase 3" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "điều chỉnh"
      Then việc tạo phiên bản bị từ chối vì phase không đang chạy
      And phase "Phase 3" không thêm phiên bản nào

      Examples:
        | trang_thai                          |
        | ở dạng nháp                         |
        | đã lên lịch bắt đầu "08/12/2026"    |
        | đã kết thúc ngày "20/11/2026"       |

  @BR-f06b-phien-ban-giao-an-005
  Rule: Phase của học viên đã kết thúc coaching không tạo được phiên bản

    @ignore @chua-lam-f06b
    Scenario: Học viên đang tạm dừng coaching vẫn được chỉnh giáo án
      Given học viên "Hoàng Minh Đức" đang tạm dừng coaching
      And học viên đó có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "điều chỉnh"
      Then phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" đang chờ

    @ignore @chua-lam-f06b
    Scenario: Học viên đã kết thúc coaching không chỉnh được giáo án
      Given học viên "Hoàng Minh Đức" đã kết thúc coaching
      And học viên đó có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "điều chỉnh"
      Then việc tạo phiên bản bị từ chối vì học viên đã kết thúc coaching
      And phase "Phase 2" chỉ có Bản 1

  @BR-f06b-phien-ban-giao-an-006
  Rule: Phiên bản bắt buộc có lý do không rỗng

    @ignore @chua-lam-f06b
    Scenario: Phiên bản không có lý do bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026" mà không ghi lý do
      Then việc tạo phiên bản bị từ chối vì thiếu lý do
      And phase "Phase 2" chỉ có Bản 1

  @BR-f06b-phien-ban-giao-an-007
  Rule: Người tạo và thời điểm tạo phiên bản là người đang thực hiện và thời điểm hệ thống lúc tạo

    @ignore @chua-lam-f06b
    Scenario: Phiên bản ghi người tạo và thời điểm tạo
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And thời điểm hiện tại là "23/11/2026 10:40" theo giờ Việt Nam
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then Bản 2 của phase "Phase 2" do "Coach Duobexiuuu" tạo lúc "23/11/2026 10:40"

  @BR-f06b-phien-ban-giao-an-008
  Rule: Ngày hiệu lực của phiên bản không sớm hơn hôm nay theo giờ Việt Nam

    @ignore @chua-lam-f06b
    Scenario: Phiên bản có hiệu lực ngay hôm nay
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "23/11/2026", lý do "vai trái mỏi"
      Then phase "Phase 2" có Bản 2 hiệu lực "23/11/2026" đang áp dụng

    @ignore @chua-lam-f06b
    Scenario: Ngày hiệu lực đã qua bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "22/11/2026", lý do "vai trái mỏi"
      Then việc tạo phiên bản bị từ chối vì ngày hiệu lực đã qua
      And phase "Phase 2" chỉ có Bản 1

    @ignore @chua-lam-f06b
    Scenario: Vừa qua nửa đêm giờ Việt Nam thì hôm nay là ngày mới
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And thời điểm hiện tại là "23/11/2026 00:05" theo giờ Việt Nam
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "23/11/2026", lý do "vai trái mỏi"
      Then phase "Phase 2" có Bản 2 hiệu lực "23/11/2026" đang áp dụng

  @BR-f06b-phien-ban-giao-an-009
  Rule: Ngày hiệu lực không muộn hơn ngày kết thúc dự kiến của phase, khi hôm nay chưa qua ngày kết thúc dự kiến

    @ignore @chua-lam-f06b
    Scenario: Hiệu lực đúng ngày kết thúc dự kiến được nhận
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "07/12/2026", lý do "tuần cuối giảm tải"
      Then phase "Phase 2" có Bản 2 hiệu lực "07/12/2026" đang chờ

    @ignore @chua-lam-f06b
    Scenario: Hiệu lực sau ngày kết thúc dự kiến bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "08/12/2026", lý do "tuần cuối giảm tải"
      Then việc tạo phiên bản bị từ chối vì ngày hiệu lực sau ngày kết thúc dự kiến của phase
      And phase "Phase 2" chỉ có Bản 1

  @BR-f06b-phien-ban-giao-an-010
  Rule: Phase Đang chạy đã qua ngày kết thúc dự kiến chỉ nhận phiên bản có ngày hiệu lực là hôm nay

    @ignore @chua-lam-f06b
    Scenario: Phase quá ngày kết thúc dự kiến nhận phiên bản hiệu lực hôm nay
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "09/12/2026", lý do "thêm tuần giữ sức"
      Then phase "Phase 2" có Bản 2 hiệu lực "09/12/2026" đang áp dụng

    @ignore @chua-lam-f06b
    Scenario: Phase quá ngày kết thúc dự kiến không nhận phiên bản cho ngày sau
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "10/12/2026", lý do "thêm tuần giữ sức"
      Then việc tạo phiên bản bị từ chối vì phase đã qua ngày kết thúc dự kiến chỉ nhận hiệu lực hôm nay
      And phase "Phase 2" chỉ có Bản 1

  @BR-f06b-phien-ban-giao-an-011
  Rule: Hai phiên bản của cùng một phase không có cùng ngày hiệu lực

    @ignore @chua-lam-f06b
    Scenario: Phiên bản trùng ngày hiệu lực với phiên bản đã có bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "23/11/2026"
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "23/11/2026", lý do "chỉnh thêm"
      Then việc tạo phiên bản bị từ chối vì đã có phiên bản cùng ngày hiệu lực
      And phase "Phase 2" có 2 phiên bản

  @BR-f06b-phien-ban-giao-an-012
  Rule: Mỗi phase có tối đa một phiên bản chưa tới ngày hiệu lực

    @ignore @chua-lam-f06b
    Scenario: Đang có phiên bản chờ thì không tạo thêm phiên bản chờ khác
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026"
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "01/12/2026", lý do "chỉnh thêm"
      Then việc tạo phiên bản bị từ chối vì phase đang có phiên bản chờ hiệu lực
      And phase "Phase 2" có 2 phiên bản

    @ignore @chua-lam-f06b
    Scenario: Phiên bản đã áp dụng hôm nay không tính là phiên bản chờ
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "23/11/2026"
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "28/11/2026", lý do "chỉnh thêm"
      Then phase "Phase 2" có Bản 3 hiệu lực "28/11/2026" đang chờ

  @BR-f06b-phien-ban-giao-an-026
  Rule: Nội dung của một phiên bản phải khác nội dung của phiên bản liền trước nó

    @ignore @chua-lam-f06b
    Scenario: Phiên bản không thay đổi gì bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với nội dung y hệt Bản 1, hiệu lực "24/11/2026", lý do "ghi mốc"
      Then việc tạo phiên bản bị từ chối vì phiên bản không có thay đổi
      And phase "Phase 2" chỉ có Bản 1

    @ignore @chua-lam-f06b
    Scenario: Sửa phiên bản chờ về y hệt phiên bản trước bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026" với bài "Machine shoulder press" 4 set
      When coach sửa Bản 2 của phase "Phase 2" về bài "Machine shoulder press" 3 set
      Then việc sửa phiên bản bị từ chối vì phiên bản không có thay đổi
      And Bản 2 của phase "Phase 2" vẫn có bài "Machine shoulder press" 4 set

  # ---------- Sửa, huỷ phiên bản ----------

  @BR-f06b-phien-ban-giao-an-013
  Rule: Phiên bản chưa tới ngày hiệu lực sửa được nội dung, ngày hiệu lực và lý do

    @ignore @chua-lam-f06b
    Scenario: Sửa phiên bản chờ
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026" với bài "Machine shoulder press" 4 set
      When coach sửa Bản 2 của phase "Phase 2" thành bài "Machine shoulder press" 5 set, hiệu lực "30/11/2026"
      Then Bản 2 của phase "Phase 2" có bài "Machine shoulder press" 5 set, hiệu lực "30/11/2026"

    @ignore @chua-lam-f06b
    Scenario: Sửa phiên bản chờ về ngày đã qua bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026"
      When coach sửa ngày hiệu lực Bản 2 của phase "Phase 2" thành "20/11/2026"
      Then việc sửa phiên bản bị từ chối vì ngày hiệu lực đã qua
      And Bản 2 của phase "Phase 2" vẫn hiệu lực "28/11/2026"

  @BR-f06b-phien-ban-giao-an-014
  Rule: Phiên bản chưa tới ngày hiệu lực huỷ được; phiên bản đã huỷ không bao giờ được áp dụng

    @ignore @chua-lam-f06b
    Scenario: Huỷ phiên bản chờ
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026"
      When coach huỷ Bản 2 của phase "Phase 2"
      Then ngày "28/11/2026" của phase "Phase 2" áp dụng Bản 1

  @BR-f06b-phien-ban-giao-an-015
  Rule: Phiên bản đã tới ngày hiệu lực không sửa và không huỷ được

    @ignore @chua-lam-f06b
    Scenario: Không sửa được phiên bản đã tới ngày hiệu lực
      Given hôm nay là "24/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" với bài "Machine shoulder press" 4 set
      When coach sửa Bản 2 của phase "Phase 2" thành bài "Machine shoulder press" 5 set
      Then việc sửa phiên bản bị từ chối vì phiên bản đã có hiệu lực
      And Bản 2 của phase "Phase 2" vẫn có bài "Machine shoulder press" 4 set

    @ignore @chua-lam-f06b
    Scenario: Không huỷ được Bản 1
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach huỷ Bản 1 của phase "Phase 2"
      Then việc huỷ phiên bản bị từ chối vì phiên bản đã có hiệu lực
      And phase "Phase 2" vẫn có Bản 1

  @BR-f06b-phien-ban-giao-an-016
  Rule: Khi phase kết thúc, phiên bản chưa tới ngày hiệu lực của phase đó không bao giờ được áp dụng

    @ignore @chua-lam-f06b
    Scenario: Phiên bản chờ của phase đã kết thúc không được áp dụng
      Given hôm nay là "26/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026"
      When coach kết thúc phase "Phase 2"
      Then Bản 2 của phase "Phase 2" ở trạng thái chưa áp dụng
      And ngày "28/11/2026" của phase "Phase 2" không áp dụng Bản 2

  # ---------- Phiên bản áp dụng, tóm tắt, lịch sử ----------

  @BR-f06b-phien-ban-giao-an-017
  Rule: Phiên bản áp dụng cho một ngày của phase là phiên bản còn hiệu lực có ngày hiệu lực muộn nhất không sau ngày đó, tính từ 00:00 giờ Việt Nam của ngày hiệu lực

    @ignore @chua-lam-f06b
    Scenario: Mỗi ngày áp dụng đúng một phiên bản
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "24/11/2026"
      When coach xem phiên bản áp dụng của phase "Phase 2" cho ngày "23/11/2026" và ngày "24/11/2026"
      Then ngày "23/11/2026" của phase "Phase 2" áp dụng Bản 1
      And ngày "24/11/2026" của phase "Phase 2" áp dụng Bản 2



  @BR-f06b-phien-ban-giao-an-018
  Rule: Tạo hoặc sửa một phiên bản không làm thay đổi nội dung của phiên bản khác

    @ignore @chua-lam-f06b
    Scenario: Ngày đã qua giữ nội dung của phiên bản lúc đó
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then nội dung ngày "20/11/2026" của phase "Phase 2" có bài "Machine shoulder press" 3 set
      And nội dung ngày "24/11/2026" của phase "Phase 2" có bài "Machine shoulder press" 4 set

    @ignore @chua-lam-f06b
    Scenario: Sửa phiên bản chờ không làm đổi Bản 1
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026" với bài "Machine shoulder press" 4 set
      When coach sửa Bản 2 của phase "Phase 2" thành bài "Machine shoulder press" 5 set
      Then Bản 1 của phase "Phase 2" vẫn có bài "Machine shoulder press" 3 set

  @BR-f06b-phien-ban-giao-an-019
  Rule: Mỗi phiên bản có tóm tắt thay đổi do hệ thống liệt kê, so với phiên bản liền trước nó

    @ignore @chua-lam-f06b
    Scenario: Tóm tắt liệt kê các thay đổi so với phiên bản trước
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set và tên "Phase 2 — giảm tải", hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then tóm tắt thay đổi của Bản 2 gồm "Machine shoulder press: 3 → 4 set" và "đổi tên phase"

  @BR-f06b-phien-ban-giao-an-020
  Rule: Tạo, sửa và huỷ phiên bản đều ghi một dòng lịch sử phase gồm người thực hiện, thời điểm, số bản, ngày hiệu lực và lý do; thao tác bị từ chối không ghi lịch sử

    @ignore @chua-lam-f06b
    Scenario: Tạo phiên bản ghi lịch sử phase
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And thời điểm hiện tại là "23/11/2026 10:40" theo giờ Việt Nam
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026", lý do "vai trái mỏi"
      Then lịch sử của phase "Phase 2" có dòng tạo Bản 2 hiệu lực "24/11/2026", lý do "vai trái mỏi", của "Coach Duobexiuuu" lúc "23/11/2026 10:40"

    @ignore @chua-lam-f06b
    Scenario: Huỷ phiên bản ghi lịch sử phase
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026"
      And thời điểm hiện tại là "23/11/2026 10:40" theo giờ Việt Nam
      When coach huỷ Bản 2 của phase "Phase 2"
      Then lịch sử của phase "Phase 2" có dòng huỷ Bản 2 hiệu lực "28/11/2026" của "Coach Duobexiuuu" lúc "23/11/2026 10:40"

    @ignore @chua-lam-f06b
    Scenario: Tạo phiên bản bị từ chối không ghi lịch sử
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "24/11/2026" mà không ghi lý do
      Then lịch sử của phase "Phase 2" không thêm dòng nào

  # ---------- Bản 1 và nội dung phase ----------

  @BR-f06b-phien-ban-giao-an-021
  Rule: Khi phase chuyển sang Đang chạy, phase có Bản 1 mang nội dung của phase tại lúc đó, hiệu lực từ ngày bắt đầu phase, lý do "Phát hành ban đầu"

    @ignore @chua-lam-f06b
    Scenario: Phase đã lên lịch tự chạy có Bản 1
      Given hôm nay là "08/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đã lên lịch bắt đầu "10/11/2026" và không có phase nào đang chạy
      When thời điểm hiện tại là "10/11/2026 00:00" theo giờ Việt Nam
      Then phase "Phase 2" có Bản 1 hiệu lực "10/11/2026", lý do "Phát hành ban đầu", tóm tắt "Phát hành ban đầu"

    @ignore @chua-lam-f06b
    Scenario: Phase phát hành và chạy ngay có Bản 1 từ hôm nay
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 2" bắt đầu "23/11/2026", 4 tuần, đủ buổi và bài
      And học viên đó không có phase nào đang chạy
      When coach phát hành phase "Phase 2"
      Then phase "Phase 2" có Bản 1 hiệu lực "23/11/2026", lý do "Phát hành ban đầu"

    @ignore @chua-lam-f06b
    Scenario: Bản 1 mang nội dung đã sửa lúc phase còn đã lên lịch
      Given hôm nay là "08/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đã lên lịch bắt đầu "10/11/2026", bài "Machine shoulder press" 3 set, và không có phase nào đang chạy
      And coach đã sửa phase "Phase 2" thành bài "Machine shoulder press" 4 set
      When thời điểm hiện tại là "10/11/2026 00:00" theo giờ Việt Nam
      Then Bản 1 của phase "Phase 2" có bài "Machine shoulder press" 4 set

    @ignore @chua-lam-f06b
    Scenario: Phase kế tiếp giữ ngày hẹn có Bản 1 từ ngày hẹn
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach kết thúc phase "Phase 2" và giữ ngày đã hẹn cho phase kế tiếp
      Then phase "Phase 3" có Bản 1 hiệu lực "08/12/2026", lý do "Phát hành ban đầu"

  @BR-f06b-phien-ban-giao-an-022
  Rule: Phase chưa từng Đang chạy không có phiên bản

    @ignore @chua-lam-f06b
    Scenario Outline: Phase chưa chạy không có phiên bản
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach xem các phiên bản của phase "Phase 3"
      Then phase "Phase 3" không có phiên bản nào

      Examples:
        | trang_thai                          |
        | ở dạng nháp                         |
        | đã lên lịch bắt đầu "08/12/2026"    |

  @BR-f06b-phien-ban-giao-an-023
  Rule: Nội dung của phase Đang chạy hoặc đã Kết thúc tại một ngày là nội dung của phiên bản áp dụng ngày đó

    @ignore @chua-lam-f06b
    Scenario: Tên phase hôm nay theo phiên bản đang áp dụng
      Given hôm nay là "24/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" với tên "Phase 2 — giảm tải"
      When coach xem phase đang chạy của học viên "Hoàng Minh Đức"
      Then phase đang chạy của học viên "Hoàng Minh Đức" hôm nay có tên "Phase 2 — giảm tải"

  @BR-f06b-phien-ban-giao-an-024
  Rule: Nội dung hiện tại của phase đã Kết thúc là nội dung của phiên bản áp dụng vào ngày kết thúc thực tế

    @ignore @chua-lam-f06b
    Scenario: Phase đã kết thúc giữ nội dung phiên bản áp dụng ngày kết thúc
      Given hôm nay là "26/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "24/11/2026" với bài "Machine shoulder press" 4 set
      And phase "Phase 2" có Bản 3 hiệu lực "28/11/2026" với bài "Machine shoulder press" 5 set
      When coach kết thúc phase "Phase 2"
      Then nội dung hiện tại của phase "Phase 2" có bài "Machine shoulder press" 4 set

  # ---------- Nhân bản ----------

  @BR-f06b-phien-ban-giao-an-025
  Rule: Nhân bản một phase có phiên bản thì bản nhân bản mang nội dung của phiên bản mới nhất chưa bị huỷ (kể cả chưa tới ngày hiệu lực) và không mang theo phiên bản nào

    @ignore @chua-lam-f06b
    Scenario: Nhân bản lấy nội dung phiên bản chờ
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026" với bài "Machine shoulder press" 4 set
      And coach có học viên "Trần Thu Hà"
      When coach nhân bản phase "Phase 2" cho học viên "Trần Thu Hà" bắt đầu "07/12/2026"
      Then học viên "Trần Thu Hà" có phase nháp mới với bài "Machine shoulder press" 4 set
      And phase nháp mới đó không có phiên bản nào

    @ignore @chua-lam-f06b
    Scenario: Nhân bản phase đã kết thúc lấy phiên bản mới nhất
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc với Bản 1, Bản 2 và Bản 3 đều đã áp dụng, Bản 3 có bài "Machine shoulder press" 5 set
      And coach có học viên "Trần Thu Hà"
      When coach nhân bản phase "Phase 1" cho học viên "Trần Thu Hà" bắt đầu "07/12/2026"
      Then học viên "Trần Thu Hà" có phase nháp mới với bài "Machine shoulder press" 5 set

    @ignore @chua-lam-f06b
    Scenario: Nhân bản bỏ qua phiên bản đã huỷ
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And phase "Phase 2" có Bản 2 hiệu lực "28/11/2026" với bài "Machine shoulder press" 4 set
      And coach đã huỷ Bản 2 của phase "Phase 2"
      And coach có học viên "Trần Thu Hà"
      When coach nhân bản phase "Phase 2" cho học viên "Trần Thu Hà" bắt đầu "07/12/2026"
      Then học viên "Trần Thu Hà" có phase nháp mới với bài "Machine shoulder press" 3 set

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f06b-phien-ban-giao-an-002
  Rule: Hai thao tác cùng lúc trên phiên bản của một phase không tạo ra hai phiên bản chờ hay hai phiên bản cùng ngày hiệu lực

    @integration
    @ignore @chua-lam-f06b
    Scenario: Hai lần tạo phiên bản chờ cùng lúc chỉ một lần thành công
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      When coach tạo đồng thời hai phiên bản cho phase "Phase 2" với bài "Machine shoulder press" 4 set, hiệu lực "28/11/2026" và "01/12/2026"
      Then một lần tạo thành công, lần còn lại bị từ chối vì xung đột
      And phase "Phase 2" có đúng một phiên bản chờ hiệu lực

  @NFR-f06b-phien-ban-giao-an-003
  Rule: Chỉ coach sở hữu học viên tạo, sửa, huỷ và xem phiên bản

    @ignore @chua-lam-f06b
    Scenario: Học viên không tạo được phiên bản
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, bài "Machine shoulder press" 3 set
      And học viên "Hoàng Minh Đức" đã đăng nhập
      When học viên đó gọi thao tác tạo phiên bản cho phase "Phase 2"
      Then thao tác bị từ chối vì không có quyền
      And phase "Phase 2" chỉ có Bản 1
