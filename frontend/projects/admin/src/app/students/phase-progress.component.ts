import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { PhaseListItem } from '../plans/plan.models';
import { METRIC_LABEL, METRIC_ORDER, lowerFirst, metricTarget, metricValue, perWeek } from './progress-format';
import { MetricCode, PhaseProgress, ProgressMetric, ProgressWeek } from './student.models';

/**
 * Khối "Chỉ tiêu và thực tế {phase}" của tab Tổng quan — nguyên văn section h-ss của prototype AdHoSo (@BR-f08-dashboard-tien-do-023
 * @BR-f08-dashboard-tien-do-024 @BR-f08-dashboard-tien-do-025). Số liệu do API tính (NFR-f08-dashboard-tien-do-004); dòng "n/m ngày" suy ra từ BR-020.
 */
@Component({
  selector: 'app-phase-progress',
  template: `
    <section aria-labelledby="h-ss">
      <div class="head">
        <h2 id="h-ss">Chỉ tiêu và thực tế {{ lower(title()) }}</h2>
        @if (phases().length > 1) {
          <label class="pick">Phase
            <select (change)="selected.emit($any($event.target).value)">
              @for (p of phases(); track p.id) {
                <option [value]="p.id" [selected]="p.id === (selectedId() ?? progress().phase.id)">{{ p.name }}</option>
              }
            </select>
          </label>
        }
      </div>
      @if (failed()) {
        <p class="empty" role="status">Không tải được chỉ tiêu và thực tế. <button type="button" class="link-btn" (click)="retry.emit()">Thử lại</button></p>
      } @else if (loading()) {
        <p class="empty" role="status">Đang tải…</p>
      } @else if (lastWeek(); as last) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Chỉ số</th>
                <th scope="col">Chỉ tiêu</th>
                @for (w of progress().weeks; track w.number) {
                  <th scope="col" [class.now]="w.partial">Tuần {{ w.number }}</th>
                }
                @if (progress().previous; as prev) {
                  <th scope="col">TB {{ lower(prev.name) }}</th>
                }
              </tr>
            </thead>
            <tbody>
              <tr>
                <th scope="row">Buổi tập</th>
                <td class="goal">{{ last.sessions.planned }} buổi/tuần</td>
                @for (w of progress().weeks; track w.number) {
                  <td [class.now]="w.partial">{{ w.sessions.completed }}</td>
                }
                @if (progress().previous; as prev) {
                  <td class="goal">{{ perWeek(prev.sessions, prev.startedWeeks) }}</td>
                }
              </tr>
              @for (code of codes(); track code) {
                <tr>
                  <th scope="row">{{ label[code] }}</th>
                  <td class="goal">{{ targetOf(last, code) }}</td>
                  @for (w of progress().weeks; track w.number) {
                    <td [class.now]="w.partial">{{ value(code, metric(w, code)?.average ?? null) }} <span class="days">{{ metric(w, code)?.days ?? 0 }}/{{ w.daysPassed }} ngày</span></td>
                  }
                  @if (progress().previous; as prev) {
                    <td class="goal">{{ value(code, previousAverage(code)) }}</td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p class="empty">Phase chưa bắt đầu tuần nào.</p>
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    section { display: flex; flex-direction: column; gap: 10px; }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .pick { display: flex; align-items: center; gap: 8px; font-size: 14px; color: var(--muted); }
    select { height: 40px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 12px;
      font: inherit; font-size: 14px; }
    .table-wrap { overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 560px; border-collapse: collapse; font-size: 14px; font-variant-numeric: tabular-nums; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    thead th.now { color: var(--primary); }
    tbody th { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); text-align: left; font-weight: 500; }
    td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    td.goal { color: var(--ink2); }
    td.now { font-weight: 600; }
    .days { display: block; font-size: 12px; font-weight: 400; color: var(--muted); }
    .link-btn { border: 0; background: transparent; padding: 0; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer;
      text-decoration: underline; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseProgressComponent {
  readonly progress = input.required<PhaseProgress>();
  /** Phase Đang chạy / Đã kết thúc của học viên — chọn phase khác. */
  readonly phases = input<PhaseListItem[]>([]);
  readonly selected = output<string>();
  /** Phase coach đã chọn (có thể chưa tải xong / tải lỗi) — ô chọn bám theo đây, không theo progress(). */
  readonly selectedId = input<string | null>(null);
  readonly loading = input(false);
  readonly failed = input(false);
  readonly retry = output<void>();

  protected readonly label = METRIC_LABEL;
  protected readonly value = metricValue;
  protected readonly perWeek = perWeek;
  protected readonly lower = lowerFirst;
  /** @BR-f14-chinh-hanh-vi-nho-017 @ADR-f14-chinh-hanh-vi-nho-010: tên theo phase coach vừa chọn, không theo số liệu đã tải. */
  protected readonly title = computed(() => {
    const id = this.selectedId();
    return this.phases().find((p) => p.id === id)?.name ?? this.progress().phase.name;
  });
  protected readonly lastWeek = computed(() => this.progress().weeks.at(-1) ?? null);
  /** @BR-f08-dashboard-tien-do-025: chỉ chỉ số phase theo dõi (hợp mọi tuần, theo thứ tự hiển thị). */
  protected readonly codes = computed(() => {
    const present = new Set(this.progress().weeks.flatMap((w) => w.metrics.map((m) => m.code)));
    return METRIC_ORDER.filter((code) => present.has(code));
  });

  protected metric(week: ProgressWeek, code: MetricCode): ProgressMetric | null {
    return week.metrics.find((m) => m.code === code) ?? null;
  }

  protected targetOf(week: ProgressWeek, code: MetricCode): string {
    const m = this.metric(week, code);
    return m ? metricTarget(m) : '—';
  }

  protected previousAverage(code: MetricCode): number | null {
    return this.progress().previous?.averages.find((m) => m.code === code)?.average ?? null;
  }
}
