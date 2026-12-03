import { ChangeDetectionStrategy, Component, input, linkedSignal, model, output, signal } from '@angular/core';
import { CHECKIN_METRICS, CheckInMetricCode, TargetsModel } from './plan.models';
import { TargetField, formatTarget, parseTarget } from './target-text';

export type TargetsField = TargetField | 'weight';
type Texts = Record<TargetsField, string>;

interface FieldDef { key: TargetsField; id: string; label: string; placeholder: string; }
// Prototype AdSoanGiaoAn nhánh isCI: id st / sl / kgm; "Nước", "Muối" là suy ra (OQ-21)
const FIELDS: readonly FieldDef[] = [
  { key: 'steps', id: 'st', label: 'Chỉ tiêu bước mỗi ngày', placeholder: 'Vd: 10.000–12.000' },
  { key: 'sleep', id: 'sl', label: 'Giấc ngủ', placeholder: 'Vd: Từ 7 giờ' },
  { key: 'weight', id: 'kgm', label: 'Cân nặng', placeholder: 'Vd: Giảm 0,2–0,3 kg/tuần' },
  { key: 'water', id: 'nuoc', label: 'Nước', placeholder: 'Vd: 3 lít' },
  { key: 'salt', id: 'muoi', label: 'Muối', placeholder: 'Vd: Từ 5 gram' },
];

/** Tab "Check-in và chỉ tiêu" (prototype AdSoanGiaoAn nhánh isCI). Đọc/viết chữ chỉ tiêu bằng target-text.ts (Task 6: đọc chữ + kiểm luật số BR-036…041 cùng câu báo với server, nhận cả '-' thường giữa hai số); server kiểm lại BR-035…046. */
@Component({
  selector: 'app-targets-editor',
  templateUrl: './targets-editor.component.html',
  styleUrl: './targets-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TargetsEditorComponent {
  readonly targets = model.required<TargetsModel>();
  readonly checkInMetrics = model.required<CheckInMetricCode[]>();
  readonly disabled = input(false);
  /** Lỗi `target.*` của server theo `extensions.field`. */
  readonly serverErrors = input<Partial<Record<TargetsField, string>>>({});
  /** false khi còn ô chữ không đọc được → phase-editor chặn "Lưu nháp". */
  readonly valid = output<boolean>();

  protected readonly fields = FIELDS;
  protected readonly metrics = CHECKIN_METRICS;
  private readonly parseErrors = signal<Partial<Record<TargetField, string>>>({});

  /** Chữ trong ô: ô đang lỗi giữ chữ coach gõ; ô khác viết lại từ model theo đúng mẫu (formatTarget). */
  protected readonly texts = linkedSignal<{ t: TargetsModel; e: Partial<Record<TargetField, string>> }, Texts>({
    source: () => ({ t: this.targets(), e: this.parseErrors() }),
    computation: ({ t, e }, previous) => {
      const text = (f: TargetField) => (e[f] !== undefined && previous ? previous.value[f] : formatTarget(f, t[f]));
      return { steps: text('steps'), sleep: text('sleep'), water: text('water'), salt: text('salt'), weight: t.weight ?? '' };
    },
  });

  protected errorFor(key: TargetsField): string | undefined {
    return (key === 'weight' ? undefined : this.parseErrors()[key]) ?? this.serverErrors()[key];
  }

  protected onChange(key: TargetsField, value: string): void {
    if (key === 'weight') {
      // @BR-f05b-thuc-don-chi-tieu-042: chữ tự do (maxlength 200, server kiểm lại); @BR-f05b-thuc-don-chi-tieu-035: trống = không đặt
      this.targets.set({ ...this.targets(), weight: value.trim() || null });
      return;
    }
    // @BR-f05b-thuc-don-chi-tieu-036 … 041: đọc "8000", "10.000–12.000", "Từ 7 giờ", "2,5 lít"; chữ khác → lỗi dưới ô
    const parsed = parseTarget(key, value);
    this.texts.update((t) => ({ ...t, [key]: value }));
    const errors = { ...this.parseErrors() };
    if (parsed.ok) {
      delete errors[key];
      this.parseErrors.set(errors);
      this.targets.set({ ...this.targets(), [key]: parsed.value });
    } else {
      errors[key] = parsed.error;
      this.parseErrors.set(errors);
    }
    this.valid.emit(Object.keys(errors).length === 0);
  }

  // @BR-f05b-thuc-don-chi-tieu-043: tập con (có thể rỗng), giữ thứ tự cố định CHECKIN_METRICS
  protected toggle(code: CheckInMetricCode, checked: boolean): void {
    const chosen = new Set(this.checkInMetrics());
    if (checked) chosen.add(code);
    else chosen.delete(code);
    this.checkInMetrics.set(CHECKIN_METRICS.filter((m) => chosen.has(m.code)).map((m) => m.code));
  }
}
