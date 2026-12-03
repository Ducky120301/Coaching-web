@api
Feature: Soạn thực đơn, thực phẩm bổ sung và chỉ tiêu cho phase
  # spec: docs/agentic-workflow/specs/2026-12-03-f05b-thuc-don-chi-tieu.md
  Là coach của Duobexiuuu Coaching
  Tôi muốn soạn thực đơn theo bữa từ thư viện thực phẩm, ghi thực phẩm bổ sung, đặt chỉ tiêu và chọn chỉ số check-in cho phase nháp
  Để học viên có hướng dẫn ăn uống và mục tiêu rõ mà tôi không phải tính macro hay quy đổi lượng bằng tay

  Background:
    Given coach "Coach Duobexiuuu" đã đăng nhập

  @BR-f05b-thuc-don-chi-tieu-001
  Rule: Mỗi phase có đúng một thực đơn, dùng chung cho mọi ngày của phase (không tách ngày tập và ngày nghỉ)

    Scenario: Thực đơn của phase dùng chung cho ngày tập và ngày nghỉ
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" dài 4 tuần, có cả ngày tập và ngày nghỉ
      When coach soạn thực đơn 5 bữa cho phase đó
      Then phase "PPL + Upper" có một thực đơn 5 bữa dùng chung cho mọi ngày tập và ngày nghỉ của 4 tuần

  @BR-f05b-thuc-don-chi-tieu-002
  Rule: Tên bữa là bắt buộc và dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối

    Scenario: Bữa có tên được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Wake Up Meal" vào thực đơn của phase đó
      Then thực đơn của phase "PPL + Upper" có bữa "Wake Up Meal"

    Scenario: Bữa không có tên thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm một bữa với tên chỉ có khoảng trắng vào thực đơn của phase đó
      Then phase không được lưu vì thiếu tên bữa

    Scenario: Tên bữa dài hơn 100 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa có tên dài 101 ký tự vào thực đơn của phase đó
      Then phase không được lưu vì tên bữa quá 100 ký tự

  @BR-f05b-thuc-don-chi-tieu-003
  Rule: Giờ ăn của bữa không bắt buộc; bữa có giờ ăn thì có giờ bắt đầu, giờ kết thúc không bắt buộc; bữa không có giờ bắt đầu thì không có giờ kết thúc

    Scenario: Bữa có giờ ăn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa sáng" ăn từ 07:00 đến 08:00 vào thực đơn của phase đó
      Then bữa "Bữa sáng" của phase "PPL + Upper" có giờ ăn 07:00–08:00

    Scenario: Bữa không có giờ ăn vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Wake Up Meal" không có giờ ăn vào thực đơn của phase đó
      Then thực đơn của phase "PPL + Upper" có bữa "Wake Up Meal" không có giờ ăn

    Scenario: Bữa chỉ có giờ bắt đầu vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa sáng" ăn từ 07:00 mà không có giờ kết thúc vào thực đơn của phase đó
      Then bữa "Bữa sáng" của phase "PPL + Upper" có giờ bắt đầu 07:00 và không có giờ kết thúc

    Scenario: Bữa chỉ có giờ kết thúc thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa sáng" ăn đến 08:00 mà không có giờ bắt đầu vào thực đơn của phase đó
      Then phase không được lưu vì bữa có giờ kết thúc thì phải có giờ bắt đầu

  @BR-f05b-thuc-don-chi-tieu-004
  Rule: Bữa có cả giờ bắt đầu và giờ kết thúc thì giờ bắt đầu không được sau giờ kết thúc

    Scenario: Bữa có giờ bắt đầu trùng giờ kết thúc được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa trưa" ăn từ 12:00 đến 12:00 vào thực đơn của phase đó
      Then bữa "Bữa trưa" của phase "PPL + Upper" có giờ ăn 12:00–12:00

    Scenario: Giờ bắt đầu sau giờ kết thúc thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa sáng" ăn từ 08:00 đến 07:00 vào thực đơn của phase đó
      Then phase không được lưu vì giờ bắt đầu của bữa sau giờ kết thúc

  @BR-f05b-thuc-don-chi-tieu-005
  Rule: Các bữa trong thực đơn có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu

    Scenario: Đổi thứ tự bữa trong thực đơn
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với thực đơn gồm "Bữa sáng", "Bữa trưa", "Bữa phụ"
      When coach lưu phase với "Bữa phụ" đứng trước "Bữa trưa"
      Then khi mở lại phase, thực đơn có thứ tự "Bữa sáng", "Bữa phụ", "Bữa trưa"

  @BR-f05b-thuc-don-chi-tieu-006
  Rule: Các món trong một bữa có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu

    Scenario: Đổi thứ tự món trong bữa
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng" gồm "Trứng gà", "Yến mạch", "Whey"
      When coach lưu phase với "Whey" là món đầu tiên của "Bữa sáng"
      Then khi mở lại phase, bữa "Bữa sáng" có thứ tự "Whey", "Trứng gà", "Yến mạch"

  @BR-f05b-thuc-don-chi-tieu-007
  Rule: Phase nháp lưu được khi thực đơn chưa có bữa nào hoặc có bữa chưa có món

    Scenario: Phase nháp chưa soạn thực đơn vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa có thực đơn
      When coach lưu phase đó
      Then phase "PPL + Upper" được lưu với thực đơn chưa có bữa nào

    Scenario: Phase nháp có bữa chưa có món vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm bữa "Bữa tối" chưa có món vào thực đơn của phase đó
      Then phase "PPL + Upper" được lưu với bữa "Bữa tối" chưa có món

  @BR-f05b-thuc-don-chi-tieu-008
  Rule: Thực phẩm được thêm vào bữa, hoặc được chọn để thay cho một món, phải là thực phẩm đang không ẩn trong thư viện thực phẩm của coach

    Scenario: Thêm thực phẩm đang hiện trong thư viện
      Given thư viện có thực phẩm "Cơm trắng" nhóm "Tinh bột" tính theo "gram"
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa trưa"
      When coach thêm 250 gram "Cơm trắng" vào bữa "Bữa trưa"
      Then bữa "Bữa trưa" có món "Cơm trắng" 250 gram

    Scenario: Thực phẩm đang ẩn thì không thêm được vào bữa
      Given thư viện có thực phẩm "Táo" nhóm "Trái cây" tính theo "gram" đang ẩn
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa phụ"
      When coach thêm 150 gram "Táo" vào bữa "Bữa phụ"
      Then món không được thêm vì thực phẩm đang ẩn trong thư viện

    Scenario: Không đổi được món sang thực phẩm đang ẩn
      Given thư viện có thực phẩm "Tôm" nhóm "Đạm" tính theo "gram" đang ẩn
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram trong bữa "Bữa trưa"
      When coach đổi món "Ức gà" sang "Tôm"
      Then món không được đổi vì thực phẩm đang ẩn trong thư viện

  @BR-f05b-thuc-don-chi-tieu-009
  Rule: Một thực phẩm được xuất hiện nhiều lần trong thực đơn, kể cả trong cùng một bữa, mỗi lần với lượng riêng

    Scenario: Cùng một thực phẩm hai lần trong bữa với lượng khác nhau
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Hạnh nhân" 10 gram trong bữa "Bữa sáng"
      When coach thêm 20 gram "Hạnh nhân" vào bữa "Bữa sáng"
      Then bữa "Bữa sáng" có hai món "Hạnh nhân": 10 gram và 20 gram

  @BR-f05b-thuc-don-chi-tieu-010
  Rule: Món trong thực đơn giữ bản chụp thông tin thực phẩm lúc thêm (tên, nhóm macro chính, đơn vị tính, kcal/Carb/Fat/Protein hoặc không tính macro); sửa, đổi tên hay ẩn thực phẩm trong thư viện không làm đổi thực đơn

    Scenario: Sửa thực phẩm trong thư viện không đổi thực đơn
      Given thư viện có thực phẩm "Ức gà" nhóm "Đạm" tính theo "gram" với Protein 22,5
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram trong bữa "Bữa trưa"
      When coach sửa thực phẩm "Ức gà" trong thư viện thành tên "Ức gà phi lê" với Protein 23
      Then món trong bữa "Bữa trưa" vẫn là "Ức gà" tính theo Protein 22,5

    Scenario: Ẩn thực phẩm trong thư viện không làm mất món khỏi thực đơn
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Dứa" 100 gram trong bữa "Bữa phụ"
      When coach ẩn thực phẩm "Dứa" trong thư viện
      Then bữa "Bữa phụ" vẫn có món "Dứa" 100 gram

  @BR-f05b-thuc-don-chi-tieu-011
  Rule: Lượng của món tính theo gram là số nguyên lớn hơn 0, không có mức tối đa

    Scenario Outline: Lượng gram là số nguyên lớn hơn 0 được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa trưa"
      When coach thêm <luong> gram "Ức gà" vào bữa "Bữa trưa"
      Then bữa "Bữa trưa" có món "Ức gà" <luong> gram

      Examples:
        | luong |
        | 1     |
        | 200   |
        | 6000  |

    Scenario Outline: Lượng gram không phải số nguyên lớn hơn 0 thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa trưa"
      When coach thêm <luong> gram "Ức gà" vào bữa "Bữa trưa"
      Then phase không được lưu vì lượng tính theo gram phải là số nguyên lớn hơn 0

      Examples:
        | luong |
        | 0     |
        | 150,5 |

  @BR-f05b-thuc-don-chi-tieu-012
  Rule: Lượng của món tính theo quả, scoop, muỗng hoặc thìa là bội số của 0,5 và lớn hơn 0, không có mức tối đa

    Scenario Outline: Lượng theo đơn vị đếm hợp lệ được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng"
      When coach thêm <luong> <don_vi> "<thuc_pham>" vào bữa "Bữa sáng"
      Then bữa "Bữa sáng" có món "<thuc_pham>" <luong> <don_vi>

      Examples:
        | thuc_pham    | luong | don_vi |
        | Trứng gà     | 2     | quả    |
        | Whey         | 1,5   | scoop  |
        | Bơ đậu phộng | 60,5  | muỗng  |

    Scenario Outline: Lượng theo đơn vị đếm không hợp lệ thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng"
      When coach thêm <luong> <don_vi> "<thuc_pham>" vào bữa "Bữa sáng"
      Then phase không được lưu vì lượng theo đơn vị đếm phải là bội số của 0,5 lớn hơn 0

      Examples:
        | thuc_pham | luong | don_vi |
        | Trứng gà  | 0     | quả    |
        | Trứng gà  | 1,3   | quả    |

  @BR-f05b-thuc-don-chi-tieu-013
  Rule: Số liệu (kcal, Carb, Fat, Protein) của món tính theo gram bằng số liệu trong 100g nhân lượng chia 100

    Scenario Outline: Số liệu của món tính theo gram
      Given thư viện có thực phẩm "<thuc_pham>" tính theo "gram" với <so_lieu_100g> trong 100g
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa trưa"
      When coach thêm <luong> gram "<thuc_pham>" vào bữa "Bữa trưa"
      Then món "<thuc_pham>" có <so_lieu_mon>

      Examples:
        | thuc_pham | so_lieu_100g | luong | so_lieu_mon |
        | Ức gà     | Protein 23   | 200   | Protein 46g |
        | Cơm trắng | 130 kcal     | 250   | 325 kcal    |

  @BR-f05b-thuc-don-chi-tieu-014
  Rule: Số liệu (kcal, Carb, Fat, Protein) của món tính theo quả, scoop, muỗng hoặc thìa bằng số liệu của 1 đơn vị nhân lượng

    Scenario Outline: Số liệu của món tính theo đơn vị đếm
      Given thư viện có thực phẩm "<thuc_pham>" tính theo "<don_vi>" với <so_lieu_1_don_vi> mỗi <don_vi>
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng"
      When coach thêm <luong> <don_vi> "<thuc_pham>" vào bữa "Bữa sáng"
      Then món "<thuc_pham>" có <so_lieu_mon>

      Examples:
        | thuc_pham | don_vi | so_lieu_1_don_vi | luong | so_lieu_mon   |
        | Trứng gà  | quả    | Protein 6,3      | 2     | Protein 12,6g |
        | Whey      | scoop  | 92 kcal          | 1,5   | 138 kcal      |

  @BR-f05b-thuc-don-chi-tieu-015
  Rule: Món là thực phẩm không tính macro góp 0 vào mọi tổng kcal, Carb, Fat, Protein

    Scenario: Món không tính macro không làm đổi tổng của bữa
      Given thư viện có thực phẩm "Muối hồng" nhóm "Khác" tính theo "gram" không tính macro
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa trưa" có tổng 650 kcal
      When coach thêm 2 gram "Muối hồng" vào bữa "Bữa trưa"
      Then bữa "Bữa trưa" vẫn có tổng 650 kcal

  @BR-f05b-thuc-don-chi-tieu-016
  Rule: Tổng kcal, Carb, Fat, Protein của một bữa là tổng số liệu các món trong bữa, luôn được tính lại và coach không sửa tay được

    Scenario: Tổng bữa cộng từ các món
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng" có một món 300 kcal
      When coach thêm một món 150 kcal vào bữa "Bữa sáng"
      Then bữa "Bữa sáng" có tổng 450 kcal

    Scenario: Bỏ món thì tổng bữa được tính lại
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng" gồm một món 300 kcal và một món 150 kcal
      When coach bỏ món 150 kcal khỏi bữa "Bữa sáng"
      Then bữa "Bữa sáng" có tổng 300 kcal

  @BR-f05b-thuc-don-chi-tieu-017
  Rule: Tổng kcal, Carb, Fat, Protein của ngày là tổng số liệu của mọi món trong mọi bữa của thực đơn

    Scenario: Tổng ngày cộng từ mọi bữa
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với ba bữa có tổng 700, 800 và 600 kcal
      When coach xem thực đơn của phase đó
      Then tổng ngày của thực đơn là 2100 kcal

    Scenario: Thực đơn chưa có món thì tổng ngày bằng 0
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa có thực đơn
      When coach xem thực đơn của phase đó
      Then tổng ngày của thực đơn là 0 kcal, Carb 0, Fat 0, Protein 0

  @BR-f05b-thuc-don-chi-tieu-018
  Rule: Tổng bữa và tổng ngày được cộng từ số liệu chưa làm tròn của từng món; số liệu của món, bữa và ngày chỉ làm tròn tới 1 chữ số thập phân khi trình bày, dùng dấu phẩy thập phân

    # Làm tròn chỉ khi trình bày → chỉ quan sát được trên giao diện admin
    @web
    Scenario: Tổng bữa cộng số chưa làm tròn rồi mới làm tròn khi trình bày
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa phụ"
      When coach thêm vào bữa "Bữa phụ" ba món, mỗi món có 0,04g Fat
      Then coach thấy mỗi món có Fat 0,0g và bữa "Bữa phụ" có tổng Fat 0,1g

  @BR-f05b-thuc-don-chi-tieu-019
  Rule: Macro chính của thực phẩm theo nhóm: Đạm là Protein; Tinh bột, Trái cây và Rau là Carb; Chất béo là Fat; nhóm Khác không có macro chính

    # Macro chính chỉ lộ ra khi đổi món trong trình soạn giáo án
    @web
    Scenario Outline: Đổi món cùng nhóm thì lượng tự tính theo macro chính của nhóm
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "<mon_cu>" nhóm "<nhom>" tính theo gram trong bữa "Bữa trưa"
      When coach đổi món "<mon_cu>" sang "<mon_moi>" cùng nhóm "<nhom>"
      Then lượng "<mon_moi>" được tự tính để có cùng lượng <macro_chinh> với món "<mon_cu>"

      Examples:
        | nhom      | mon_cu        | mon_moi    | macro_chinh |
        | Tinh bột  | Cơm trắng     | Khoai lang | Carb        |
        | Trái cây  | Chuối (bỏ vỏ) | Táo        | Carb        |
        | Chất béo  | Dầu ô liu     | Bơ         | Fat         |

  @BR-f05b-thuc-don-chi-tieu-020
  Rule: Đổi một món sang thực phẩm cùng nhóm macro chính, khi cả hai cùng tính theo gram, cả hai có macro chính lớn hơn 0 và lượng tính ra (đã làm tròn) ít nhất 1 gram, thì lượng món mới được tự tính để lượng macro chính bằng món cũ

    @web
    Scenario: Đổi ức gà sang cá trắng giữ nguyên lượng đạm
      Given thư viện có thực phẩm "Cá trắng" nhóm "Đạm" tính theo "gram" với Protein 20
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram có 46g Protein trong bữa "Bữa trưa"
      When coach đổi món "Ức gà" sang "Cá trắng"
      Then bữa "Bữa trưa" có món "Cá trắng" 230 gram với 46g Protein

  @BR-f05b-thuc-don-chi-tieu-021
  Rule: Lượng món được tự tính khi đổi món làm tròn tới 1 gram, phần lẻ từ 0,5 trở lên làm tròn lên

    @web
    Scenario Outline: Lượng tự tính được làm tròn tới gram
      Given thư viện có thực phẩm "Cá trắng" nhóm "Đạm" tính theo "gram" với Protein 20
      And học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Ức gà" 200 gram có <protein_cu>g Protein trong bữa "Bữa trưa"
      When coach đổi món "Ức gà" sang "Cá trắng"
      Then bữa "Bữa trưa" có món "Cá trắng" <luong_moi> gram

      Examples:
        | protein_cu | luong_moi |
        | 46,7       | 234       |
        | 46,68      | 233       |

  @BR-f05b-thuc-don-chi-tieu-022
  Rule: Đổi một món sang thực phẩm khác nhóm macro chính, thuộc nhóm Khác, không tính macro, có macro chính bằng 0, khác đơn vị tính với món cũ, hoặc đổi từ một món như vậy, hoặc khi lượng tính ra làm tròn thành 0 gram, thì lượng không tự tính; coach nhập lượng món mới

    @web
    Scenario Outline: Đổi món không quy đổi được thì coach nhập lượng
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "<mon_cu>" <luong_cu> trong bữa "Bữa trưa"
      When coach đổi món "<mon_cu>" sang "<mon_moi>"
      Then lượng của món "<mon_moi>" không được tự tính và coach phải tự nhập lượng

      Examples:
        | mon_cu                           | luong_cu | mon_moi                      |
        | Ức gà                            | 200 gram | Cơm trắng                    |
        | Muối hồng                        | 2 gram   | Bột quế                      |
        | Ức gà                            | 200 gram | Trứng gà                     |
        | Cải bó xôi (Carb 0,3 trong 100g) | 1 gram   | Bông cải (Carb 7 trong 100g) |

  @BR-f05b-thuc-don-chi-tieu-023
  Rule: Coach chốt được thực đơn hiện tại làm thực đơn gốc của phase; chốt lại thì bản gốc mới thay bản gốc cũ

    Scenario: Chốt thực đơn hiện tại làm thực đơn gốc
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với thực đơn 5 bữa
      When coach chốt thực đơn hiện tại làm thực đơn gốc của phase đó
      Then thực đơn gốc của phase "PPL + Upper" là đúng 5 bữa đó với các món và lượng lúc chốt

    Scenario: Chốt lại thì bản gốc mới thay bản gốc cũ
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Ức gà" 200 gram
      And coach đã đổi món "Ức gà" sang "Cá trắng" 230 gram
      When coach chốt lại thực đơn gốc của phase đó
      Then thực đơn gốc của phase "PPL + Upper" có món "Cá trắng" 230 gram và không còn món "Ức gà"

  @BR-f05b-thuc-don-chi-tieu-024
  Rule: Khi phase đã có thực đơn gốc, món đã đổi thực phẩm, đã đổi lượng, hoặc được thêm so với thực đơn gốc được đánh dấu là khác gốc

    Scenario: Món đổi thực phẩm và món thêm được đánh dấu khác gốc
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Ức gà" 200 gram trong bữa "Bữa trưa"
      When coach lưu phase với "Ức gà" đã đổi sang "Cá trắng" và "Chuối (bỏ vỏ)" mới thêm vào bữa "Bữa sáng"
      Then món "Cá trắng" và món "Chuối (bỏ vỏ)" được đánh dấu khác gốc

    Scenario: Món chỉ đổi lượng cũng được đánh dấu khác gốc
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Cơm trắng" 250 gram
      When coach đổi lượng "Cơm trắng" thành 200 gram
      Then món "Cơm trắng" được đánh dấu khác gốc

    Scenario: Đổi món về lại như gốc thì không còn đánh dấu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Ức gà" 200 gram trong bữa "Bữa trưa"
      And coach đã đổi món "Ức gà" sang "Cá trắng"
      When coach đổi món "Cá trắng" về lại "Ức gà" 200 gram
      Then món "Ức gà" trong bữa "Bữa trưa" không được đánh dấu khác gốc

  @BR-f05b-thuc-don-chi-tieu-025
  Rule: Khi phase đã có thực đơn gốc, bữa có món bị bỏ so với thực đơn gốc được đánh dấu là khác gốc

    Scenario: Bỏ món khỏi bữa thì bữa được đánh dấu khác gốc
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Hạnh nhân" 20 gram trong bữa "Bữa sáng"
      When coach bỏ món "Hạnh nhân" khỏi bữa "Bữa sáng"
      Then bữa "Bữa sáng" được đánh dấu khác gốc

    Scenario: Thêm lại món đã bỏ như gốc thì bữa không còn đánh dấu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Hạnh nhân" 20 gram trong bữa "Bữa sáng"
      And coach đã bỏ món "Hạnh nhân" khỏi bữa "Bữa sáng"
      When coach thêm lại 20 gram "Hạnh nhân" vào bữa "Bữa sáng"
      Then bữa "Bữa sáng" không được đánh dấu khác gốc

  @BR-f05b-thuc-don-chi-tieu-026
  Rule: Khi phase chưa có thực đơn gốc, không món và bữa nào được đánh dấu khác gốc

    Scenario: Phase chưa chốt gốc thì không có đánh dấu khác gốc
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa chốt thực đơn gốc
      When coach lưu phase với nhiều món đã đổi và món mới thêm
      Then không món và bữa nào của thực đơn được đánh dấu khác gốc

  @BR-f05b-thuc-don-chi-tieu-027
  Rule: Về thực đơn gốc đưa thực đơn về đúng bản gốc đã chốt (các bữa, giờ ăn, món, lượng, thứ tự và bản chụp số liệu lúc chốt) và không còn đánh dấu khác gốc

    @web
    Scenario: Về thực đơn gốc bỏ mọi thay đổi sau khi chốt
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc
      And sau khi chốt, coach đã đổi "Ức gà" sang "Cá trắng", thêm "Chuối (bỏ vỏ)", bỏ "Hạnh nhân" và thêm bữa "Bữa khuya"
      When coach đưa thực đơn của phase đó về thực đơn gốc
      Then thực đơn của phase "PPL + Upper" giống hệt thực đơn gốc đã chốt và không còn đánh dấu khác gốc

    @web
    Scenario: Về thực đơn gốc dùng số liệu lúc chốt
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Ức gà" tính theo Protein 22,5
      And sau khi chốt, thư viện sửa Protein của "Ức gà" thành 23
      When coach đưa thực đơn của phase đó về thực đơn gốc
      Then món "Ức gà" trong thực đơn tính theo Protein 22,5

    @web
    Scenario: Phase chưa có thực đơn gốc thì không về thực đơn gốc được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa chốt thực đơn gốc
      When coach đưa thực đơn của phase đó về thực đơn gốc
      Then thực đơn của phase "PPL + Upper" giữ nguyên vì phase chưa có thực đơn gốc


  @BR-f05b-thuc-don-chi-tieu-028
  Rule: Tên thực phẩm bổ sung là chữ tự do, bắt buộc, dài tối đa 100 ký tự sau khi bỏ khoảng trắng đầu/cuối

    Scenario: Thực phẩm bổ sung không cần có trong thư viện thực phẩm
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      And thư viện thực phẩm không có "Vitamin D3 & K2"
      When coach thêm thực phẩm bổ sung "Vitamin D3 & K2" nhóm "Vitamin" vào phase đó
      Then phase "PPL + Upper" có thực phẩm bổ sung "Vitamin D3 & K2"

    Scenario: Thực phẩm bổ sung không có tên thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung với tên trống nhóm "Vitamin" vào phase đó
      Then phase không được lưu vì thiếu tên thực phẩm bổ sung

    Scenario: Tên thực phẩm bổ sung dài hơn 100 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung có tên dài 101 ký tự nhóm "Vitamin" vào phase đó
      Then phase không được lưu vì tên thực phẩm bổ sung quá 100 ký tự

  @BR-f05b-thuc-don-chi-tieu-029
  Rule: Liều dùng của thực phẩm bổ sung là chữ tự do, không bắt buộc, dài tối đa 100 ký tự

    Scenario Outline: Liều dùng là chữ tự do hoặc để trống
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "<ten>" nhóm "<nhom>" với liều "<lieu>" vào phase đó
      Then thực phẩm bổ sung "<ten>" của phase "PPL + Upper" có liều "<lieu>"

      Examples:
        | ten      | nhom         | lieu      |
        | Creatine | Pre-workout  | 5 gram    |
        | Whey     | Post-workout | 1 serving |
        | Omega 3  | Vi chất      |           |

    Scenario: Liều dùng dài hơn 100 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "Creatine" nhóm "Pre-workout" với liều dài 101 ký tự vào phase đó
      Then phase không được lưu vì liều dùng quá 100 ký tự

  @BR-f05b-thuc-don-chi-tieu-030
  Rule: Nhóm của thực phẩm bổ sung là bắt buộc và thuộc một trong Pre-workout, Post-workout, Vitamin, Vi chất

    Scenario: Thực phẩm bổ sung có nhóm được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "Omega 3" nhóm "Vi chất" vào phase đó
      Then thực phẩm bổ sung "Omega 3" của phase "PPL + Upper" thuộc nhóm "Vi chất"

    Scenario: Thực phẩm bổ sung không có nhóm thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "Creatine" chưa chọn nhóm vào phase đó
      Then phase không được lưu vì thiếu nhóm thực phẩm bổ sung

  @BR-f05b-thuc-don-chi-tieu-031
  Rule: Thời điểm dùng thực phẩm bổ sung là chữ tự do, không bắt buộc, dài tối đa 100 ký tự

    Scenario Outline: Thời điểm dùng là chữ tự do hoặc để trống
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "<ten>" nhóm "<nhom>" dùng lúc "<thoi_diem>" vào phase đó
      Then thực phẩm bổ sung "<ten>" của phase "PPL + Upper" có thời điểm dùng "<thoi_diem>"

      Examples:
        | ten       | nhom        | thoi_diem            |
        | Creatine  | Pre-workout | Trước buổi tập       |
        | Vitamin C | Vitamin     | Bữa sáng 07:00–08:00 |
        | Omega 3   | Vi chất     |                      |

    Scenario: Thời điểm dùng dài hơn 100 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "Creatine" nhóm "Pre-workout" với thời điểm dùng dài 101 ký tự vào phase đó
      Then phase không được lưu vì thời điểm dùng quá 100 ký tự

  @BR-f05b-thuc-don-chi-tieu-032
  Rule: Thực phẩm bổ sung nhóm Pre-workout hoặc Post-workout chỉ áp dụng vào ngày tập

    Scenario Outline: Thực phẩm bổ sung trước và sau tập chỉ dùng ngày tập
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "<ten>" nhóm "<nhom>" vào phase đó
      Then thực phẩm bổ sung "<ten>" chỉ áp dụng vào ngày tập, không áp dụng ngày nghỉ

      Examples:
        | ten       | nhom         |
        | Creatine  | Pre-workout  |
        | Glutamine | Post-workout |

  @BR-f05b-thuc-don-chi-tieu-033
  Rule: Thực phẩm bổ sung nhóm Vitamin hoặc Vi chất áp dụng mỗi ngày của phase

    Scenario Outline: Vitamin và vi chất dùng mỗi ngày
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach thêm thực phẩm bổ sung "<ten>" nhóm "<nhom>" vào phase đó
      Then thực phẩm bổ sung "<ten>" áp dụng mỗi ngày, cả ngày tập và ngày nghỉ

      Examples:
        | ten       | nhom    |
        | Vitamin C | Vitamin |
        | Zinc      | Vi chất |

  @BR-f05b-thuc-don-chi-tieu-034
  Rule: Các thực phẩm bổ sung của phase có thứ tự do coach sắp xếp, và thứ tự được giữ khi lưu

    Scenario: Đổi thứ tự thực phẩm bổ sung
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với thực phẩm bổ sung nhóm "Pre-workout" gồm "Hydration Product", "Creatine"
      When coach lưu phase với "Creatine" đứng trước "Hydration Product"
      Then khi mở lại phase, nhóm "Pre-workout" có thứ tự "Creatine", "Hydration Product"

  @BR-f05b-thuc-don-chi-tieu-035
  Rule: Các chỉ tiêu hoạt động của phase (bước mỗi ngày, ngủ, nước, muối, cân nặng) đều không bắt buộc

    Scenario: Phase chỉ có chỉ tiêu bước vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach chỉ đặt chỉ tiêu bước 10.000–12.000 cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu bước 10.000–12.000 và các chỉ tiêu khác để trống

    Scenario: Phase không có chỉ tiêu nào vẫn được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa có chỉ tiêu
      When coach lưu phase đó
      Then phase "PPL + Upper" được lưu không có chỉ tiêu hoạt động nào

  @BR-f05b-thuc-don-chi-tieu-036
  Rule: Chỉ tiêu bước (bước), ngủ (giờ), nước (lít) và muối (gram) là một số, hoặc một khoảng có cả "từ" và "đến", hoặc một khoảng chỉ có "từ"

    Scenario Outline: Chỉ tiêu là một số, một khoảng, hoặc chỉ có "từ"
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu <chi_tieu> là "<gia_tri>" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu <chi_tieu> "<gia_tri>"

      Examples:
        | chi_tieu | gia_tri         |
        | nước     | 3 lít           |
        | bước     | 10.000–12.000   |
        | ngủ      | từ 7 giờ        |

    Scenario: Chỉ tiêu chỉ có "đến" thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu bước chỉ có "đến 12.000" cho phase đó
      Then phase không được lưu vì chỉ tiêu dạng khoảng phải có giá trị "từ"

  @BR-f05b-thuc-don-chi-tieu-037
  Rule: Mọi giá trị của chỉ tiêu bước, ngủ, nước, muối không âm

    Scenario: Chỉ tiêu bằng 0 được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu muối là "0 gram" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu muối "0 gram"

    Scenario: Chỉ tiêu âm thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu nước là "-1 lít" cho phase đó
      Then phase không được lưu vì chỉ tiêu không được âm

  @BR-f05b-thuc-don-chi-tieu-038
  Rule: Chỉ tiêu dạng khoảng có giá trị "từ" không lớn hơn giá trị "đến"

    Scenario: Khoảng có "từ" bằng "đến" được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu ngủ là "8–8 giờ" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu ngủ "8–8 giờ"

    Scenario: Khoảng có "từ" lớn hơn "đến" thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu bước là "12.000–10.000" cho phase đó
      Then phase không được lưu vì giá trị "từ" lớn hơn giá trị "đến"

  @BR-f05b-thuc-don-chi-tieu-039
  Rule: Giá trị chỉ tiêu bước là số nguyên

    Scenario: Chỉ tiêu bước có phần thập phân thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu bước là "8.000,5" cho phase đó
      Then phase không được lưu vì chỉ tiêu bước phải là số nguyên

  @BR-f05b-thuc-don-chi-tieu-040
  Rule: Giá trị chỉ tiêu ngủ, nước và muối có tối đa 1 chữ số thập phân

    Scenario Outline: Chỉ tiêu có 1 chữ số thập phân được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu <chi_tieu> là "<gia_tri>" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu <chi_tieu> "<gia_tri>"

      Examples:
        | chi_tieu | gia_tri    |
        | ngủ      | từ 7,5 giờ |
        | nước     | 2,5 lít    |

    Scenario: Chỉ tiêu có 2 chữ số thập phân thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu muối là "2,25 gram" cho phase đó
      Then phase không được lưu vì chỉ tiêu chỉ được tối đa 1 chữ số thập phân

  @BR-f05b-thuc-don-chi-tieu-041
  Rule: Giá trị chỉ tiêu bước, ngủ, nước, muối không có mức tối đa; chỉ cần không âm và "từ" không lớn hơn "đến"

    Scenario Outline: Chỉ tiêu lớn vẫn được lưu vì không có mức tối đa
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu <chi_tieu> là "<gia_tri>" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu <chi_tieu> "<gia_tri>"

      Examples:
        | chi_tieu | gia_tri |
        | bước     | 150.000 |
        | nước     | 21 lít  |
        | muối     | 60 gram |

  @BR-f05b-thuc-don-chi-tieu-042
  Rule: Chỉ tiêu cân nặng là chữ mô tả tự do, dài tối đa 200 ký tự

    Scenario: Chỉ tiêu cân nặng là chữ mô tả
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu cân nặng "Giảm 0,2–0,3 kg/tuần" cho phase đó
      Then phase "PPL + Upper" có chỉ tiêu cân nặng "Giảm 0,2–0,3 kg/tuần"

    Scenario: Chỉ tiêu cân nặng dài hơn 200 ký tự thì không được lưu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach đặt chỉ tiêu cân nặng dài 201 ký tự cho phase đó
      Then phase không được lưu vì chỉ tiêu cân nặng quá 200 ký tự

  @BR-f05b-thuc-don-chi-tieu-043
  Rule: Các chỉ số học viên phải check-in của phase là một tập con (có thể rỗng) của: Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn, Vòng eo

    Scenario: Chọn một phần các chỉ số check-in
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach chọn chỉ số check-in của phase đó là "Cân nặng" và "Vòng eo"
      Then học viên phải check-in đúng hai chỉ số "Cân nặng" và "Vòng eo" trong phase "PPL + Upper"

    Scenario: Không chọn chỉ số check-in nào
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach bỏ chọn mọi chỉ số check-in của phase đó
      Then phase "PPL + Upper" được lưu và học viên không phải check-in chỉ số nào

  @BR-f05b-thuc-don-chi-tieu-044
  Rule: Chỉ số check-in Cân nặng, Bước, Ngủ và Tuân thủ tập và ăn được check-in mỗi ngày

    Scenario: Cân nặng được check-in mỗi ngày
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach chọn chỉ số check-in "Cân nặng" cho phase đó
      Then học viên check-in "Cân nặng" mỗi ngày của phase "PPL + Upper"

  @BR-f05b-thuc-don-chi-tieu-045
  Rule: Chỉ số check-in Vòng eo được check-in mỗi tuần

    Scenario: Vòng eo được check-in mỗi tuần
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      When coach chọn chỉ số check-in "Vòng eo" cho phase đó
      Then học viên check-in "Vòng eo" mỗi tuần của phase "PPL + Upper"

  @BR-f05b-thuc-don-chi-tieu-046
  Rule: Phase mới tạo có sẵn các chỉ số check-in Cân nặng, Bước, Ngủ, Tuân thủ tập và ăn; Vòng eo chưa được chọn

    Scenario: Phase mới có chỉ số check-in mặc định
      Given học viên "Phạm Hoàng Quân" đang coaching
      When coach tạo phase "PPL + Upper" cho học viên đó
      Then chỉ số check-in của phase "PPL + Upper" là "Cân nặng", "Bước", "Ngủ", "Tuân thủ tập và ăn"

    Scenario: Coach đổi chỉ số check-in mặc định
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với chỉ số check-in mặc định
      When coach lưu phase đó với "Ngủ" bỏ chọn và "Vòng eo" được chọn thêm
      Then chỉ số check-in của phase "PPL + Upper" là "Cân nặng", "Bước", "Tuân thủ tập và ăn", "Vòng eo"

  @BR-f05b-thuc-don-chi-tieu-047
  Rule: Thay đổi thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu hoặc chỉ số check-in dựa trên một phiên bản phase đã cũ (phase vừa được lưu ở nơi khác) bị từ chối

    Scenario: Thêm món dựa trên bản phase cũ bị từ chối
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      And coach mở phase "PPL + Upper" ở hai nơi
      And nơi thứ nhất đã lưu phase với chỉ tiêu bước 10.000–12.000
      When nơi thứ hai lưu phase với một món mới thêm vào thực đơn
      Then thay đổi của nơi thứ hai bị từ chối vì phase vừa được lưu ở nơi khác
      And phase "PPL + Upper" có chỉ tiêu bước 10.000–12.000 và thực đơn không có món mới đó

  @BR-f05b-thuc-don-chi-tieu-048
  Rule: Thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu và chỉ số check-in của phase chỉ thay đổi được khi học viên đang coaching hoặc đang tạm dừng

    Scenario: Học viên đang tạm dừng vẫn được soạn thực đơn
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với bữa "Bữa sáng"
      And học viên đó đang tạm dừng coaching
      When coach thêm 2 quả "Trứng gà" vào bữa "Bữa sáng"
      Then bữa "Bữa sáng" có món "Trứng gà" 2 quả

    Scenario: Học viên đã kết thúc coaching thì không đổi được chỉ tiêu
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper"
      And học viên đó đã kết thúc coaching
      When coach đặt chỉ tiêu ngủ là "từ 7 giờ" cho phase đó
      Then phase không được lưu vì học viên đã kết thúc coaching

  @BR-f05b-thuc-don-chi-tieu-049
  Rule: Thực phẩm đang có trong thực đơn hoặc thực đơn gốc của ít nhất một phase của coach (kể cả phase Nháp) thì không xoá được khỏi thư viện, chỉ ẩn được

    Scenario: Thực phẩm đang có trong thực đơn phase nháp không xoá được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Cơm trắng" 250 gram trong bữa "Bữa trưa"
      When coach xoá thực phẩm "Cơm trắng" khỏi thư viện
      Then thực phẩm không bị xoá vì đang có trong thực đơn
      And coach được gợi ý ẩn thực phẩm đó

    Scenario: Thực phẩm chỉ còn trong thực đơn gốc vẫn không xoá được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" đã chốt thực đơn gốc có món "Hạnh nhân" 20 gram
      And coach đã bỏ món "Hạnh nhân" khỏi thực đơn của phase đó
      When coach xoá thực phẩm "Hạnh nhân" khỏi thư viện
      Then thực phẩm không bị xoá vì đang có trong thực đơn
      And coach được gợi ý ẩn thực phẩm đó

    Scenario: Xoá phase nháp thì thực phẩm trong đó xoá được khỏi thư viện
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" với món "Cơm trắng" 250 gram trong bữa "Bữa trưa"
      And đó là phase duy nhất có "Cơm trắng"
      And coach đã xoá phase "PPL + Upper"
      When coach xoá thực phẩm "Cơm trắng" khỏi thư viện
      Then thư viện không còn thực phẩm "Cơm trắng"

    Scenario: Bỏ món khỏi thực đơn duy nhất có nó thì thực phẩm xoá được
      Given học viên "Phạm Hoàng Quân" có phase nháp "PPL + Upper" chưa chốt thực đơn gốc, với món "Dứa" 100 gram trong bữa "Bữa phụ"
      And đó là thực đơn duy nhất có "Dứa"
      And coach đã lưu phase với món "Dứa" bị bỏ khỏi bữa "Bữa phụ"
      When coach xoá thực phẩm "Dứa" khỏi thư viện
      Then thư viện không còn thực phẩm "Dứa"
