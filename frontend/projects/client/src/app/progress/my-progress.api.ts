import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { MyProgress } from './my-progress.models';

/** @ADR-f13-tien-do-hoc-vien-001: trang Tiến độ của học viên đang đăng nhập — không gửi studentId (NFR-f13-tien-do-hoc-vien-001). */
@Injectable({ providedIn: 'root' })
export class MyProgressApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  get(): Observable<MyProgress> {
    return this.http.get<MyProgress>(this.auth.apiUrl('/api/client/me/progress'));
  }
}
