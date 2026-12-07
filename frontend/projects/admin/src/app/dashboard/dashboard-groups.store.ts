import { Injectable, signal } from '@angular/core';
import { DashboardGroup } from './dashboard.models';

/** Số đếm nhóm việc của lần xem dashboard gần nhất — rail (AdminShell) hiện mục con theo prototype Admin-Dashboard. */
@Injectable({ providedIn: 'root' })
export class DashboardGroupsStore {
  readonly groups = signal<DashboardGroup[] | null>(null);
}
