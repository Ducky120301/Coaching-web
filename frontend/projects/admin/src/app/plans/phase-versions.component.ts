import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { PhaseStatus, PhaseVersionItem, versionChip, versionLineRest } from './plan.models';
import { PlansApi } from './plans.api';

/**
 * @ADR-f06b-phien-ban-giao-an-007: khối "Phiên bản giáo án" ở tab Tổng quan của màn Soạn (phase đã từng chạy) — nguyên văn section h-pb của prototype
 * AdPhatHanh: card, tiêu đề, câu dẫn, danh sách mới → cũ, mỗi dòng một câu + chip trạng thái. Nạp lại khi phaseId / version của phase đổi (lưu, huỷ).
 */
@Component({
  selector: 'app-phase-versions',
  imports: [StatusBadgeComponent],
  template: `
    <section class="card" aria-labelledby="h-pb">
      <h2 id="h-pb">{{ title() }}</h2>
      <p class="lead">Chỉnh phần chưa diễn ra bằng phiên bản mới có ngày hiệu lực. Các buổi đã ghi giữ chỉ tiêu cũ.</p>
      @if (failed()) {
        <p class="msg" role="alert">Không tải được các phiên bản. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
      }
      @if (items(); as list) {
        @if (list.length === 0) {
          <p class="empty">Phase chưa có phiên bản nào.</p>
        } @else {
          <ol>
            @for (v of list; track v.id) {
              <li [class.now]="v.status === 'applied' || v.status === 'pending'">
                <span class="text"><strong>Bản {{ v.number }}</strong>{{ rest(v) }}</span>
                <dbx-status-badge [tone]="chip(v).tone">{{ chip(v).label }}</dbx-status-badge>
              </li>
            }
          </ol>
        }
      }
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    /* Nguyên văn AdPhatHanh section h-pb */
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex;
      flex-direction: column; gap: 10px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 700; font-size: 24px; }
    .lead { margin: 0; font-size: 13px; color: var(--muted); }
    ol { margin: 0; padding: 0; list-style: none; display: flex; flex-direction: column; gap: 8px; }
    li { border: 1px solid var(--line); border-radius: 12px; padding: 10px 12px; font-size: 14px; color: var(--ink2); display: flex;
      flex-wrap: wrap; gap: 8px; align-items: flex-start; justify-content: space-between; }
    li.now { border: 0; background: var(--soft); color: var(--ink); }
    .text { flex: 1 1 240px; min-width: 0; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    /* Câu báo + "Tải lại" — kiểu màn Soạn */
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseVersionsComponent {
  readonly phaseId = input.required<string>();
  readonly phaseName = input.required<string>();
  readonly phaseStatus = input.required<PhaseStatus>();
  /** rowversion của phase — tạo / sửa / huỷ phiên bản đổi version → nạp lại. */
  readonly version = input.required<string>();

  private readonly api = inject(PlansApi);

  protected readonly items = signal<PhaseVersionItem[] | null>(null);
  protected readonly failed = signal(false);
  protected chip(v: PhaseVersionItem) {
    return versionChip(v.status, this.phaseStatus());
  }

  protected readonly rest = versionLineRest;
  // prototype: "Phiên bản giáo án phase 2 đang chạy"; phase Kết thúc (suy ra): "… đã kết thúc"
  protected readonly title = computed(() =>
    `Phiên bản giáo án ${this.phaseName()} ${this.phaseStatus() === 'Ended' ? 'đã kết thúc' : 'đang chạy'}`);

  constructor() {
    effect(() => {
      this.phaseId();
      this.version();
      untracked(() => void this.load());
    });
  }

  /** Lần nạp mới nhất — kết quả của lần cũ về muộn thì bỏ (final review F06b T7-1). */
  private request = 0;

  protected async load(): Promise<void> {
    const request = ++this.request;
    try {
      const items = await firstValueFrom(this.api.listVersions(this.phaseId()));
      if (request !== this.request) return;
      this.items.set(items);
      this.failed.set(false);
    } catch {
      if (request !== this.request) return;
      this.items.set(null);
      this.failed.set(true);
    }
  }
}
