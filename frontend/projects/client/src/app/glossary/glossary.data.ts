/**
 * @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: thuật ngữ là nội dung chung cố định — chép NGUYÊN VĂN
 * `window.__CLIENT__.glossary` của docs/duobexiuuu-coaching-design.html (dòng 65). Không có API; đổi nội dung = sửa file này và deploy web client.
 * Phần tử thứ 3 là ví dụ ('' = không có ví dụ).
 */
export type GlossaryTerm = readonly [term: string, meaning: string, example: string];

export interface GlossaryGroup {
  readonly cat: string;
  readonly terms: readonly GlossaryTerm[];
}

export const GLOSSARY: readonly GlossaryGroup[] = [
  {
    cat: 'Cơ bản',
    terms: [
      ['Reps', 'Lần lặp', 'Ví dụ: Thực hiện 10 reps squat.'],
      ['Sets', 'Hiệp tập', 'Ví dụ: Thực hiện 3 sets squat.'],
      ['Rest', 'Nghỉ ngơi', 'Ví dụ: Nghỉ 30 giây giữa các sets.'],
      ['Form', 'Kỹ thuật tập luyện', 'Thực hiện động tác đúng kỹ thuật để tránh chấn thương.'],
      ['Tempo', 'Tốc độ, nhịp độ của chuyển động.', 'Ví dụ: 3010: Eccentric (xuống tạ) 3s - Pause (điểm dừng) 0s - Concentric (lên tạ) 1s - Pause (điểm dừng) 0s. 30X1: Trong đó, X có nghĩa là phát lực mạnh nhất có thể.'],
    ],
  },
  {
    cat: 'Cường độ',
    terms: [
      ['RPE', 'Rate of Perceived Exertion: Đây là thước đo chủ quan về mức độ khó khăn của một bài tập. RPE được đánh giá trên thang điểm từ 1 đến 10, với 1 là rất dễ và 10 là rất khó.', 'Mẹo: Bắt đầu bằng cách chọn một trọng lượng mà bạn cảm thấy thoải mái khi thực hiện 10 lần lặp. Đánh giá mức độ gắng sức của bạn trên thang điểm từ 1 đến 10. Điều chỉnh trọng lượng theo RPE mong muốn của bạn. Ví dụ: Nếu RPE của bạn là 7 và bạn muốn tăng cường độ tập luyện, hãy tăng trọng lượng. Nếu RPE của bạn là 9 và bạn muốn giảm cường độ tập luyện, hãy giảm trọng lượng.'],
      ['RIR', 'Reps In Reserve (Đây là thước đo mức độ khó khăn của một bài tập dựa trên số lần lặp mà bạn có thể thực hiện thêm với kỹ thuật tốt.)', 'Ví dụ: Nếu bạn có thể thực hiện 10 lần lặp squat với kỹ thuật tốt và bạn cảm thấy như bạn có thể thực hiện thêm 2 lần lặp nữa, thì RIR của bạn là 2. Nếu bạn có thể thực hiện 10 lần lặp bench press với kỹ thuật tốt và bạn cảm thấy như bạn không thể thực hiện thêm bất kỳ lần lặp nào nữa, thì RIR của bạn là 0.'],
      ['To Failure', 'Đến Thất bại', 'Không thể thực hiện thêm lần lặp nào với kỹ thuật tốt.'],
      ['AMRAP', 'As many reps as possible (with good form).', 'Khác với Until Failure là có thể break form, thì AMRAP thực hiện nhiều nhất số reps với form tốt.'],
    ],
  },
  {
    cat: 'Kỹ thuật hiệp',
    terms: [
      ['SuperSet', 'Tập luyện 2 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Tri-Set', 'Tập luyện 3 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Giant-Set', 'Tập luyện 4 bài tập liên tiếp nhau mà không nghỉ ngơi.', ''],
      ['Myo Reps', 'Là một Set lớn bao gồm nhiều Mini-Set.', 'Bạn chọn mức tạ 40-60% của 1 Rep Max, thực hiện 20-30 reps cho set đầu tiên, sau đó các bạn nghỉ 5-10s để bắt đầu thực hiện 5-6 Mini-set. Mỗi Mini-set các bạn thực hiện 1/3 số reps của Set đầu tiên (thường sẽ là khoảng 8 Reps cho 1 mini-set). Thực hiện đến khi thất bại.'],
      ['Partial Rep', 'Các rep tập đó các bạn sẽ tập 1 phần trên hoặc dưới.', ''],
    ],
  },
  {
    cat: 'Bài tập & mục tiêu',
    terms: [
      ['Cardio', 'Bài tập tim mạch', 'Ví dụ: Chạy bộ, đạp xe, bơi lội.'],
      ['Fasted Cardio', 'Cardio được thực hiện khi bụng đói', 'Nghĩa là bạn chưa ăn gì trong vòng 8-12 tiếng trước khi tập Cardio.'],
      ['Weak Point', 'Điểm yếu của cơ thể', 'Chọn một bài tập bất kì (thuộc thân trên hoặc thân dưới) mà bạn muốn cải thiện phần cơ đó. Ưu tiên các chuyển động cô lập. Thực hiện chậm, cảm nhận kỹ thuật.'],
      ['Hypertrophy', 'Tăng cường cơ bắp', 'Tập luyện với mức tạ nặng, số lần lặp thấp.'],
      ['Isolation', 'Bài tập cô lập', 'Tập trung vào một nhóm cơ cụ thể.'],
      ['Compound', 'Bài tập phối hợp', 'Tập trung vào nhiều nhóm cơ cùng lúc.'],
    ],
  },
  {
    cat: 'Dụng cụ',
    terms: [
      ['DB', 'Dumbbell (Tạ đơn)', ''],
      ['KB', 'Kettlebell (Tạ ấm)', ''],
      ['BB', 'Barbell (Đòn tạ)', ''],
    ],
  },
  {
    cat: 'Dinh dưỡng',
    terms: [
      ['Intra-workout', 'Bữa ăn hoặc thực phẩm bổ sung trong khi tập luyện', 'Uống nước điện giải trong khi tập gym.'],
      ['Post-workout', 'Bữa ăn hoặc thực phẩm bổ sung sau khi tập luyện', 'Uống protein shake và ăn thịt gà sau khi tập gym.'],
    ],
  },
];
