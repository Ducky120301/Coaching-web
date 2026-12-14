Feature: Học viên nộp review tuần và xem phản hồi của coach
  # spec: docs/agentic-workflow/specs/2026-12-14-f09-review-tuan.md
  Là học viên của Duobexiuuu Coaching
  Tôi muốn nộp review gắn đúng tuần kèm stress, ghi chú và link Drive, lưu nháp, nộp lại bản mới và xem phản hồi của coach
  Để coach đánh giá đúng tuần tập của tôi và tôi biết cần làm gì tiếp

  Background:
    Given học viên "Hoàng Minh Đức" đã đăng nhập
    And học viên đó có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, thứ Ba tập "Pull", thứ Tư tập "Push", thứ Năm tập "Posterior", thứ Bảy tập "Pull 2", Chủ nhật tập "Push 2"
    And hôm nay là "23/11/2026" theo giờ Việt Nam

  # ---------- Tuần có review ----------

  @BR-f09-review-tuan-001
  Rule: Review chỉ có cho tuần 1 tới tuần cuối theo số tuần của phase ở trạng thái Đang chạy, Tạm dừng hoặc Đã kết thúc

    @ignore @chua-lam-f09
    @api
    Scenario: Phase đã kết thúc vẫn nộp được review tuần chưa nộp
      Given phase "Phase 2" đã kết thúc ngày "07/12/2026"
      And hôm nay là "08/12/2026" theo giờ Việt Nam
      When học viên nộp review tuần 4 của phase "Phase 2" với stress 4
      Then review tuần 4 của phase "Phase 2" có bản 1

    @api
    Scenario: Phase quá hạn không có tuần thêm sau tuần cuối
      Given hôm nay là "15/12/2026" theo giờ Việt Nam
      When học viên xem danh sách review
      Then danh sách review của phase "Phase 2" chỉ có tuần 1 tới tuần 4

  @BR-f09-review-tuan-002
  Rule: Ngày cuối của tuần chứa ngày phase kết thúc là ngày phase kết thúc

    @api
    Scenario: Phase kết thúc giữa tuần thì tuần đó kết thúc cùng phase
      Given hôm nay là "03/12/2026" theo giờ Việt Nam
      And phase "Phase 2" đã kết thúc ngày "03/12/2026"
      When học viên xem danh sách review
      Then tuần 4 của phase "Phase 2" có hạn "03/12/2026 23:59:59"

  @BR-f09-review-tuan-003
  Rule: Tuần bắt đầu sau ngày phase kết thúc không có review

    @api
    Scenario: Phase kết thúc giữa tuần 2 thì chỉ có review tuần 1 và tuần 2
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      And phase "Phase 2" đã kết thúc ngày "20/11/2026"
      When học viên xem danh sách review
      Then danh sách review của phase "Phase 2" lần lượt là tuần 2 và tuần 1

  # ---------- Thời điểm nộp và hạn ----------

  @BR-f09-review-tuan-004
  Rule: Học viên nộp được review của một tuần kể từ ngày cuối của tuần đó

    @ignore @chua-lam-f09
    @web
    Scenario: Nộp review vào ngày cuối tuần
      Given bây giờ là "23/11/2026 00:00" theo giờ Việt Nam
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần sau nộp được dù tuần trước chưa nộp
      Given hôm nay là "30/11/2026" theo giờ Việt Nam
      When học viên nộp review tuần 3 với stress 4
      Then review tuần 3 ở trạng thái "Đã nộp"
      And tuần 2 chưa có review

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần có ngày tạm dừng nộp được vào ngày cuối mới
      Given phase "Phase 2" đã tạm dừng từ "19/11/2026" và tiếp tục ngày "21/11/2026"
      And hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"

    @ignore @chua-lam-f09
    @api
    Scenario: Phase đang tạm dừng vẫn nộp được tuần đã kết thúc
      Given hôm nay là "27/11/2026" theo giờ Việt Nam
      And phase "Phase 2" đã tạm dừng từ "26/11/2026"
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"

  @BR-f09-review-tuan-005
  Rule: Hạn review mặc định là 23:59:59 ngày cuối tuần

    @api
    Scenario: Học viên không có hạn riêng có hạn 23:59:59 ngày cuối tuần
      When học viên xem review tuần 2
      Then review tuần 2 có hạn "23/11/2026 23:59:59"

    @api
    Scenario: Tuần có ngày tạm dừng có hạn theo ngày cuối đã lùi
      Given phase "Phase 2" đã tạm dừng từ "19/11/2026" và tiếp tục ngày "21/11/2026"
      And hôm nay là "25/11/2026" theo giờ Việt Nam
      When học viên xem review tuần 2
      Then review tuần 2 có hạn "25/11/2026 23:59:59"

  @BR-f09-review-tuan-006
  Rule: Hạn review của học viên có hạn riêng là ngày cuối tuần cộng số ngày của hạn riêng, vào giờ và phút của hạn riêng, giây 59

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Hạn riêng tính từ ngày cuối tuần
      Given học viên đó có hạn review riêng "<han_rieng>"
      When học viên xem review tuần 2
      Then review tuần 2 có hạn "<han>"

      Examples:
        | han_rieng          | han                 |
        | 1 ngày sau, 23:59  | 24/11/2026 23:59:59 |
        | 0 ngày sau, 20:00  | 23/11/2026 20:00:59 |

    @ignore @chua-lam-f09
    @api
    Scenario: Hạn riêng của một học viên không đổi hạn của học viên khác
      Given học viên đó có hạn review riêng "1 ngày sau, 23:59"
      And học viên "Lê Thu Hà" có phase "Phase 1" đang chạy từ "10/11/2026", 4 tuần, thứ Ba tập "Pull"
      And học viên "Lê Thu Hà" đã đăng nhập
      When học viên "Lê Thu Hà" xem review tuần 2 của phase "Phase 1"
      Then review tuần 2 có hạn "23/11/2026 23:59:59"

  @BR-f09-review-tuan-007
  Rule: Hạn của một review được chốt vào lúc nộp bản 1

    @ignore @chua-lam-f09
    @api
    Scenario: Đổi hạn riêng sau khi nộp không đổi hạn của review đã nộp
      Given hôm nay là "25/11/2026" theo giờ Việt Nam
      And học viên đã nộp review tuần 2 lúc "24/11/2026 08:00"
      And coach đặt hạn review riêng "1 ngày sau, 23:59" cho học viên đó
      When học viên xem review tuần 2
      Then review tuần 2 có hạn "23/11/2026 23:59:59"
      And review tuần 2 có nhãn "Trễ"

    @ignore @chua-lam-f09
    @api
    Scenario: Đổi hạn riêng trước khi nộp thì tuần đó theo hạn mới
      Given coach đặt hạn review riêng "1 ngày sau, 23:59" cho học viên đó
      And hôm nay là "30/11/2026" theo giờ Việt Nam
      When học viên xem review tuần 3
      Then review tuần 3 có hạn "01/12/2026 23:59:59"

  @BR-f09-review-tuan-008
  Rule: Review có bản 1 nộp sau hạn của review bị gắn nhãn Trễ và vẫn được nhận

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp đúng giây cuối của hạn không bị Trễ
      Given bây giờ là "23/11/2026 23:59:59" theo giờ Việt Nam
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"
      And review tuần 2 không có nhãn "Trễ"

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Nộp sau hạn vẫn được nhận và có nhãn Trễ
      Given bây giờ là "<luc_nop>" theo giờ Việt Nam
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"
      And review tuần 2 có nhãn "Trễ"

      Examples:
        | luc_nop             |
        | 24/11/2026 00:00:00 |
        | 24/11/2026 08:00:00 |

  @BR-f09-review-tuan-009
  Rule: Nhãn Trễ của review chỉ xét bản 1; các bản nộp lại không đổi nhãn

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp lại sau hạn không làm review đúng hạn thành Trễ
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã yêu cầu bổ sung review tuần 2 với mục "Cấp quyền xem video form"
      And bây giờ là "26/11/2026 09:00" theo giờ Việt Nam
      When học viên nộp lại review tuần 2 với stress 4
      Then review tuần 2 có bản 2
      And review tuần 2 không có nhãn "Trễ"

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp lại không xoá nhãn Trễ của review nộp trễ
      Given học viên đã nộp review tuần 2 lúc "24/11/2026 08:00"
      And bây giờ là "24/11/2026 09:00" theo giờ Việt Nam
      When học viên nộp lại review tuần 2 với stress 4
      Then review tuần 2 có bản 2
      And review tuần 2 có nhãn "Trễ"

  # ---------- Nội dung bản nộp ----------

  @BR-f09-review-tuan-010
  Rule: Bản nộp phải có mức stress tuần là số nguyên từ 1 đến 10

    @ignore @chua-lam-f09
    @api
    Scenario: Chỉ cần stress là nộp được
      When học viên nộp review tuần 2 với stress 4, không ghi chú, không link
      Then review tuần 2 ở trạng thái "Đã nộp"

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp review không có stress bị từ chối
      When học viên nộp review tuần 2 không có stress
      Then học viên bị từ chối vì chưa chọn mức stress
      And tuần 2 chưa có review

  @BR-f09-review-tuan-011
  Rule: Ghi chú cho coach trong bản nộp và nháp dài tối đa 2000 ký tự

    @ignore @chua-lam-f09
    @api
    Scenario: Ghi chú cho coach được lưu cùng bản nộp
      When học viên nộp review tuần 2 với stress 4 và ghi chú "Push 2 chủ nhật hết giờ nên còn 2 bài."
      Then review tuần 2 bản 1 có ghi chú "Push 2 chủ nhật hết giờ nên còn 2 bài."

  @BR-f09-review-tuan-012
  Rule: Link ảnh và link video trong bản nộp và nháp phải là địa chỉ http hoặc https có tên miền đúng là drive.google.com hoặc docs.google.com

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Link Google Drive được nhận
      When học viên nộp review tuần 2 với stress 4 và link ảnh bốn góc "<link>"
      Then review tuần 2 bản 1 có link ảnh bốn góc "<link>"

      Examples:
        | link                                         |
        | https://drive.google.com/drive/folders/1aX   |
        | https://docs.google.com/document/d/7Qp       |
        | http://drive.google.com/file/d/7Qp/view      |

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Link không phải Google Drive bị từ chối
      When học viên nộp review tuần 2 với stress 4 và link ảnh bốn góc "<link>"
      Then học viên bị từ chối vì link không phải Google Drive
      And tuần 2 chưa có review

      Examples:
        | link                                  |
        | https://facebook.com/abc              |
        | https://drive.google.com.evil.com/x   |
        | https://evil.com/?u=drive.google.com  |
        | ftp://drive.google.com/x              |

    @ignore @chua-lam-f09
    @api
    Scenario: Nháp có link không phải Google Drive bị từ chối
      When học viên lưu nháp review tuần 2 với link ảnh bốn góc "https://facebook.com/abc"
      Then học viên bị từ chối vì link không phải Google Drive
      And tuần 2 không có nháp

  @BR-f09-review-tuan-013
  Rule: Mỗi link ảnh hoặc video trong review dài tối đa 2048 ký tự

    @ignore @chua-lam-f09
    @api
    Scenario: Link Drive dài vẫn được lưu
      When học viên nộp review tuần 2 với stress 4 và link ảnh bốn góc Google Drive dài 300 ký tự
      Then review tuần 2 bản 1 có link ảnh bốn góc dài 300 ký tự

  @BR-f09-review-tuan-014
  Rule: Video form chỉ gắn được với bài có trong các buổi dự kiến của tuần đó

    @ignore @chua-lam-f09
    @api
    Scenario: Video form cho bài có trong tuần được nhận
      Given buổi "Push 2" của phase đó có bài "Incline dumbbell press"
      When học viên nộp review tuần 2 với stress 4 và video form bài "Incline dumbbell press" là "https://drive.google.com/file/d/7Qp/view"
      Then review tuần 2 bản 1 có video form bài "Incline dumbbell press"

    @api
    Scenario: Bài gắn được video form là các bài của tuần
      Given buổi "Push 2" của phase đó có bài "Incline dumbbell press"
      And buổi "Pull 2" của phase đó có bài "Lat pulldown"
      When học viên xem review tuần 2
      Then bài gắn được video form của tuần 2 gồm "Incline dumbbell press" và "Lat pulldown"
      And bài gắn được video form của tuần 2 không có "Squat"

  @BR-f09-review-tuan-015
  Rule: Mỗi bài có tối đa một link video form trong một bản nộp hoặc nháp

    @ignore @chua-lam-f09
    @api
    Scenario: Mỗi bài một video form
      Given buổi "Push 2" của phase đó có bài "Incline dumbbell press"
      And buổi "Pull 2" của phase đó có bài "Lat pulldown"
      When học viên nộp review tuần 2 với stress 4 và một video form cho mỗi bài "Incline dumbbell press", "Lat pulldown"
      Then review tuần 2 bản 1 có video form bài "Incline dumbbell press" và bài "Lat pulldown"

  # ---------- Nháp ----------

  @BR-f09-review-tuan-016
  Rule: Học viên lưu nháp được stress, ghi chú và link của review một tuần kể từ ngày cuối của tuần đó, không cần stress; nháp được giữ trên máy chủ cho lần mở sau

    @ignore @chua-lam-f09
    @web
    Scenario: Nháp được giữ cho lần mở sau
      Given học viên đã lưu nháp review tuần 2 với stress 4 và link ảnh bốn góc "https://drive.google.com/drive/folders/1aX"
      When học viên đăng nhập lại và xem review tuần 2
      Then học viên thấy nháp review tuần 2 có stress 4 và link ảnh bốn góc "https://drive.google.com/drive/folders/1aX"

    @ignore @chua-lam-f09
    @api
    Scenario: Nháp không cần stress
      When học viên lưu nháp review tuần 2 chỉ với ghi chú "Vai trái hơi mỏi"
      Then tuần 2 có nháp với ghi chú "Vai trái hơi mỏi"

  @BR-f09-review-tuan-017
  Rule: Học viên lưu nháp được cho tuần chưa có bản nộp và cho review đang Đã nộp, Đã xem hoặc Cần bổ sung; review Đã phản hồi không lưu nháp được

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Lưu nháp không đổi trạng thái của review đã nộp
      Given review tuần 2 của học viên đó ở trạng thái "<trang_thai>"
      When học viên lưu nháp review tuần 2 chỉ với ghi chú "Đã cấp quyền video"
      Then tuần 2 có nháp với ghi chú "Đã cấp quyền video"
      And review tuần 2 ở trạng thái "<trang_thai>"

      Examples:
        | trang_thai   |
        | Đã xem       |
        | Cần bổ sung  |

    @ignore @chua-lam-f09
    @api
    Scenario: Review đã phản hồi không lưu nháp được
      Given review tuần 1 của học viên đó ở trạng thái "Đã phản hồi"
      When học viên lưu nháp review tuần 1 chỉ với ghi chú "Bổ sung thêm"
      Then học viên bị từ chối vì review tuần 1 đã được phản hồi
      And tuần 1 không có nháp

  @BR-f09-review-tuan-018
  Rule: Nộp một bản mới xoá nháp của review đó

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp bản 1 xoá nháp
      Given học viên đã lưu nháp review tuần 2 với stress 4
      When học viên nộp review tuần 2 với stress 5
      Then review tuần 2 bản 1 có stress 5
      And tuần 2 không có nháp

  @BR-f09-review-tuan-019
  Rule: Nháp không phải bản nộp: coach không thấy nội dung nháp, và tuần chỉ có nháp vẫn chưa được nộp

    @ignore @chua-lam-f09
    @api
    Scenario: Coach thấy tuần chỉ có nháp là chưa nộp
      Given học viên đã lưu nháp review tuần 2 với stress 4 và ghi chú "Vai trái hơi mỏi"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then coach thấy tuần 2 chưa nộp
      And coach không thấy "Vai trái hơi mỏi"

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần chỉ có nháp không vào nhóm review chờ xem
      Given học viên đã lưu nháp review tuần 2 với stress 4
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Review chờ xem"

    @ignore @chua-lam-f09
    @api
    Scenario: Tuần chỉ có nháp đã qua hạn chưa có nhãn Trễ
      Given hôm nay là "25/11/2026" theo giờ Việt Nam
      And học viên đã lưu nháp review tuần 2 với stress 4
      When học viên xem danh sách review
      Then tuần 2 trong danh sách không có nhãn "Trễ"

  @BR-f09-review-tuan-020
  Rule: Học viên có trạng thái coaching Đã kết thúc không lưu nháp, nộp hay nộp lại review, vẫn xem được review đã có

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên đã kết thúc coaching không nộp được review
      Given học viên đó có trạng thái coaching Đã kết thúc
      When học viên nộp review tuần 2 với stress 4
      Then học viên bị từ chối vì đã kết thúc coaching
      And tuần 2 chưa có review

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên đã kết thúc coaching không lưu nháp được
      Given học viên đó có trạng thái coaching Đã kết thúc
      When học viên lưu nháp review tuần 2 chỉ với ghi chú "Ok"
      Then học viên bị từ chối vì đã kết thúc coaching
      And tuần 2 không có nháp

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên đã kết thúc coaching vẫn xem review và phản hồi cũ
      Given review tuần 1 của học viên đó đã được coach phản hồi với nhận xét tuần "Cân giảm đúng nhịp."
      And học viên đó có trạng thái coaching Đã kết thúc
      When học viên xem review tuần 1
      Then học viên thấy nhận xét tuần "Cân giảm đúng nhịp."

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên tạm dừng coaching vẫn nộp được review
      Given học viên đó có trạng thái coaching Tạm dừng
      When học viên nộp review tuần 2 với stress 4
      Then review tuần 2 ở trạng thái "Đã nộp"

  # ---------- Bản nộp và nộp lại ----------

  @BR-f09-review-tuan-021
  Rule: Mỗi học viên có tối đa một review cho mỗi tuần của mỗi phase; mỗi lần nộp thêm một bản đánh số tiếp theo vào review của tuần đó

    @ignore @chua-lam-f09
    @api
    Scenario: Nộp lại thêm bản 2 vào cùng một review
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When học viên nộp lại review tuần 2 với stress 5
      Then phase "Phase 2" có đúng một review tuần 2
      And review tuần 2 có bản 1 và bản 2

  @BR-f09-review-tuan-022
  Rule: Bản đã nộp không thay đổi nội dung (stress, ghi chú, link) và thời điểm nộp; coach xem được mọi bản của review

    @ignore @chua-lam-f09
    @api
    Scenario: Coach thấy mỗi bản giữ nguyên nội dung và thời điểm nộp
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30" với stress 4 và ghi chú "Bản đầu"
      And học viên đã nộp lại review tuần 2 lúc "23/11/2026 20:00" với stress 5 và ghi chú "Bản sau"
      When coach xem review tuần 2 của học viên "Hoàng Minh Đức"
      Then coach thấy bản 1 nộp lúc "23/11/2026 07:30" với stress 4 và ghi chú "Bản đầu"
      And coach thấy bản 2 nộp lúc "23/11/2026 20:00" với stress 5 và ghi chú "Bản sau"

  @BR-f09-review-tuan-023
  Rule: Học viên nộp lại được review đang Đã nộp, Đã xem hoặc Cần bổ sung; bản mới đưa review về Đã nộp

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Nộp lại đưa review về Đã nộp
      Given review tuần 2 của học viên đó ở trạng thái "<trang_thai>"
      When học viên nộp lại review tuần 2 với stress 4
      Then review tuần 2 có bản 2
      And review tuần 2 ở trạng thái "Đã nộp"

      Examples:
        | trang_thai   |
        | Đã nộp       |
        | Đã xem       |
        | Cần bổ sung  |

    @ignore @chua-lam-f09
    @api
    Scenario: Review đã phản hồi không nộp lại được
      Given review tuần 2 của học viên đó ở trạng thái "Đã phản hồi"
      When học viên nộp lại review tuần 2 với stress 4
      Then học viên bị từ chối vì review tuần 2 đã được phản hồi
      And review tuần 2 chỉ có bản 1

    @ignore @chua-lam-f09
    @api
    Scenario: Nháp lưu khi cần bổ sung không nộp được sau khi coach đã phản hồi chốt
      Given review tuần 2 của học viên đó ở trạng thái "Cần bổ sung"
      And học viên đã lưu nháp review tuần 2 với stress 5
      And coach đã phản hồi review tuần 2 với nhận xét tuần "Chốt tuần 2."
      When học viên nộp lại review tuần 2 với stress 5
      Then học viên bị từ chối vì review tuần 2 đã được phản hồi
      And review tuần 2 chỉ có bản 1

  # ---------- Học viên xem review ----------

  @BR-f09-review-tuan-024
  Rule: Danh sách review của học viên gồm mọi tuần có review của các phase của học viên mà ngày cuối tuần không sau hôm nay, tuần mới nhất trước, mỗi tuần kèm hạn và nhãn Trễ

    @ignore @chua-lam-f09
    @web
    Scenario: Danh sách review gồm các tuần đã tới ngày cuối, mới nhất trước
      Given học viên đã nộp review tuần 1 lúc "17/11/2026 08:00"
      When học viên xem danh sách review
      Then danh sách review lần lượt là tuần 2 hạn "23/11/2026 23:59:59" và tuần 1 hạn "16/11/2026 23:59:59" có nhãn "Trễ"
      And danh sách review không có tuần 3

  @BR-f09-review-tuan-025
  Rule: Mỗi tuần trong danh sách của học viên mang trạng thái của review khi đã có bản nộp, Nháp khi chỉ có nháp, và Chưa nộp khi chưa có gì

    @ignore @chua-lam-f09
    @api
    Scenario Outline: Trạng thái của tuần trong danh sách review
      Given tuần 2 của học viên đó <tinh_trang>
      When học viên xem danh sách review
      Then tuần 2 trong danh sách ở trạng thái "<trang_thai>"

      Examples:
        | tinh_trang                                                 | trang_thai  |
        | chưa có nháp hay bản nộp                                   | Chưa nộp    |
        | chỉ có nháp                                                | Nháp        |
        | đã nộp và coach đã mở review                               | Đã xem      |
        | có review Cần bổ sung và học viên đã lưu nháp              | Cần bổ sung |

  @BR-f09-review-tuan-026
  Rule: Review Đã phản hồi cho học viên thấy nhận xét tuần, nhận xét theo bài và ngày coach phản hồi

    @ignore @chua-lam-f09
    @web
    Scenario: Học viên thấy phản hồi theo tuần và theo bài
      Given học viên đã nộp review tuần 1 lúc "16/11/2026 20:00"
      And coach đã phản hồi review tuần 1 lúc "17/11/2026 20:15" với nhận xét tuần "Cân giảm đúng nhịp." và nhận xét bài "Incline dumbbell press" là "Đủ 10 reps set đầu thì lên 26 kg."
      When học viên xem review tuần 1
      Then học viên thấy nhận xét tuần "Cân giảm đúng nhịp." ngày "17/11/2026"
      And học viên thấy nhận xét bài "Incline dumbbell press" là "Đủ 10 reps set đầu thì lên 26 kg."

  @BR-f09-review-tuan-027
  Rule: Review Cần bổ sung cho học viên thấy các mục coach yêu cầu bổ sung

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên thấy mục cần bổ sung
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach đã yêu cầu bổ sung review tuần 2 với mục "Cấp quyền xem video form Incline dumbbell press"
      When học viên xem review tuần 2
      Then học viên thấy review tuần 2 cần bổ sung "Cấp quyền xem video form Incline dumbbell press"

  @BR-f09-review-tuan-038
  Rule: Học viên xem tuần chưa có bản nộp thấy số liệu tuần tính theo dữ liệu hiện tại

    @api
    Scenario: Số liệu tuần chưa nộp cập nhật theo check-in mới
      Given học viên đã check-in ngày "22/11/2026" với cân nặng "72,6" kg
      And học viên đã check-in ngày "23/11/2026" với cân nặng "72,2" kg
      When học viên xem review tuần 2
      Then số liệu tuần 2 có cân nặng trung bình "72,4" kg trên 2/7 ngày

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f09-review-tuan-001
  Rule: Học viên chỉ xem, lưu nháp và nộp review của chính mình; coach chỉ xem và xử lý review của học viên mình phụ trách; tài khoản coach không dùng được chức năng của học viên và ngược lại

    @api
    Scenario: Học viên không xem được review của học viên khác
      Given học viên "Lê Thu Hà" có phase "Phase 1" đang chạy từ "10/11/2026", 4 tuần, thứ Ba tập "Pull"
      And học viên "Lê Thu Hà" đã nộp review tuần 2 của phase "Phase 1" với ghi chú "Tuần mệt"
      When học viên "Hoàng Minh Đức" xem review tuần 2 của phase "Phase 1"
      Then phase đó coi như không tồn tại với học viên "Hoàng Minh Đức"

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên không nộp được review vào phase của học viên khác
      Given học viên "Lê Thu Hà" có phase "Phase 1" đang chạy từ "10/11/2026", 4 tuần, thứ Ba tập "Pull"
      When học viên "Hoàng Minh Đức" nộp review tuần 2 của phase "Phase 1" với stress 4
      Then phase đó coi như không tồn tại với học viên "Hoàng Minh Đức"
      And học viên "Lê Thu Hà" chưa có review tuần 2

    @ignore @chua-lam-f09
    @api
    Scenario: Tài khoản coach không nộp được review bằng chức năng của học viên
      Given coach "Duobexiuuu" đã đăng nhập
      When coach nộp review tuần 2 với stress 4 bằng chức năng của học viên
      Then coach bị từ chối

    @ignore @chua-lam-f09
    @api
    Scenario: Học viên không dùng được chức năng xử lý review của coach
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30"
      When học viên gửi phản hồi review tuần 2 bằng chức năng của coach
      Then học viên bị từ chối
      And review tuần 2 ở trạng thái "Đã nộp"

  @NFR-f09-review-tuan-002
  Rule: Dữ liệu trả cho học viên không bao giờ chứa ghi chú nội bộ của review, dấu Mở được / Chưa cấp quyền của link, ghi chú hồ sơ nội bộ hay mục tiêu phase tiếp theo

    @ignore @chua-lam-f09
    @api
    Scenario: Review học viên nhận không có ghi chú nội bộ và dấu link
      Given học viên đã nộp review tuần 2 lúc "23/11/2026 07:30" với link ảnh bốn góc "https://drive.google.com/drive/folders/1aX"
      And coach đã đánh dấu link ảnh bốn góc của review tuần 2 là "Chưa cấp quyền"
      And coach đã phản hồi review tuần 2 với nhận xét tuần "Tuần tốt." và ghi chú nội bộ "Theo dõi vai trái thêm 2 tuần"
      And học viên đó có ghi chú hồ sơ nội bộ "Hay bỏ buổi chân"
      And học viên đó có phase "Phase 1" đã kết thúc với mục tiêu phase tiếp theo "Tăng volume thân trên"
      When học viên xem review tuần 2 và danh sách review
      Then dữ liệu học viên nhận không chứa "Theo dõi vai trái thêm 2 tuần", "Hay bỏ buổi chân", "Tăng volume thân trên" hay dấu "Chưa cấp quyền"

  @NFR-f09-review-tuan-006
  Rule: API p95 dưới 500 ms; riêng nộp review (tính bản chụp) p95 dưới 1 giây

    @ignore @chua-lam-f09
    @manual
    Scenario: Nộp và xem review nhanh
      Given học viên đã ghi nhật ký và check-in đủ tuần 1 và tuần 2
      When học viên nộp review tuần 2 rồi nộp lại 29 lần qua mạng 4G
      Then 95% lần nộp phản hồi dưới 1 giây
      And 95% lần xem review tuần 2 phản hồi dưới 500 ms
