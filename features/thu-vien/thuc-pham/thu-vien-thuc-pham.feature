@api
Feature: Thư viện thực phẩm của coach
  # spec: docs/agentic-workflow/specs/2026-11-30-f04-thu-vien-thuc-pham.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn lưu mỗi thực phẩm một lần với nhóm macro, đơn vị tính và số liệu dinh dưỡng
  Để khi soạn thực đơn chỉ cần chọn món và nhập lượng thay vì tự tính kcal, macro

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  @BR-f04-thu-vien-thuc-pham-001
  Rule: Tên thực phẩm là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối

    Scenario: Thêm thực phẩm có tên hợp lệ
      When coach thêm thực phẩm "Cơm trắng" nhóm "Tinh bột" tính theo "gram"
      Then thư viện có thực phẩm "Cơm trắng"

    Scenario: Thực phẩm không có tên thì không được lưu
      When coach thêm thực phẩm với tên chỉ có khoảng trắng nhóm "Tinh bột" tính theo "gram"
      Then thực phẩm không được thêm vì thiếu tên

    Scenario: Tên dài hơn 100 ký tự thì không được lưu
      When coach thêm thực phẩm có tên dài 101 ký tự nhóm "Tinh bột" tính theo "gram"
      Then thực phẩm không được thêm vì tên quá 100 ký tự

  @BR-f04-thu-vien-thuc-pham-002
  Rule: Mỗi thực phẩm trong thư viện của coach là duy nhất theo tên, kể cả thực phẩm đang ẩn và bất kể đơn vị tính; hai tên chỉ khác chữ hoa/thường, dấu tiếng Việt, khoảng trắng thừa hoặc kiểu dấu gạch được coi là trùng

    # @web: kiểm thêm qua giao diện admin (giống F03), lane @api vẫn chạy
    @web
    Scenario: Tên khác nhau là hai thực phẩm khác nhau
      Given thư viện có thực phẩm "Khoai lang luộc (cân chín)" nhóm "Tinh bột" tính theo "gram"
      When coach thêm thực phẩm "Khoai lang (cân sống)" nhóm "Tinh bột" tính theo "gram"
      Then thư viện có cả "Khoai lang luộc (cân chín)" và "Khoai lang (cân sống)"

    Scenario Outline: Tên chỉ khác cách viết, hoặc khác đơn vị tính, vẫn là thực phẩm trùng
      Given thư viện có thực phẩm "<ten_co_san>" nhóm "Đạm" tính theo "<don_vi_co_san>"
      When coach thêm thực phẩm "<ten_moi>" nhóm "Đạm" tính theo "<don_vi_moi>"
      Then thực phẩm không được thêm vì đã có thực phẩm cùng tên

      Examples:
        | ten_co_san        | don_vi_co_san | ten_moi              | don_vi_moi |
        | Ức gà (cân sống)  | gram          | uc ga (CÂN  SỐNG)    | gram       |
        | Cá ngừ – hộp      | gram          | ca ngu - hop         | gram       |
        | Whey              | scoop         | Whey                 | gram       |

    Scenario: Thực phẩm trùng với một thực phẩm đang ẩn
      Given thư viện có thực phẩm "Tôm" nhóm "Đạm" tính theo "gram" đang ẩn
      When coach thêm thực phẩm "tom" nhóm "Đạm" tính theo "gram"
      Then thực phẩm không được thêm vì đã có thực phẩm cùng tên
      And coach được gợi ý bỏ ẩn thực phẩm "Tôm"

    Scenario: Đổi tên trùng với thực phẩm khác thì giữ tên cũ
      Given thư viện có thực phẩm "Cá tuyết" nhóm "Đạm" tính theo "gram"
      And thư viện có thực phẩm "Cá rô phi" nhóm "Đạm" tính theo "gram"
      When coach đổi tên "Cá tuyết" thành "cá rô phi"
      Then thay đổi không được lưu vì đã có thực phẩm cùng tên
      And thư viện vẫn có thực phẩm "Cá tuyết"

    Scenario: Sửa số liệu và giữ nguyên tên của chính thực phẩm đó
      Given thư viện có thực phẩm "Ức gà (cân sống)" nhóm "Đạm" tính theo "gram" với 120 kcal, Carb 0, Fat 2,6, Protein 22,5
      When coach sửa Protein của "Ức gà (cân sống)" thành 23
      Then "Ức gà (cân sống)" có Protein 23

  @BR-f04-thu-vien-thuc-pham-003
  Rule: Mỗi thực phẩm thuộc đúng một nhóm macro chính trong 6 nhóm cố định: Đạm, Tinh bột, Chất béo, Trái cây, Rau, Khác

    Scenario: Thực phẩm thuộc một nhóm macro chính
      When coach thêm thực phẩm "Chuối (bỏ vỏ)" nhóm "Trái cây" tính theo "gram"
      Then thư viện có thực phẩm "Chuối (bỏ vỏ)" thuộc nhóm "Trái cây"

    Scenario: Thực phẩm không có nhóm thì không được lưu
      When coach thêm thực phẩm "Chuối (bỏ vỏ)" chưa chọn nhóm tính theo "gram"
      Then thực phẩm không được thêm vì thiếu nhóm macro

  @BR-f04-thu-vien-thuc-pham-004
  Rule: Mỗi thực phẩm có đúng một đơn vị tính trong 5 đơn vị cố định: gram, quả, scoop, muỗng, thìa

    Scenario: Thực phẩm tính theo đơn vị đếm
      When coach thêm thực phẩm "Trứng gà (quả lớn ~50g)" nhóm "Đạm" tính theo "quả"
      Then thư viện có thực phẩm "Trứng gà (quả lớn ~50g)" tính theo "quả"

    Scenario: Thực phẩm không có đơn vị tính thì không được lưu
      When coach thêm thực phẩm "Trứng gà (quả lớn ~50g)" nhóm "Đạm" chưa chọn đơn vị
      Then thực phẩm không được thêm vì thiếu đơn vị tính

  @BR-f04-thu-vien-thuc-pham-005
  Rule: Số liệu dinh dưỡng của thực phẩm tính gram là lượng trong 100g; của thực phẩm tính theo đơn vị khác là lượng trong 1 đơn vị

    Scenario Outline: Số liệu được hiểu theo đơn vị tính của thực phẩm
      When coach thêm thực phẩm "<ten>" nhóm "Đạm" tính theo "<don_vi>" với <kcal> kcal, Carb <carb>, Fat <fat>, Protein <protein>
      Then "<ten>" được ghi là số liệu trên <co_so>

      Examples:
        | ten                            | don_vi | kcal | carb | fat | protein | co_so   |
        | Ức gà bỏ da – USDA (cân sống)  | gram   | 120  | 0    | 2,6 | 22,5    | 100g    |
        | Trứng gà (quả lớn ~50g)        | quả    | 72   | 0,4  | 4,8 | 6,3     | 1 quả   |
        | Whey                           | scoop  | 92   | 0    | 0   | 23      | 1 scoop |

  @BR-f04-thu-vien-thuc-pham-006
  Rule: Mỗi số liệu dinh dưỡng có giá trị là số không âm, tối đa 2 chữ số thập phân, không giới hạn giá trị tối đa

    Scenario: Số liệu không âm được giữ đúng như coach nhập
      When coach thêm thực phẩm "Óc chó" nhóm "Chất béo" tính theo "gram" với 654 kcal, Carb 0, Fat 65,2, Protein 21,13
      Then "Óc chó" có 654 kcal, Carb 0, Fat 65,2, Protein 21,13

    Scenario: Số liệu âm thì không được lưu
      When coach thêm thực phẩm "Bơ đậu phộng" nhóm "Chất béo" tính theo "gram" với 588 kcal, Carb 19,6, Fat -1, Protein 25,1
      Then thực phẩm không được thêm vì số liệu không được âm

    Scenario: Số liệu quá 2 chữ số thập phân thì không được lưu
      When coach thêm thực phẩm "Ức gà (cân sống)" nhóm "Đạm" tính theo "gram" với 120 kcal, Carb 0, Fat 2,6, Protein 23,456
      Then thực phẩm không được thêm vì số liệu chỉ được tối đa 2 chữ số thập phân

  @BR-f04-thu-vien-thuc-pham-007
  Rule: Thực phẩm có đủ cả bốn số liệu kcal, Carb, Fat, Protein, hoặc không có số liệu nào

    Scenario: Thực phẩm không tính macro
      When coach thêm thực phẩm "Muối hồng" nhóm "Khác" tính theo "gram" không có số liệu dinh dưỡng
      Then thư viện có "Muối hồng" là thực phẩm không tính macro

    Scenario: Số liệu bằng 0 khác với không có số liệu
      When coach thêm thực phẩm "Nước lọc" nhóm "Khác" tính theo "gram" với 0 kcal, Carb 0, Fat 0, Protein 0
      Then thư viện có "Nước lọc" là thực phẩm có số liệu dinh dưỡng bằng 0

    Scenario: Thiếu một phần số liệu thì không được lưu
      When coach thêm thực phẩm "Ức gà (cân sống)" nhóm "Đạm" tính theo "gram" chỉ có 120 kcal, Carb 0, Fat 2,6 và thiếu Protein
      Then thực phẩm không được thêm vì phải có đủ cả bốn số liệu hoặc không có số liệu nào

  @BR-f04-thu-vien-thuc-pham-012
  Rule: kcal của thực phẩm là đúng số coach nhập; hệ thống không tự tính lại và không đòi kcal khớp với 4 × Carb + 9 × Fat + 4 × Protein

    Scenario: kcal lệch công thức vẫn được lưu đúng số coach nhập
      When coach thêm thực phẩm "Dầu dừa (1 muỗng canh)" nhóm "Chất béo" tính theo "muỗng" với 121 kcal, Carb 0, Fat 13,5, Protein 0
      Then "Dầu dừa (1 muỗng canh)" có 121 kcal

  @BR-f04-thu-vien-thuc-pham-013
  Rule: Sửa thực phẩm trong thư viện không làm đổi số liệu của thực đơn đã tạo; thực đơn giữ bản chụp số liệu tại lúc thêm món

    # Cần F05 (soạn giáo án, thực đơn theo bữa) để kiểm thật
    @manual
    Scenario: Thực đơn đã có giữ số liệu cũ khi thư viện thay đổi
      Given thư viện có thực phẩm "Ức gà (cân sống)" với Protein 22,5
      And thực đơn của một học viên đã có món "Ức gà (cân sống)"
      When coach sửa Protein của "Ức gà (cân sống)" thành 23
      Then món "Ức gà (cân sống)" trong thực đơn đó vẫn tính theo Protein 22,5

  @BR-f04-thu-vien-thuc-pham-008
  Rule: Coach ẩn và bỏ ẩn được thực phẩm; thực phẩm đang ẩn không có trong danh sách và kết quả tìm mặc định nhưng xem được khi coach chọn xem thực phẩm đã ẩn

    Scenario: Thực phẩm đã ẩn chỉ thấy khi xem thực phẩm đã ẩn
      Given thư viện có thực phẩm "Táo" nhóm "Trái cây" tính theo "gram"
      When coach ẩn thực phẩm "Táo"
      Then danh sách thực phẩm mặc định không có "Táo"
      And danh sách thực phẩm đã ẩn có "Táo"

    Scenario: Bỏ ẩn thì thực phẩm trở lại danh sách mặc định
      Given thư viện có thực phẩm "Táo" nhóm "Trái cây" tính theo "gram" đang ẩn
      When coach bỏ ẩn thực phẩm "Táo"
      Then danh sách thực phẩm mặc định có "Táo"

  @BR-f04-thu-vien-thuc-pham-009
  Rule: Coach chỉ xoá được thực phẩm chưa có trong thực đơn nào; thực phẩm đang có trong thực đơn chỉ ẩn được

    Scenario: Xoá thực phẩm chưa dùng thì thêm lại được tên đó
      Given thư viện có thực phẩm "Khế" nhóm "Trái cây" tính theo "gram"
      When coach xoá thực phẩm "Khế"
      Then thư viện không còn thực phẩm "Khế"
      And tên "Khế" không còn bị trùng với thực phẩm nào trong thư viện

    # Cần F05 (thực đơn) để có thực phẩm "đang được dùng"
    @manual
    Scenario: Thực phẩm đang có trong thực đơn không xoá được
      Given thực phẩm "Ức gà (cân sống)" đang có trong thực đơn của một học viên
      When coach xoá thực phẩm "Ức gà (cân sống)"
      Then thực phẩm không bị xoá
      And coach được gợi ý ẩn thực phẩm đó

  @BR-f04-thu-vien-thuc-pham-010
  Rule: Tìm thực phẩm theo một phần tên, không phân biệt chữ hoa/thường và dấu tiếng Việt

    # @web: kiểm thêm ô tìm của giao diện admin (giống F03), lane @api vẫn chạy
    @web
    Scenario Outline: Tìm theo một phần tên, không dấu
      Given thư viện có thực phẩm "<ten>" nhóm "<nhom>" tính theo "gram"
      When coach tìm thực phẩm với từ khoá "<tu_khoa>"
      Then kết quả tìm có thực phẩm "<ten>"

      Examples:
        | tu_khoa | ten               | nhom     |
        | uc ga   | Ức gà (cân sống)  | Đạm      |
        | chuoi   | Chuối (bỏ vỏ)     | Trái cây |

    Scenario: Từ khoá không khớp thực phẩm nào
      Given thư viện có thực phẩm "Cơm trắng" nhóm "Tinh bột" tính theo "gram"
      When coach tìm thực phẩm với từ khoá "sầu riêng xyz"
      Then kết quả tìm rỗng

  @BR-f04-thu-vien-thuc-pham-011
  Rule: Lọc theo nhóm macro và từ khoá cho kết quả thoả đồng thời mọi điều kiện đã chọn

    Scenario: Lọc theo nhóm và từ khoá cùng lúc
      Given thư viện có các thực phẩm:
        | ten                    | nhom     | don_vi |
        | Cá hồi nuôi (cân sống) | Đạm      | gram   |
        | Cá rô phi (cân sống)   | Đạm      | gram   |
        | Cam (bỏ vỏ)            | Trái cây | gram   |
        | Cải bó xôi             | Rau      | gram   |
      When coach lọc nhóm "Đạm" với từ khoá "ca"
      Then kết quả chỉ có "Cá hồi nuôi (cân sống)" và "Cá rô phi (cân sống)"

  @BR-f04-thu-vien-thuc-pham-014
  Rule: Bản lưu dựa trên một phiên bản thực phẩm đã cũ (thực phẩm vừa được sửa ở nơi khác) bị từ chối

    Scenario: Lưu dựa trên bản cũ bị từ chối
      Given thư viện có thực phẩm "Cơm trắng" nhóm "Tinh bột" tính theo "gram" với 123,5 kcal, Carb 27,6, Fat 0,27, Protein 2,67
      And coach mở "Cơm trắng" ở hai nơi
      And nơi thứ nhất đã lưu "Cơm trắng" với 130 kcal
      When nơi thứ hai lưu "Cơm trắng" với 125 kcal
      Then thay đổi của nơi thứ hai bị từ chối vì thực phẩm vừa được sửa ở nơi khác
      And "Cơm trắng" có 130 kcal
