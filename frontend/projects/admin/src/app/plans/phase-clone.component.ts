import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { StatusBadgeComponent } from '@coaching/shared';
import { Subject, catchError, debounceTime, firstValueFrom, map, merge, of, switchMap } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import {
  CLONE_RESULT_LIMIT, PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseSearchItem, formatDateRange, phaseEndDate,
} from './plan.models';
import { PlansApi } from './plans.api';

/**
 * @ADR-f05c-nhan-ban-phase-009: panel "Nhân bản phase cũ" trên màn Giáo án của học viên đích (*suy ra* — prototype không có màn
 * này, OQ-09). Tìm phase nguồn của mọi học viên (debounce 300 ms), chọn một dòng, nhập ngày bắt đầu, "Nhân bản" → mở trình soạn
 * phase nháp vừa tạo. Mọi kiểm tra nghiệp vụ ở server; câu báo lỗi hiện nguyên văn.
 */
@Component({
  selector: 'app-phase-clone',
  imports: [StatusBadgeComponent],
  template: `
    <section class="card" aria-labelledby="h-clone">
      <h2 id="h-clone">Nhân bản phase cũ</h2>
      <p class="intro">Chọn một phase đã soạn của bất kỳ học viên nào. Bản nhân bản là phase nháp mới của {{ studentName() }}, giữ đủ buổi tập, thực đơn và chỉ tiêu.</p>

      <div class="field">
        <label for="cl-q">Tìm theo tên phase hoặc tên học viên</label>
        <input id="cl-q" class="ctl" type="search" placeholder="Vd: PPL, Nguyễn Văn An" autocomplete="off"
          [value]="query()" (input)="onSearch($any($event.target).value)">
      </div>

      @if (failed()) {
        <p class="msg" role="alert">Không tải được danh sách phase. <button type="button" class="reload" (click)="reload()">Tải lại</button></p>
      } @else if (results(); as list) {
        @if (list.length === 0) {
          <p class="empty">Không tìm thấy phase nào.</p>
        } @else {
          <ul class="results" role="listbox" aria-label="Phase nguồn">
            @for (p of shown(); track p.phaseId) {
              <li role="option" class="option" tabindex="0" [attr.data-phase-id]="p.phaseId"
                [attr.aria-selected]="p.phaseId === selected()?.phaseId" [class.selected]="p.phaseId === selected()?.phaseId"
                (click)="select(p)" (keydown.enter)="select(p)" (keydown.space)="$event.preventDefault(); select(p)">
                <div class="info">
                  <span class="pname">{{ p.phaseName }}</span>
                  <span class="meta num">{{ p.studentName }} · {{ range(p) }} · {{ p.weeks }} tuần</span>
                </div>
                <dbx-status-badge [tone]="statusTone[p.status]" [dense]="true">{{ statusLabel[p.status] }}</dbx-status-badge>
              </li>
            }
          </ul>
          @if (list.length > limit) {
            <p class="more">Có {{ list.length }} phase. Gõ từ khoá để thu hẹp kết quả.</p>
          }
        }
      }

      <div class="field">
        <label for="cl-start">Ngày bắt đầu</label>
        <input id="cl-start" class="ctl date" type="date" [value]="startDate()" (input)="startDate.set($any($event.target).value)">
        @if (preview(); as text) {
          <p class="hint num">Phase nháp mới: {{ text }}</p>
        }
      </div>

      @if (error(); as e) {
        <p class="msg" role="alert">{{ e }}</p>
      }
      <div class="actions">
        <button type="button" class="primary" [disabled]="!selected() || busy()" (click)="clone()">Nhân bản</button>
        <button type="button" class="secondary" [disabled]="busy()" (click)="cancelled.emit()">Huỷ</button>
      </div>
    </section>
  `,
  styles: `
    :host { display: block; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 16px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; line-height: 1; letter-spacing: -.01em; }
    .intro { margin: 0; font-size: 14px; line-height: 1.5; color: var(--ink2); }
    .field { display: flex; flex-direction: column; gap: 6px; }
    label { font-size: 14px; font-weight: 600; }
    .ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
      font: inherit; font-size: 15px; box-sizing: border-box; width: 100%; }
    .ctl::placeholder { color: var(--faint); }
    .date { max-width: 240px; }
    .results { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 8px; max-height: 360px; overflow-y: auto; }
    .option { border: 1px solid var(--line); border-radius: 12px; padding: 12px 14px; display: flex; flex-wrap: wrap; align-items: center; gap: 12px;
      background: var(--surface); cursor: pointer; }
    .option:hover { background: var(--rowHover); }
    .option.selected { border-color: var(--primary); background: var(--soft); }
    .option:focus-visible { outline: 2px solid var(--primary); outline-offset: 2px; }
    .info { flex: 1 1 220px; min-width: 0; display: flex; flex-direction: column; gap: 4px; }
    .pname { font-size: 15px; font-weight: 600; color: var(--ink); }
    .meta, .more, .hint { margin: 0; font-size: 13px; color: var(--muted); }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .primary:disabled, .secondary:disabled { opacity: .6; cursor: default; }
    @media (max-width: 879.98px) { .date { max-width: none; } }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseCloneComponent {
  /** Học viên đích (route `:id` của màn Giáo án). */
  readonly studentId = input.required<string>();
  readonly studentName = input.required<string>();
  /** "Huỷ" — màn Giáo án đóng panel. */
  readonly cancelled = output<void>();

  private readonly api = inject(PlansApi);
  private readonly router = inject(Router);
  private readonly typed$ = new Subject<string>();
  private readonly reload$ = new Subject<void>();

  protected readonly query = signal('');
  protected readonly results = signal<PhaseSearchItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly selected = signal<PhaseSearchItem | null>(null);
  protected readonly startDate = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly limit = CLONE_RESULT_LIMIT;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly statusTone = PHASE_STATUS_TONE;
  // @ADR-f05c-nhan-ban-phase-005: server không phân trang — panel chỉ vẽ 50 dòng đầu
  protected readonly shown = computed(() => (this.results() ?? []).slice(0, CLONE_RESULT_LIMIT));
  // BR-f05c-nhan-ban-phase-014 (Task 1): số tuần lấy từ phase nguồn; cùng công thức PhaseCalendar.EndDate
  protected readonly preview = computed(() => {
    const source = this.selected();
    const start = this.startDate();
    return source && start ? `${formatDateRange(start, phaseEndDate(start, source.weeks))} · ${source.weeks} tuần` : null;
  });

  constructor() {
    // @ADR-f05c-nhan-ban-phase-009: mở panel → tìm ngay với từ khoá trống (OQ-03); gõ → chờ 300 ms; switchMap bỏ phản hồi cũ
    merge(of(''), this.typed$.pipe(debounceTime(300)), this.reload$.pipe(map(() => this.query())))
      .pipe(
        switchMap((q) => this.api.searchPhases(q).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((list) => {
        this.results.set(list);
        this.failed.set(list === null);
        // @ADR-f05c-nhan-ban-phase-005: giữ lựa chọn chỉ khi phase đó còn trong các dòng đang vẽ — ngoài 50 dòng là ẩn, bỏ chọn
        const current = this.selected();
        if (current && !this.shown().some((p) => p.phaseId === current.phaseId)) this.selected.set(null);
      });
  }

  protected onSearch(value: string): void {
    this.query.set(value);
    this.typed$.next(value);
  }

  protected reload(): void {
    this.reload$.next();
  }

  protected select(p: PhaseSearchItem): void {
    this.selected.set(p);
    this.error.set(null);
  }

  protected range(p: PhaseSearchItem): string {
    return formatDateRange(p.startDate, p.endDate);
  }

  // @ADR-f05c-nhan-ban-phase-009: kiểm học viên đích / ngày / chồng ngày ở server (Task 1), câu báo nguyên văn qua problemTitle
  protected async clone(): Promise<void> {
    const source = this.selected();
    if (!source) return;
    this.error.set(null);
    this.busy.set(true);
    try {
      const created = await firstValueFrom(this.api.clonePhase(this.studentId(), {
        sourcePhaseId: source.phaseId,
        startDate: this.startDate() || null,
      }));
      await this.router.navigate(['/hoc-vien', this.studentId(), 'giao-an', created.id]);
    } catch (error) {
      this.error.set(problemTitle(error, 'Không nhân bản được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }
}
