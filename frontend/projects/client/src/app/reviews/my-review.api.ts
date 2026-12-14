import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyPhaseConclusion, MyReview, MyReviewBody, MyReviewList } from './my-review.models';

/**
 * @ADR-f09-review-tuan-008: review tuần của học viên đang đăng nhập — không gửi studentId, server lấy từ token (NFR-f09-review-tuan-001).
 * GET không đánh dấu đã xem.
 */
@Injectable({ providedIn: 'root' })
export class MyReviewApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(path = ''): string {
    return this.auth.apiUrl(`/api/client/me/reviews${path}`);
  }

  list(): Observable<MyReviewList> {
    return this.http.get<MyReviewList>(this.url());
  }

  /** Kết luận các phase đã kết thúc (F10, @ADR-f10-chuyen-phase-007) — hiện cùng phản hồi trên Tiến độ. */
  phaseConclusions(): Observable<MyPhaseConclusion[]> {
    return this.http.get<MyPhaseConclusion[]>(this.auth.apiUrl('/api/client/me/phase-conclusions'));
  }

  get(phaseId: string, week: number): Observable<MyReview> {
    return this.http.get<MyReview>(this.url(`/${phaseId}/${week}`));
  }

  saveDraft(phaseId: string, week: number, body: MyReviewBody): Observable<MyReview> {
    return this.http.put<MyReview>(this.url(`/${phaseId}/${week}/draft`), body);
  }

  submit(phaseId: string, week: number, body: MyReviewBody & { basedOn: number }): Observable<MyReview> {
    return this.http.post<MyReview>(this.url(`/${phaseId}/${week}/submissions`), body);
  }
}
