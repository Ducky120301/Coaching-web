import { Injectable, inject, signal } from '@angular/core';
import { DashboardApi } from './dashboard.api';
import { DashboardGroup } from './dashboard.models';

/**
 * Số đếm nhóm việc — rail (AdminShell) luôn hiện mục con theo prototype Admin-Dashboard.
 * @BR-f14-chinh-hanh-vi-nho-015 @ADR-f14-chinh-hanh-vi-nho-009: rail tự tải số không lọc một lần khi chưa có; dashboard ghi đè sau mỗi lần tải của nó.
 */
@Injectable({ providedIn: 'root' })
export class DashboardGroupsStore {
  private readonly api = inject(DashboardApi);
  private loading = false;
  readonly groups = signal<DashboardGroup[] | null>(null);
  readonly failed = signal(false);

  ensureLoaded(): void {
    if (this.groups() || this.loading) return;
    this.loading = true;
    this.api.get({ q: '', status: 'all', phase: 'all', group: 'all' }).subscribe({
      next: (d) => {
        this.loading = false;
        this.failed.set(false);
        // dashboard có thể đã ghi số của nó trong lúc chờ → không đè
        if (!this.groups()) this.groups.set(d.groups);
      },
      error: () => {
        this.loading = false;
        this.failed.set(true);
      },
    });
  }
}
