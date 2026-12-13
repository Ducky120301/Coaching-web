import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyNutrition } from '../plan/my-plan.models';
import { formatNumber } from '../plan/plan-format';
import { leadText, macroBars, mealNote, mealTime, quantityText, supplementGroups } from './nutrition.models';

/**
 * HV06 "Dinh dưỡng" (prototype HvDinhDuong) — /dinh-duong. Một thực đơn dùng chung mọi ngày nên không có tab loại ngày (prototype `tabs: []`).
 * Số liệu do server tính theo phiên bản hiệu lực (@BR-f11-hom-nay-lich-dinh-duong-005, @BR-f11-hom-nay-lich-dinh-duong-022); web chỉ định dạng.
 */
@Component({
  selector: 'app-nutrition-page',
  templateUrl: './nutrition-page.component.html',
  styleUrl: './nutrition-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NutritionPageComponent {
  private readonly api = inject(MyPlanApi);

  protected readonly data = signal<MyNutrition | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly lead = computed(() => {
    const d = this.data();
    return d?.phase ? leadText(d) : null;
  });
  protected readonly bars = computed(() => {
    const t = this.data()?.totals;
    return t ? macroBars(t) : [];
  });
  protected readonly kcal = computed(() => {
    const t = this.data()?.totals;
    return t ? formatNumber(t.kcal) : '';
  });
  protected readonly groups = computed(() => supplementGroups(this.data()?.supplements ?? []));

  protected readonly mealTime = mealTime;
  protected readonly mealNote = mealNote;
  protected readonly quantityText = quantityText;

  constructor() {
    this.api.nutrition().subscribe({
      next: (d) => this.data.set(d),
      error: () => this.error.set('Không tải được dinh dưỡng. Thử lại sau.'), // *(suy ra)*
    });
  }
}
