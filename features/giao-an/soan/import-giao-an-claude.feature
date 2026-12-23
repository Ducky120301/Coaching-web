@api
Feature: Import giáo án từ file Claude thành phase nháp cho học viên
  # spec: docs/agentic-workflow/specs/2026-12-23-f15-import-giao-an-claude.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn nạp file giáo án Claude đã soạn sẵn vào hồ sơ một học viên, với bài tập và thực phẩm lấy từ thư viện của tôi
  Để onboard học viên đang có mà không phải soạn tay lại từng phase, và không giá trị nào trong giáo án bị đổi mà tôi không biết

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập
    And học viên "Phạm Hoàng Quân" đang coaching

  # ---------- Nhận file ----------

  @BR-f15-import-giao-an-claude-001
  Rule: File import chỉ được nhận khi là trang HTML giáo án Claude có khối dữ liệu giáo án đọc được với ít nhất một phase; file khác bị từ chối toàn bộ

    @ignore @chua-lam-f15
    Scenario: File giáo án Claude hợp lệ được nhận để xem trước
      Given coach có file giáo án Claude với hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then bản xem trước có hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"

    @ignore @chua-lam-f15
    Scenario Outline: File không phải giáo án Claude bị từ chối toàn bộ
      Given coach có <loai_file>
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then file bị từ chối với lý do "Không phải file giáo án Claude"
      And học viên không có thêm phase nào

      Examples:
        | loai_file                                          |
        | một file bảng tính Excel                           |
        | một trang HTML không có dữ liệu giáo án            |
        | một trang giáo án Claude có dữ liệu giáo án bị hỏng |
        | một trang giáo án Claude không có phase nào         |

  @BR-f15-import-giao-an-claude-002
  Rule: File import lớn hơn 5 MB bị từ chối toàn bộ

    @ignore @chua-lam-f15
    Scenario: File 6 MB bị từ chối
      Given coach có file giáo án Claude dung lượng 6 MB
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then file bị từ chối vì vượt 5 MB

  @BR-f15-import-giao-an-claude-003
  Rule: Mỗi phase trong file phải có tên, số tuần, số buổi mỗi tuần, lịch tuần 7 ngày và danh sách buổi, và lịch tuần chỉ trỏ tới buổi có trong phase đó; file sai bị từ chối toàn bộ

    @ignore @chua-lam-f15
    Scenario: Phase thiếu lịch tuần làm cả file bị từ chối
      Given coach có file giáo án Claude với hai phase, phase thứ hai không có lịch tuần
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then file bị từ chối toàn bộ
      And lý do nêu phase thứ hai thiếu lịch tuần

    @ignore @chua-lam-f15
    Scenario: Lịch tuần trỏ tới buổi không có trong phase làm cả file bị từ chối
      Given coach có file giáo án Claude có phase "Phase 2: Accumulation 2" với lịch thứ Năm trỏ tới một buổi không có trong phase
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then file bị từ chối toàn bộ
      And lý do nêu lịch tuần của "Phase 2: Accumulation 2" trỏ tới buổi không tồn tại

  @BR-f15-import-giao-an-claude-004
  Rule: Phần dữ liệu không thuộc phase trong file (thuật ngữ, gói, cấp độ, tổng quan, thông tin coach, tổng macro dự kiến, tên học viên) không được nhập và không làm file bị từ chối

    @ignore @chua-lam-f15
    Scenario: Thuật ngữ và gói tập trong file không cản import
      Given coach có file giáo án Claude hợp lệ một phase kèm danh sách thuật ngữ và gói tập
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then học viên có thêm một phase nháp

    @ignore @chua-lam-f15
    Scenario: Tên học viên trong file không quyết định phase thuộc về ai
      Given coach có file giáo án Claude hợp lệ ghi tên học viên "Hoang Minh Duc"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then các phase mới thuộc học viên "Phạm Hoàng Quân"

  # ---------- Học viên, phase và ngày ----------

  @BR-f15-import-giao-an-claude-005
  Rule: Import chỉ tạo được phase cho học viên đang coaching hoặc tạm dừng coaching của chính coach

    @ignore @chua-lam-f15
    Scenario: Học viên đang coaching được import
      Given coach có file giáo án Claude hợp lệ một phase
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then học viên "Phạm Hoàng Quân" có thêm một phase nháp

    @ignore @chua-lam-f15
    Scenario: Học viên tạm dừng coaching được import
      Given học viên "Vũ Thảo Phương" đang tạm dừng coaching
      And coach có file giáo án Claude hợp lệ một phase
      When coach import file đó cho học viên "Vũ Thảo Phương"
      Then học viên "Vũ Thảo Phương" có thêm một phase nháp

    @ignore @chua-lam-f15
    Scenario: Học viên đã kết thúc coaching không được import
      Given học viên "Đỗ Gia Huy" đã kết thúc coaching
      And coach có file giáo án Claude hợp lệ một phase
      When coach import file đó cho học viên "Đỗ Gia Huy"
      Then import bị từ chối vì học viên đã kết thúc coaching
      And học viên "Đỗ Gia Huy" không có thêm phase nào

  @BR-f15-import-giao-an-claude-006
  Rule: Mỗi lần import coach chọn ít nhất một phase trong file; mặc định mọi phase của file đều được chọn

    @web
    @ignore @chua-lam-f15
    Scenario: Mọi phase của file được chọn sẵn
      Given coach có file giáo án Claude với hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then cả hai phase đều đang được chọn để import

    @ignore @chua-lam-f15
    Scenario: Chỉ phase được chọn được tạo
      Given coach có file giáo án Claude với hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"
      When coach import file đó cho học viên "Phạm Hoàng Quân" chỉ với phase "Phase 3: Intensification 1"
      Then học viên có thêm đúng một phase nháp "Phase 3: Intensification 1"

    @ignore @chua-lam-f15
    Scenario: Không chọn phase nào thì không tạo được
      Given coach có file giáo án Claude với hai phase
      When coach import file đó cho học viên "Phạm Hoàng Quân" mà không chọn phase nào
      Then import bị từ chối vì chưa chọn phase nào
      And học viên không có thêm phase nào

  @BR-f15-import-giao-an-claude-007
  Rule: Mỗi phase được chọn thành một phase Nháp mới của học viên; import không phát hành phase và không sửa hay ghi đè phase đã có

    @ignore @chua-lam-f15
    Scenario: Hai phase được chọn thành hai phase nháp
      Given coach có file giáo án Claude với hai phase "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"
      When coach import cả hai phase cho học viên "Phạm Hoàng Quân"
      Then học viên có thêm hai phase ở trạng thái Nháp "Phase 2: Accumulation 2" và "Phase 3: Intensification 1"
      And không phase nào của học viên được phát hành

    @ignore @chua-lam-f15
    Scenario: Import lại cùng file thêm phase nháp mới, phase cũ giữ nguyên
      Given học viên "Phạm Hoàng Quân" đã có hai phase nháp import từ một file giáo án Claude
      When coach import lại file đó cho học viên "Phạm Hoàng Quân"
      Then học viên có bốn phase nháp
      And hai phase nháp cũ không đổi

    @ignore @chua-lam-f15
    Scenario: Phase nháp import được trùng ngày với phase đang chạy
      Given học viên "Phạm Hoàng Quân" có phase đang chạy từ 30/11/2026 đến 27/12/2026
      And coach có file giáo án Claude hợp lệ một phase 4 tuần
      When coach import phase đó cho học viên "Phạm Hoàng Quân" bắt đầu 14/12/2026
      Then học viên có thêm một phase nháp bắt đầu 14/12/2026

  @BR-f15-import-giao-an-claude-008
  Rule: Phase đầu tiên được chọn bắt đầu vào ngày coach chọn; ngày gợi ý là ngày bắt đầu ghi trong file

    @web
    @ignore @chua-lam-f15
    Scenario: Ngày bắt đầu trong file được gợi ý
      Given coach có file giáo án Claude ghi ngày bắt đầu 10/11/2026
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then ngày bắt đầu được gợi ý là 10/11/2026

    @ignore @chua-lam-f15
    Scenario: Phase đầu bắt đầu vào ngày coach chọn
      Given coach có file giáo án Claude ghi ngày bắt đầu 10/11/2026
      When coach import file đó cho học viên "Phạm Hoàng Quân" với ngày bắt đầu 04/01/2027
      Then phase đầu tiên bắt đầu 04/01/2027

    @ignore @chua-lam-f15
    Scenario: Thiếu ngày bắt đầu thì không tạo được
      Given coach có file giáo án Claude hợp lệ
      When coach import file đó cho học viên "Phạm Hoàng Quân" mà không có ngày bắt đầu
      Then import bị từ chối vì thiếu ngày bắt đầu

  @BR-f15-import-giao-an-claude-009
  Rule: Mỗi phase được chọn sau phase đầu bắt đầu ngay ngày sau ngày kết thúc của phase được chọn liền trước nó

    @ignore @chua-lam-f15
    Scenario: Phase sau nối tiếp phase trước
      Given coach có file giáo án Claude với "Phase 2: Accumulation 2" 4 tuần và "Phase 3: Intensification 1" 4 tuần
      When coach import cả hai phase cho học viên "Phạm Hoàng Quân" với ngày bắt đầu 10/11/2026
      Then "Phase 2: Accumulation 2" chạy từ 10/11/2026 đến 07/12/2026
      And "Phase 3: Intensification 1" bắt đầu 08/12/2026

  @BR-f15-import-giao-an-claude-010
  Rule: Tên phase, số tuần, số buổi mỗi tuần, mục tiêu và ghi chú lịch tuần của phase import lấy theo file

    @ignore @chua-lam-f15
    Scenario: Thông tin phase lấy theo file
      Given coach có file giáo án Claude có phase "Phase 2: Accumulation 2" 4 tuần, 5 buổi mỗi tuần, mục tiêu "Recomposition" và ghi chú lịch "Tập 5 buổi/tuần, nghỉ 2 ngày."
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp "Phase 2: Accumulation 2" có 4 tuần, 5 buổi mỗi tuần, mục tiêu "Recomposition" và ghi chú lịch "Tập 5 buổi/tuần, nghỉ 2 ngày."

  @BR-f15-import-giao-an-claude-011
  Rule: Buổi được xếp vào thứ theo lịch tuần của file; buổi không có trong lịch tuần vẫn được nhập nhưng chưa xếp thứ

    @ignore @chua-lam-f15
    Scenario: Buổi xếp đúng thứ theo lịch tuần
      Given coach có file giáo án Claude có phase với lịch thứ Hai "Pull", thứ Ba "Push", thứ Tư "Posterior", thứ Sáu "Pull 2", thứ Bảy "Push 2", thứ Năm và Chủ nhật nghỉ
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp có buổi "Pull" thứ Hai, "Push" thứ Ba, "Posterior" thứ Tư, "Pull 2" thứ Sáu, "Push 2" thứ Bảy

    @ignore @chua-lam-f15
    Scenario: Buổi không có trong lịch tuần được nhập nhưng chưa xếp thứ
      Given coach có file giáo án Claude có phase với buổi "Arms" không xuất hiện trong lịch tuần
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp có buổi "Arms" chưa xếp thứ

  # ---------- Bài tập và thực phẩm từ thư viện ----------

  @BR-f15-import-giao-an-claude-012
  Rule: Bài tập trong file khớp với một bài đang hiện trong thư viện của coach khi trùng tên (sau khi bỏ tiền tố thứ tự, không phân biệt hoa thường và dấu) và trùng dụng cụ; thứ tự bài trong buổi theo file

    @ignore @chua-lam-f15
    Scenario: Bài có tiền tố thứ tự khớp bài thư viện cùng tên và dụng cụ
      Given thư viện của coach có bài "Rack Pull" dụng cụ Barbell đang hiện
      And file giáo án Claude có buổi "Pull" với bài "A. Rack Pull" dụng cụ Barbell
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then bài "A. Rack Pull" khớp bài thư viện "Rack Pull" dụng cụ Barbell, đứng đầu buổi "Pull"

    @ignore @chua-lam-f15
    Scenario Outline: Bài không có bản đang hiện cùng tên và dụng cụ thì chưa khớp
      Given thư viện của coach có <tinh_trang_thu_vien>
      And file giáo án Claude có bài "<bai_trong_file>" dụng cụ Barbell
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then bài "<bai_trong_file>" chưa khớp thư viện

      Examples:
        | tinh_trang_thu_vien                       | bai_trong_file |
        | bài "Rack Pull" chỉ với dụng cụ Dumbbell  | A. Rack Pull   |
        | bài "Rack Pull" dụng cụ Barbell đang ẩn   | A. Rack Pull   |
        | bài "Rack Pull" dụng cụ Barbell đang hiện | A. Rack Pulls  |

  @BR-f15-import-giao-an-claude-013
  Rule: Thực phẩm trong thực đơn của file khớp với một thực phẩm đang hiện trong thư viện của coach khi trùng tên (không phân biệt hoa thường và dấu)

    @ignore @chua-lam-f15
    Scenario: Thực phẩm trùng tên khớp thư viện
      Given thư viện của coach có thực phẩm "Cơm trắng" đang hiện
      And file giáo án Claude có món "Cơm trắng" trong "Meal 1"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then món "Cơm trắng" khớp thực phẩm thư viện "Cơm trắng"

    @ignore @chua-lam-f15
    Scenario Outline: Thực phẩm không có bản đang hiện cùng tên thì chưa khớp
      Given thư viện của coach có <tinh_trang_thu_vien>
      And file giáo án Claude có món "<mon_trong_file>"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then món "<mon_trong_file>" chưa khớp thư viện

      Examples:
        | tinh_trang_thu_vien                             | mon_trong_file    |
        | thực phẩm "Ức gà (cân sống)" nhưng không có "Ức gà đã nấu chín" | Ức gà đã nấu chín |
        | thực phẩm "Cơm trắng" đang ẩn                   | Cơm trắng         |

  @BR-f15-import-giao-an-claude-014
  Rule: Với mỗi tên bài tập hoặc thực phẩm chưa khớp, coach chọn một mục đang hiện trong thư viện cho tên đó (áp cho mọi chỗ dùng tên đó trong lần import) hoặc bỏ mọi dòng dùng tên đó; import không tự tạo mục mới trong thư viện

    @ignore @chua-lam-f15
    Scenario: Mục thư viện coach chọn áp cho mọi chỗ dùng tên chưa khớp
      Given thư viện của coach có thực phẩm "Ức gà (cân sống)" đang hiện
      And file giáo án Claude có món "Ức gà đã nấu chín" trong "Meal 1" và "Meal 3"
      When coach import file đó cho học viên "Phạm Hoàng Quân", chọn "Ức gà (cân sống)" cho "Ức gà đã nấu chín"
      Then "Meal 1" và "Meal 3" của phase nháp đều có món "Ức gà (cân sống)"
      And thư viện thực phẩm của coach không có thêm mục nào

    @ignore @chua-lam-f15
    Scenario: Tên chưa khớp coach bỏ thì không có trong phase
      Given thư viện của coach không có bài "Nordic Curl"
      And file giáo án Claude có buổi "Posterior" với bài "Nordic Curl"
      When coach import file đó cho học viên "Phạm Hoàng Quân", bỏ "Nordic Curl"
      Then buổi "Posterior" của phase nháp không có bài "Nordic Curl"
      And thư viện bài tập của coach không có thêm bài nào

  @BR-f15-import-giao-an-claude-015
  Rule: Video, nhóm cơ, dụng cụ của bài tập và nhóm, đơn vị, macro của thực phẩm trong phase import lấy theo mục thư viện tại lúc tạo, không theo file

    @ignore @chua-lam-f15
    Scenario: Video bài tập lấy theo thư viện
      Given bài "Rack Pull" dụng cụ Barbell trong thư viện có video khác video ghi trong file giáo án Claude
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then bài "Rack Pull" trong phase nháp có video của thư viện

    @ignore @chua-lam-f15
    Scenario: Macro thực phẩm lấy theo thư viện
      Given thực phẩm "Cơm trắng" trong thư viện có macro khác macro ghi trong file giáo án Claude
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then món "Cơm trắng" trong phase nháp tính theo macro của thư viện

  # ---------- Giá trị cần coach xác nhận ----------

  @BR-f15-import-giao-an-claude-016
  Rule: Sets, reps, RIR, thời gian nghỉ của bài trong file thuộc đúng các mức hệ thống nhận được nhập nguyên

    @ignore @chua-lam-f15
    Scenario Outline: Liều tập hợp lệ được nhập nguyên
      Given file giáo án Claude có bài "Rack Pull" với <truong> "<gia_tri_file>"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then bài "Rack Pull" trong phase nháp có <truong> <gia_tri_phase>

      Examples:
        | truong | gia_tri_file | gia_tri_phase |
        | reps   | 8–10         | 8-10          |
        | nghỉ   | 120s         | 120 giây      |
        | reps   | AMRAP        | AMRAP         |

  @BR-f15-import-giao-an-claude-017
  Rule: Sets, reps, RIR, thời gian nghỉ của bài trong file không thuộc các mức hệ thống nhận (kể cả để trống) có giá trị gợi ý hợp lệ gần nhất, và coach phải xác nhận hoặc sửa từng giá trị trước khi tạo

    @ignore @chua-lam-f15
    Scenario Outline: Liều tập hệ thống không nhận được gợi ý mức hợp lệ gần nhất
      Given file giáo án Claude có bài "Incline Chest Press" với <truong> "<gia_tri_file>"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then <truong> của bài "Incline Chest Press" cần coach xác nhận, gợi ý <goi_y>

      Examples:
        | truong | gia_tri_file | goi_y   |
        | reps   | 4–6          | 5-6     |
        | nghỉ   | 100s         | 90 giây |

    @ignore @chua-lam-f15
    Scenario: RIR để trống được gợi ý RIR mặc định của bài trong thư viện
      Given thư viện có bài "Chest Dip" với RIR mặc định 1-2
      And file giáo án Claude có bài "Chest Dip" với RIR để trống
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then RIR của bài "Chest Dip" cần coach xác nhận, gợi ý 1-2

    @ignore @chua-lam-f15
    Scenario: Giá trị coach sửa thay gợi ý được dùng
      Given file giáo án Claude có bài "Chest Dip" với RIR để trống, gợi ý 1-2
      When coach import file đó cho học viên "Phạm Hoàng Quân", sửa RIR của "Chest Dip" thành 0-1
      Then bài "Chest Dip" trong phase nháp có RIR 0-1

  @BR-f15-import-giao-an-claude-018
  Rule: Lượng thực phẩm trong file ghi đúng đơn vị của thực phẩm thư viện và đúng quy tắc lượng của đơn vị đó được nhập nguyên

    @ignore @chua-lam-f15
    Scenario Outline: Lượng hợp lệ được nhập nguyên
      Given thư viện có thực phẩm "<thuc_pham>" tính theo <don_vi>
      And file giáo án Claude có món "<thuc_pham>" với lượng "<luong_file>"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then món "<thuc_pham>" trong phase nháp có lượng <luong_phase>

      Examples:
        | thuc_pham               | don_vi | luong_file | luong_phase |
        | Cơm trắng               | gram   | 150 gram   | 150 gram    |
        | Trứng gà (quả lớn ~50g) | quả    | 3 quả      | 3 quả       |
        | Whey Protein            | muỗng  | 1 spoon    | 1 muỗng     |

  @BR-f15-import-giao-an-claude-019
  Rule: Lượng thực phẩm trong file ghi dạng khoảng, sai quy tắc lượng của đơn vị, hoặc khác đơn vị của thực phẩm thư viện có giá trị gợi ý, và coach phải xác nhận hoặc sửa từng lượng trước khi tạo

    @ignore @chua-lam-f15
    Scenario Outline: Lượng hệ thống không nhận được gợi ý giá trị hợp lệ
      Given thư viện có thực phẩm "<thuc_pham>" tính theo <don_vi>
      And file giáo án Claude có món "<thuc_pham>" với lượng "<luong_file>"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then lượng món "<thuc_pham>" cần coach xác nhận, gợi ý <goi_y>

      Examples:
        | thuc_pham                  | don_vi | luong_file | goi_y    |
        | Rau xanh                   | gram   | 80-90 gram | 85 gram  |
        | Muối hồng                  | gram   | 1.5 gram   | 2 gram   |
        | Organic Lemon juice + 50ml | thìa   | 2-3 thìa   | 2,5 thìa |

    @ignore @chua-lam-f15
    Scenario: Lượng coach sửa thay gợi ý được dùng
      Given file giáo án Claude có món "Muối hồng" lượng "1.5 gram", gợi ý 2 gram
      When coach import file đó cho học viên "Phạm Hoàng Quân", sửa lượng "Muối hồng" thành 1 gram
      Then món "Muối hồng" trong phase nháp có lượng 1 gram

    @ignore @chua-lam-f15
    Scenario: Lượng ghi khác đơn vị thư viện do coach nhập lại
      Given thư viện có thực phẩm "Bơ đậu phộng" tính theo gram
      And file giáo án Claude có món "Bơ đậu phộng" lượng "1 spoon"
      When coach import file đó cho học viên "Phạm Hoàng Quân", nhập lượng "Bơ đậu phộng" là 15 gram
      Then món "Bơ đậu phộng" trong phase nháp có lượng 15 gram

  @BR-f15-import-giao-an-claude-020
  Rule: Mã buổi trong file trùng một trong các kiểu buổi hệ thống có được nhận làm kiểu buổi; tên buổi giữ theo file

    @ignore @chua-lam-f15
    Scenario: Mã buổi trùng kiểu buổi được nhận
      Given file giáo án Claude có buổi "Pull" mã "PULL"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp có buổi "Pull" kiểu PULL

  @BR-f15-import-giao-an-claude-021
  Rule: Mã buổi trong file không trùng kiểu buổi nào có kiểu gợi ý (bỏ hậu tố số để ra kiểu gốc; không suy ra được thì không có kiểu), và coach phải xác nhận hoặc sửa kiểu buổi trước khi tạo

    @ignore @chua-lam-f15
    Scenario Outline: Mã buổi lạ được gợi ý kiểu buổi
      Given file giáo án Claude có buổi mã "<ma_buoi>"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then kiểu buổi của buổi mã "<ma_buoi>" cần coach xác nhận, gợi ý <goi_y>

      Examples:
        | ma_buoi      | goi_y          |
        | PULL 2       | PULL           |
        | UPPER 1      | UPPER          |
        | LOWER + ARMS | không có kiểu  |

    @ignore @chua-lam-f15
    Scenario: Kiểu buổi coach chọn thay gợi ý được dùng
      Given file giáo án Claude có buổi "Lower + Arms" mã "LOWER + ARMS", gợi ý không có kiểu
      When coach import file đó cho học viên "Phạm Hoàng Quân", chọn kiểu LOWER cho buổi đó
      Then phase nháp có buổi "Lower + Arms" kiểu LOWER

  @BR-f15-import-giao-an-claude-022
  Rule: Chỉ tiêu bước chân, nước, muối của phase trong file đọc được rõ thành một khoảng hoặc một số được nhập (khoảng thành chỉ tiêu trong khoảng, một số thành chỉ tiêu đúng mức); chỉ tiêu ngủ và cân nặng không có trong file được để trống

    @ignore @chua-lam-f15
    Scenario: Chỉ tiêu dạng chữ rõ ràng được nhập
      Given file giáo án Claude có phase với chỉ tiêu bước chân "10,000–12,000", nước "3 lít", muối "5 gram"
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp có chỉ tiêu bước chân 10.000–12.000 bước, nước 3 lít, muối 5 gram

    @ignore @chua-lam-f15
    Scenario: Chỉ tiêu không có trong file được để trống
      Given file giáo án Claude có phase không có chỉ tiêu ngủ
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp không có chỉ tiêu ngủ

  @BR-f15-import-giao-an-claude-023
  Rule: Chỉ tiêu bước chân, nước, muối trong file không đọc được rõ thành một khoảng hoặc một số có giá trị gợi ý (hoặc gợi ý để trống), và coach phải xác nhận hoặc sửa trước khi tạo

    @ignore @chua-lam-f15
    Scenario Outline: Chỉ tiêu không rõ ràng được gợi ý
      Given file giáo án Claude có phase với chỉ tiêu <chi_tieu> "<gia_tri_file>"
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then chỉ tiêu <chi_tieu> cần coach xác nhận, gợi ý <goi_y>

      Examples:
        | chi_tieu  | gia_tri_file                            | goi_y                |
        | bước chân | 12,000–15,000 · tuần 7–8: 13,500–16,500 | 12.000–15.000 bước   |
        | nước      | uống đủ                                 | để trống             |

  @BR-f15-import-giao-an-claude-024
  Rule: Chỉ số check-in của phase import là bộ mặc định của hệ thống

    @ignore @chua-lam-f15
    Scenario: Phase import dùng chỉ số check-in mặc định
      Given coach có file giáo án Claude hợp lệ một phase
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp yêu cầu check-in cân nặng, bước chân, giấc ngủ và mức tuân thủ

  @BR-f15-import-giao-an-claude-025
  Rule: Thực phẩm bổ sung trong file được nhập theo tên và liều ghi trong file, nhóm xác định theo tiêu đề nhóm của file (Pre-workout là Trước tập, Post-workout là Sau tập, bắt đầu bằng "Vitamin" là Vitamin, bắt đầu bằng "Vi chất" là Vi chất)

    @ignore @chua-lam-f15
    Scenario Outline: Thực phẩm bổ sung được nhập vào nhóm theo tiêu đề
      Given file giáo án Claude có thực phẩm bổ sung "<ten>" liều "<lieu>" trong nhóm "<tieu_de_nhom>"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then phase nháp có thực phẩm bổ sung "<ten>" liều "<lieu>" thuộc nhóm <nhom>

      Examples:
        | ten              | lieu    | tieu_de_nhom      | nhom      |
        | Creatine         | 5 gram  | Pre-workout       | Trước tập |
        | Glutamine        | 1 serving | Post-workout    | Sau tập   |
        | Vitamin D3 & K2  | 1 pill  | Vitamin hằng ngày | Vitamin   |
        | Magnesium        | 150mg   | Vi chất khác      | Vi chất   |

  @BR-f15-import-giao-an-claude-026
  Rule: Thực phẩm bổ sung có tiêu đề nhóm trong file không xác định được nhóm thì coach phải chọn một trong bốn nhóm trước khi tạo

    @ignore @chua-lam-f15
    Scenario: Nhóm bổ sung lạ do coach chọn
      Given file giáo án Claude có thực phẩm bổ sung "BCAA" trong nhóm "Intra-workout"
      When coach import file đó cho học viên "Phạm Hoàng Quân", chọn nhóm Trước tập cho "BCAA"
      Then phase nháp có thực phẩm bổ sung "BCAA" thuộc nhóm Trước tập

  @BR-f15-import-giao-an-claude-027
  Rule: Ghi chú của bài trong phase import gộp từ ghế, kiểu cầm và ghi chú của bài trong file theo thứ tự đó, tối đa 500 ký tự; ghi chú gộp dài hơn có gợi ý cắt còn 500 ký tự và coach phải xác nhận hoặc sửa

    @ignore @chua-lam-f15
    Scenario: Ghế, kiểu cầm và ghi chú được gộp thành ghi chú bài
      Given file giáo án Claude có bài "Incline Dumbbell Press" với ghế "30°", kiểu cầm "Neutral", ghi chú "Chậm pha hạ"
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then bài "Incline Dumbbell Press" trong phase nháp có ghi chú "Bench 30° · Grip Neutral · Chậm pha hạ"

    @ignore @chua-lam-f15
    Scenario: Ghi chú gộp quá 500 ký tự được gợi ý cắt
      Given file giáo án Claude có bài "Rack Pull" với ghi chú gộp dài 620 ký tự
      When coach nạp file đó cho học viên "Phạm Hoàng Quân"
      Then ghi chú bài "Rack Pull" cần coach xác nhận, gợi ý 500 ký tự đầu

  @BR-f15-import-giao-an-claude-028
  Rule: Bữa ăn của phase import lấy tên, giờ bắt đầu, giờ kết thúc và thứ tự món theo file; giờ để trống trong file thì bữa không có giờ

    @ignore @chua-lam-f15
    Scenario: Bữa ăn lấy tên và giờ theo file
      Given file giáo án Claude có thực đơn "Wake Up Meal" không ghi giờ và "Meal 1" 07:00–08:00
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then thực đơn phase nháp có bữa "Wake Up Meal" không có giờ và bữa "Meal 1" 07:00–08:00

  # ---------- Tất cả hoặc không ----------

  @BR-f15-import-giao-an-claude-029
  Rule: Import không tạo phase nào khi còn tên chưa khớp chưa xử lý, giá trị chưa xác nhận hoặc nhóm bổ sung chưa chọn ở bất kỳ phase được chọn nào

    @ignore @chua-lam-f15
    Scenario Outline: Còn mục chưa xử lý ở một phase thì không phase nào được tạo
      Given coach có file giáo án Claude với "Phase 2: Accumulation 2" đã xử lý xong
      And "Phase 3: Intensification 1" còn <muc_chua_xu_ly>
      When coach import cả hai phase cho học viên "Phạm Hoàng Quân"
      Then import bị từ chối, nêu mục chưa xử lý của "Phase 3: Intensification 1"
      And học viên không có thêm phase nào

      Examples:
        | muc_chua_xu_ly                        |
        | một tên thực phẩm chưa khớp chưa xử lý |
        | một lượng thực phẩm chưa xác nhận      |
        | một kiểu buổi chưa xác nhận            |
        | một nhóm bổ sung chưa chọn             |

  @BR-f15-import-giao-an-claude-030
  Rule: Lúc tạo, import kiểm tra lại thư viện; bài tập hoặc thực phẩm đã chọn mà không còn đang hiện trong thư viện thì không tạo phase nào và báo đủ mọi mục như vậy

    @ignore @chua-lam-f15
    Scenario: Mục thư viện bị ẩn sau khi xem trước làm import không tạo gì
      Given coach đã nạp file giáo án Claude có bài "Rack Pull" và món "Cơm trắng" khớp thư viện
      And sau đó bài "Rack Pull" và thực phẩm "Cơm trắng" bị ẩn trong thư viện
      When coach import file đó cho học viên "Phạm Hoàng Quân"
      Then import bị từ chối, báo cả "Rack Pull" và "Cơm trắng" không còn trong thư viện
      And học viên không có thêm phase nào

  @BR-f15-import-giao-an-claude-031
  Rule: Phase import phải thỏa mọi ràng buộc nội dung của phase soạn tay (độ dài tên phase, tên buổi, ghi chú; số tuần 1–52; số buổi mỗi tuần 1–7; mỗi thứ tối đa một buổi); phase vi phạm thì không tạo phase nào và báo đủ mọi vi phạm

    @ignore @chua-lam-f15
    Scenario: Phase vi phạm nhiều ràng buộc được báo đủ, không tạo gì
      Given coach có file giáo án Claude có phase tên dài 120 ký tự và 60 tuần
      When coach import phase đó cho học viên "Phạm Hoàng Quân"
      Then import bị từ chối, báo cả tên phase quá 100 ký tự và số tuần ngoài 1–52
      And học viên không có thêm phase nào
