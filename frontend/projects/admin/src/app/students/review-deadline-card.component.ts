import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { StudentsApi } from './students.api';
import { StudentDetail } from './student.models';

/**
 * F09 — thẻ "Hạn review tuần" trên hồ sơ (AdHoSo) — *(suy ra)*, tech-design §3 UI "AdHoSo (thêm)"; style theo `.card` của hồ sơ (F02/F08).
 * @ADR-f09-review-tuan-010: hạn riêng = số ngày sau ngày cuối tuần (0–6) + giờ phút; bỏ hạn riêng → hạn mặc định.
 */
@Component({
  selector: 'app-review-deadline-card',
  template: `
    <section class="card" aria-labelledby="h-rd">
      <h2 id="h-rd">Hạn review tuần</h2>
      @if (student().reviewDeadline; as d) {
        <p>Riêng: {{ d.offsetDays }} ngày sau ngày cuối tuần, {{ d.time }}.</p>
      } @else {
        <p>Mặc định: 23:59 ngày cuối mỗi tuần phase.</p>
      }
      @if (editing()) {
        <div class="row">
          <label for="rd-days">Số ngày sau ngày cuối tuần</label>
          <select id="rd-days" (change)="days.set(+$any($event.target).value)">
            @for (n of dayOptions; track n) { <option [value]="n" [selected]="n === days()">{{ n }}</option> }
          </select>
          <label for="rd-time">Giờ</label>
          <input id="rd-time" type="time" [value]="time()" (input)="time.set($any($event.target).value)">
        </div>
        <div class="acts">
          <button type="button" class="save" [disabled]="busy()" (click)="save()">Lưu</button>
          <button type="button" class="cancel" [disabled]="busy()" (click)="cancel()">Huỷ</button>
          @if (student().reviewDeadline) {
            <button type="button" class="link-btn" [disabled]="busy()" (click)="clear()">Dùng hạn mặc định</button>
          }
        </div>
        @if (error()) { <p role="alert" class="err">{{ error() }}</p> }
      } @else {
        <button type="button" class="edit" (click)="start()">Đổi hạn</button>
      }
    </section>`,
  styles: [`
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-direction: column; gap: 12px; }
    h2 { margin: 0; font-size: 16px; font-weight: 600; }
    p { margin: 0; font-size: 14px; color: var(--ink2); }
    /* BUG-09: cột nhãn nhường chỗ (nhãn xuống dòng), cột ô ≥ 140px để ô giờ hiện đủ "11:59 PM" khi Chrome dùng locale 12 giờ */
    .row { display: grid; grid-template-columns: minmax(0, auto) minmax(140px, 1fr); gap: 8px 12px; align-items: center; font-size: 14px; }
    select, input { box-sizing: border-box; min-width: 0; height: 44px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); padding: 0 12px; font: inherit; font-size: 14px; }
    input[type="time"] { min-width: 140px; }
    .acts { display: flex; flex-wrap: wrap; gap: 12px; align-items: center; }
    .save, .edit { height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary); font: inherit;
      font-weight: 600; font-size: 14px; cursor: pointer; align-self: flex-start; }
    .cancel { height: 44px; padding: 0 20px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); font: inherit;
      font-weight: 600; font-size: 14px; cursor: pointer; }
    .save:disabled, .cancel:disabled, .link-btn:disabled { opacity: .6; cursor: default; }
    .link-btn { background: none; border: 0; padding: 0; color: var(--primary); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; text-decoration: underline; }
    .link-btn:hover { color: var(--linkHover); }
    .err { color: var(--alert); }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewDeadlineCardComponent {
  private readonly api = inject(StudentsApi);
  readonly student = input.required<StudentDetail>();
  /** Hồ sơ mới nhất sau khi lưu / bỏ hạn riêng (có `version` mới). */
  readonly changed = output<StudentDetail>();
  protected readonly dayOptions = [0, 1, 2, 3, 4, 5, 6]; // @BR-f09-review-tuan-055: 0–6 ngày
  readonly editing = signal(false);
  readonly busy = signal(false);
  readonly days = signal(0);
  readonly time = signal('23:59');
  readonly error = signal('');

  start(): void {
    const d = this.student().reviewDeadline;
    this.days.set(d?.offsetDays ?? 0);
    this.time.set(d?.time ?? '23:59');
    this.error.set('');
    this.editing.set(true);
  }

  cancel(): void {
    this.error.set('');
    this.editing.set(false);
  }

  // @BR-f09-review-tuan-055: lưu hạn riêng
  save(): void {
    const s = this.student();
    this.run(this.api.setReviewDeadline(s.id, { offsetDays: this.days(), time: this.time(), version: s.version }));
  }

  // @BR-f09-review-tuan-056: bỏ hạn riêng → hạn mặc định
  clear(): void {
    const s = this.student();
    this.run(this.api.clearReviewDeadline(s.id, s.version));
  }

  /** Lỗi → câu báo của server (ProblemDetails.title), 409 hồ sơ vừa đổi cũng hiện ở đây. */
  private run(request: Observable<StudentDetail>): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (s) => { this.busy.set(false); this.editing.set(false); this.changed.emit(s); },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(typeof e.error?.title === 'string' ? e.error.title : 'Chưa lưu được hạn review.');
      },
    });
  }
}
