Feature: Hôm nay, lịch và giáo án, dinh dưỡng, thuật ngữ của học viên
  # spec: docs/agentic-workflow/specs/2026-12-14-f11-hom-nay-lich-dinh-duong.md
  Là học viên của Duobexiuuu Coaching
  Tôi muốn thấy ngay buổi tập và chỉ tiêu hôm nay, xem lịch và giáo án đang hiệu lực, tự dời buổi trong tuần, xem thực đơn và thuật ngữ
  Để tập và ăn đúng kế hoạch coach đã phát hành mà không phải hỏi lại coach

  Background:
    Given học viên "Phạm Hoàng Quân" đã đăng nhập
    And hôm nay là "30/11/2026" theo giờ Việt Nam

  # ---------- Phase học viên thấy ----------

  @BR-f11-hom-nay-lich-dinh-duong-001
  Rule: Học viên xem được nội dung giáo án của phase Đang chạy, Tạm dừng hoặc Đã kết thúc của chính mình

    @api
    Scenario Outline: Học viên xem được giáo án của phase đã phát hành
      Given học viên đó có phase "Phase 1" <trang_thai> với buổi "Push" có bài "Incline Chest Press"
      When học viên xem giáo án phase "Phase 1"
      Then học viên thấy buổi "Push" có bài "Incline Chest Press"

      Examples:
        | trang_thai                      |
        | đang chạy từ "30/11/2026"       |
        | đang tạm dừng từ "30/11/2026"   |
        | đã kết thúc ngày "29/11/2026"   |

  @BR-f11-hom-nay-lich-dinh-duong-002
  Rule: Với phase Đã lên lịch, học viên chỉ biết tên phase và ngày bắt đầu đã hẹn, không thấy nội dung giáo án

    @api
    Scenario: Phase đã lên lịch chỉ cho biết ngày bắt đầu
      Given học viên đó có phase "Phase 1" đã lên lịch bắt đầu "08/12/2026" với buổi "Push" có bài "Incline Chest Press"
      When học viên xem giáo án phase "Phase 1"
      Then học viên chỉ biết tên "Phase 1" và ngày bắt đầu "08/12/2026", không thấy buổi, bài hay thực đơn

    @api
    Scenario: Phase đã lên lịch chờ phase hiện tại kết thúc
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 2" đang chạy từ "02/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When học viên xem trang hôm nay
      Then học viên biết "Phase 3" bắt đầu khi phase hiện tại kết thúc

  @BR-f11-hom-nay-lich-dinh-duong-003
  Rule: Phase Nháp không hiện với học viên dưới bất kỳ hình thức nào, kể cả tên và ngày bắt đầu

    @api
    Scenario: Phase nháp không lộ ra với học viên
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần
      And học viên đó có phase nháp "Phase 2" bắt đầu "28/12/2026"
      When học viên xem trang hôm nay
      Then học viên chỉ biết phase "Phase 1"

  @BR-f11-hom-nay-lich-dinh-duong-004
  Rule: Phase hiện tại của học viên là phase Đang chạy hoặc Tạm dừng; khi không có, là phase Đã lên lịch có ngày hẹn sớm nhất; khi cũng không có, là phase Đã kết thúc gần nhất

    @api
    Scenario Outline: Chọn phase hiện tại theo trạng thái
      Given học viên đó có <cac_phase>
      When học viên xem trang hôm nay
      Then phase hiện tại của học viên là "<phase_hien_tai>"

      Examples:
        | cac_phase                                                                                                     | phase_hien_tai |
        | phase "Phase 1" đã kết thúc, phase "Phase 2" đang chạy và phase "Phase 3" đã lên lịch bắt đầu "28/12/2026"   | Phase 2        |
        | phase "Phase 2" đã kết thúc, phase "Phase 3" đã lên lịch bắt đầu "08/12/2026" và "Phase 4" bắt đầu "05/01/2027" | Phase 3      |
        | chỉ phase "Phase 1" đã kết thúc ngày "29/11/2026"                                                             | Phase 1        |

    @api
    Scenario: Chưa có phase nào được phát hành
      Given học viên đó chỉ có phase nháp "Phase 1"
      When học viên xem trang hôm nay
      Then học viên chưa có phase hiện tại và biết coach đang chuẩn bị giáo án

  # ---------- Buổi và chỉ tiêu theo ngày ----------

  @BR-f11-hom-nay-lich-dinh-duong-005
  Rule: Buổi tập, chỉ tiêu, thực đơn và thực phẩm bổ sung của một ngày lấy theo phiên bản giáo án có hiệu lực vào ngày đó theo giờ Việt Nam

    @api
    Scenario: Hôm nay theo phiên bản có hiệu lực từ hôm nay
      Given hôm nay là "24/11/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "16/11/2026", 4 tuần, chỉ tiêu bước "8.000" đến "10.000"
      And Bản 2 của phase đó hiệu lực từ "24/11/2026" đặt chỉ tiêu bước "10.000" đến "12.000"
      When học viên xem trang hôm nay
      Then chỉ tiêu bước hôm nay là "10.000–12.000"

    @api
    Scenario: Cuối ngày trước ngày hiệu lực vẫn theo phiên bản cũ
      Given bây giờ là "23/11/2026 23:59" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "16/11/2026", 4 tuần, chỉ tiêu bước "8.000" đến "10.000"
      And Bản 2 của phase đó hiệu lực từ "24/11/2026" đặt chỉ tiêu bước "10.000" đến "12.000"
      When học viên xem trang hôm nay
      Then chỉ tiêu bước hôm nay là "8.000–10.000"

    @api
    Scenario: Lịch tuần đổi theo bản chờ từ ngày hiệu lực
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Ba tập "Pull", thứ Năm tập "Legs"
      And Bản 2 của phase đó chờ hiệu lực từ "03/12/2026" đổi buổi thứ Ba thành "Back" và buổi thứ Năm thành "Lower"
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then thứ Ba "01/12/2026" có buổi "Pull" và thứ Năm "03/12/2026" có buổi "Lower"

    @api
    Scenario: Bản đã huỷ không làm đổi lịch
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Năm tập "Legs"
      And Bản 2 của phase đó hiệu lực từ "03/12/2026" đổi buổi thứ Năm thành "Lower" đã bị huỷ
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then thứ Năm "03/12/2026" có buổi "Legs"

  @BR-f11-hom-nay-lich-dinh-duong-006
  Rule: Buổi đã được dời giữ nội dung (bài, liều, ghi chú) của buổi theo phiên bản có hiệu lực ở ngày gốc

    @api
    Scenario: Buổi dời sang ngày của phiên bản khác giữ bài của ngày gốc
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, buổi "Push" thứ Hai có bài "Incline Chest Press"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      And Bản 2 của phase đó hiệu lực từ "01/12/2026" đổi bài của buổi "Push" thành "Chest Press"
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then thứ Tư "02/12/2026" có buổi "Push" với bài "Incline Chest Press"

  @BR-f11-hom-nay-lich-dinh-duong-007
  Rule: Ngày phase đang hoặc đã tạm dừng không có buổi tập

    @api
    Scenario: Phase đang tạm dừng thì hôm nay không có buổi
      Given hôm nay là "05/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Bảy tập "Upper"
      And phase "Phase 1" đã tạm dừng từ "04/12/2026"
      When học viên xem trang hôm nay
      Then hôm nay học viên không có buổi tập
      And học viên biết phase "Phase 1" đang tạm dừng từ "04/12/2026"

    @api
    Scenario: Những ngày đã dừng không có buổi trong lịch
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần
      And phase "Phase 1" đã tạm dừng từ "04/12/2026" và tiếp tục ngày "09/12/2026"
      When học viên xem lịch phase "Phase 1" từ "04/12/2026" tới "08/12/2026"
      Then các ngày từ "04/12/2026" tới "08/12/2026" không có buổi

  @BR-f11-hom-nay-lich-dinh-duong-008
  Rule: Phase Đang chạy đã qua ngày kết thúc dự kiến vẫn có buổi theo lịch tuần cho tới khi coach kết thúc phase

    @api
    Scenario: Phase quá ngày kết thúc dự kiến vẫn có buổi hôm nay
      Given hôm nay là "28/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên xem trang hôm nay
      Then buổi hôm nay của học viên là "Push"

  @BR-f11-hom-nay-lich-dinh-duong-009
  Rule: Phase Đã kết thúc không có buổi tập từ sau ngày kết thúc thực tế

    @api
    Scenario: Không có buổi sau ngày phase kết thúc
      Given hôm nay là "21/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" bắt đầu "30/11/2026", 4 tuần, thứ Hai tập "Push", đã kết thúc ngày "20/12/2026"
      When học viên xem trang hôm nay
      Then hôm nay học viên không có buổi tập

  @BR-f11-hom-nay-lich-dinh-duong-010
  Rule: Buổi kế tiếp là buổi dự kiến có ngày gần nhất sau hôm nay trong phase hiện tại, tính cả các buổi đã dời

    @api
    Scenario: Buổi kế tiếp theo lịch tuần
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      When học viên xem trang hôm nay
      Then buổi kế tiếp là "Pull" ngày "01/12/2026"

    @api
    Scenario: Buổi kế tiếp tính theo ngày đã dời
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      And buổi "Pull" thứ Ba "01/12/2026" đã được dời sang thứ Tư "02/12/2026"
      When học viên xem trang hôm nay
      Then buổi kế tiếp là "Pull" ngày "02/12/2026"

    @api
    Scenario: Phase kết thúc hôm nay thì không có buổi kế tiếp
      Given hôm nay là "20/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" bắt đầu "30/11/2026", 4 tuần, đã kết thúc ngày "20/12/2026"
      When học viên xem trang hôm nay
      Then học viên không có buổi kế tiếp

  # ---------- Dời buổi ----------

  @BR-f11-hom-nay-lich-dinh-duong-011
  Rule: Chỉ dời được buổi của phase Đang chạy

    @api
    Scenario: Dời buổi của phase đang chạy
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then thứ Tư "02/12/2026" có buổi "Push"

    @api
    Scenario Outline: Không dời được buổi của phase không đang chạy
      Given học viên đó có phase "Phase 1" bắt đầu "23/11/2026", 4 tuần, thứ Hai tập "Push", <trang_thai>
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then việc dời bị từ chối vì phase không đang chạy
      And lịch tuần của phase "Phase 1" giữ nguyên

      Examples:
        | trang_thai                    |
        | đang tạm dừng từ "01/12/2026" |
        | đã kết thúc ngày "30/11/2026" |

    @web
    Scenario: Học viên dời buổi trên lịch tập
      Given học viên đó có phase "Phase 1" đang chạy từ hôm nay, 4 tuần, hôm nay tập "Push"
      When học viên dời buổi "Push" của hôm nay sang ngày mai
      Then hôm nay học viên nghỉ và buổi kế tiếp là "Push" vào ngày mai

  @BR-f11-hom-nay-lich-dinh-duong-012
  Rule: Buổi đã có nhật ký ở bất kỳ trạng thái nào không dời được

    @api
    Scenario Outline: Không dời được buổi đã có nhật ký
      Given hôm nay là "01/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" ngày "30/11/2026" đã có nhật ký <trang_thai_nhat_ky>
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then việc dời bị từ chối vì buổi đã có nhật ký
      And lịch tuần của phase "Phase 1" giữ nguyên

      Examples:
        | trang_thai_nhat_ky |
        | Hoàn thành         |
        | Lưu dở             |
        | Bỏ buổi            |

  @BR-f11-hom-nay-lich-dinh-duong-013
  Rule: Ngày mới của buổi phải thuộc cùng tuần phase với buổi

    @api
    Scenario: Dời sang ngày cuối cùng của tuần
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang Chủ nhật "06/12/2026"
      Then Chủ nhật "06/12/2026" có buổi "Push"

    @api
    Scenario: Không dời sang tuần sau
      Given hôm nay là "05/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Bảy tập "Upper"
      When học viên dời buổi "Upper" thứ Bảy "05/12/2026" sang thứ Hai "07/12/2026"
      Then việc dời bị từ chối vì ngày mới khác tuần, cần liên hệ coach
      And lịch tuần của phase "Phase 1" giữ nguyên

    @api
    Scenario: Tuần của phase bắt đầu giữa tuần lịch
      Given hôm nay là "04/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "02/12/2026", 4 tuần, thứ Sáu tập "Legs"
      When học viên dời buổi "Legs" thứ Sáu "04/12/2026" sang thứ Ba "08/12/2026"
      Then thứ Ba "08/12/2026" có buổi "Legs"

  @BR-f11-hom-nay-lich-dinh-duong-014
  Rule: Ngày mới của buổi không được trước hôm nay

    @api
    Scenario: Dời buổi đã lỡ sang hôm nay
      Given hôm nay là "02/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" ngày "30/11/2026" chưa có nhật ký
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then buổi hôm nay của học viên là "Push"

    @api
    Scenario: Không dời vào ngày đã qua
      Given hôm nay là "02/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Năm tập "Legs"
      When học viên dời buổi "Legs" thứ Năm "03/12/2026" sang thứ Ba "01/12/2026"
      Then việc dời bị từ chối vì ngày mới đã qua
      And lịch tuần của phase "Phase 1" giữ nguyên

  @BR-f11-hom-nay-lich-dinh-duong-015
  Rule: Ngày mới của buổi không được sau ngày kết thúc dự kiến của phase

    @api
    Scenario: Dời trong tuần cuối tới ngày kết thúc dự kiến
      Given hôm nay là "26/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Bảy tập "Upper"
      When học viên dời buổi "Upper" thứ Bảy "26/12/2026" sang Chủ nhật "27/12/2026"
      Then Chủ nhật "27/12/2026" có buổi "Upper"

    @api
    Scenario: Không dời khi phase đã quá ngày kết thúc dự kiến
      Given hôm nay là "28/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "28/12/2026" sang thứ Ba "29/12/2026"
      Then việc dời bị từ chối vì ngày mới sau ngày kết thúc dự kiến của phase
      And lịch tuần của phase "Phase 1" giữ nguyên

  @BR-f11-hom-nay-lich-dinh-duong-016
  Rule: Chỉ dời buổi vào ngày chưa có buổi tập và chưa có nhật ký

    @api
    Scenario: Dời vào ngày vừa được để trống
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      When học viên dời buổi "Pull" thứ Ba "01/12/2026" sang thứ Hai "30/11/2026"
      Then thứ Hai "30/11/2026" có buổi "Pull"

    @api
    Scenario Outline: Không dời vào ngày đã có buổi
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      And <tinh_huong>
      When học viên dời buổi "Pull" thứ Ba "01/12/2026" sang <ngay_moi>
      Then việc dời bị từ chối vì ngày đó đã có buổi
      And lịch tuần của phase "Phase 1" giữ nguyên

      Examples:
        | tinh_huong                                                            | ngay_moi                |
        | thứ Năm "03/12/2026" có buổi "Legs" theo lịch                         | thứ Năm "03/12/2026"    |
        | buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026" | thứ Tư "02/12/2026"     |

    @api
    Scenario: Không dời vào ngày nghỉ đã có nhật ký
      Given hôm nay là "02/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Ba tập "Pull"
      And ngày nghỉ thứ Tư "02/12/2026" đã có nhật ký
      When học viên dời buổi "Pull" thứ Ba "01/12/2026" sang thứ Tư "02/12/2026"
      Then việc dời bị từ chối vì ngày đó đã có nhật ký
      And lịch tuần của phase "Phase 1" giữ nguyên

  @BR-f11-hom-nay-lich-dinh-duong-017
  Rule: Dời buổi không làm tăng hay giảm số buổi của tuần: buổi chuyển khỏi ngày cũ và có ở ngày mới

    @api
    Scenario: Dời buổi giữ nguyên số buổi của tuần
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, 4 buổi mỗi tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then tuần 1 của phase "Phase 1" vẫn có 4 buổi
      And thứ Hai "30/11/2026" là ngày nghỉ

    @api
    Scenario: Dời tiếp một buổi đã dời vẫn chỉ có một buổi
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      When học viên dời buổi "Push" thứ Tư "02/12/2026" sang thứ Sáu "04/12/2026"
      Then tuần 1 của phase "Phase 1" có đúng một buổi "Push", vào thứ Sáu "04/12/2026"
      And thứ Tư "02/12/2026" là ngày nghỉ

  @BR-f11-hom-nay-lich-dinh-duong-018
  Rule: Dời buổi về đúng ngày gốc trả buổi về lịch ban đầu

    @api
    Scenario: Dời buổi về ngày gốc
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      When học viên dời buổi "Push" thứ Tư "02/12/2026" sang thứ Hai "30/11/2026"
      Then thứ Hai "30/11/2026" có buổi "Push"
      And thứ Tư "02/12/2026" là ngày nghỉ

  @BR-f11-hom-nay-lich-dinh-duong-019
  Rule: Buổi dời có hiệu lực ngay, không cần coach duyệt, và coach thấy buổi ở ngày mới

    @api
    Scenario: Coach thấy buổi ở ngày học viên đã dời tới
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then coach thấy buổi "Push" của học viên đó dự kiến vào thứ Tư "02/12/2026"

  @BR-f11-hom-nay-lich-dinh-duong-020
  Rule: Học viên có trạng thái coaching Đã kết thúc không dời được buổi

    @api
    Scenario: Học viên tạm dừng coaching vẫn dời được buổi
      Given học viên đó có trạng thái coaching Tạm dừng
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then thứ Tư "02/12/2026" có buổi "Push"

    @api
    Scenario: Học viên đã kết thúc coaching không dời được buổi
      Given học viên đó có trạng thái coaching Đã kết thúc
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "30/11/2026" sang thứ Tư "02/12/2026"
      Then việc dời bị từ chối vì học viên đã kết thúc coaching
      And học viên vẫn xem được giáo án phase "Phase 1"

  # ---------- Tạm dừng phase và buổi đã dời ----------

  @BR-f11-hom-nay-lich-dinh-duong-021
  Rule: Khi coach tạm dừng phase, mọi lần dời buổi có ngày gốc hoặc ngày mới từ ngày tạm dừng trở đi bị huỷ

    @api
    Scenario: Tạm dừng huỷ lần dời chưa tới
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" thứ Hai "07/12/2026" đã được dời sang thứ Tư "09/12/2026"
      And hôm nay là "08/12/2026" theo giờ Việt Nam
      When coach tạm dừng phase "Phase 1"
      Then buổi "Push" trở về thứ Hai "07/12/2026" và thứ Tư "09/12/2026" không có buổi

    @api
    Scenario: Tạm dừng giữ lần dời đã qua
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      And hôm nay là "04/12/2026" theo giờ Việt Nam
      When coach tạm dừng phase "Phase 1"
      Then buổi "Push" của tuần 1 vẫn vào thứ Tư "02/12/2026"

  # ---------- Dinh dưỡng ----------

  @BR-f11-hom-nay-lich-dinh-duong-022
  Rule: Mục tiêu kcal và macro hằng ngày học viên thấy bằng tổng các món tính được macro trong thực đơn đang hiệu lực

    @api
    Scenario: Mục tiêu mỗi ngày là tổng thực đơn
      Given học viên đó có phase "Phase 1" đang chạy với thực đơn tổng "2.204" kcal, protein "166" g
      When học viên xem dinh dưỡng
      Then mục tiêu mỗi ngày là "2.204" kcal, protein "166" g

    @api
    Scenario: Món không tính được macro vẫn hiện nhưng không cộng vào mục tiêu
      Given học viên đó có phase "Phase 1" đang chạy với thực đơn tổng "2.204" kcal
      And bữa "Bữa sáng" của phase đó có thêm món "Cà phê đen" không tính được macro
      When học viên xem dinh dưỡng
      Then bữa "Bữa sáng" có món "Cà phê đen" kèm lượng
      And mục tiêu mỗi ngày vẫn là "2.204" kcal

    @api
    Scenario: Phase chưa có thực đơn
      Given học viên đó có phase "Phase 1" đang chạy chưa có thực đơn
      When học viên xem dinh dưỡng
      Then học viên không có mục tiêu kcal và biết coach chưa thêm thực đơn

  @BR-f11-hom-nay-lich-dinh-duong-023
  Rule: Mỗi thực phẩm bổ sung học viên thấy kèm ngày dùng theo nhóm: Pre-workout và Post-workout dùng ngày tập, Vitamin và Vi chất dùng mỗi ngày

    @api
    Scenario Outline: Ngày dùng của thực phẩm bổ sung theo nhóm
      Given học viên đó có phase "Phase 1" đang chạy với thực phẩm bổ sung "<san_pham>" nhóm "<nhom>"
      When học viên xem dinh dưỡng
      Then "<san_pham>" được dùng vào "<ngay_dung>"

      Examples:
        | san_pham  | nhom         | ngay_dung |
        | Creatine  | Post-workout | ngày tập  |
        | Vitamin D | Vitamin      | mỗi ngày  |

    @api
    Scenario: Phase không có thực phẩm bổ sung
      Given học viên đó có phase "Phase 1" đang chạy không có thực phẩm bổ sung
      When học viên xem dinh dưỡng
      Then học viên biết phase này không có thực phẩm bổ sung

  # ---------- Thuật ngữ ----------

  @BR-f11-hom-nay-lich-dinh-duong-024
  Rule: Thuật ngữ là bộ nội dung chung cố định theo nhóm, học viên xem được kể cả khi chưa có phase

    @web
    Scenario: Học viên chưa có phase vẫn xem được thuật ngữ
      Given học viên đó chưa có phase nào
      When học viên xem thuật ngữ
      Then học viên thấy thuật ngữ "RIR" kèm giải thích

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f11-hom-nay-lich-dinh-duong-001
  Rule: Học viên chỉ xem và chỉ dời buổi trong giáo án của chính mình

    @api
    Scenario: Học viên không xem được giáo án của học viên khác
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần
      When học viên "Phạm Hoàng Quân" xem giáo án phase "Phase 1" của học viên "Hoàng Minh Đức"
      Then phase đó coi như không tồn tại với học viên "Phạm Hoàng Quân"

    @api
    Scenario: Học viên không dời được buổi của học viên khác
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên "Phạm Hoàng Quân" dời buổi "Push" thứ Hai "30/11/2026" của học viên "Hoàng Minh Đức" sang thứ Tư "02/12/2026"
      Then phase đó coi như không tồn tại với học viên "Phạm Hoàng Quân"
      And lịch tuần của phase "Phase 1" giữ nguyên

    @api
    Scenario: Tài khoản coach không dùng được chức năng của học viên
      Given coach "Coach Duobexiuuu" đã đăng nhập
      When coach xem trang hôm nay dành cho học viên
      Then coach bị từ chối

  @NFR-f11-hom-nay-lich-dinh-duong-002
  Rule: Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của coach

    @api
    Scenario: Giáo án học viên nhận không có ghi chú nội bộ
      Given học viên đó có phase "Phase 1" đã kết thúc với lý do và mục tiêu phase tiếp theo "Chuyển sang Lean bulk"
      And học viên đó có ghi chú hồ sơ nội bộ "Hay bỏ buổi chân"
      And phase "Phase 1" có thực đơn gốc và Bản 2 với lý do sửa "Học viên than đói"
      When học viên xem giáo án phase "Phase 1"
      Then dữ liệu học viên nhận không chứa "Chuyển sang Lean bulk", "Hay bỏ buổi chân", "Học viên than đói", người sửa phiên bản hay thực đơn gốc

  @NFR-f11-hom-nay-lich-dinh-duong-003
  Rule: Hai lần dời buổi đồng thời trên cùng phase không bao giờ tạo ra một ngày có hai buổi hay một buổi xuất hiện hai lần

    @api
    Scenario: Hai lần dời cùng lúc vào một ngày nghỉ
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      When học viên cùng lúc dời buổi "Push" thứ Hai và buổi "Pull" thứ Ba sang thứ Tư "02/12/2026"
      Then đúng một lần dời thành công, lần còn lại bị từ chối vì ngày đó đã có buổi

  # ---------- F14 — chỉnh hành vi nhỏ sau chạy thử (spec: docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md) ----------

  @BR-f14-chinh-hanh-vi-nho-022
  Rule: Câu hướng dẫn "Ghi tạ và reps từng set ngay sau mỗi bài." đi kèm buổi hôm nay chỉ khi buổi đó Chưa ghi hoặc Lưu dở

    @ignore @chua-lam-f14
    @web
    Scenario: Buổi hôm nay chưa ghi có câu hướng dẫn ghi set
      Given học viên đó có phase "Phase 1" đang chạy từ hôm nay, 4 tuần, hôm nay tập "Push"
      When học viên xem trang hôm nay
      Then buổi hôm nay có câu "Ghi tạ và reps từng set ngay sau mỗi bài."

    @ignore @chua-lam-f14
    @web
    Scenario: Buổi hôm nay đã hoàn thành không còn câu hướng dẫn ghi set
      Given học viên đó có phase "Phase 1" đang chạy từ hôm nay, 4 tuần, hôm nay tập "Push"
      And học viên đã hoàn thành buổi "Push" hôm nay
      When học viên xem trang hôm nay
      Then buổi hôm nay không có câu "Ghi tạ và reps từng set ngay sau mỗi bài."

  @BR-f14-chinh-hanh-vi-nho-003
  Rule: Lần dời buổi của học viên bị từ chối vì lịch dời vừa thay đổi ở nơi khác cùng lúc được báo "Lịch vừa thay đổi, tải lại để xem mới nhất."

    @ignore @chua-lam-f14
    @manual
    Scenario: Coach tạm dừng phase đúng lúc học viên dời tiếp buổi đã dời
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      And buổi "Push" thứ Hai "30/11/2026" đã được dời sang thứ Tư "02/12/2026"
      When học viên dời tiếp buổi "Push" sang thứ Năm "03/12/2026" đúng lúc coach tạm dừng phase "Phase 1" từ "01/12/2026"
      Then học viên được báo "Lịch vừa thay đổi, tải lại để xem mới nhất."

  @BR-f14-chinh-hanh-vi-nho-004
  Rule: Lịch của phase có nội dung xem được các tuần từ tuần 1 tới tuần muộn hơn giữa tuần cuối dự kiến và tuần chứa ngày mốc của phase (phase Đang chạy: ngày muộn hơn giữa hôm nay và buổi kế tiếp; Tạm dừng: ngày liền trước ngày bắt đầu tạm dừng; Đã kết thúc: ngày kết thúc thực tế)

    @ignore @chua-lam-f14
    @api
    Scenario: Phase đang chạy quá hạn xem được tuần chứa hôm nay
      Given hôm nay là "28/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên xem lịch tuần 5 của phase "Phase 1"
      Then tuần 5 của phase "Phase 1" từ "28/12/2026" tới "03/01/2027"
      And phase "Phase 1" vẫn có 4 tuần dự kiến

    @ignore @chua-lam-f14
    @api
    Scenario: Buổi kế tiếp sau ngày kết thúc dự kiến nằm trong tuần xem được
      Given hôm nay là "26/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên xem lịch tuần 5 của phase "Phase 1"
      Then thứ Hai "28/12/2026" có buổi "Push"

    @ignore @chua-lam-f14
    @api
    Scenario: Phase kết thúc sau ngày kết thúc dự kiến xem được tuần chứa ngày kết thúc
      Given hôm nay là "30/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" bắt đầu "30/11/2026", 4 tuần, thứ Hai tập "Push", đã kết thúc ngày "29/12/2026"
      When học viên xem lịch tuần 5 của phase "Phase 1"
      Then thứ Hai "28/12/2026" có buổi "Push"

    @ignore @chua-lam-f14
    @api
    Scenario Outline: Tuần sau khoảng xem được bị từ chối
      Given hôm nay là "<hom_nay>" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên xem lịch tuần <tuan> của phase "Phase 1"
      Then việc xem lịch bị từ chối vì tuần không thuộc phase

      Examples:
        | hom_nay    | tuan |
        | 28/12/2026 | 7    |
        | 16/12/2026 | 5    |

  @BR-f14-chinh-hanh-vi-nho-005
  Rule: Lịch của phase Đang chạy đã qua ngày kết thúc dự kiến mở sẵn tuần chứa hôm nay khi học viên không chỉ định tuần

    @ignore @chua-lam-f14
    @web
    Scenario: Phase quá hạn mở sẵn tuần của hôm nay
      Given học viên đó có phase "Phase 1" đang chạy, 4 tuần, đã qua ngày kết thúc dự kiến 2 ngày
      When học viên xem lịch tập
      Then lịch đang mở tuần 5, tuần hiện tại

  @BR-f14-chinh-hanh-vi-nho-006
  Rule: Mỗi ngày của tuần quá hạn thuộc phase Đang chạy có buổi theo lịch tuần, kể cả các ngày sau hôm nay

    @ignore @chua-lam-f14
    @api
    Scenario: Tuần quá hạn có buổi ở các ngày sau hôm nay
      Given hôm nay là "28/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push", thứ Ba tập "Pull"
      When học viên xem lịch tuần 5 của phase "Phase 1"
      Then thứ Ba "29/12/2026" có buổi "Pull"

    @ignore @chua-lam-f14
    @api
    Scenario: Buổi của tuần quá hạn vẫn không dời được sau ngày kết thúc dự kiến
      Given hôm nay là "28/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Hai tập "Push"
      When học viên dời buổi "Push" thứ Hai "28/12/2026" sang thứ Tư "30/12/2026"
      Then việc dời bị từ chối vì ngày mới sau ngày kết thúc dự kiến của phase

  @BR-f14-chinh-hanh-vi-nho-007
  Rule: Lần dời buổi vào ngày đã có buổi bị từ chối với câu "Ngày này đã có buổi."

    @ignore @chua-lam-f14
    @api
    Scenario: Học viên được báo ngày này đã có buổi
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, thứ Ba tập "Pull", thứ Năm tập "Legs"
      When học viên dời buổi "Pull" thứ Ba "01/12/2026" sang thứ Năm "03/12/2026"
      Then học viên được báo "Ngày này đã có buổi."

  @BR-f14-chinh-hanh-vi-nho-008
  Rule: Lịch của phase Đã kết thúc mở sẵn tuần chứa ngày kết thúc thực tế khi học viên không chỉ định tuần

    @ignore @chua-lam-f14
    @web
    Scenario: Phase kết thúc sớm mở sẵn tuần có ngày kết thúc
      Given học viên đó có phase "Phase 1" 4 tuần bắt đầu 8 ngày trước, đã kết thúc hôm qua
      When học viên xem lịch tập
      Then lịch đang mở tuần 2

  @BR-f14-chinh-hanh-vi-nho-009
  Rule: Khi tải lịch của tuần học viên vừa chọn thất bại, học viên được báo lỗi cho tuần đó và không còn thấy lịch của tuần trước như thể là tuần vừa chọn

    @ignore @chua-lam-f14
    @manual
    Scenario: Tải tuần mới lỗi không giữ lịch tuần cũ
      Given học viên đang xem lịch tuần 1 của phase "Phase 1"
      When học viên chuyển sang tuần 2 và lịch tuần 2 tải không thành công
      Then học viên được báo "Không tải được lịch tập. Thử lại sau." cho tuần 2
      And học viên không thấy buổi nào của tuần 1

  @BR-f14-chinh-hanh-vi-nho-010
  Rule: Lời nhắc của một ngày nghỉ trong lịch dùng chỉ tiêu bước và nước của phiên bản giáo án có hiệu lực vào chính ngày nghỉ đó; chỉ tiêu nào phiên bản không đặt thì không nhắc

    @ignore @chua-lam-f14
    @api
    Scenario: Ngày nghỉ tuần cũ nhắc chỉ tiêu của phiên bản cũ
      Given hôm nay là "16/12/2026" theo giờ Việt Nam
      And học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, chỉ tiêu bước "8.000–10.000" và nước "3 lít"
      And phase đó có bản 2 hiệu lực từ "14/12/2026" với chỉ tiêu bước "từ 10.000"
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then ngày nghỉ Chủ nhật "06/12/2026" nhắc chỉ tiêu bước "8.000–10.000" và nước "3 lít"

    @ignore @chua-lam-f14
    @api
    Scenario: Phiên bản không đặt chỉ tiêu nước thì không nhắc nước
      Given học viên đó có phase "Phase 1" đang chạy từ "30/11/2026", 4 tuần, chỉ tiêu bước "8.000–10.000", không có chỉ tiêu nước
      When học viên xem lịch tuần 1 của phase "Phase 1"
      Then ngày nghỉ Chủ nhật "06/12/2026" nhắc chỉ tiêu bước "8.000–10.000" và không nhắc nước

  @BR-f14-chinh-hanh-vi-nho-011
  Rule: Mỗi nhóm thực phẩm bổ sung được nêu kèm tên nhóm và ngày dùng, dạng "{tên nhóm}, {Chỉ ngày tập | Mỗi ngày}"

    @ignore @chua-lam-f14
    @web
    Scenario: Nhóm thực phẩm bổ sung nêu tên nhóm và ngày dùng
      Given học viên đó có phase "Phase 1" đang chạy từ hôm nay với thực phẩm bổ sung "Creatine" nhóm "Post-workout"
      When học viên xem dinh dưỡng
      Then nhóm "Post-workout" được nêu "Post-workout, Chỉ ngày tập"
