import { Injectable, inject, signal } from '@angular/core';
import { Subject, Subscription } from 'rxjs';
import { DashboardApi } from './dashboard.api';
import { DashboardGroup } from './dashboard.models';

/**
 * Số đếm nhóm việc — rail (AdminShell) luôn hiện mục con theo prototype Admin-Dashboard.
 * @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: ngoài /dashboard rail tự tải số không lọc; dashboard ghi đè sau mỗi lần tải của nó.
 * BUG-01: rail tải lại mỗi lần điều hướng ra ngoài /dashboard và sau mỗi thay đổi dữ liệu (`invalidate()`) — không cần F5.
 * Tải lỗi → giữ số cũ (lần đầu: `groups()` null, rail hiện đủ 7 nhóm, không kèm số).
 */
@Injectable({ providedIn: 'root' })
export class DashboardGroupsStore {
  private readonly api = inject(DashboardApi);
  private pending?: Subscription;
  private readonly stale = new Subject<void>();
  readonly groups = signal<DashboardGroup[] | null>(null);
  /** Phát khi dữ liệu admin vừa đổi — rail quyết định tải lại (ngoài /dashboard). */
  readonly invalidated$ = this.stale.asObservable();

  invalidate(): void {
    this.stale.next();
  }

  /** Tải số không lọc; lần tải mới huỷ lần đang chờ. */
  refresh(): void {
    this.pending?.unsubscribe();
    this.pending = this.api.get({ q: '', status: 'all', phase: 'all', group: 'all' }).subscribe({
      next: (d) => this.groups.set(d.groups),
      error: () => undefined,
    });
  }

  /** Số của dashboard (sau tìm / lọc) — thắng lần tải không lọc đang chờ. */
  publish(groups: DashboardGroup[]): void {
    this.pending?.unsubscribe();
    this.pending = undefined;
    this.groups.set(groups);
  }
}
