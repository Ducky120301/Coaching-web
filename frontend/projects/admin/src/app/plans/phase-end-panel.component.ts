import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemCode, problemTitle } from '../exercises/exercises.api';
import { EndPhaseResult, PhaseListItem, formatDayMonth } from './plan.models';
import { PlansApi } from './plans.api';

type NextStart = 'today' | 'scheduled';

/** Số ngày từ <paramref name="from"/> tới <paramref name="to"/> trên DateOnly (không lệch múi giờ). */
function daysBetween(from: string, to: string): number {
  const utc = (d: string) => {
    const [y, m, day] = d.split('-').map(Number);
    return Date.UTC(y, m - 1, day);
  };
  return Math.round((utc(to) - utc(from)) / 86_400_000);
}

/**
 * @ADR-f06a-phat-hanh-vong-doi-013 @ADR-f06a-phat-hanh-vong-doi-010: panel "Kết thúc phase" ngay dưới dòng phase Đang chạy trên màn
 * Giáo án (*suy ra* — prototype không có). Không dùng window.confirm vì có thể phải chọn ngày bắt đầu của phase kế tiếp. Lựa chọn
 * kiểu nhãn radio của AdPhatHanh. Mọi kiểm tra ở server; câu báo hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-end-panel',
  template: `
    <section class="card" [attr.aria-labelledby]="headingId()">
      <h3 [id]="headingId()">Kết thúc {{ phase().name }}?</h3>
      <!-- @BR-f06a-phat-hanh-vong-doi-020 @BR-f06a-phat-hanh-vong-doi-022 -->
      <p class="lead">Ngày kết thúc thực tế là hôm nay {{ day(today()) }}. Phase đã kết thúc không mở lại được.</p>
      @if (next(); as n) {
        <!-- @BR-f06a-phat-hanh-vong-doi-024 -->
        <p class="lead">Phase kế tiếp {{ n.name }} đã tới ngày hẹn {{ day(n.startDate) }}.</p>
        @if (hasChoice()) {
          <!-- @BR-f06a-phat-hanh-vong-doi-025: chỉ hôm nay hoặc ngày đã hẹn -->
          <fieldset class="choices">
            <legend class="sr-only">Ngày bắt đầu của {{ n.name }}</legend>
            @for (o of options(); track o.key) {
              <label class="mode" [class.on]="nextStart() === o.key">
                <input type="radio" [name]="'next-start-' + phase().id" [checked]="nextStart() === o.key" (change)="nextStart.set(o.key)">
                <span><span class="m-title">{{ o.title }}</span><span class="m-desc">{{ o.description }}</span></span>
              </label>
            }
          </fieldset>
        }
      }
      <!-- @BR-f06a-phat-hanh-vong-doi-023 (OQ-07): lý do tuỳ chọn, tối đa 500 ký tự -->
      <label class="field">
        <span class="label">Lý do kết thúc (không bắt buộc)</span>
        <textarea rows="3" maxlength="500" [value]="reason()" [disabled]="busy()" (input)="onReason($event)"></textarea>
      </label>
      @if (error(); as e) {
        <p class="msg" role="alert">{{ e }}</p>
      }
      <div class="actions">
        <button type="button" class="primary" [disabled]="busy() || !version()" (click)="end()">Kết thúc phase</button>
        <button type="button" class="secondary" [disabled]="busy()" (click)="cancelled.emit()">Huỷ</button>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; flex: 1 1 100%; min-width: 0; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
      flex-direction: column; gap: 10px; }
    h3 { margin: 0; font-size: 15px; font-weight: 600; }
    .lead { margin: 0; font-size: 14px; color: var(--ink2); }
    .choices { margin: 0; padding: 0; border: 0; min-width: 0; display: flex; flex-direction: column; gap: 10px; }
    /* Nhãn lựa chọn — nguyên văn AdPhatHanh */
    .mode { display: flex; gap: 12px; align-items: flex-start; padding: 12px 14px; border-radius: 14px; cursor: pointer; font-size: 15px;
      border: 1px solid var(--line); }
    .mode.on { background: var(--soft); border: 1.5px solid var(--primary); }
    .mode input { width: 18px; height: 18px; accent-color: var(--primary); margin: 2px 0 0; }
    .m-title { display: block; font-weight: 600; }
    .m-desc { display: block; font-size: 13px; color: var(--ink2); }
    /* Ô lý do — kiểu input của màn Soạn (tech-design §3 UI) */
    .field { display: flex; flex-direction: column; gap: 6px; }
    .field .label { font-size: 13px; font-weight: 600; color: var(--ink2); }
    .field textarea { border: 1px solid var(--field); border-radius: 10px; padding: 11px 12px; font: inherit; font-size: 14px;
      color: var(--ink); background: var(--surface); resize: vertical; min-width: 0; }
    .field textarea::placeholder { color: var(--faint); }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .primary:disabled, .secondary:disabled { opacity: .6; cursor: default; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseEndPanelComponent implements OnInit {
  /** Phase Đang chạy cần kết thúc. */
  readonly phase = input.required<PhaseListItem>();
  /** Phase Đã lên lịch tới hẹn sớm nhất (màn Giáo án tính; null khi không có hoặc học viên đã kết thúc coaching — ADR-009). */
  readonly next = input<PhaseListItem | null>(null);
  /** Hôm nay theo giờ Việt Nam ("yyyy-MM-dd") lúc mở panel. */
  readonly today = input.required<string>();
  /** Kết thúc xong — phase vừa kết thúc + phase kế tiếp (server). */
  readonly ended = output<EndPhaseResult>();
  readonly cancelled = output<void>();

  private readonly api = inject(PlansApi);

  protected readonly version = signal<string | null>(null);
  protected readonly nextStart = signal<NextStart>('today');
  /** @BR-f06a-phat-hanh-vong-doi-023: lý do coach gõ (chưa trim). */
  protected readonly reason = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly headingId = computed(() => `h-end-${this.phase().id}`);
  // Hẹn đúng hôm nay thì hai lựa chọn trùng nhau — không hỏi
  protected readonly hasChoice = computed(() => {
    const n = this.next();
    return n !== null && n.startDate < this.today();
  });
  protected readonly options = computed(() => {
    const n = this.next();
    if (!n) return [];
    const days = daysBetween(n.startDate, this.today());
    const week = Math.floor(days / 7) + 1; // PhaseCalendar: tuần n từ start + 7(n-1)
    // PO chốt 2026-12-05: quá hẹn dưới 7 ngày thì nói rõ số ngày đã qua của tuần 1
    const kept = week === 1 ? `Học viên vẫn ở tuần 1, đã qua ${days} ngày.` : `Học viên vào thẳng tuần ${week}.`;
    return [
      { key: 'today' as const, title: `Bắt đầu hôm nay ${formatDayMonth(this.today())}`, description: 'Tuần 1 tính từ hôm nay.' },
      { key: 'scheduled' as const, title: `Giữ ngày đã hẹn ${formatDayMonth(n.startDate)}`, description: kept },
    ];
  });

  protected readonly day = formatDayMonth;

  ngOnInit(): void {
    void this.loadVersion();
  }

  // @BR-f06a-phat-hanh-vong-doi-019 @ADR-f06a-phat-hanh-vong-doi-010: một lần gọi — kết thúc + chạy phase kế tiếp trong một transaction
  protected async end(): Promise<void> {
    const version = this.version();
    if (!version || this.busy()) return;
    this.error.set(null);
    this.busy.set(true);
    try {
      this.ended.emit(await firstValueFrom(this.api.endPhase(this.phase().id, {
        version,
        nextStart: this.hasChoice() ? this.nextStart() : null,
        reason: this.reason().trim() || null, // @BR-f06a-phat-hanh-vong-doi-023: rỗng → không ghi lý do
      })));
    } catch (error) {
      this.error.set(problemTitle(error, 'Không kết thúc được phase. Vui lòng thử lại.'));
      // Final review M1: 409 do phase đổi ở nơi khác → nạp lại version để lần bấm sau dùng version mới (giữ nguyên câu báo của server)
      if (problemCode(error) === 'phase.version_conflict' || problemCode(error) === 'phase.conflict') await this.loadVersion();
    } finally {
      this.busy.set(false);
    }
  }

  protected onReason(event: Event): void {
    this.reason.set((event.target as HTMLTextAreaElement).value);
  }

  /** Dòng danh sách không có version — đọc phase lúc mở panel. */
  private async loadVersion(): Promise<void> {
    try {
      this.version.set((await firstValueFrom(this.api.getPhase(this.phase().id))).version);
    } catch {
      this.error.set('Không tải được phase. Vui lòng thử lại.');
    }
  }
}
