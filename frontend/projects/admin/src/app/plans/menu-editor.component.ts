import {
  ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, input, model, output, signal,
} from '@angular/core';
import { FOOD_GROUPS, FoodListItem, groupLabel, unitLabel } from '../foods/food.models';
import { swapQuantity } from './food-swap';
import { diffMenu, restoreOriginal } from './menu-diff';
import { dayTotals, formatMacro, itemAmounts, mealTotals } from './nutrition-math';
import { FoodGroupCode, Macro, MealItemModel, MealModel, MenuModel } from './plan.models';

/** Lựa chọn cuối select thực phẩm (prototype: "✕ Không chọn (xoá dòng này)"). */
export const NO_FOOD = '__none';
export const NEED_QUANTITY = 'Nhập lượng cho món mới.';

/** Nút "Thêm món:" của prototype — 5 nhóm có macro chính, theo thứ tự prototype. */
const ADD_GROUPS: readonly FoodGroupCode[] = ['Protein', 'Carb', 'Fat', 'Fruit', 'Vegetable'];
const QUANTITY = /^\d+(?:[.,]\d*)?$/;

const perOf = (f: FoodListItem): Macro | null =>
  f.kcal === null ? null : { kcal: f.kcal, carb: f.carb ?? 0, fat: f.fat ?? 0, protein: f.protein ?? 0 };

/** "150" / "1,5" / "1," (đang gõ) → số; chữ khác → null (ô để trống, server chặn khi lưu — BR-011, 012). */
function parseQuantity(text: string): number | null {
  const t = text.trim();
  return QUANTITY.test(t) ? Number(t.replace(',', '.')) : null;
}

/** Tab "Dinh dưỡng" — thực đơn theo bữa (prototype AdSoanGiaoAn nhánh isDD; phần suy ra theo tech-design §3 UI, OQ-21). */
@Component({
  selector: 'app-menu-editor',
  templateUrl: './menu-editor.component.html',
  styleUrl: './menu-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MenuEditorComponent {
  readonly meals = model.required<MealModel[]>();
  readonly original = input<MenuModel | null>(null);
  readonly foods = input.required<FoodListItem[]>();
  readonly disabled = input(false);
  /** @ADR-f05b-thuc-don-chi-tieu-006: phase-editor chép thực đơn thành bản gốc, gửi `pinOriginalMenu: true` khi Lưu nháp. */
  readonly pinRequested = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  protected readonly addGroups = ADD_GROUPS;
  protected readonly noFood = NO_FOOD;
  protected readonly needQuantityText = NEED_QUANTITY;
  protected readonly groupLabel = groupLabel;
  protected readonly unitLabel = unitLabel;
  protected readonly format = formatMacro;
  protected readonly amounts = itemAmounts;
  protected readonly mealTotals = mealTotals;
  /** Dòng vừa đổi món mà lượng không tự tính được (BR-022). */
  protected readonly needQuantity = signal<{ meal: number; item: number } | null>(null);

  // @BR-f05b-thuc-don-chi-tieu-017: KPI = tổng ngày; @BR-f05b-thuc-don-chi-tieu-018: chỉ làm tròn khi trình bày
  protected readonly kpis = computed(() => {
    const t = dayTotals(this.meals());
    return [
      { key: 'carb', label: 'Carb', value: formatMacro(t.carb), unit: 'g' },
      { key: 'fat', label: 'Fat', value: formatMacro(t.fat), unit: 'g' },
      { key: 'protein', label: 'Protein', value: formatMacro(t.protein), unit: 'g' },
      { key: 'kcal', label: 'Calo', value: formatMacro(t.kcal), unit: 'kcal' },
    ];
  });
  protected readonly dayTotal = computed(() => dayTotals(this.meals()));

  // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026 (@ADR-f05b-thuc-don-chi-tieu-007)
  protected readonly diff = computed(() => diffMenu(this.meals(), this.original()));
  // @BR-f05b-thuc-don-chi-tieu-027: tắt khi chưa có gốc hoặc đang giống hệt gốc (tính cả bữa bị xoá — OQ-22)
  protected readonly canRestore = computed(() => this.original() !== null && !this.diff().identical);

  // @BR-f05b-thuc-don-chi-tieu-008: chỉ thực phẩm đang không ẩn được thêm/đổi sang
  private readonly visible = computed(() => {
    const byGroup = new Map<FoodGroupCode, FoodListItem[]>();
    for (const f of this.foods()) {
      if (f.isHidden) continue;
      byGroup.set(f.group, [...(byGroup.get(f.group) ?? []), f]);
    }
    return byGroup;
  });
  private readonly foodById = computed(() => new Map(this.foods().map((f) => [f.id, f])));

  /** Optgroup cùng nhóm với món trước, rồi các nhóm khác (BR-022 cho đổi khác nhóm); món hiện tại luôn có (BR-010). */
  protected optionGroups(item: MealItemModel): { label: string; options: { id: string; name: string }[] }[] {
    const visible = this.visible();
    const order = [item.group, ...FOOD_GROUPS.map((g) => g.value).filter((g) => g !== item.group)];
    const groups = order.map((g) => ({ label: groupLabel(g), options: (visible.get(g) ?? []).map((f) => ({ id: f.id, name: f.id === item.foodId ? item.name : f.name })) }));
    // @BR-f05b-thuc-don-chi-tieu-010: món đang chọn hiện tên bản chụp, không lấy tên sống của thư viện
    if (!groups[0].options.some((o) => o.id === item.foodId)) groups[0].options.unshift({ id: item.foodId, name: item.name });
    return groups.filter((g) => g.options.length > 0);
  }

  protected firstOf(group: FoodGroupCode): FoodListItem | undefined {
    return this.visible().get(group)?.[0];
  }

  protected showQuantity(q: number | null): string {
    return q === null ? '' : `${q}`.replace('.', ',');
  }

  /**
   * "món thêm" (prototype): món không nối với món gốc nào và bị đánh dấu khác gốc. @BR-f05b-thuc-don-chi-tieu-025: món thêm lại
   * giống hệt gốc (khớp ở bước 2 của diff, ví dụ Hạnh nhân) không phải món thêm.
   */
  protected isExtra(item: MealItemModel, m: number, i: number): boolean {
    return !item.originalItemId && this.diff().itemDiffers[m]?.[i] === true;
  }

  protected tag(item: MealItemModel, m: number, i: number): string {
    return groupLabel(item.group) + (this.isExtra(item, m, i) ? ', món thêm' : '');
  }

  protected pin(): void {
    this.pinRequested.emit();
  }

  // @BR-f05b-thuc-don-chi-tieu-027
  protected restore(): void {
    const original = this.original();
    if (!original) return;
    this.meals.set(restoreOriginal(original));
    this.needQuantity.set(null);
  }

  // @BR-f05b-thuc-don-chi-tieu-001: một thực đơn chung; bữa mới chưa có giờ ăn, chưa có món (BR-007)
  protected addMeal(): void {
    this.edit((meals) => {
      meals.push({ name: `Bữa ${meals.length + 1}`, startTime: null, endTime: null, items: [] });
    });
  }

  protected renameMeal(m: number, name: string): void {
    this.edit((meals) => {
      meals[m].name = name;
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-003: ô trống → null; chỉ có giờ kết thúc và thứ tự do server kiểm (BR-003, 004)
  protected setTime(m: number, field: 'startTime' | 'endTime', value: string): void {
    this.edit((meals) => {
      meals[m][field] = value || null;
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-005
  protected moveMeal(m: number, delta: number): void {
    this.edit((meals) => {
      const target = m + delta;
      if (target < 0 || target >= meals.length) return;
      [meals[m], meals[target]] = [meals[target], meals[m]];
      // @BR-f05b-thuc-don-chi-tieu-022: lời nhắc nhập lượng đi theo dòng của nó
      this.needQuantity.update((n) => (n && (n.meal === m || n.meal === target) ? { ...n, meal: n.meal === m ? target : m } : n));
    });
  }

  protected removeMeal(m: number): void {
    const name = this.meals()[m].name;
    if (!window.confirm(`Xoá ${name}? Các món trong bữa cũng bị xoá.`)) return;
    this.edit((meals) => {
      meals.splice(m, 1);
    });
    this.needQuantity.set(null);
  }

  // @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm được thêm nhiều lần; gram bắt đầu 100, đơn vị đếm bắt đầu 1 (prototype)
  protected addItem(m: number, group: FoodGroupCode): void {
    const f = this.firstOf(group);
    if (!f) return;
    this.edit((meals) => {
      meals[m].items.push({ foodId: f.id, name: f.name, group: f.group, unit: f.unit, per: perOf(f), quantity: f.unit === 'Gram' ? 100 : 1 });
    });
  }

  // @BR-f05b-thuc-don-chi-tieu-006
  protected moveItem(m: number, i: number, delta: number): void {
    this.edit((meals) => {
      const items = meals[m].items;
      const target = i + delta;
      if (target < 0 || target >= items.length) return;
      [items[i], items[target]] = [items[target], items[i]];
      this.needQuantity.update((n) =>
        n?.meal === m && (n.item === i || n.item === target) ? { meal: m, item: n.item === i ? target : i } : n);
    });
  }

  protected removeItem(m: number, i: number): void {
    this.edit((meals) => {
      meals[m].items.splice(i, 1);
    });
    this.needQuantity.set(null);
  }

  protected setQuantity(m: number, i: number, text: string): void {
    const quantity = parseQuantity(text);
    this.edit((meals) => {
      meals[m].items[i].quantity = quantity;
    });
    const need = this.needQuantity();
    if (quantity !== null && need?.meal === m && need.item === i) this.needQuantity.set(null);
  }

  /**
   * @BR-f05b-thuc-don-chi-tieu-019 @BR-f05b-thuc-don-chi-tieu-020 @BR-f05b-thuc-don-chi-tieu-021 @BR-f05b-thuc-don-chi-tieu-022
   * Đổi món: dòng mới (bỏ `id` → server chụp lại thư viện, BR-010), giữ `originalItemId` để so gốc (ADR-008);
   * lượng tự tính hoặc để trống + focus + "Nhập lượng cho món mới.".
   */
  protected swap(m: number, i: number, foodId: string): void {
    if (foodId === NO_FOOD) {
      this.removeItem(m, i);
      return;
    }
    const f = this.foodById().get(foodId);
    const old = this.meals()[m].items[i];
    if (!f || f.id === old.foodId) return;
    const per = perOf(f);
    const quantity = old.quantity === null ? null : swapQuantity(old, old.quantity, { group: f.group, unit: f.unit, per });
    this.edit((meals) => {
      meals[m].items[i] = {
        originalItemId: old.originalItemId ?? null, foodId: f.id, name: f.name, group: f.group, unit: f.unit, per, quantity,
      };
    });
    if (quantity !== null) {
      this.needQuantity.set(null);
      return;
    }
    this.needQuantity.set({ meal: m, item: i });
    afterNextRender(() => {
      this.host.nativeElement.querySelector<HTMLInputElement>(`input[data-meal="${m}"][data-item="${i}"]`)?.focus();
    }, { injector: this.injector });
  }

  private edit(fn: (meals: MealModel[]) => void): void {
    const meals = structuredClone(this.meals());
    fn(meals);
    this.meals.set(meals);
  }
}
