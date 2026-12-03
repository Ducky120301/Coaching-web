import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { SUPPLEMENT_GROUPS, SupplementGroupCode, SupplementModel } from './plan.models';

type TextField = 'name' | 'dose' | 'timing';

/** @BR-f05b-thuc-don-chi-tieu-034: nối các nhóm theo thứ tự SUPPLEMENT_GROUPS, giữ thứ tự coach sắp trong nhóm. */
function ordered(list: SupplementModel[]): SupplementModel[] {
  return SUPPLEMENT_GROUPS.flatMap((g) => list.filter((s) => s.group === g.code));
}

/** Section "Thực phẩm bổ sung" của tab Dinh dưỡng — suy ra (OQ-21), khung nhóm theo `__CLIENT__.suppGroups` (HvDinhDuong). */
@Component({
  selector: 'app-supplements-editor',
  templateUrl: './supplements-editor.component.html',
  styleUrl: './supplements-editor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupplementsEditorComponent {
  readonly supplements = model.required<SupplementModel[]>();
  readonly disabled = input(false);

  // @BR-f05b-thuc-don-chi-tieu-030 @BR-f05b-thuc-don-chi-tieu-032 @BR-f05b-thuc-don-chi-tieu-033
  protected readonly groups = computed(() =>
    SUPPLEMENT_GROUPS.map((g) => ({ ...g, rows: this.supplements().filter((s) => s.group === g.code) })));

  protected add(group: SupplementGroupCode): void {
    this.edit(group, (rows) => rows.push({ name: '', dose: null, group, timing: null }));
  }

  // @BR-f05b-thuc-don-chi-tieu-028 @BR-f05b-thuc-don-chi-tieu-029 @BR-f05b-thuc-don-chi-tieu-031: độ dài do maxlength + server kiểm
  protected set(group: SupplementGroupCode, row: number, field: TextField, value: string): void {
    this.edit(group, (rows) => {
      rows[row] = field === 'name' ? { ...rows[row], name: value } : { ...rows[row], [field]: value.trim() ? value : null };
    });
  }

  protected move(group: SupplementGroupCode, row: number, delta: number): void {
    this.edit(group, (rows) => {
      const target = row + delta;
      if (target < 0 || target >= rows.length) return;
      [rows[row], rows[target]] = [rows[target], rows[row]];
    });
  }

  protected remove(group: SupplementGroupCode, row: number): void {
    this.edit(group, (rows) => rows.splice(row, 1));
  }

  private edit(group: SupplementGroupCode, fn: (rows: SupplementModel[]) => void): void {
    const list = ordered(this.supplements());
    const rows = list.filter((s) => s.group === group);
    fn(rows);
    this.supplements.set(SUPPLEMENT_GROUPS.flatMap((g) => (g.code === group ? rows : list.filter((s) => s.group === g.code))));
  }
}
