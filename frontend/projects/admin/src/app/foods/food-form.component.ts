import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { FOOD_GROUPS, FOOD_UNITS, FoodDetail, FoodGroup, FoodUnit, SaveFoodBody, basisLabel } from './food.models';
import { FoodsApi } from './foods.api';
import { NutritionProblem, formatNutritionInput, parseNutrition } from './nutrition-format';

/** Câu 409 phiên bản nguyên văn tech-design (@BR-f04-thu-vien-thuc-pham-014). */
export const VERSION_CONFLICT = 'Thực phẩm vừa được sửa ở nơi khác. Tải lại để xem bản mới nhất.';
export const FIX_FIELDS = 'Có ô chưa đúng. Sửa các ô được đánh dấu đỏ.';
export const PARTIAL_NUTRITION = 'Nhập đủ cả 4 số liệu hoặc để trống cả 4.';

const NUTRIENTS = ['kcal', 'carb', 'fat', 'protein'] as const;
type Nutrient = (typeof NUTRIENTS)[number];
type FieldKey = 'name' | 'group' | 'unit' | Nutrient;
type Values = Record<FieldKey, string>;
type Errors = Partial<Record<FieldKey | 'nutrition', string>>;

const EMPTY: Values = { name: '', group: '', unit: '', kcal: '', carb: '', fat: '', protein: '' };

const NUMBER_ERROR: Record<NutritionProblem, string> = {
  invalid: 'Nhập một số, VD: 2,6.',
  negative: 'Số liệu không được âm.',
  precision: 'Tối đa 2 chữ số thập phân.',
};

/** Lỗi 400 của API → ô/khối hiển thị `title` (BR-001, 003–007). */
const FIELD_BY_CODE: Record<string, FieldKey | 'nutrition'> = {
  'food.name_required': 'name',
  'food.name_too_long': 'name',
  'food.group_required': 'group',
  'food.unit_required': 'unit',
  'food.nutrition_negative': 'nutrition',
  'food.nutrition_precision': 'nutrition',
  'food.nutrition_incomplete': 'nutrition',
  'food.nutrition_too_large': 'nutrition',
};

/**
 * Thêm thực phẩm (thu-vien/thuc-pham/moi) / Sửa thực phẩm (thu-vien/thuc-pham/:id/sua) — kiểu form AdTaoHoSo như F03
 * (prototype chưa có màn này). Số liệu nhập chữ "2,6"/"2.6", gửi API số; trống cả 4 → null (@BR-f04-thu-vien-thuc-pham-007).
 */
@Component({
  selector: 'app-food-form',
  imports: [RouterLink],
  templateUrl: './food-form.component.html',
  styleUrl: './food-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FoodFormComponent implements OnInit {
  /** Route data: 'create' | 'edit'. */
  readonly mode = input<'create' | 'edit'>('create');
  /** Route param `:id` (chế độ sửa). */
  readonly id = input<string>();

  private readonly api = inject(FoodsApi);
  private readonly router = inject(Router);

  protected readonly groups = FOOD_GROUPS;
  protected readonly units = FOOD_UNITS;
  protected readonly values = signal<Values>({ ...EMPTY });
  protected readonly errors = signal<Errors>({});
  protected readonly loaded = signal<FoodDetail | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly saving = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly conflict = signal(false);
  protected readonly hiddenDuplicateId = signal<string | null>(null);
  protected readonly versionConflict = VERSION_CONFLICT;

  protected readonly isEdit = computed(() => this.mode() === 'edit');
  protected readonly title = computed(() => (this.isEdit() ? 'Sửa thực phẩm' : 'Thêm thực phẩm'));
  /** @BR-f04-thu-vien-thuc-pham-005: số liệu trên 100g (gram) hoặc trên 1 đơn vị. */
  protected readonly nutritionTitle = computed(() => {
    const unit = this.values().unit;
    return unit ? `Dinh dưỡng trên ${basisLabel(unit)}` : 'Dinh dưỡng';
  });

  async ngOnInit(): Promise<void> {
    if (!this.isEdit()) return;
    try {
      this.fill(await firstValueFrom(this.api.get(this.id()!)));
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected setValue(key: FieldKey, value: string): void {
    this.values.set({ ...this.values(), [key]: value });
    const errors = this.errors();
    const isNutrient = (NUTRIENTS as readonly string[]).includes(key);
    if (errors[key] || (isNutrient && errors.nutrition)) {
      const rest = { ...errors };
      delete rest[key];
      if (isNutrient) delete rest.nutrition;
      this.errors.set(rest);
    }
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving() || (this.isEdit() && !this.loaded())) return;
    const body = this.toBody();
    if (!body) return;
    this.saving.set(true);
    this.message.set(null);
    this.conflict.set(false);
    this.hiddenDuplicateId.set(null);
    try {
      const current = this.loaded();
      await firstValueFrom(current
        ? this.api.update(current.id, { ...body, version: current.version })
        : this.api.create(body));
      await this.router.navigateByUrl('/thu-vien/thuc-pham');
    } catch (error) {
      this.showError(error);
    } finally {
      this.saving.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-002: trùng thực phẩm đang ẩn → bỏ ẩn thực phẩm đó rồi về thư viện
  protected async unhideDuplicate(): Promise<void> {
    const id = this.hiddenDuplicateId();
    if (!id || this.saving()) return;
    this.saving.set(true);
    try {
      await firstValueFrom(this.api.unhide(id));
      await this.router.navigateByUrl('/thu-vien/thuc-pham');
    } catch (error) {
      this.hiddenDuplicateId.set(null);
      this.message.set(problemTitle(error, 'Không bỏ ẩn được thực phẩm. Vui lòng thử lại.'));
    } finally {
      this.saving.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-014: tải bản mới nhất (bỏ phần đang sửa)
  protected async reload(): Promise<void> {
    try {
      this.fill(await firstValueFrom(this.api.get(this.id()!)));
      this.conflict.set(false);
      this.message.set(null);
    } catch {
      this.message.set('Không tải được thực phẩm. Vui lòng thử lại.');
    }
  }

  private fill(d: FoodDetail): void {
    this.loaded.set(d);
    this.values.set({
      name: d.name,
      group: d.group,
      unit: d.unit,
      kcal: formatNutritionInput(d.kcal),
      carb: formatNutritionInput(d.carb),
      fat: formatNutritionInput(d.fat),
      protein: formatNutritionInput(d.protein),
    });
    this.errors.set({});
  }

  /** FE kiểm bắt buộc, định dạng số và "đủ 4 hoặc trống 4"; Domain kiểm lại (BR-001, 003–007). */
  private toBody(): SaveFoodBody | null {
    const v = this.values();
    const errors: Errors = {};
    const name = v.name.trim();
    if (!name) errors.name = 'Nhập tên thực phẩm.';
    if (!v.group) errors.group = 'Chọn nhóm.';
    if (!v.unit) errors.unit = 'Chọn đơn vị tính.';
    const numbers: Partial<Record<Nutrient, number | null>> = {};
    for (const key of NUTRIENTS) {
      const parsed = parseNutrition(v[key]);
      if (typeof parsed === 'string') errors[key] = NUMBER_ERROR[parsed];
      else numbers[key] = parsed;
    }
    if (NUTRIENTS.every((k) => k in numbers)) {
      const filled = NUTRIENTS.filter((k) => numbers[k] !== null).length;
      if (filled > 0 && filled < NUTRIENTS.length) errors.nutrition = PARTIAL_NUTRITION;
    }
    this.errors.set(errors);
    if (Object.keys(errors).length > 0) {
      this.message.set(FIX_FIELDS);
      this.hiddenDuplicateId.set(null);
      this.conflict.set(false);
      return null;
    }
    return {
      name,
      group: v.group as FoodGroup,
      unit: v.unit as FoodUnit,
      kcal: numbers.kcal ?? null,
      carb: numbers.carb ?? null,
      fat: numbers.fat ?? null,
      protein: numbers.protein ?? null,
    };
  }

  private showError(error: unknown): void {
    const code = problemCode(error);
    if (code === 'food.version_conflict') {
      this.conflict.set(true);
      return;
    }
    const title = problemTitle(error, 'Không lưu được thực phẩm. Vui lòng thử lại.');
    if (code === 'food.duplicate') {
      const hidden = (error as { error?: { hiddenFoodId?: unknown } }).error?.hiddenFoodId;
      this.hiddenDuplicateId.set(typeof hidden === 'string' ? hidden : null);
      this.message.set(typeof hidden === 'string' ? `${title} Thực phẩm đó đang ẩn.` : title);
      return;
    }
    const field = code ? FIELD_BY_CODE[code] : undefined;
    if (field) {
      this.errors.set({ ...this.errors(), [field]: title });
      this.message.set(FIX_FIELDS);
      return;
    }
    this.message.set(title);
  }
}
