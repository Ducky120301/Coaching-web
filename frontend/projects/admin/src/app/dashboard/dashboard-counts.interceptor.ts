import { HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { DashboardGroupsStore } from './dashboard-groups.store';

/**
 * BUG-01 @BR-f14-chinh-hanh-vi-nho-015: lệnh ghi thành công ở /api/admin (tạo học viên, kết thúc coaching, mở review…)
 * có thể đổi số đếm nhóm việc → báo store để rail tải lại.
 */
export const dashboardCountsInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.method === 'GET' || !req.url.includes('/api/admin/')) return next(req);
  const store = inject(DashboardGroupsStore);
  return next(req).pipe(tap((e) => { if (e instanceof HttpResponse) store.invalidate(); }));
};
