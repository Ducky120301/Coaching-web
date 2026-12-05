@api
Feature: Phát hành phase và vòng đời phase
  # spec: docs/agentic-workflow/specs/2026-12-04-f06a-phat-hanh-vong-doi.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn kiểm tra rồi phát hành ngay hoặc lên lịch phase cho học viên, và tự quyết định khi nào phase kết thúc
  Để học viên luôn có đúng một giáo án đang chạy, chuyển phase liền mạch, và mọi lần đổi trạng thái đều có vết

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập
    And hôm nay là "04/12/2026" theo giờ Việt Nam

  # ---------- Điều kiện phát hành ----------

  @BR-f06a-phat-hanh-vong-doi-001
  Rule: Chỉ phase Nháp được phát hành

    Scenario: Phát hành phase nháp đủ buổi
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 3"
      Then phase "Phase 3" được phát hành

    Scenario: Không phát hành lại phase đã lên lịch
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối vì phase không còn là nháp
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "08/12/2026"

  @BR-f06a-phat-hanh-vong-doi-002
  Rule: Phase của học viên đã kết thúc coaching không phát hành được

    Scenario: Phát hành được cho học viên đang tạm dừng coaching
      Given học viên "Vũ Thảo Phương" có phase nháp "Phase 1" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And học viên đó đang tạm dừng coaching
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" đã lên lịch bắt đầu "08/12/2026"

    Scenario: Không phát hành phase của học viên đã kết thúc coaching
      Given học viên "Đỗ Gia Huy" có phase nháp "Phase 1" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And học viên đó đã kết thúc coaching
      When coach phát hành phase "Phase 1"
      Then việc phát hành bị từ chối vì học viên đã kết thúc coaching
      And phase "Phase 1" vẫn là nháp

  @BR-f06a-phat-hanh-vong-doi-003
  Rule: Phase được phát hành phải có ít nhất một buổi được xếp vào một thứ trong tuần

    Scenario: Phase chỉ có một buổi trong tuần vẫn phát hành được
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 1" bắt đầu "09/12/2026", 1 tuần
      And phase đó chỉ có buổi "Full body" xếp vào Chủ nhật với 5 bài
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" được phát hành

    Scenario: Phase chưa có buổi nào không phát hành được
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 1" bắt đầu "09/12/2026" chưa có buổi nào
      When coach phát hành phase "Phase 1"
      Then việc phát hành bị từ chối vì phase chưa có buổi tập
      And phase "Phase 1" vẫn là nháp

  @BR-f06a-phat-hanh-vong-doi-004
  Rule: Mỗi buổi đã xếp thứ của phase được phát hành phải có ít nhất một bài; khi từ chối, mọi buổi thiếu bài đều được nêu tên

    Scenario: Từ chối và nêu mọi buổi thiếu bài
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And buổi "Pull" xếp Thứ Ba và buổi "Legs" xếp Thứ Sáu của phase đó chưa có bài nào
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối, nêu các buổi thiếu bài "Pull" và "Legs"
      And phase "Phase 3" vẫn là nháp

  @BR-f06a-phat-hanh-vong-doi-005
  Rule: Phase được phát hành không được có buổi chưa xếp vào thứ nào

    Scenario: Từ chối khi còn buổi chưa xếp thứ
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And phase đó có buổi "Cardio" có bài nhưng chưa xếp vào thứ nào
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối, nêu buổi chưa xếp thứ "Cardio"
      And phase "Phase 3" vẫn là nháp

  @BR-f06a-phat-hanh-vong-doi-006
  Rule: Phase có ngày kết thúc dự kiến trước hôm nay vẫn phát hành được; coach tự kết thúc phase đó

    Scenario: Phase đã qua toàn bộ ngày dự kiến vẫn phát hành được và đang chạy
      Given học viên "Hoàng Minh Đức" chưa có phase nào đang chạy
      And học viên đó có phase nháp "Phase 1" bắt đầu "01/10/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" đang chạy

  @BR-f06a-phat-hanh-vong-doi-007
  Rule: Khoảng ngày của phase được phát hành không được chồng lên khoảng ngày của phase Đã lên lịch hoặc Đang chạy trong cùng chương trình

    Scenario: Phase nối tiếp ngay sau phase đang chạy phát hành được
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 3"
      Then phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"

    Scenario: Phase chồng ngày phase đang chạy không phát hành được
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 3" bắt đầu "01/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối vì chồng ngày phase "Phase 2" từ "10/11/2026" đến "07/12/2026"
      And phase "Phase 3" vẫn là nháp

    Scenario: Hai phase nháp cùng ngày chỉ phát hành được một
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3A" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And học viên đó có phase nháp "Phase 3B" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And coach đã phát hành phase "Phase 3A"
      When coach phát hành phase "Phase 3B"
      Then việc phát hành bị từ chối vì chồng ngày phase "Phase 3A" từ "08/12/2026" đến "04/01/2027"

  # ---------- Cảnh báo không chặn ----------

  @BR-f06a-phat-hanh-vong-doi-008
  Rule: Bài trong phase chưa có video mẫu tạo một cảnh báo cho mỗi bài và không chặn phát hành

    Scenario: Bài thiếu video ở nhiều buổi chỉ có một cảnh báo
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And bài "Landmine press" chưa có video mẫu trong thư viện và có ở 3 buổi của phase đó
      When coach kiểm tra phase "Phase 3" trước khi phát hành
      Then kết quả kiểm tra có đúng một cảnh báo thiếu video cho "Landmine press"
      And phase "Phase 3" đủ điều kiện phát hành

    Scenario: Thêm video trong thư viện thì hết cảnh báo
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And bài "Landmine press" chưa có video mẫu trong thư viện và có ở 3 buổi của phase đó
      And coach đã thêm video mẫu cho "Landmine press" trong thư viện
      When coach kiểm tra phase "Phase 3" trước khi phát hành
      Then kết quả kiểm tra không có cảnh báo thiếu video

  @BR-f06a-phat-hanh-vong-doi-009
  Rule: Số buổi đã xếp thứ khác số buổi mỗi tuần đã khai báo của phase tạo cảnh báo và không chặn phát hành

    Scenario: Xếp thiếu buổi so với khai báo chỉ cảnh báo
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, khai báo 5 buổi mỗi tuần
      And phase đó mới xếp 4 buổi, buổi nào cũng có bài
      When coach kiểm tra phase "Phase 3" trước khi phát hành
      Then kết quả kiểm tra có cảnh báo đã xếp 4 trên 5 buổi mỗi tuần
      And phase "Phase 3" đủ điều kiện phát hành

  @BR-f06a-phat-hanh-vong-doi-010
  Rule: Thực đơn của phase không có món nào tạo cảnh báo và không chặn phát hành

    Scenario: Phase chỉ giao lịch tập vẫn phát hành được
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And thực đơn của phase đó chưa có món nào
      When coach kiểm tra phase "Phase 3" trước khi phát hành
      Then kết quả kiểm tra có cảnh báo thực đơn trống
      And phase "Phase 3" đủ điều kiện phát hành

  @BR-f06a-phat-hanh-vong-doi-011
  Rule: Phase không theo dõi chỉ số check-in nào tạo cảnh báo và không chặn phát hành

    Scenario: Không theo dõi chỉ số check-in nào chỉ cảnh báo
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And phase đó không theo dõi chỉ số check-in nào
      When coach kiểm tra phase "Phase 3" trước khi phát hành
      Then kết quả kiểm tra có cảnh báo chưa theo dõi chỉ số check-in nào
      And phase "Phase 3" đủ điều kiện phát hành

  # ---------- Trạng thái khi phát hành ----------

  @BR-f06a-phat-hanh-vong-doi-012
  Rule: Phase được phát hành với ngày bắt đầu từ hôm nay trở về trước, khi chương trình không có phase Đang chạy, chuyển ngay sang Đang chạy

    Scenario: Phát hành phase bắt đầu hôm nay
      Given học viên "Hoàng Minh Đức" chưa có phase nào đang chạy
      And học viên đó có phase nháp "Phase 1" bắt đầu "04/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" đang chạy, hôm nay thuộc tuần 1

    Scenario: Phát hành phase của học viên cũ bắt đầu trong quá khứ
      Given học viên "Hoàng Minh Đức" chưa có phase nào đang chạy
      And học viên đó có phase nháp "Phase 1" bắt đầu "10/11/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" đang chạy, hôm nay thuộc tuần 4 từ "01/12/2026" đến "07/12/2026"

  @BR-f06a-phat-hanh-vong-doi-013
  Rule: Phase có ngày bắt đầu từ hôm nay trở về trước không phát hành được khi chương trình đang có phase Đang chạy

    Scenario: Phát hành ngay khi phase trước còn đang chạy bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "03/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 3" bắt đầu "01/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối vì phase "Phase 2" đang chạy
      And phase "Phase 3" vẫn là nháp
      And phase "Phase 2" vẫn đang chạy

    Scenario: Kết thúc phase đang chạy rồi phát hành thì phase mới chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "03/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 3" bắt đầu "01/12/2026", 4 tuần, đủ buổi và bài
      And coach đã kết thúc phase "Phase 2"
      When coach phát hành phase "Phase 3"
      Then phase "Phase 3" đang chạy

    Scenario: Lên lịch phase kế tiếp trong lúc phase trước còn đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 3"
      Then phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      And phase "Phase 2" vẫn đang chạy

  @BR-f06a-phat-hanh-vong-doi-014
  Rule: Phase được phát hành với ngày bắt đầu sau hôm nay chuyển sang Đã lên lịch

    Scenario: Phát hành phase bắt đầu trong tương lai
      Given học viên "Hoàng Minh Đức" chưa có phase nào đang chạy
      And học viên đó có phase nháp "Phase 1" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      When coach phát hành phase "Phase 1"
      Then phase "Phase 1" đã lên lịch bắt đầu "08/12/2026"

  # ---------- Tự chuyển Đã lên lịch → Đang chạy ----------

  @BR-f06a-phat-hanh-vong-doi-015
  Rule: Phase Đã lên lịch chuyển sang Đang chạy khi ngày hiện tại theo giờ Việt Nam đã tới ngày bắt đầu và chương trình không có phase Đang chạy

    @ignore @chua-lam-f06a
    Scenario Outline: Phase đã lên lịch chạy từ 00:00 giờ Việt Nam của ngày bắt đầu
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      When thời điểm hiện tại là "<thoi_diem>" theo giờ Việt Nam
      Then phase "Phase 3" <trang_thai>

      Examples:
        | thoi_diem        | trang_thai        |
        | 07/12/2026 23:59 | vẫn đã lên lịch   |
        | 08/12/2026 00:00 | đang chạy         |

    @ignore @chua-lam-f06a
    Scenario: Hệ thống ngừng qua nửa đêm vẫn chạy phase khi hoạt động lại
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      And hệ thống không hoạt động từ "07/12/2026 22:00" đến "08/12/2026 07:00" theo giờ Việt Nam
      When thời điểm hiện tại là "08/12/2026 07:00" theo giờ Việt Nam
      Then phase "Phase 3" đang chạy

    @ignore @chua-lam-f06a
    Scenario: Đổi ngày bắt đầu của phase đã lên lịch về hôm nay thì phase chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      When coach đổi ngày bắt đầu của phase "Phase 3" thành "04/12/2026"
      Then phase "Phase 3" đang chạy

  @BR-f06a-phat-hanh-vong-doi-016
  Rule: Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình đang có phase Đang chạy, kể cả khi đã quá ngày bắt đầu

    Scenario: Phase kế tiếp chờ phase trước còn chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When thời điểm hiện tại là "08/12/2026 00:00" theo giờ Việt Nam
      Then phase "Phase 3" vẫn đã lên lịch
      And phase "Phase 2" vẫn đang chạy

  @BR-f06a-phat-hanh-vong-doi-017
  Rule: Khi chương trình có nhiều phase Đã lên lịch cùng đã tới ngày bắt đầu, chỉ phase có ngày bắt đầu sớm nhất chuyển sang Đang chạy

    @ignore @chua-lam-f06a
    Scenario: Chỉ phase hẹn sớm nhất được chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "25/11/2026", 1 tuần
      And học viên đó có phase "Phase 4" đã lên lịch bắt đầu "02/12/2026"
      And học viên đó không có phase nào đang chạy
      When thời điểm hiện tại là "04/12/2026 08:00" theo giờ Việt Nam
      Then phase "Phase 3" đang chạy
      And phase "Phase 4" vẫn đã lên lịch

  @BR-f06a-phat-hanh-vong-doi-018
  Rule: Phase Đã lên lịch của học viên đã kết thúc coaching không tự chuyển sang Đang chạy

    @ignore @chua-lam-f06a
    Scenario Outline: Trạng thái coaching quyết định phase có tự chạy hay không
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      And học viên đó <trang_thai_coaching>
      When thời điểm hiện tại là "08/12/2026 00:00" theo giờ Việt Nam
      Then phase "Phase 3" <ket_qua>

      Examples:
        | trang_thai_coaching    | ket_qua         |
        | đã kết thúc coaching   | vẫn đã lên lịch |
        | đang tạm dừng coaching | đang chạy       |

  # ---------- Kết thúc phase ----------

  @BR-f06a-phat-hanh-vong-doi-019
  Rule: Chỉ phase Đang chạy kết thúc được

    @ignore @chua-lam-f06a
    Scenario: Kết thúc phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2"
      Then phase "Phase 2" đã kết thúc

    @ignore @chua-lam-f06a
    Scenario Outline: Không kết thúc được phase chưa chạy hoặc đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach kết thúc phase "Phase 3"
      Then việc kết thúc bị từ chối vì phase không đang chạy
      And phase "Phase 3" vẫn <trang_thai_sau>

      Examples:
        | trang_thai                           | trang_thai_sau  |
        | ở dạng nháp                          | là nháp         |
        | đã lên lịch bắt đầu "08/12/2026"     | đã lên lịch     |
        | đã kết thúc ngày "01/12/2026"        | đã kết thúc     |

  @BR-f06a-phat-hanh-vong-doi-020
  Rule: Ngày kết thúc thực tế của phase là ngày coach kết thúc, theo giờ Việt Nam, kể cả trước ngày kết thúc dự kiến

    @ignore @chua-lam-f06a
    Scenario Outline: Ngày kết thúc thực tế là ngày coach kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "<bat_dau>", 4 tuần
      And hôm nay là "<hom_nay>" theo giờ Việt Nam
      When coach kết thúc phase "Phase 2"
      Then phase "Phase 2" đã kết thúc, ngày kết thúc "<hom_nay>"

      Examples:
        | bat_dau    | hom_nay    |
        | 10/11/2026 | 09/12/2026 |
        | 01/12/2026 | 04/12/2026 |

  @BR-f06a-phat-hanh-vong-doi-021
  Rule: Phase Đang chạy không tự kết thúc khi qua ngày kết thúc dự kiến

    Scenario: Phase vẫn chạy sau ngày kết thúc dự kiến
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When thời điểm hiện tại là "08/12/2026 00:00" theo giờ Việt Nam
      Then phase "Phase 2" vẫn đang chạy

  @BR-f06a-phat-hanh-vong-doi-022
  Rule: Phase đã Kết thúc không chuyển lại sang trạng thái nào khác

    Scenario: Không phát hành lại phase đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc ngày "01/12/2026"
      When coach phát hành phase "Phase 1"
      Then việc phát hành bị từ chối vì phase không còn là nháp
      And phase "Phase 1" vẫn đã kết thúc

  @BR-f06a-phat-hanh-vong-doi-023
  Rule: Lý do kết thúc phase là tuỳ chọn; lý do coach ghi (nếu có) được lưu cùng dòng lịch sử kết thúc

    @ignore @chua-lam-f06a
    Scenario: Kết thúc phase không kèm lý do
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" mà không ghi lý do
      Then phase "Phase 2" đã kết thúc
      And dòng lịch sử "Đang chạy → Kết thúc" của phase "Phase 2" không có lý do

    @ignore @chua-lam-f06a
    Scenario: Lý do kết thúc được lưu vào lịch sử
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" với lý do "Học viên chấn thương vai"
      Then phase "Phase 2" đã kết thúc
      And dòng lịch sử "Đang chạy → Kết thúc" của phase "Phase 2" có lý do "Học viên chấn thương vai"

  # ---------- Phase kế tiếp khi kết thúc ----------

  @BR-f06a-phat-hanh-vong-doi-024
  Rule: Khi phase Đang chạy kết thúc mà chương trình có phase Đã lên lịch đã tới hoặc quá ngày hẹn, phase Đã lên lịch có ngày hẹn sớm nhất chuyển sang Đang chạy ngay trong cùng lần kết thúc

    @ignore @chua-lam-f06a
    Scenario: Phase kế tiếp quá hẹn chạy ngay khi phase trước kết thúc
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach kết thúc phase "Phase 2"
      Then phase "Phase 2" đã kết thúc
      And phase "Phase 3" đang chạy

    @ignore @chua-lam-f06a
    Scenario: Phase kế tiếp hẹn đúng hôm nay chạy từ hôm nay
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "12/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "10/12/2026"
      When coach kết thúc phase "Phase 2"
      Then phase "Phase 3" đang chạy, bắt đầu "10/12/2026"

  @BR-f06a-phat-hanh-vong-doi-025
  Rule: Ngày bắt đầu của phase kế tiếp được chạy khi kết thúc phase trước chỉ có thể là hôm nay hoặc ngày đã hẹn; coach không chọn thì là hôm nay

    @ignore @chua-lam-f06a
    Scenario Outline: Coach chọn ngày bắt đầu cho phase kế tiếp
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach kết thúc phase "Phase 2" và <lua_chon>
      Then phase "Phase 3" đang chạy, tuần 1 từ "<tuan_1_tu>" đến "<tuan_1_den>"

      Examples:
        | lua_chon                                        | tuan_1_tu  | tuan_1_den |
        | không chọn ngày cho phase kế tiếp               | 10/12/2026 | 16/12/2026 |
        | giữ ngày đã hẹn cho phase kế tiếp               | 08/12/2026 | 14/12/2026 |

    @ignore @chua-lam-f06a
    Scenario: Ngày khác hôm nay và ngày đã hẹn bị từ chối
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach kết thúc phase "Phase 2" và chọn ngày "09/12/2026" cho phase kế tiếp
      Then việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ
      And phase "Phase 2" vẫn đang chạy
      And phase "Phase 3" vẫn đã lên lịch

  @BR-f06a-phat-hanh-vong-doi-026
  Rule: Khi phase kế tiếp được bắt đầu hôm nay (coach chọn hoặc mặc định) mà khoảng ngày mới chồng lên phase Đã lên lịch khác trong chương trình, phase kế tiếp bắt đầu theo ngày đã hẹn và coach được báo là đã giữ ngày hẹn

    @ignore @chua-lam-f06a
    Scenario: Bắt đầu hôm nay sẽ chồng phase sau nữa thì giữ ngày đã hẹn
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "03/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "01/12/2026", 4 tuần
      And học viên đó có phase "Phase 4" đã lên lịch bắt đầu "29/12/2026"
      When coach kết thúc phase "Phase 2" và chọn bắt đầu phase kế tiếp hôm nay
      Then phase "Phase 2" đã kết thúc
      And phase "Phase 3" đang chạy, bắt đầu "01/12/2026"
      And coach được báo đã giữ ngày hẹn "01/12/2026" vì chồng phase "Phase 4"

    @ignore @chua-lam-f06a
    Scenario: Bắt đầu hôm nay không chồng phase sau nữa thì bắt đầu hôm nay
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "03/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "01/12/2026", 4 tuần
      And học viên đó có phase "Phase 4" đã lên lịch bắt đầu "05/01/2027"
      When coach kết thúc phase "Phase 2" và chọn bắt đầu phase kế tiếp hôm nay
      Then phase "Phase 3" đang chạy, bắt đầu "04/12/2026"
      And coach không nhận thông báo giữ ngày hẹn

  @BR-f06a-phat-hanh-vong-doi-027
  Rule: Khi phase Đang chạy kết thúc, phase Đã lên lịch có ngày hẹn sau hôm nay giữ Đã lên lịch và ngày hẹn

    @ignore @chua-lam-f06a
    Scenario: Phase kế tiếp chưa tới hẹn tiếp tục chờ
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "15/12/2026"
      When coach kết thúc phase "Phase 2"
      Then phase "Phase 2" đã kết thúc
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "15/12/2026"

  # ---------- Thu hồi, xoá và sửa ----------

  @BR-f06a-phat-hanh-vong-doi-028
  Rule: Phase Đã lên lịch thu hồi được về Nháp, giữ nguyên nội dung và ngày bắt đầu

    @ignore @chua-lam-f06a
    Scenario: Thu hồi phase đã lên lịch
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach thu hồi phase "Phase 3"
      Then phase "Phase 3" là nháp, bắt đầu "08/12/2026", nội dung không đổi

    @ignore @chua-lam-f06a
    Scenario: Không thu hồi được phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach thu hồi phase "Phase 2"
      Then việc thu hồi bị từ chối vì phase không ở trạng thái đã lên lịch
      And phase "Phase 2" vẫn đang chạy

  @BR-f06a-phat-hanh-vong-doi-029
  Rule: Phase Đã lên lịch, Đang chạy hoặc Kết thúc không xoá được

    @ignore @chua-lam-f06a
    Scenario Outline: Không xoá phase đã phát hành
      Given học viên "Hoàng Minh Đức" có phase "Phase X" <trang_thai>
      When coach xoá phase "Phase X"
      Then việc xoá bị từ chối vì phase đã phát hành
      And phase "Phase X" vẫn còn trong chương trình

      Examples:
        | trang_thai                       |
        | đã lên lịch bắt đầu "08/12/2026" |
        | đã kết thúc ngày "01/12/2026"    |

    @ignore @chua-lam-f06a
    Scenario: Thu hồi về nháp rồi xoá được
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      And coach đã thu hồi phase "Phase 3"
      When coach xoá phase "Phase 3"
      Then phase "Phase 3" không còn trong chương trình

  @BR-f06a-phat-hanh-vong-doi-030
  Rule: Nội dung của phase Đã lên lịch sửa được như phase Nháp

    @ignore @chua-lam-f06a
    Scenario: Đổi bài trong phase đã lên lịch
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" có bài "Bench press" trong buổi "Push"
      When coach lưu phase "Phase 3" với bài "Incline bench press" thay cho "Bench press"
      Then phase "Phase 3" vẫn đã lên lịch bắt đầu "08/12/2026"
      And buổi "Push" của phase đó có bài "Incline bench press"

  @BR-f06a-phat-hanh-vong-doi-031
  Rule: Lưu phase Đã lên lịch bị từ chối nếu kết quả không còn đủ buổi để phát hành: không có buổi nào được xếp thứ, có buổi đã xếp thứ mà không có bài, hoặc có buổi chưa xếp thứ

    @ignore @chua-lam-f06a
    Scenario: Bỏ hết bài của một buổi thì không lưu được
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach lưu phase "Phase 3" với buổi "Legs" không còn bài nào
      Then việc lưu bị từ chối, nêu buổi thiếu bài "Legs"
      And phase "Phase 3" giữ nội dung cũ

    @ignore @chua-lam-f06a
    Scenario: Thêm bài vào phase đã lên lịch thì lưu được
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach lưu phase "Phase 3" với thêm một bài vào buổi "Push"
      Then phase "Phase 3" được lưu và vẫn đã lên lịch

  @BR-f06a-phat-hanh-vong-doi-032
  Rule: Nội dung và thông tin của phase Đang chạy không sửa trực tiếp được

    @ignore @chua-lam-f06a
    Scenario: Không sửa được nội dung phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach lưu phase "Phase 2" với số set của một bài thay đổi
      Then việc lưu bị từ chối vì phase đang chạy
      And phase "Phase 2" không đổi

    @ignore @chua-lam-f06a
    Scenario: Không đổi được ngày bắt đầu của phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach đổi ngày bắt đầu của phase "Phase 2" thành "17/11/2026"
      Then việc lưu bị từ chối vì phase đang chạy
      And phase "Phase 2" vẫn bắt đầu "10/11/2026"

  @BR-f06a-phat-hanh-vong-doi-033
  Rule: Nội dung và thông tin của phase đã Kết thúc không sửa được

    @ignore @chua-lam-f06a
    Scenario: Không đổi tên được phase đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc ngày "01/12/2026"
      When coach lưu phase "Phase 1" với tên mới "Phase 1 sửa"
      Then việc lưu bị từ chối vì phase đã kết thúc
      And phase "Phase 1" giữ tên cũ

    @ignore @chua-lam-f06a
    Scenario: Phase đã kết thúc vẫn nhân bản được
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc ngày "01/12/2026"
      And coach có học viên "Trần Thu Hà"
      When coach nhân bản phase "Phase 1" cho học viên "Trần Thu Hà" với ngày bắt đầu "08/12/2026"
      Then học viên "Trần Thu Hà" có thêm phase nháp "Phase 1"
      And phase "Phase 1" của học viên "Hoàng Minh Đức" vẫn đã kết thúc

  # ---------- Lịch sử ----------

  @BR-f06a-phat-hanh-vong-doi-034
  Rule: Mỗi lần phase đổi trạng thái được ghi một dòng lịch sử gồm trạng thái trước, trạng thái sau, người thực hiện (hoặc Hệ thống khi tự chuyển), thời điểm, và ngày bắt đầu hoặc ngày kết thúc có liên quan

    Scenario: Phát hành ghi một dòng lịch sử của coach
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And thời điểm hiện tại là "04/12/2026 15:20" theo giờ Việt Nam
      When coach phát hành phase "Phase 3"
      Then lịch sử của phase "Phase 3" có đúng một dòng "Nháp → Đã lên lịch" do coach "Coach Duobexiuuu" lúc "04/12/2026 15:20", bắt đầu "08/12/2026"

    @ignore @chua-lam-f06a
    Scenario: Tự chạy ghi một dòng lịch sử của Hệ thống
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      When thời điểm hiện tại là "08/12/2026 00:00" theo giờ Việt Nam
      Then lịch sử của phase "Phase 3" có đúng một dòng "Đã lên lịch → Đang chạy" do Hệ thống

    @ignore @chua-lam-f06a
    Scenario: Kết thúc kèm chạy phase kế tiếp ghi hai dòng lịch sử
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach kết thúc phase "Phase 2"
      Then lịch sử của phase "Phase 2" có dòng "Đang chạy → Kết thúc" do coach "Coach Duobexiuuu", ngày kết thúc "10/12/2026"
      And lịch sử của phase "Phase 3" có dòng "Đã lên lịch → Đang chạy" do coach "Coach Duobexiuuu", bắt đầu "10/12/2026"

    Scenario: Phát hành bị từ chối không ghi lịch sử
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 1" bắt đầu "09/12/2026" chưa có buổi nào
      When coach phát hành phase "Phase 1"
      Then lịch sử của phase "Phase 1" không có dòng nào

  @BR-f06a-phat-hanh-vong-doi-035
  Rule: Mỗi lần lưu thay đổi nội dung của phase Đã lên lịch được ghi một dòng lịch sử gồm người thực hiện và thời điểm

    @ignore @chua-lam-f06a
    Scenario: Sửa phase đã lên lịch ghi lịch sử
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      And thời điểm hiện tại là "05/12/2026 09:10" theo giờ Việt Nam
      When coach lưu phase "Phase 3" với thêm một bài vào buổi "Push"
      Then lịch sử của phase "Phase 3" có thêm một dòng "sửa phase đã lên lịch" do coach "Coach Duobexiuuu" lúc "05/12/2026 09:10"

    @ignore @chua-lam-f06a
    Scenario: Lưu nháp không ghi lịch sử
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      When coach lưu phase "Phase 3" với thêm một bài vào buổi "Push"
      Then lịch sử của phase "Phase 3" không có dòng nào

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f06a-phat-hanh-vong-doi-001
  Rule: Tự chuyển Đã lên lịch sang Đang chạy cho cùng kết quả dù cơ chế chuyển chạy nhiều lần

    @ignore @chua-lam-f06a
    Scenario: Cơ chế chuyển chạy hai lần vẫn chỉ một lần chuyển
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và không có phase nào đang chạy
      And thời điểm hiện tại là "08/12/2026 00:00" theo giờ Việt Nam
      When cơ chế tự chuyển trạng thái chạy hai lần liên tiếp
      Then phase "Phase 3" đang chạy
      And lịch sử của phase "Phase 3" có đúng một dòng "Đã lên lịch → Đang chạy"

  @NFR-f06a-phat-hanh-vong-doi-002
  Rule: Hai thao tác đồng thời không tạo ra hai phase Đang chạy trong một chương trình

    @integration
    Scenario: Phát hành hai phase bắt đầu hôm nay cùng lúc chỉ một phase chạy
      Given học viên "Hoàng Minh Đức" chưa có phase nào đang chạy
      And học viên đó có phase nháp "Phase A" bắt đầu "04/12/2026", 1 tuần, đủ buổi và bài
      And học viên đó có phase nháp "Phase B" bắt đầu "11/12/2026", 1 tuần, đủ buổi và bài
      When coach phát hành đồng thời phase "Phase A" và phase "Phase B"
      Then chương trình của học viên "Hoàng Minh Đức" có tối đa một phase đang chạy

  @NFR-f06a-phat-hanh-vong-doi-005
  Rule: Học viên không gọi được các thao tác phát hành, kết thúc, thu hồi

    Scenario: Học viên không phát hành được phase
      Given học viên "Hoàng Minh Đức" có phase nháp "Phase 3" bắt đầu "08/12/2026", 4 tuần, đủ buổi và bài
      And học viên "Hoàng Minh Đức" đã đăng nhập
      When học viên đó gọi thao tác phát hành phase "Phase 3"
      Then thao tác bị từ chối vì không có quyền
      And phase "Phase 3" vẫn là nháp
