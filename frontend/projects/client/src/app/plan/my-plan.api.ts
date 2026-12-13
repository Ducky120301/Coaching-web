import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyNutrition, MyToday, MyWeek } from './my-plan.models';

/**
 * @ADR-f11-hom-nay-lich-dinh-duong-007: API web học viên (`/api/client/me/*`). Không bao giờ gửi studentId — server lấy học viên từ token
 * (NFR-f11-hom-nay-lich-dinh-duong-001).
 */
@Injectable({ providedIn: 'root' })
export class MyPlanApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  today(): Observable<MyToday> {
    return this.http.get<MyToday>(this.auth.apiUrl('/api/client/me/today'));
  }

  week(phaseId: string, week: number): Observable<MyWeek> {
    return this.http.get<MyWeek>(this.auth.apiUrl(`/api/client/me/phases/${encodeURIComponent(phaseId)}/weeks/${week}`));
  }

  nutrition(): Observable<MyNutrition> {
    return this.http.get<MyNutrition>(this.auth.apiUrl('/api/client/me/nutrition'));
  }

  move(phaseId: string, from: string, to: string): Observable<void> {
    return this.http.post<void>(this.auth.apiUrl(`/api/client/me/phases/${encodeURIComponent(phaseId)}/session-moves`), { from, to });
  }
}
