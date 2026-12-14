@api
Feature: Việc cần xử lý của coach
  # spec: docs/agentic-workflow/specs/2026-12-07-f08-dashboard-tien-do.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn thấy ngay học viên nào đang cần tôi xử lý việc gì, tìm và lọc được khi có nhiều học viên
  Để làm đúng việc trong ngày, không bỏ sót học viên chờ phản hồi, thiếu dữ liệu hay sắp hết phase

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  # ---------- Nhóm việc ----------

  @BR-f08-dashboard-tien-do-001
  Rule: Học viên chưa kết thúc coaching thuộc nhóm "Sắp hết phase" khi phase đang chạy của họ còn từ 0 đến 7 ngày tới ngày kết thúc dự kiến

    Scenario Outline: Phase còn trong khoảng 0 đến 7 ngày thì học viên thuộc nhóm sắp hết phase
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "<bat_dau>", <so_tuan> tuần
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Sắp hết phase"

      Examples:
        | bat_dau    | so_tuan | ghi_chu                            |
        | 17/11/2026 | 4       | kết thúc 14/12, còn 7 ngày         |
        | 10/11/2026 | 4       | kết thúc 07/12, còn 0 ngày         |
        | 07/12/2026 | 1       | phase 1 tuần bắt đầu hôm nay       |

    Scenario Outline: Phase còn hơn 7 ngày hoặc đã qua ngày kết thúc thì học viên không thuộc nhóm sắp hết phase
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "<bat_dau>", <so_tuan> tuần
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Sắp hết phase"

      Examples:
        | bat_dau    | so_tuan | ghi_chu                    |
        | 18/11/2026 | 4       | kết thúc 15/12, còn 8 ngày |
        | 09/11/2026 | 4       | kết thúc 06/12, đã qua     |

    Scenario: Học viên đang tạm dừng coaching vẫn thuộc nhóm sắp hết phase
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "13/11/2026", 4 tuần
      And học viên "Hoàng Minh Đức" đang tạm dừng coaching
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Sắp hết phase"

  @BR-f08-dashboard-tien-do-002
  Rule: Học viên chưa kết thúc coaching thuộc nhóm "Phase quá hạn" khi phase đang chạy của họ đã qua ngày kết thúc dự kiến và coach chưa kết thúc phase

    Scenario: Phase đã qua ngày kết thúc dự kiến mà chưa kết thúc thì học viên thuộc nhóm phase quá hạn
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Phase quá hạn"

    Scenario: Hôm nay đúng ngày kết thúc dự kiến thì phase chưa quá hạn
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Phase quá hạn"

    Scenario: Phase đã được coach kết thúc thì không còn quá hạn
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" từ "10/11/2026", 4 tuần, đã được coach kết thúc ngày "07/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Phase quá hạn"

  @BR-f08-dashboard-tien-do-003
  Rule: Việc của một phase quá hạn nêu số ngày đã quá hạn và phase kế tiếp kèm trạng thái của phase đó, nếu có phase kế tiếp

    Scenario Outline: Việc của phase quá hạn nêu số ngày quá hạn và phase kế tiếp
      Given hôm nay là "<hom_nay>" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And <phase_sau>
      When coach xem việc cần xử lý
      Then việc của học viên "Hoàng Minh Đức" có "<viec>"

      Examples:
        | hom_nay    | phase_sau                                                          | viec                             |
        | 09/12/2026 | học viên đó có phase "Phase 3" đã lên lịch từ "15/12/2026"         | Quá 2 ngày, phase 3 đã lên lịch  |
        | 08/12/2026 | học viên đó có phase "Phase 3" nháp từ "15/12/2026"                | Quá 1 ngày, phase 3 đang nháp    |
        | 08/12/2026 | học viên đó không có phase nào sau "Phase 2"                       | Quá 1 ngày                       |

    Scenario: Có nhiều phase sau thì việc chỉ nêu phase bắt đầu sớm nhất
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên "Hoàng Minh Đức" có phase "Phase 3" đã lên lịch từ "15/12/2026" và phase "Phase 4" nháp từ "12/01/2027"
      When coach xem việc cần xử lý
      Then việc của học viên "Hoàng Minh Đức" có "Quá 2 ngày, phase 3 đã lên lịch"

  @BR-f08-dashboard-tien-do-004
  Rule: Học viên chưa kết thúc coaching, có phase đang chạy, thuộc nhóm "Chưa có phase sau" khi không có phase kế tiếp

    Scenario: Phase đang chạy không có phase nào sau thì học viên thuộc nhóm chưa có phase sau
      Given hôm nay là "23/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And không có phase nào sau "Phase 2"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Chưa có phase sau" với việc "Chưa có phase kế tiếp"

    Scenario: Phase đang chạy đã quá hạn và không có phase nào sau
      Given hôm nay là "09/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And không có phase nào sau "Phase 2"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Chưa có phase sau" với việc "Chưa có phase kế tiếp"

    Scenario Outline: Có phase kế tiếp nháp hoặc đã lên lịch thì học viên không thuộc nhóm chưa có phase sau
      Given hôm nay là "23/11/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      And học viên "Hoàng Minh Đức" có phase "Phase 3" <trang_thai> từ "08/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Chưa có phase sau"

      Examples:
        | trang_thai                          |
        | nháp                                |
        | đã lên lịch                         |
        | nháp sau khi bị thu hồi lịch        |

  @BR-f08-dashboard-tien-do-005
  Rule: Học viên chưa kết thúc coaching, không có phase nào đang chạy, Nháp hoặc Đã lên lịch, thuộc nhóm "Chưa có phase sau"

    Scenario: Học viên vừa kích hoạt chưa có phase nào
      Given học viên "Nguyễn Thu Trang" đang coaching và chưa có phase nào
      When coach xem việc cần xử lý
      Then học viên "Nguyễn Thu Trang" thuộc nhóm "Chưa có phase sau" với việc "Chưa có phase nào"

    Scenario: Mọi phase của học viên đã kết thúc
      Given học viên "Nguyễn Thu Trang" đang coaching và mọi phase của học viên đó đã kết thúc
      When coach xem việc cần xử lý
      Then học viên "Nguyễn Thu Trang" thuộc nhóm "Chưa có phase sau" với việc "Chưa có phase kế tiếp"

    Scenario Outline: Học viên chỉ có phase chưa chạy thì không thuộc nhóm chưa có phase sau
      Given học viên "Nguyễn Thu Trang" đang coaching và chỉ có một phase <trang_thai>
      When coach xem việc cần xử lý
      Then học viên "Nguyễn Thu Trang" không thuộc nhóm "Chưa có phase sau"

      Examples:
        | trang_thai   |
        | nháp         |
        | đã lên lịch  |

  @BR-f08-dashboard-tien-do-006
  Rule: Học viên Đang coaching có phase đang chạy thuộc nhóm "Thiếu log, check-in" khi hôm qua hoặc hôm kia, trong phase, không có check-in nào trong khi phase theo dõi ít nhất một chỉ số check-in hằng ngày

    Scenario: Không check-in hai ngày qua, kể cả ngày nghỉ tập
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Trần Mai Anh" có phase đang chạy từ "23/11/2026", 4 tuần, theo dõi cân nặng hằng ngày
      And Chủ nhật "06/12/2026" là ngày nghỉ tập của phase đó
      And học viên "Trần Mai Anh" không có check-in ngày "05/12/2026" và "06/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Trần Mai Anh" thuộc nhóm "Thiếu log, check-in" với việc "Thiếu check-in 2 ngày"

    Scenario: Phase bắt đầu hôm qua thì chỉ xét hôm qua
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Trần Mai Anh" có phase đang chạy từ "06/12/2026", 4 tuần, theo dõi cân nặng hằng ngày
      And học viên "Trần Mai Anh" không có check-in ngày "06/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Trần Mai Anh" thuộc nhóm "Thiếu log, check-in" với việc "Thiếu check-in 1 ngày"

    Scenario: Hôm nay chưa check-in không bị tính thiếu
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Trần Mai Anh" có phase đang chạy từ "23/11/2026", 4 tuần, theo dõi cân nặng hằng ngày, không có buổi tập dự kiến trong hai ngày qua
      And học viên "Trần Mai Anh" đã check-in ngày "05/12/2026" và "06/12/2026", chưa check-in hôm nay
      When coach xem việc cần xử lý
      Then học viên "Trần Mai Anh" không thuộc nhóm "Thiếu log, check-in"

    Scenario: Check-in chỉ có cân nặng vẫn là đã check-in
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Trần Mai Anh" có phase đang chạy từ "23/11/2026", 4 tuần, theo dõi cân nặng, bước và ngủ hằng ngày, không có buổi tập dự kiến trong hai ngày qua
      And check-in ngày "05/12/2026" và "06/12/2026" của học viên "Trần Mai Anh" chỉ có cân nặng
      When coach xem việc cần xử lý
      Then học viên "Trần Mai Anh" không thuộc nhóm "Thiếu log, check-in"

    Scenario Outline: Không xét thiếu check-in
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And <tinh_huong>
      And học viên "Trần Mai Anh" không có check-in ngày "05/12/2026" và "06/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Trần Mai Anh" không thuộc nhóm "Thiếu log, check-in"

      Examples:
        | tinh_huong                                                                                              |
        | học viên "Trần Mai Anh" có phase đang chạy từ "07/12/2026", theo dõi cân nặng hằng ngày                  |
        | học viên "Trần Mai Anh" có phase đang chạy từ "23/11/2026", chỉ theo dõi vòng eo, không có buổi tập dự kiến trong hai ngày qua |
        | học viên "Trần Mai Anh" đang tạm dừng coaching, có phase đang chạy từ "23/11/2026", theo dõi cân nặng hằng ngày |

  @BR-f08-dashboard-tien-do-007
  Rule: Học viên Đang coaching có phase đang chạy thuộc nhóm "Thiếu log, check-in" khi có buổi dự kiến vào hôm qua hoặc hôm kia, trong phase, mà chưa có nhật ký nào; buổi đã dời được xét theo ngày mới

    Scenario: Buổi dự kiến hôm qua chưa có nhật ký
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Vũ Minh Tâm" đã check-in đủ hai ngày qua
      And học viên "Vũ Minh Tâm" có buổi "Pull" dự kiến Chủ nhật "06/12/2026" chưa có nhật ký
      When coach xem việc cần xử lý
      Then học viên "Vũ Minh Tâm" thuộc nhóm "Thiếu log, check-in" với việc "Thiếu nhật ký 1 buổi"

    Scenario Outline: Buổi đã có nhật ký hoặc chưa tới lúc xét thì không thiếu nhật ký
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Vũ Minh Tâm" đã check-in đủ hai ngày qua
      And học viên "Vũ Minh Tâm" có <buoi>
      When coach xem việc cần xử lý
      Then học viên "Vũ Minh Tâm" không thuộc nhóm "Thiếu log, check-in"

      Examples:
        | buoi                                                      |
        | buổi dự kiến thứ Bảy 05/12 có nhật ký Lưu dở              |
        | buổi dự kiến Chủ nhật 06/12 có nhật ký Bỏ buổi            |
        | buổi dự kiến thứ Bảy 05/12 đã dời sang hôm nay            |
        | buổi dự kiến hôm nay chưa có nhật ký                      |

  @BR-f08-dashboard-tien-do-008
  Rule: Học viên chưa kết thúc coaching thuộc nhóm "Review chờ xem" khi có ít nhất một review tuần ở trạng thái Đã nộp; mỗi học viên được tính một lần, việc nêu số review và các tuần

    Scenario Outline: Review đã nộp mà coach chưa mở thì học viên thuộc nhóm review chờ xem
      Given học viên "Lê Quốc Bảo" có review tuần 2 <review>
      When coach xem việc cần xử lý
      Then học viên "Lê Quốc Bảo" thuộc nhóm "Review chờ xem" với việc "Review tuần 2 chờ xem"

      Examples:
        | review                                         |
        | đã nộp                                         |
        | đã nộp trễ hạn                                 |
        | nộp lại sau khi coach yêu cầu bổ sung          |

    Scenario: Hai review cùng chờ xem được tính là một học viên
      Given học viên "Lê Quốc Bảo" có review tuần 2 và tuần 3 đã nộp
      When coach xem việc cần xử lý
      Then nhóm "Review chờ xem" có 1 học viên
      And việc của học viên "Lê Quốc Bảo" có "2 review chờ xem (tuần 2, 3)"

    Scenario Outline: Review coach đã mở hoặc đã xử lý thì không còn chờ xem
      Given học viên "Lê Quốc Bảo" chỉ có review tuần 2 ở trạng thái "<trang_thai>"
      When coach xem việc cần xử lý
      Then học viên "Lê Quốc Bảo" không thuộc nhóm "Review chờ xem"

      Examples:
        | trang_thai    |
        | Đã xem        |
        | Đã phản hồi   |
        | Cần bổ sung   |

  @BR-f08-dashboard-tien-do-009
  Rule: Học viên chưa kết thúc coaching, có tài khoản chưa kích hoạt, thuộc nhóm "Chờ kích hoạt"

    Scenario: Tài khoản chưa kích hoạt
      Given học viên "Phạm Gia Huy" có tài khoản chờ kích hoạt
      When coach xem việc cần xử lý
      Then học viên "Phạm Gia Huy" thuộc nhóm "Chờ kích hoạt" với việc "Chưa kích hoạt tài khoản"

    Scenario: Tài khoản đã kích hoạt
      Given học viên "Phạm Gia Huy" có tài khoản đã kích hoạt
      When coach xem việc cần xử lý
      Then học viên "Phạm Gia Huy" không thuộc nhóm "Chờ kích hoạt"

  @BR-f08-dashboard-tien-do-010
  Rule: Việc cần xử lý của một học viên liệt kê mọi việc theo thứ tự: review chờ xem, phase quá hạn, thiếu log/check-in, sắp hết phase, chưa có phase sau, chờ kích hoạt; học viên không có việc nào có việc "Không có việc"

    Scenario: Nhiều việc được liệt kê theo thứ tự ưu tiên
      Given học viên "Nguyễn Thu Trang" có review tuần 3 đã nộp, thiếu check-in 1 ngày, phase đang chạy còn 4 ngày và chưa có phase kế tiếp
      When coach xem việc cần xử lý
      Then việc của học viên "Nguyễn Thu Trang" lần lượt là "Review tuần 3 chờ xem", "Thiếu check-in 1 ngày", "Sắp hết phase", "Chưa có phase kế tiếp"

    Scenario: Học viên không thuộc nhóm nào
      Given học viên "Hoàng Yến Nhi" đang coaching, đủ check-in và nhật ký, phase đang chạy còn 20 ngày và đã có phase kế tiếp
      When coach xem việc cần xử lý
      Then việc của học viên "Hoàng Yến Nhi" là "Không có việc"

    Scenario Outline: Học viên đã kết thúc coaching không có việc nào
      Given học viên "Ngô Đức Thịnh" đã kết thúc coaching và <tinh_trang>
      When coach xem việc cần xử lý của các học viên đã kết thúc
      Then việc của học viên "Ngô Đức Thịnh" là "Không có việc"
      And học viên "Ngô Đức Thịnh" không thuộc nhóm việc nào

      Examples:
        | tinh_trang                                                  |
        | phase đang chạy còn 3 ngày, đã có phase kế tiếp             |
        | phase đang chạy đã quá hạn, không có phase kế tiếp          |
        | mọi phase đã kết thúc                                       |

  # ---------- Tìm và lọc ----------

  @BR-f08-dashboard-tien-do-011
  Rule: Tìm học viên khớp theo tên hoặc email, không phân biệt chữ hoa/thường và dấu tiếng Việt

    Scenario Outline: Tìm không phân biệt hoa thường và dấu
      Given có học viên "Hoàng Minh Đức" email "hmd@gmail.com" và học viên "Nguyễn Thu Trang" email "trang.nt@gmail.com"
      When coach tìm học viên với "<tu_khoa>"
      Then kết quả chỉ có học viên "<hoc_vien>"

      Examples:
        | tu_khoa  | hoc_vien          |
        | duc      | Hoàng Minh Đức    |
        | TRANG.NT | Nguyễn Thu Trang  |

  @BR-f08-dashboard-tien-do-012
  Rule: Lọc theo trạng thái học viên gồm Tất cả, Đang coaching, Chờ kích hoạt, Tạm dừng, Đã kết thúc; "Tất cả" không gồm học viên Đã kết thúc

    Scenario: Mặc định không gồm học viên đã kết thúc
      Given có học viên đang coaching "Hoàng Minh Đức", chờ kích hoạt "Phạm Gia Huy", tạm dừng "Ngô Đức Thịnh" và đã kết thúc "Bùi Ngọc Hân"
      When coach xem việc cần xử lý với trạng thái "Tất cả"
      Then danh sách có "Hoàng Minh Đức", "Phạm Gia Huy", "Ngô Đức Thịnh"
      And danh sách không có "Bùi Ngọc Hân"

    Scenario: Lọc học viên đã kết thúc
      Given có học viên đang coaching "Hoàng Minh Đức" và đã kết thúc "Bùi Ngọc Hân"
      When coach xem việc cần xử lý với trạng thái "Đã kết thúc"
      Then danh sách chỉ có "Bùi Ngọc Hân"

  @BR-f08-dashboard-tien-do-013
  Rule: Lọc theo phase khớp theo phase hiện tại của học viên: phase đang chạy, nếu không có thì phase Nháp hoặc Đã lên lịch có ngày bắt đầu sớm nhất

    Scenario: Học viên có phase đang chạy và phase nháp khớp bộ lọc đang chạy
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy và phase "Phase 3" nháp
      When coach xem việc cần xử lý với phase "Đang chạy"
      Then danh sách có "Hoàng Minh Đức"

    Scenario: Học viên có phase đang chạy không khớp bộ lọc nháp
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy và phase "Phase 3" nháp
      When coach xem việc cần xử lý với phase "Nháp"
      Then danh sách không có "Hoàng Minh Đức"

    Scenario: Học viên chỉ có phase đã lên lịch khớp bộ lọc đã lên lịch
      Given học viên "Phạm Gia Huy" chỉ có phase "Phase 1" đã lên lịch
      When coach xem việc cần xử lý với phase "Đã lên lịch"
      Then danh sách có "Phạm Gia Huy"

  @BR-f08-dashboard-tien-do-014
  Rule: Số đếm của mỗi nhóm việc chỉ tính các học viên khớp tìm kiếm và bộ lọc đang áp dụng

    Scenario: Số đếm theo từ khoá tìm
      Given có 3 học viên có review chờ xem, trong đó chỉ "Nguyễn Thu Trang" khớp từ khoá "trang"
      When coach tìm học viên với "trang"
      Then nhóm "Review chờ xem" có 1 học viên

    Scenario: Bộ lọc trạng thái kết hợp với nhóm việc
      Given học viên tạm dừng "Ngô Đức Thịnh" và học viên đang coaching "Hoàng Minh Đức" cùng có phase còn 3 ngày
      When coach xem nhóm "Sắp hết phase" với trạng thái "Tạm dừng"
      Then danh sách chỉ có "Ngô Đức Thịnh"
      And nhóm "Sắp hết phase" có 1 học viên

  @BR-f08-dashboard-tien-do-015
  Rule: Một học viên thuộc nhiều nhóm việc được đếm ở mỗi nhóm đó và đếm một lần trong "Tất cả"

    Scenario: Học viên thuộc hai nhóm
      Given học viên "Nguyễn Thu Trang" là học viên duy nhất, phase đang chạy còn 4 ngày và chưa có phase kế tiếp
      When coach xem việc cần xử lý
      Then nhóm "Sắp hết phase" có 1 học viên
      And nhóm "Chưa có phase sau" có 1 học viên
      And "Tất cả" có 1 học viên

  # ---------- Thông tin từng học viên ----------

  @BR-f08-dashboard-tien-do-016
  Rule: Hoạt động gần nhất của học viên là hành động mới nhất do chính học viên làm, tính theo thời điểm thao tác; học viên chưa kích hoạt tài khoản lấy lần gửi thông tin đăng nhập gần nhất

    Scenario: Hành động mới nhất của học viên
      Given học viên "Hoàng Minh Đức" check-in lúc "23/11/2026 07:10" và nộp review tuần 2 lúc "23/11/2026 07:30"
      When coach xem việc cần xử lý
      Then hoạt động gần nhất của học viên "Hoàng Minh Đức" là "Nộp review tuần 2" lúc "23/11/2026 07:30"

    Scenario: Sửa check-in ngày cũ là hoạt động mới
      Given học viên "Hoàng Minh Đức" nộp review tuần 2 lúc "23/11/2026 07:30"
      And học viên "Hoàng Minh Đức" sửa check-in ngày "20/11/2026" lúc "23/11/2026 09:00"
      When coach xem việc cần xử lý
      Then hoạt động gần nhất của học viên "Hoàng Minh Đức" là "Check-in" lúc "23/11/2026 09:00"

    Scenario: Học viên chưa kích hoạt lấy lần gửi thông tin đăng nhập
      Given học viên "Phạm Gia Huy" chưa kích hoạt tài khoản, được gửi thông tin đăng nhập lần gần nhất lúc "20/11/2026 10:00"
      When coach xem việc cần xử lý
      Then hoạt động gần nhất của học viên "Phạm Gia Huy" là "Gửi thông tin đăng nhập" lúc "20/11/2026 10:00"

    Scenario: Hành động của coach không phải hoạt động của học viên
      Given học viên "Hoàng Minh Đức" nộp review tuần 2 lúc "23/11/2026 07:30"
      And coach phản hồi review tuần 2 đó lúc "23/11/2026 08:00"
      When coach xem việc cần xử lý
      Then hoạt động gần nhất của học viên "Hoàng Minh Đức" là "Nộp review tuần 2" lúc "23/11/2026 07:30"

  @BR-f08-dashboard-tien-do-017
  Rule: Phase và tuần của học viên nêu phase hiện tại cùng vị trí trong phase; học viên Tạm dừng nêu ngày bắt đầu tạm dừng thay cho vị trí trong phase

    Scenario Outline: Vị trí của học viên trong phase hiện tại
      Given hôm nay là "23/11/2026" theo giờ Việt Nam
      And <tinh_trang>
      When coach xem việc cần xử lý
      Then phase và tuần của học viên "Hoàng Minh Đức" là "<mo_ta>"

      Examples:
        | tinh_trang                                                                          | mo_ta                      |
        | học viên đó có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần                     | Tuần 2/4, 17–23/11         |
        | học viên đó có phase "Phase 1" đang chạy từ "02/11/2026", 4 tuần                     | Tuần 4/4, kết thúc 29/11   |
        | học viên đó có phase "Phase 1" đã lên lịch từ "01/12/2026"                           | Bắt đầu 01/12              |
        | học viên đó có phase "Phase 2" đang chạy từ "19/10/2026", 4 tuần                     | Quá hạn 8 ngày             |
        | học viên đó có phase "Phase 2" đang chạy và tạm dừng coaching từ "15/11/2026"        | Tạm dừng từ 15/11          |
        | học viên đó không có phase nào                                                       | Chưa có phase              |

  # ---------- Phase tạm dừng và gia hạn (F10) ----------
  # spec: docs/agentic-workflow/specs/2026-12-13-f10-chuyen-phase.md

  @BR-f10-chuyen-phase-031
  Rule: Phase Tạm dừng không được xếp vào nhóm việc "Sắp hết phase" hay "Phase quá hạn"

    Scenario: Phase đang tạm dừng không thuộc nhóm sắp hết phase
      Given hôm nay là "04/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "10/11/2026", 4 tuần
      And phase đó đã tạm dừng từ "01/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Sắp hết phase"

    Scenario: Phase tạm dừng qua ngày kết thúc dự kiến gốc không thuộc nhóm phase quá hạn
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "10/11/2026", 4 tuần
      And phase đó đã tạm dừng từ "01/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" không thuộc nhóm "Phase quá hạn"

    Scenario: Phase đã tiếp tục và còn 5 ngày thuộc nhóm sắp hết phase
      Given hôm nay là "07/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "10/11/2026", 4 tuần
      And phase đó đã từng tạm dừng 5 ngày, ngày kết thúc dự kiến "12/12/2026"
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Sắp hết phase"

  @BR-f10-chuyen-phase-032
  Rule: Số ngày còn lại và số ngày quá hạn của phase tính theo ngày kết thúc dự kiến sau mọi lần gia hạn và tạm dừng

    Scenario: Phase đã gia hạn tính ngày còn lại theo ngày kết thúc mới
      Given hôm nay là "08/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "10/11/2026", 4 tuần
      And phase đó đã được gia hạn 1 tuần, ngày kết thúc dự kiến "14/12/2026"
      When coach xem việc cần xử lý
      Then việc sắp hết phase của học viên "Hoàng Minh Đức" nêu còn "6" ngày

    Scenario: Phase đã tạm dừng chưa bị coi là quá hạn trước ngày kết thúc đã lùi
      Given hôm nay là "10/12/2026" theo giờ Việt Nam
      And học viên "Hoàng Minh Đức" có phase đang chạy từ "10/11/2026", 4 tuần
      And phase đó đã từng tạm dừng 5 ngày, ngày kết thúc dự kiến "12/12/2026"
      When coach xem việc cần xử lý
      Then việc sắp hết phase của học viên "Hoàng Minh Đức" nêu còn "2" ngày
      And học viên "Hoàng Minh Đức" không thuộc nhóm "Phase quá hạn"

  # ---------- Yêu cầu phi chức năng ----------

  @NFR-f08-dashboard-tien-do-001 @manual
  Rule: Việc cần xử lý cùng số đếm các nhóm tải xong dưới 1 giây với 1000 học viên

    Scenario: Dashboard với 1000 học viên
      Given coach có 1000 học viên với phase, check-in, nhật ký và review đủ các trạng thái
      When coach xem việc cần xử lý
      Then danh sách và số đếm các nhóm có trong dưới 1 giây

  @NFR-f08-dashboard-tien-do-002
  Rule: Chỉ coach xem được việc cần xử lý và tiến độ, và mỗi coach chỉ thấy học viên của mình
    # "Mỗi coach chỉ thấy học viên của mình": MVP chỉ có một coach — kiểm bằng integration test (dữ liệu nhiều coach chỉ dựng được bằng seed).

    Scenario Outline: Học viên không xem được dữ liệu của khu vực coach
      Given học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy
      When học viên đó đăng nhập web học viên và yêu cầu xem <du_lieu>
      Then hệ thống từ chối vì học viên không có quyền

      Examples:
        | du_lieu                                     |
        | việc cần xử lý của coach                    |
        | tiến độ phase "Phase 2" trong khu vực coach |

  @NFR-f08-dashboard-tien-do-003
  Rule: Mọi phép tính ngày, tuần, hôm nay, hôm qua theo giờ Việt Nam

    Scenario: Qua nửa đêm giờ Việt Nam thì phase đã quá hạn
      Given bây giờ là "08/12/2026 00:30" giờ Việt Nam (vẫn là ngày "07/12/2026" theo UTC)
      And học viên "Hoàng Minh Đức" có phase "Phase 2" đang chạy từ "10/11/2026", 4 tuần
      When coach xem việc cần xử lý
      Then học viên "Hoàng Minh Đức" thuộc nhóm "Phase quá hạn"
      And học viên "Hoàng Minh Đức" không thuộc nhóm "Sắp hết phase"

  # ---------- F14 — chỉnh hành vi nhỏ sau chạy thử (spec: docs/agentic-workflow/specs/2026-12-15-f14-chinh-hanh-vi-nho.md) ----------

  @BR-f14-chinh-hanh-vi-nho-013
  Rule: Khi việc cần xử lý đang được tải, coach được báo đang tải, không được báo là không có việc hay không có học viên

    @ignore @chua-lam-f14
    @manual
    Scenario: Mạng chậm thì coach thấy đang tải
      Given mạng của coach chậm
      When coach xem việc cần xử lý
      Then trong lúc chờ coach thấy "Đang tải việc cần xử lý…" và không thấy câu nhóm rỗng

  @BR-f14-chinh-hanh-vi-nho-014
  Rule: Tìm kiếm hoặc lọc theo trạng thái, theo phase không ra học viên nào thì coach được báo "Không tìm thấy học viên phù hợp.", khác câu của nhóm việc rỗng

    @ignore @chua-lam-f14
    @web
    Scenario: Tìm không ra học viên nào
      Given coach có ít nhất một học viên
      When coach tìm học viên "zzz"
      Then coach thấy "Không tìm thấy học viên phù hợp."

    @ignore @chua-lam-f14
    @web
    Scenario: Nhóm việc rỗng dùng câu của nhóm
      Given coach có học viên nhưng không review nào chờ xem
      When coach xem nhóm việc "Review chờ xem"
      Then coach thấy "Không còn việc trong nhóm này. Chọn nhóm khác để xem tiếp."

  @BR-f14-chinh-hanh-vi-nho-015
  Rule: Ở mọi trang của khu vực coach, coach thấy các nhóm việc kèm số đếm mà không cần mở dashboard trước; số đếm khi chưa mở dashboard là số không tìm kiếm, không lọc

    @ignore @chua-lam-f14
    @web
    Scenario: Mở thẳng hồ sơ học viên vẫn thấy số việc theo nhóm
      Given học viên "Hoàng Minh Đức" có một review tuần chờ xem
      When coach mở thẳng hồ sơ của học viên "Hoàng Minh Đức"
      Then coach thấy nhóm việc "Review chờ xem" kèm số đếm không nhỏ hơn 1

  @BR-f14-chinh-hanh-vi-nho-016
  Rule: Tên học viên trong danh sách việc cần xử lý dẫn tới hồ sơ của học viên đó

    @ignore @chua-lam-f14
    @web
    Scenario: Từ tên học viên tới hồ sơ
      Given coach có học viên "Hoàng Minh Đức"
      When coach chọn tên "Hoàng Minh Đức" trong việc cần xử lý
      Then coach đang xem hồ sơ của học viên "Hoàng Minh Đức"
