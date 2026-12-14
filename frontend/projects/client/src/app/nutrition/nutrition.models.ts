import { MyFoodUnit, MyMacro, MyMeal, MyMealItem, MyNutrition, MySupplement, MySupplementGroup, MySupplementSchedule } from '../plan/my-plan.models';
import { ddMM, formatNumber, targetText } from '../plan/plan-format';

/** @BR-f04-thu-vien-thuc-pham-004: 5 đơn vị tính — gram, quả, scoop, muỗng, thìa. */
export const UNIT_TEXT: Record<MyFoodUnit, string> = { Gram: 'gram', Piece: 'quả', Scoop: 'scoop', Spoon: 'muỗng', Teaspoon: 'thìa' };

/** prototype HvDinhDuong suppGroups.title. */
export const GROUP_TITLE: Record<MySupplementGroup, string> = {
  PreWorkout: 'Pre-workout', PostWorkout: 'Post-workout', Vitamin: 'Vitamin', Micronutrient: 'Vi chất',
};

/** @BR-f11-hom-nay-lich-dinh-duong-023: prototype suppGroups.days — "Chỉ ngày tập" / "Mỗi ngày". */
export const SCHEDULE_TEXT: Record<MySupplementSchedule, string> = { TrainingDays: 'Chỉ ngày tập', EveryDay: 'Mỗi ngày' };

const GROUP_ORDER: MySupplementGroup[] = ['PreWorkout', 'PostWorkout', 'Vitamin', 'Micronutrient'];

export interface MacroBar { label: string; grams: string; width: number; }
export interface SupplementGroupView { title: string; days: string; items: MySupplement[]; }

/** prototype: "Áp dụng từ 30/11 trong phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối." — vế thiếu chỉ tiêu thì bỏ. */
export function leadText(n: MyNutrition): string {
  const from = n.effectiveFrom ? `từ ${ddMM(n.effectiveFrom)} ` : '';
  const base = `Áp dụng ${from}trong ${n.phase?.name ?? ''}, ngày tập và ngày nghỉ ăn như nhau.`;
  const daily: string[] = [];
  const water = targetText('water', n.water); // "3 lít"
  const salt = targetText('salt', n.salt); // "5 g"
  if (water) daily.push(`${water} nước`);
  if (salt) daily.push(`${salt} muối`);
  return daily.length ? `${base} Mỗi ngày: ${daily.join(', ')}.` : base;
}

/** prototype: thanh mỗi macro = phần năng lượng (Protein ×4, Carb ×4, Fat ×9) trên tổng, làm tròn %. */
export function macroBars(t: MyMacro): MacroBar[] {
  const total = t.protein * 4 + t.carb * 4 + t.fat * 9;
  const width = (g: number, k: number) => (total > 0 ? Math.round((g * k / total) * 100) : 0);
  return [
    { label: 'Protein', grams: `${formatNumber(t.protein, 1)} g`, width: width(t.protein, 4) },
    { label: 'Carb', grams: `${formatNumber(t.carb, 1)} g`, width: width(t.carb, 4) },
    { label: 'Fat', grams: `${formatNumber(t.fat, 1)} g`, width: width(t.fat, 9) },
  ];
}

/** prototype: "07:00–08:00"; bữa không có giờ ăn → chuỗi rỗng *(suy ra)*. */
export function mealTime(m: MyMeal): string {
  if (!m.startTime) return '';
  const hhmm = (t: string) => t.slice(0, 5);
  return m.endTime ? `${hhmm(m.startTime)}–${hhmm(m.endTime)}` : hhmm(m.startTime);
}

/** prototype: "80 gram", "2 quả" (số thập phân dấu phẩy). */
export function quantityText(i: MyMealItem): string {
  return `${formatNumber(i.quantity, 1)} ${UNIT_TEXT[i.unit]}`;
}

/**
 * prototype: "Khoảng 758 kcal, protein 51 g" / "Không tính vào macro trong ngày" — @BR-f11-hom-nay-lich-dinh-duong-022: câu "không tính" chỉ khi mọi món
 * đều không tính macro (`countsMacro` của server), không suy từ kcal (bữa tính macro vẫn có thể 0 kcal).
 */
export function mealNote(m: MyMeal): string {
  return m.items.every((i) => !i.countsMacro)
    ? 'Không tính vào macro trong ngày'
    : `Khoảng ${formatNumber(m.totals.kcal)} kcal, protein ${formatNumber(m.totals.protein)} g`;
}

/** @BR-f11-hom-nay-lich-dinh-duong-023: nhóm thực phẩm bổ sung theo thứ tự nhóm, kèm nhãn đầy đủ "{nhóm}, {ngày dùng}" trong `days`. */
export function supplementGroups(list: MySupplement[]): SupplementGroupView[] {
  return GROUP_ORDER
    .map((group) => ({ group, items: list.filter((s) => s.group === group) }))
    .filter((g) => g.items.length > 0)
    // @BR-f14-chinh-hanh-vi-nho-011: tech-design F11 "{nhóm}, {ngày}"
    .map((g) => ({ title: GROUP_TITLE[g.group], days: `${GROUP_TITLE[g.group]}, ${SCHEDULE_TEXT[g.items[0].schedule]}`, items: g.items }));
}
