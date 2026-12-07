import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { Dashboard, DashboardFilter } from './dashboard.models';

/** GET /api/admin/dashboard — chỉ gửi tham số khác mặc định ("all", từ khoá trống). */
@Injectable({ providedIn: 'root' })
export class DashboardApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  get(filter: DashboardFilter): Observable<Dashboard> {
    let params = new HttpParams();
    const q = filter.q.trim();
    if (q) params = params.set('q', q);
    if (filter.status !== 'all') params = params.set('status', filter.status);
    if (filter.phase !== 'all') params = params.set('phase', filter.phase);
    if (filter.group !== 'all') params = params.set('group', filter.group);
    return this.http.get<Dashboard>(this.auth.apiUrl('/api/admin/dashboard'), { params });
  }
}
