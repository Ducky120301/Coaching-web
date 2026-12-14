import { ChangeDetectionStrategy, Component, inject, input, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { pickEntry } from './review-format';
import { ReviewApi } from './review.api';

/** @ADR-f09-review-tuan-012: /hoc-vien/:id/review → review cần xử lý; không có review → câu trống *(suy ra)*. */
@Component({
  selector: 'app-review-entry',
  template: `@if (empty()) { <h1>Review tuần</h1><p class="sub">Học viên chưa nộp review nào.</p> }
    @if (failed()) { <p role="alert" class="err">Chưa tải được review.</p> }`,
  styles: [`
    :host { display: flex; flex-direction: column; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 40px) 48px; }
    h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 46px; line-height: 1.05; }
    @media (max-width: 879.98px) { h1 { font-size: 38px; } }
    .sub { margin: 6px 0 0; font-size: 15px; color: var(--ink2); }
    .err { margin: 0; color: var(--alert); font-size: 14px; }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewEntryComponent implements OnInit {
  private readonly api = inject(ReviewApi);
  private readonly router = inject(Router);

  readonly id = input.required<string>();
  readonly empty = signal(false);
  readonly failed = signal(false);

  ngOnInit(): void {
    const id = this.id();
    this.api.list(id).subscribe({
      next: (weeks) => {
        const target = pickEntry(weeks);
        if (target) this.router.navigate(['/hoc-vien', id, 'review', target.phaseId, target.week], { replaceUrl: true });
        else this.empty.set(true);
      },
      error: () => this.failed.set(true),
    });
  }
}
