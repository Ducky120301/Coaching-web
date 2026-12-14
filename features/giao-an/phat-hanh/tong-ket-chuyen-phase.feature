@api
Feature: Tổng kết, gia hạn, tạm dừng và chuyển phase
  # spec: docs/agentic-workflow/specs/2026-12-13-f10-chuyen-phase.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn tổng kết phase kèm kết luận, gia hạn hoặc tạm dừng phase khi học viên cần, mà các phase đã lên lịch phía sau không bị chồng ngày
  Để học viên biết kết quả từng phase, lịch tập còn lại không bị mất và chương trình luôn liền mạch

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập
    And hôm nay là "04/12/2026" theo giờ Việt Nam

  # ---------- Kết thúc và kết luận ----------

  @BR-f10-chuyen-phase-001
  Rule: Chỉ phase Đang chạy hoặc Tạm dừng kết thúc được

    Scenario: Kết thúc phase đang tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      When coach kết thúc phase "Phase 2" với kết luận "Học viên nghỉ hẳn vì chấn thương"
      Then phase "Phase 2" đã kết thúc, ngày kết thúc "04/12/2026"

    Scenario Outline: Không kết thúc được phase chưa chạy hoặc đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach kết thúc phase "Phase 3" với kết luận "Chưa bắt đầu"
      Then việc kết thúc bị từ chối vì phase không đang chạy hay tạm dừng
      And phase "Phase 3" vẫn <trang_thai_sau>

      Examples:
        | trang_thai                       | trang_thai_sau |
        | ở dạng nháp                      | là nháp        |
        | đã lên lịch bắt đầu "08/12/2026" | đã lên lịch    |
        | đã kết thúc ngày "01/12/2026"    | đã kết thúc    |

  @BR-f10-chuyen-phase-002
  Rule: Phase chỉ kết thúc được khi kèm kết luận không trống, dài tối đa 2000 ký tự

    Scenario: Kết thúc phase kèm kết luận
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" với kết luận "Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt"
      Then phase "Phase 2" đã kết thúc
      And kết luận của phase "Phase 2" là "Giảm 0,8 kg và 2 cm vòng eo, ngủ chưa đạt"

    Scenario: Không kết thúc được khi thiếu kết luận
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" mà không có kết luận
      Then việc kết thúc bị từ chối vì thiếu kết luận
      And phase "Phase 2" vẫn đang chạy

  @BR-f10-chuyen-phase-003
  Rule: Khi việc kết thúc phase bị từ chối, kết luận cùng lý do và mục tiêu phase tiếp theo gửi kèm không được lưu

    Scenario: Kết thúc bị từ chối thì kết luận không được lưu
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When coach kết thúc phase "Phase 2" với kết luận "Đạt mục tiêu" và chọn ngày "09/12/2026" cho phase kế tiếp
      Then việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ
      And phase "Phase 2" vẫn đang chạy và chưa có kết luận

  @BR-f10-chuyen-phase-004
  Rule: Học viên xem được kết luận mới nhất của các phase đã kết thúc của chính mình

    Scenario: Học viên xem kết luận phase đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với kết luận "Đạt cân nặng"
      When học viên "Hoàng Minh Đức" xem tiến độ của mình
      Then học viên đó thấy kết luận "Đạt cân nặng" của phase "Phase 2"

    Scenario: Học viên xem bản kết luận đã được coach sửa
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với kết luận "Đạt cân nặng"
      And coach đã sửa kết luận phase "Phase 2" thành "Đạt cân nặng và vòng eo"
      When học viên "Hoàng Minh Đức" xem tiến độ của mình
      Then học viên đó thấy kết luận "Đạt cân nặng và vòng eo" của phase "Phase 2"

    Scenario: Học viên không xem được kết luận phase của học viên khác
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với kết luận "Đạt cân nặng"
      When học viên "Trần Thu Hà" xem kết luận phase "Phase 2" của học viên "Hoàng Minh Đức"
      Then việc xem bị từ chối

  @BR-f10-chuyen-phase-005
  Rule: Lý do và mục tiêu phase tiếp theo chỉ coach xem được, không bao giờ có trong dữ liệu trả cho học viên

    Scenario: Coach thấy lý do và mục tiêu phase tiếp theo
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với lý do và mục tiêu phase tiếp theo "Chuyển sang Lean bulk"
      When coach xem tổng kết phase "Phase 2"
      Then coach thấy lý do và mục tiêu phase tiếp theo "Chuyển sang Lean bulk"

    Scenario: Học viên không nhận được lý do và mục tiêu phase tiếp theo
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với lý do và mục tiêu phase tiếp theo "Chuyển sang Lean bulk"
      When học viên "Hoàng Minh Đức" xem tiến độ của mình
      Then học viên đó không thấy lý do và mục tiêu phase tiếp theo của phase "Phase 2"

  @BR-f10-chuyen-phase-006
  Rule: Kết luận của phase đã kết thúc sửa hoặc bổ sung được thành nội dung không trống; mỗi lần lưu ghi người sửa và thời điểm

    Scenario: Bổ sung kết luận cho phase đã kết thúc chưa có kết luận
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc ngày "01/11/2026" chưa có kết luận
      When coach lưu kết luận phase "Phase 1" là "Hoàn thành giai đoạn làm quen"
      Then kết luận của phase "Phase 1" là "Hoàn thành giai đoạn làm quen"
      And kết luận đó ghi người sửa "Coach Duobexiuuu" và thời điểm sửa

    Scenario: Sửa kết luận phase đã kết thúc
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với kết luận "Đạt cân nặng"
      When coach lưu kết luận phase "Phase 2" là "Đạt cân nặng và vòng eo"
      Then kết luận của phase "Phase 2" là "Đạt cân nặng và vòng eo"
      And kết luận đó ghi người sửa "Coach Duobexiuuu" và thời điểm sửa ngày "10/12/2026"

    Scenario: Không sửa kết luận thành trống
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đã kết thúc với kết luận "Đạt cân nặng"
      When coach lưu kết luận phase "Phase 2" là nội dung trống
      Then việc lưu bị từ chối vì thiếu kết luận
      And kết luận của phase "Phase 2" vẫn là "Đạt cân nặng"

  @BR-f10-chuyen-phase-007
  Rule: Lý do và mục tiêu phase tiếp theo là tuỳ chọn, dài tối đa 2000 ký tự

    Scenario: Kết thúc không ghi lý do và mục tiêu phase tiếp theo
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" với kết luận "Đạt mục tiêu" mà không ghi lý do và mục tiêu phase tiếp theo
      Then phase "Phase 2" đã kết thúc

    Scenario: Lý do và mục tiêu phase tiếp theo được lưu cùng tổng kết
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach kết thúc phase "Phase 2" với kết luận "Đạt mục tiêu" và lý do, mục tiêu phase tiếp theo "Chuyển sang Lean bulk 6 tuần, +150 kcal"
      Then lý do và mục tiêu phase tiếp theo của phase "Phase 2" là "Chuyển sang Lean bulk 6 tuần, +150 kcal"

  # ---------- Gia hạn ----------

  @BR-f10-chuyen-phase-008
  Rule: Chỉ phase Đang chạy gia hạn được

    Scenario: Gia hạn phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có 5 tuần

    Scenario: Không gia hạn được phase đang tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then việc gia hạn bị từ chối vì phase không đang chạy
      And phase "Phase 2" vẫn có 4 tuần

    Scenario Outline: Không gia hạn được phase chưa chạy hoặc đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach gia hạn phase "Phase 3" thêm "1" tuần
      Then việc gia hạn bị từ chối vì phase không đang chạy
      And phase "Phase 3" vẫn <trang_thai_sau>

      Examples:
        | trang_thai                       | trang_thai_sau |
        | ở dạng nháp                      | là nháp        |
        | đã lên lịch bắt đầu "08/12/2026" | đã lên lịch    |
        | đã kết thúc ngày "01/12/2026"    | đã kết thúc    |

  @BR-f10-chuyen-phase-009
  Rule: Mỗi lần gia hạn thêm từ 1 đến 52 tuần nguyên, và tổng số tuần của phase sau gia hạn không quá 52

    Scenario: Gia hạn vừa đủ 52 tuần
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 50 tuần
      When coach gia hạn phase "Phase 2" thêm "2" tuần
      Then phase "Phase 2" có 52 tuần

    Scenario: Gia hạn vượt 52 tuần bị từ chối
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 51 tuần
      When coach gia hạn phase "Phase 2" thêm "2" tuần
      Then việc gia hạn bị từ chối vì phase vượt 52 tuần
      And phase "Phase 2" vẫn có 51 tuần

  @BR-f10-chuyen-phase-010
  Rule: Gia hạn N tuần làm ngày kết thúc dự kiến lùi đúng N × 7 ngày so với ngày kết thúc dự kiến hiện tại

    Scenario: Gia hạn một tuần lùi ngày kết thúc dự kiến 7 ngày
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có ngày kết thúc dự kiến "14/12/2026"

    Scenario: Gia hạn phase đã từng tạm dừng tính từ ngày kết thúc dự kiến đã lùi
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã từng tạm dừng 5 ngày, ngày kết thúc dự kiến "12/12/2026"
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có ngày kết thúc dự kiến "19/12/2026"

  @BR-f10-chuyen-phase-011
  Rule: Gia hạn chỉ được khi ngày kết thúc dự kiến mới từ hôm nay trở đi

    Scenario: Gia hạn phase quá hạn vẫn tới sau hôm nay
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có ngày kết thúc dự kiến "14/12/2026"

    Scenario: Gia hạn không đủ để tới hôm nay bị từ chối
      Given hôm nay là "20/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then việc gia hạn bị từ chối vì ngày kết thúc mới trước hôm nay
      And phase "Phase 2" vẫn có ngày kết thúc dự kiến "07/12/2026"

  @BR-f10-chuyen-phase-012
  Rule: Gia hạn làm khoảng ngày của phase chồng lên phase Đã lên lịch trong chương trình chỉ được thực hiện khi coach xác nhận đề xuất lùi các phase bị chồng; không xác nhận thì phase không được gia hạn

    Scenario: Coach xác nhận đề xuất lùi khi gia hạn
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần và xác nhận đề xuất lùi
      Then phase "Phase 2" có ngày kết thúc dự kiến "14/12/2026"
      And phase "Phase 3" đã lên lịch bắt đầu "15/12/2026"

    Scenario: Coach không xác nhận đề xuất lùi thì không gia hạn
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần mà không xác nhận đề xuất lùi
      Then coach nhận đề xuất lùi phase "Phase 3" sang "15/12/2026"
      And phase "Phase 2" vẫn có ngày kết thúc dự kiến "07/12/2026"
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "08/12/2026"

    Scenario: Gia hạn không chồng phase sau thì không cần xác nhận
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "15/12/2026"
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có ngày kết thúc dự kiến "14/12/2026"
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "15/12/2026"

    Scenario: Phase kế tiếp còn nháp không chặn gia hạn
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" ở dạng nháp bắt đầu "08/12/2026"
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then phase "Phase 2" có ngày kết thúc dự kiến "14/12/2026"

  @BR-f10-chuyen-phase-013
  Rule: Phase Đã lên lịch được lùi do phase đứng trước bị kéo dài thì ngày bắt đầu lùi đúng số ngày cần để không chồng, số tuần giữ nguyên, và mọi phase Đã lên lịch phía sau bị chồng theo cũng lùi trong cùng đề xuất

    Scenario: Phase kế tiếp chỉ lùi đúng số ngày bị chồng
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "10/12/2026", 4 tuần
      When coach tiếp tục phase "Phase 2", xác nhận lịch và xác nhận đề xuất lùi
      Then phase "Phase 3" đã lên lịch bắt đầu "13/12/2026", 4 tuần

    Scenario: Lùi dây chuyền các phase đã lên lịch phía sau
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      And học viên đó có phase "Phase 4" đã lên lịch bắt đầu "05/01/2027", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần và xác nhận đề xuất lùi
      Then phase "Phase 3" đã lên lịch bắt đầu "15/12/2026", 4 tuần
      And phase "Phase 4" đã lên lịch bắt đầu "12/01/2027", 4 tuần

  # ---------- Tạm dừng và tiếp tục ----------

  @BR-f10-chuyen-phase-014
  Rule: Chỉ phase Đang chạy tạm dừng được

    Scenario: Tạm dừng phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach tạm dừng phase "Phase 2"
      Then phase "Phase 2" đang tạm dừng

    Scenario: Không tạm dừng lại phase đang tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      When coach tạm dừng phase "Phase 2"
      Then việc tạm dừng bị từ chối vì phase không đang chạy
      And phase "Phase 2" vẫn tạm dừng từ "01/12/2026"

    Scenario Outline: Không tạm dừng được phase chưa chạy hoặc đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai>
      When coach tạm dừng phase "Phase 3"
      Then việc tạm dừng bị từ chối vì phase không đang chạy
      And phase "Phase 3" vẫn <trang_thai_sau>

      Examples:
        | trang_thai                       | trang_thai_sau |
        | ở dạng nháp                      | là nháp        |
        | đã lên lịch bắt đầu "08/12/2026" | đã lên lịch    |
        | đã kết thúc ngày "01/12/2026"    | đã kết thúc    |

  @BR-f10-chuyen-phase-015
  Rule: Ngày tạm dừng của phase là hôm nay

    Scenario: Phase tạm dừng từ hôm nay
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach tạm dừng phase "Phase 2"
      Then phase "Phase 2" tạm dừng từ "04/12/2026"

  @BR-f10-chuyen-phase-016
  Rule: Phase Đã lên lịch không tự chuyển sang Đang chạy khi chương trình có phase Tạm dừng, kể cả khi đã tới ngày bắt đầu

    Scenario: Phase đã lên lịch không tự chạy khi phase trước đang tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026"
      When thời điểm hiện tại là "09/12/2026 00:00" theo giờ Việt Nam
      Then phase "Phase 3" vẫn đã lên lịch

    Scenario: Phase trước đã tiếp tục rồi kết thúc thì phase đã lên lịch chạy như thường
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã từng tạm dừng 2 ngày, ngày kết thúc dự kiến "09/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "10/12/2026"
      When coach kết thúc phase "Phase 2" với kết luận "Hoàn thành"
      Then phase "Phase 3" đang chạy

  @BR-f10-chuyen-phase-017
  Rule: Phase có ngày bắt đầu từ hôm nay trở về trước không phát hành được khi chương trình có phase Tạm dừng

    Scenario: Không phát hành phase bắt đầu hôm nay khi có phase tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      And học viên đó có phase "Phase 3" ở dạng nháp bắt đầu "04/12/2026"
      When coach phát hành phase "Phase 3"
      Then việc phát hành bị từ chối vì chương trình đang có phase tạm dừng
      And phase "Phase 3" vẫn là nháp

    Scenario: Phát hành phase bắt đầu sau ngày kết thúc dự kiến khi có phase tạm dừng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      And học viên đó có phase "Phase 3" ở dạng nháp bắt đầu "20/12/2026"
      When coach phát hành phase "Phase 3"
      Then phase "Phase 3" đã lên lịch bắt đầu "20/12/2026"

  @BR-f10-chuyen-phase-018
  Rule: Chỉ phase Tạm dừng tiếp tục được, và ngày tiếp tục là hôm nay

    Scenario: Tiếp tục phase đang tạm dừng từ hôm nay
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then phase "Phase 2" đang chạy, tiếp tục từ "09/12/2026"

    Scenario: Không tiếp tục được phase đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then việc tiếp tục bị từ chối vì phase không tạm dừng
      And phase "Phase 2" vẫn đang chạy

    Scenario: Không tiếp tục được phase đã kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 1" đã kết thúc ngày "01/12/2026"
      When coach tiếp tục phase "Phase 1" và xác nhận lịch
      Then việc tiếp tục bị từ chối vì phase không tạm dừng
      And phase "Phase 1" vẫn đã kết thúc

    @web
    Scenario: Coach tạm dừng, tiếp tục rồi kết thúc phase trên màn tổng kết
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ hôm nay, 4 tuần
      When coach tạm dừng phase "Phase 2" trên màn tổng kết
      And coach tiếp tục phase "Phase 2" trên màn tổng kết và xác nhận lịch
      And coach kết thúc phase "Phase 2" trên màn tổng kết với kết luận "Hoàn thành giai đoạn làm quen"
      Then màn tổng kết phase "Phase 2" báo đã kết thúc với kết luận "Hoàn thành giai đoạn làm quen"

  @BR-f10-chuyen-phase-019
  Rule: Phase Tạm dừng chỉ tiếp tục được khi coach xác nhận lịch sau khi lùi, gồm ngày kết thúc dự kiến mới và các buổi còn lại

    Scenario: Không tiếp tục khi coach chưa xác nhận lịch
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" mà chưa xác nhận lịch
      Then coach nhận lịch đã lùi với ngày kết thúc dự kiến "12/12/2026"
      And phase "Phase 2" vẫn đang tạm dừng

  @BR-f10-chuyen-phase-020
  Rule: Tiếp tục phase làm ngày kết thúc dự kiến lùi đúng số ngày đã dừng, bằng ngày tiếp tục trừ ngày tạm dừng

    Scenario Outline: Ngày kết thúc dự kiến lùi theo số ngày dừng
      Given hôm nay là "<ngay_tiep_tuc>" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then phase "Phase 2" có ngày kết thúc dự kiến "<ket_thuc_moi>"

      Examples:
        | ngay_tiep_tuc | ket_thuc_moi |
        | 09/12/2026    | 12/12/2026   |
        | 04/12/2026    | 07/12/2026   |

    Scenario: Nhiều lần tạm dừng cộng dồn số ngày lùi
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã từng tạm dừng 3 ngày
      And phase "Phase 2" đã tạm dừng từ "08/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then phase "Phase 2" có ngày kết thúc dự kiến "12/12/2026"

  @BR-f10-chuyen-phase-021
  Rule: Tiếp tục phase làm các buổi chưa tới ngày tại lúc tạm dừng và mốc bắt đầu các tuần còn lại lùi đúng số ngày đã dừng; mỗi tuần vẫn gồm đủ 7 ngày tập

    Scenario: Buổi và mốc tuần còn lại lùi theo số ngày dừng
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, có buổi tập thứ Sáu
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then buổi tập hẹn "04/12/2026" của phase "Phase 2" chuyển sang "09/12/2026"
      And các buổi tập sau đó của phase "Phase 2" lùi 5 ngày

    Scenario: Tạm dừng giữa tuần 2 thì tuần 2 vẫn đủ 7 ngày tập
      Given hôm nay là "25/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "20/11/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then tuần 2 của phase "Phase 2" gồm 7 ngày tập, kết thúc "28/11/2026"
      And tuần 3 của phase "Phase 2" bắt đầu "29/11/2026"

  @BR-f10-chuyen-phase-022
  Rule: Tiếp tục phase làm ngày hiệu lực của phiên bản giáo án đang chờ áp dụng, nếu ngày đó từ ngày tạm dừng trở đi, lùi đúng số ngày đã dừng

    Scenario: Bản giáo án chờ áp dụng lùi theo số ngày dừng
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" có bản giáo án chờ áp dụng từ "06/12/2026"
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then bản giáo án chờ của phase "Phase 2" có hiệu lực từ "11/12/2026"

    Scenario: Bản giáo án đã áp dụng trước khi dừng không đổi
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" có bản giáo án đã áp dụng từ "03/12/2026"
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then bản giáo án đó của phase "Phase 2" vẫn có hiệu lực từ "03/12/2026"

  @BR-f10-chuyen-phase-023
  Rule: Buổi dự kiến rơi vào những ngày phase đang tạm dừng không được tính là bỏ lỡ trong tiến độ phase

    Scenario: Tiến độ không đếm buổi trong lúc tạm dừng là bỏ lỡ
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, có buổi tập thứ Sáu
      And phase "Phase 2" đã tạm dừng từ "04/12/2026" và chưa tiếp tục
      When coach xem tiến độ phase "Phase 2"
      Then tiến độ phase "Phase 2" không có buổi bỏ lỡ nào trong "04/12/2026" đến "08/12/2026"

  @BR-f10-chuyen-phase-024
  Rule: Tiếp tục phase làm khoảng ngày của phase chồng lên phase Đã lên lịch trong chương trình chỉ được thực hiện khi coach xác nhận đề xuất lùi các phase bị chồng; không xác nhận thì phase vẫn Tạm dừng

    Scenario: Coach xác nhận đề xuất lùi khi tiếp tục
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach tiếp tục phase "Phase 2", xác nhận lịch và xác nhận đề xuất lùi
      Then phase "Phase 2" đang chạy
      And phase "Phase 3" đã lên lịch bắt đầu "13/12/2026"

    Scenario: Coach không xác nhận đề xuất lùi thì phase vẫn tạm dừng
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach tiếp tục phase "Phase 2" và xác nhận lịch mà không xác nhận đề xuất lùi
      Then coach nhận đề xuất lùi phase "Phase 3" sang "13/12/2026"
      And phase "Phase 2" vẫn đang tạm dừng
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "08/12/2026"

    Scenario: Tiếp tục không chồng phase sau thì không cần xác nhận lùi
      Given hôm nay là "06/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "10/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then phase "Phase 2" đang chạy, ngày kết thúc dự kiến "09/12/2026"
      And phase "Phase 3" vẫn đã lên lịch bắt đầu "10/12/2026"

  # ---------- Trạng thái coaching của học viên ----------

  @BR-f10-chuyen-phase-025
  Rule: Phase của học viên có trạng thái coaching Đã kết thúc không gia hạn, tạm dừng hay tiếp tục được

    Scenario: Học viên đã kết thúc coaching vẫn kết thúc được phase
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó đã kết thúc coaching
      When coach kết thúc phase "Phase 2" với kết luận "Học viên ngừng tập"
      Then phase "Phase 2" đã kết thúc

    Scenario: Không gia hạn phase của học viên đã kết thúc coaching
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó đã kết thúc coaching
      When coach gia hạn phase "Phase 2" thêm "1" tuần
      Then việc gia hạn bị từ chối vì học viên đã kết thúc coaching
      And phase "Phase 2" vẫn có 4 tuần

    Scenario: Không tạm dừng phase của học viên đã kết thúc coaching
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó đã kết thúc coaching
      When coach tạm dừng phase "Phase 2"
      Then việc tạm dừng bị từ chối vì học viên đã kết thúc coaching
      And phase "Phase 2" vẫn đang chạy

    Scenario: Không tiếp tục phase của học viên đã kết thúc coaching
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      And học viên đó đã kết thúc coaching
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then việc tiếp tục bị từ chối vì học viên đã kết thúc coaching
      And phase "Phase 2" vẫn đang tạm dừng

  @BR-f10-chuyen-phase-026
  Rule: Đổi trạng thái coaching của học viên không làm đổi trạng thái phase, và đổi trạng thái phase không làm đổi trạng thái coaching

    Scenario: Tạm dừng coaching không tạm dừng phase
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach đổi trạng thái coaching của học viên đó sang "Tạm dừng" với lý do "Đi công tác"
      Then phase "Phase 2" vẫn đang chạy

    Scenario: Tạm dừng phase không đổi trạng thái coaching
      Given học viên "Hoàng Minh Đức" đang coaching, có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach tạm dừng phase "Phase 2"
      Then học viên đó vẫn ở trạng thái coaching "Đang coaching"

  # ---------- Kết quả so với chỉ tiêu và lịch sử ----------

  @BR-f10-chuyen-phase-027
  Rule: Mỗi chỉ tiêu của phase có giá trị đầu phase, giá trị cuối phase và đánh giá Đạt hoặc Chưa đạt do hệ thống tính theo cùng cách tính tiến độ phase

    Scenario: Chỉ tiêu ngủ chưa đạt
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, chỉ tiêu ngủ từ "7" giờ
      And học viên đó có giấc ngủ trung bình "6,5" giờ tuần đầu và "6,7" giờ tuần cuối của phase "Phase 2"
      When coach xem kết quả so với chỉ tiêu của phase "Phase 2"
      Then chỉ tiêu ngủ có đầu phase "6,5", cuối phase "6,7", đánh giá "Chưa đạt"

    Scenario: Chỉ tiêu buổi hoàn thành đánh giá theo cùng quy tắc tiến độ phase
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, chỉ tiêu "20" buổi hoàn thành
      And học viên đó đã hoàn thành "19" buổi của phase "Phase 2"
      When coach xem kết quả so với chỉ tiêu của phase "Phase 2"
      Then đánh giá chỉ tiêu buổi hoàn thành trùng với đánh giá trong tiến độ phase "Phase 2"

  @BR-f10-chuyen-phase-028
  Rule: Chỉ tiêu chưa có số liệu thực tế được đánh giá "Chưa có số liệu" và không chặn việc kết thúc phase

    Scenario: Chỉ tiêu chưa có số liệu không chặn kết thúc
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần, chỉ tiêu cân nặng giảm "0,5" đến "1" kg
      And học viên đó chưa có check-in nào trong phase "Phase 2"
      When coach kết thúc phase "Phase 2" với kết luận "Chưa đủ dữ liệu đánh giá"
      Then phase "Phase 2" đã kết thúc
      And chỉ tiêu cân nặng của phase "Phase 2" được đánh giá "Chưa có số liệu"

  @BR-f10-chuyen-phase-029
  Rule: Mỗi lần tạm dừng, tiếp tục hoặc gia hạn thành công ghi một dòng lịch sử của phase gồm người thực hiện, thời điểm, lý do (tuỳ chọn) và ngày kết thúc dự kiến sau thao tác; thao tác bị từ chối hoặc không được xác nhận không ghi dòng nào

    Scenario: Gia hạn ghi một dòng lịch sử
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần với lý do "Chấn thương nhẹ"
      Then lịch sử phase "Phase 2" có thêm đúng một dòng gia hạn 1 tuần, kết thúc "07/12/2026" → "14/12/2026", lý do "Chấn thương nhẹ", người thực hiện "Coach Duobexiuuu"

    Scenario: Tiếp tục ghi một dòng lịch sử
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When coach tiếp tục phase "Phase 2" và xác nhận lịch
      Then lịch sử phase "Phase 2" có thêm đúng một dòng "Tạm dừng → Đang chạy", dừng 5 ngày, kết thúc mới "12/12/2026"

    Scenario: Gia hạn không được xác nhận không ghi lịch sử
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần mà không xác nhận đề xuất lùi
      Then lịch sử phase "Phase 2" không có dòng mới

  @BR-f10-chuyen-phase-030
  Rule: Mỗi phase Đã lên lịch bị lùi theo đề xuất được coach xác nhận có một dòng lịch sử riêng gồm ngày bắt đầu cũ, ngày bắt đầu mới, người xác nhận và thời điểm

    Scenario: Mỗi phase bị lùi có một dòng lịch sử riêng
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      And học viên đó có phase "Phase 4" đã lên lịch bắt đầu "05/01/2027", 4 tuần
      When coach gia hạn phase "Phase 2" thêm "1" tuần và xác nhận đề xuất lùi
      Then lịch sử phase "Phase 3" có thêm đúng một dòng lùi ngày bắt đầu "08/12/2026" → "15/12/2026", người xác nhận "Coach Duobexiuuu"
      And lịch sử phase "Phase 4" có thêm đúng một dòng lùi ngày bắt đầu "05/01/2027" → "12/01/2027", người xác nhận "Coach Duobexiuuu"

    Scenario: Phase bị lùi khi tiếp tục có dòng lịch sử
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      When coach tiếp tục phase "Phase 2", xác nhận lịch và xác nhận đề xuất lùi
      Then lịch sử phase "Phase 3" có thêm đúng một dòng lùi ngày bắt đầu "08/12/2026" → "13/12/2026", người xác nhận "Coach Duobexiuuu"

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f10-chuyen-phase-001
  Rule: Chỉ coach phụ trách học viên thực hiện được kết thúc, gia hạn, tạm dừng, tiếp tục, xác nhận lùi phase và sửa kết luận

    Scenario: Học viên không gia hạn được phase của mình
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When học viên "Hoàng Minh Đức" gia hạn phase "Phase 2" thêm "1" tuần
      Then việc gia hạn bị từ chối vì không có quyền
      And phase "Phase 2" vẫn có 4 tuần

    Scenario: Coach khác không tạm dừng được phase của học viên
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When một coach không phụ trách học viên đó tạm dừng phase "Phase 2"
      Then phase "Phase 2" không tìm thấy với coach đó
      And phase "Phase 2" vẫn đang chạy

  @NFR-f10-chuyen-phase-002 @integration
  Rule: Mỗi thao tác là một đơn vị trọn vẹn, và hai thao tác đồng thời không tạo ra hai phase chồng ngày hay hai phase Đang chạy hoặc Tạm dừng

    Scenario: Hai lần tiếp tục đồng thời chỉ một lần thành công
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "04/12/2026"
      When hai coach cùng lúc tiếp tục phase "Phase 2" và xác nhận lịch
      Then đúng một lần tiếp tục thành công
      And phase "Phase 2" có ngày kết thúc dự kiến "12/12/2026"

    Scenario: Gia hạn đồng thời với phát hành phase chồng ngày không cùng thành công
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" ở dạng nháp bắt đầu "10/12/2026"
      When coach cùng lúc gia hạn phase "Phase 2" thêm "1" tuần và phát hành phase "Phase 3"
      Then đúng một trong hai thao tác thành công
      And phase "Phase 2" và phase "Phase 3" không chồng ngày nhau

  @NFR-f10-chuyen-phase-003
  Rule: Đề xuất lùi được tính lại khi coach xác nhận; các phase Đã lên lịch đã đổi so với đề xuất thì thao tác bị từ chối

    Scenario: Phase kế tiếp đổi ngày sau khi coach nhận đề xuất
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó có phase "Phase 3" đã lên lịch bắt đầu "08/12/2026", 4 tuần
      And coach đã nhận đề xuất lùi phase "Phase 3" sang "15/12/2026" khi gia hạn phase "Phase 2" thêm "1" tuần
      And phase "Phase 3" đã được thu hồi về nháp
      When coach xác nhận đề xuất lùi đã nhận
      Then việc gia hạn bị từ chối vì đề xuất đã cũ
      And phase "Phase 2" vẫn có ngày kết thúc dự kiến "07/12/2026"

  # ---------- F14 — chỉnh hành vi nhỏ sau chạy thử (spec: docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md) ----------

  @BR-f14-chinh-hanh-vi-nho-023
  Rule: Xem trước gia hạn và xem trước tiếp tục phase của học viên Đã kết thúc coaching bị từ chối với lý do "Học viên đã kết thúc coaching."

    @ignore @chua-lam-f14
    Scenario: Không xem trước gia hạn cho học viên đã kết thúc coaching
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó đã kết thúc coaching
      When coach xem trước gia hạn phase "Phase 2" thêm "1" tuần
      Then việc xem trước bị từ chối vì học viên đã kết thúc coaching

    @ignore @chua-lam-f14
    Scenario: Không xem trước tiếp tục cho học viên đã kết thúc coaching
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And phase "Phase 2" đã tạm dừng từ "01/12/2026"
      And học viên đó đã kết thúc coaching
      When coach xem trước tiếp tục phase "Phase 2"
      Then việc xem trước bị từ chối vì học viên đã kết thúc coaching

    @ignore @chua-lam-f14
    Scenario: Học viên tạm dừng coaching vẫn xem trước gia hạn được
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên đó đang tạm dừng coaching
      When coach xem trước gia hạn phase "Phase 2" thêm "1" tuần
      Then xem trước cho ngày kết thúc dự kiến mới "14/12/2026"
