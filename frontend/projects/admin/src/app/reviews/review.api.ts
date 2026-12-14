import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { AdminReview, AdminReviewWeek, LinkMark, RespondBody } from './review.models';

/** F09 AD06 — @ADR-f09-review-tuan-006 (viewed là lệnh riêng). */
@Injectable({ providedIn: 'root' })
export class ReviewApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(studentId: string, path = ''): string {
    return this.auth.apiUrl(`/api/admin/students/${studentId}/reviews${path}`);
  }

  list(studentId: string): Observable<AdminReviewWeek[]> {
    return this.http.get<AdminReviewWeek[]>(this.url(studentId));
  }

  get(studentId: string, phaseId: string, week: number, number?: number): Observable<AdminReview> {
    return this.http.get<AdminReview>(this.url(studentId, `/${phaseId}/${week}`), number ? { params: { number } } : {});
  }

  viewed(studentId: string, phaseId: string, week: number, number: number): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/viewed`), { number });
  }

  respond(studentId: string, phaseId: string, week: number, body: RespondBody): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/response`), body);
  }

  moreInfo(studentId: string, phaseId: string, week: number, body: { number: number; items: string[] }): Observable<AdminReview> {
    return this.http.post<AdminReview>(this.url(studentId, `/${phaseId}/${week}/more-info`), body);
  }

  markLink(studentId: string, phaseId: string, week: number, body: { number: number; key: string; mark: Exclude<LinkMark, 'Unchecked'> }): Observable<AdminReview> {
    return this.http.put<AdminReview>(this.url(studentId, `/${phaseId}/${week}/links`), body);
  }
}
