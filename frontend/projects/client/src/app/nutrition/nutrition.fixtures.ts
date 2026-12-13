import { MyMeal, MyNutrition } from '../plan/my-plan.models';

/** Dữ liệu mẫu dùng chung cho spec Dinh dưỡng — dạng đúng như `GET /api/client/me/nutrition` trả về (TimeOnly "HH:mm:ss", ngày yyyy-MM-dd). */
export const BREAKFAST: MyMeal = {
  name: 'Bữa sáng', startTime: '07:00:00', endTime: '08:00:00', totals: { kcal: 757.8, carb: 80, fat: 20, protein: 51 },
  items: [
    { name: 'Yến mạch cán (cân khô)', quantity: 80, unit: 'Gram', countsMacro: true },
    { name: 'Trứng gà (quả lớn ~50g)', quantity: 2, unit: 'Piece', countsMacro: true },
    { name: 'Cà phê đen', quantity: 1, unit: 'Teaspoon', countsMacro: false },
  ],
};

export const NUTRITION: MyNutrition = {
  phase: { id: 'p1', name: 'Phase 1', status: 'Running' }, effectiveFrom: '2026-11-30',
  water: { kind: 'Exact', from: 3, to: null }, salt: { kind: 'Exact', from: 5, to: null },
  totals: { kcal: 2204.2, carb: 262, fat: 55, protein: 165.7 },
  meals: [
    { name: 'Wake Up Meal', startTime: null, endTime: null, totals: { kcal: 0, carb: 0, fat: 0, protein: 0 },
      items: [{ name: 'Organic Lemon juice', quantity: 2.5, unit: 'Teaspoon', countsMacro: false }] },
    BREAKFAST,
  ],
  supplements: [
    { name: 'Creatine', dose: '5 gram', group: 'PreWorkout', schedule: 'TrainingDays', timing: 'Trước buổi tập' },
    { name: 'Vitamin C', dose: '1000mg', group: 'Vitamin', schedule: 'EveryDay', timing: 'Bữa sáng 07:00–08:00' },
    { name: 'Glutamine', dose: '1 serving', group: 'PostWorkout', schedule: 'TrainingDays', timing: 'Ngay sau buổi tập' },
  ],
};

/** `MyNutritionDto.Empty` của backend: chưa có phase hiện tại, hoặc phase hiện tại chưa có nội dung (Đã lên lịch). */
export const EMPTY_NUTRITION: MyNutrition = { phase: null, effectiveFrom: null, water: null, salt: null, totals: null, meals: [], supplements: [] };
