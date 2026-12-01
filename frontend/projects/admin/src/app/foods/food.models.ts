/** 6 nhóm cố định (@BR-f04-thu-vien-thuc-pham-003) — tên enum của API. */
export type FoodGroup = 'Protein' | 'Carb' | 'Fat' | 'Fruit' | 'Vegetable' | 'Other';
/** 5 đơn vị cố định (@BR-f04-thu-vien-thuc-pham-004) — tên enum của API. */
export type FoodUnit = 'Gram' | 'Piece' | 'Scoop' | 'Spoon' | 'Teaspoon';

export const FOOD_GROUPS: readonly { value: FoodGroup; label: string }[] = [
  { value: 'Protein', label: 'Đạm' },
  { value: 'Carb', label: 'Tinh bột' },
  { value: 'Fat', label: 'Chất béo' },
  { value: 'Fruit', label: 'Trái cây' },
  { value: 'Vegetable', label: 'Rau' },
  { value: 'Other', label: 'Khác' },
];

export const FOOD_UNITS: readonly { value: FoodUnit; label: string }[] = [
  { value: 'Gram', label: 'gram' },
  { value: 'Piece', label: 'quả' },
  { value: 'Scoop', label: 'scoop' },
  { value: 'Spoon', label: 'muỗng' },
  { value: 'Teaspoon', label: 'thìa' },
];

export function groupLabel(group: string): string {
  return FOOD_GROUPS.find((g) => g.value === group)?.label ?? group;
}

export function unitLabel(unit: string): string {
  return FOOD_UNITS.find((u) => u.value === unit)?.label ?? unit;
}

/** @BR-f04-thu-vien-thuc-pham-005: gram → số liệu trong 100g; đơn vị khác → trong 1 đơn vị. */
export function basisLabel(unit: string): string {
  return unit === 'Gram' ? '100g' : `1 ${unitLabel(unit)}`;
}

/** GET /api/admin/foods — sắp theo tên; số liệu null = không tính macro (@BR-f04-thu-vien-thuc-pham-007). */
export interface FoodListItem {
  id: string;
  name: string;
  group: FoodGroup;
  unit: FoodUnit;
  kcal: number | null;
  carb: number | null;
  fat: number | null;
  protein: number | null;
  isHidden: boolean;
}

/** GET/POST/PUT /api/admin/foods/{id} (FoodDetailDto) — thêm `version` (@BR-f04-thu-vien-thuc-pham-014). */
export interface FoodDetail extends FoodListItem {
  version: string;
}

export interface FoodFilter {
  q?: string;
  group?: FoodGroup | null;
  /** true = chỉ thực phẩm đã ẩn (@BR-f04-thu-vien-thuc-pham-008). */
  hidden?: boolean;
}

/** Body POST /api/admin/foods; PUT thêm `version`. */
export interface SaveFoodBody {
  name: string;
  group: FoodGroup;
  unit: FoodUnit;
  kcal: number | null;
  carb: number | null;
  fat: number | null;
  protein: number | null;
  version?: string;
}
