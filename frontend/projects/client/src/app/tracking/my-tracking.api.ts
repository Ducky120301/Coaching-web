import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyCheckIn, MyCheckInValues, MySessionLog, MySessionLogSummary } from './my-tracking.models';

/**
 * @ADR-f12-nhat-ky-checkin-009 @ADR-f12-nhat-ky-checkin-002: nhật ký và check-in theo ngày (`yyyy-MM-dd`) — một request mỗi set (auto-save).
 * Không gửi studentId: server lấy từ token (NFR-f12-nhat-ky-checkin-001).
 */
@Injectable({ providedIn: 'root' })
export class MyTrackingApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly base = '/api/client/me';

  private url(path: string): string {
    return this.auth.apiUrl(`${this.base}${path}`);
  }

  sessionLog(date: string): Observable<MySessionLog> {
    return this.http.get<MySessionLog>(this.url(`/session-logs/${date}`));
  }

  saveSet(date: string, slot: number, setNumber: number, body: { kg: number | null; reps: number }): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(this.url(`/session-logs/${date}/exercises/${slot}/sets/${setNumber}`), body);
  }

  deleteSet(date: string, slot: number, setNumber: number): Observable<MySessionLogSummary> {
    return this.http.delete<MySessionLogSummary>(this.url(`/session-logs/${date}/exercises/${slot}/sets/${setNumber}`));
  }

  saveExercise(date: string, slot: number, body: { actualRir: string | null; note: string | null }): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(this.url(`/session-logs/${date}/exercises/${slot}`), body);
  }

  setStatus(date: string, status: 'Draft' | 'Completed' | 'Skipped'): Observable<MySessionLogSummary> {
    return this.http.put<MySessionLogSummary>(this.url(`/session-logs/${date}/status`), { status });
  }

  checkIn(date: string): Observable<MyCheckIn> {
    return this.http.get<MyCheckIn>(this.url(`/check-ins/${date}`));
  }

  saveCheckIn(date: string, body: MyCheckInValues & { note: string | null }): Observable<MyCheckIn> {
    return this.http.put<MyCheckIn>(this.url(`/check-ins/${date}`), body);
  }
}
