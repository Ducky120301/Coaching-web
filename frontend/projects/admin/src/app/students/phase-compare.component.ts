import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { METRIC_LABEL, changeText, lowerFirst, metricValue, ratio, volumeKg } from './progress-format';
import { ComparisonRow, MetricCode, PhaseProgress } from './student.models';

/**
 * Tab "So sánh phase" — nguyên văn template isSoSanh của prototype AdHoSo (@BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027): chênh lệch
 * tuyệt đối kèm đơn vị, % volume theo bài, hai tỉ lệ buổi hoàn thành; KHÔNG nhãn đánh giá ("Giữ ổn định" bỏ theo spec §5).
 */
@Component({
  selector: 'app-phase-compare',
  template: `
    <section>
      @if (status() === 'loading') {
        <h2>So sánh phase</h2>
        <p class="empty" role="status">Đang tải…</p>
      } @else if (status() === 'failed') {
        <h2>So sánh phase</h2>
        <p class="empty" role="status">Không tải được dữ liệu so sánh. Chọn lại phase ở tab Tổng quan để thử lại.</p>
      } @else if (progress(); as p) {
        @if (p.previous; as prev) {
          <h2>So sánh {{ lower(prev.name) }} và {{ lower(p.phase.name) }}</h2>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th scope="col">Chỉ số</th>
                  <th scope="col">{{ prev.name }} ({{ prev.weeks }} tuần)</th>
                  <th scope="col">{{ p.summary.name }} ({{ p.summary.startedWeeks }}/{{ p.summary.weeks }} tuần)</th>
                  <th scope="col">Thay đổi</th>
                </tr>
              </thead>
              <tbody>
                @for (row of metricRows(); track row.code) {
                  <tr>
                    <th scope="row">{{ labelOf(row.code) }}</th>
                    <td>{{ value(codeOf(row), row.previous) }}</td>
                    <td>{{ value(codeOf(row), row.current) }}</td>
                    <td class="change">{{ change(row.change, row.unit) }}</td>
                  </tr>
                }
                @for (row of volumeRows(); track row.exerciseId) {
                  <tr>
                    <th scope="row">Volume {{ row.name }} / tuần</th>
                    <td>{{ kg(row.previous) }}</td>
                    <td>{{ kg(row.current) }}</td>
                    <td class="change">{{ change(row.change, row.unit) }}</td>
                  </tr>
                }
                <tr>
                  <th scope="row">Buổi hoàn thành</th>
                  <td>{{ ratio(prev.sessions) }}</td>
                  <td>{{ ratio(p.summary.sessions) }}</td>
                  <td class="change">{{ ratio(prev.sessions) }} → {{ ratio(p.summary.sessions) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
        } @else {
          <h2>So sánh phase</h2>
          <p class="empty">{{ p.phase.name }} là phase đầu tiên, chưa có phase trước để so sánh.</p>
        }
      } @else {
        <h2>So sánh phase</h2>
        <p class="empty">Chưa có phase đang chạy hoặc đã kết thúc để so sánh.</p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 640px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    tbody th { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); text-align: left; font-weight: 500; }
    td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    td.change { color: var(--ok); font-weight: 600; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseCompareComponent {
  readonly progress = input.required<PhaseProgress | null>();
  readonly status = input<'ready' | 'loading' | 'failed'>('ready');

  protected readonly value = metricValue;
  protected labelOf(code: ComparisonRow['code']): string {
    return METRIC_LABEL[code as MetricCode];
  }

  protected codeOf(row: ComparisonRow): MetricCode {
    return row.code as MetricCode;
  }

  protected readonly change = changeText;
  protected readonly ratio = ratio;
  protected readonly kg = volumeKg;
  protected readonly lower = lowerFirst;
  protected readonly metricRows = computed<ComparisonRow[]>(() => (this.progress()?.comparison ?? []).filter((r) => r.code !== 'volume'));
  protected readonly volumeRows = computed<ComparisonRow[]>(() => (this.progress()?.comparison ?? []).filter((r) => r.code === 'volume'));
}
