import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '@coaching/shared';
import { Observable } from 'rxjs';
import { FoodDetail, FoodFilter, FoodListItem, SaveFoodBody } from './food.models';

@Injectable({ providedIn: 'root' })
export class FoodsApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  private url(path = ''): string {
    return this.auth.apiUrl(`/api/admin/foods${path}`);
  }

  /** Tìm không dấu ở server (@BR-f04-thu-vien-thuc-pham-010); lọc kết hợp (@BR-f04-thu-vien-thuc-pham-011). */
  list(filter: FoodFilter = {}): Observable<FoodListItem[]> {
    let params = new HttpParams();
    const q = filter.q?.trim();
    if (q) params = params.set('q', q);
    if (filter.group) params = params.set('group', filter.group);
    if (filter.hidden) params = params.set('hidden', 'true');
    return this.http.get<FoodListItem[]>(this.url(), { params });
  }

  get(id: string): Observable<FoodDetail> {
    return this.http.get<FoodDetail>(this.url(`/${id}`));
  }

  create(body: SaveFoodBody): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(), body);
  }

  update(id: string, body: SaveFoodBody): Observable<FoodDetail> {
    return this.http.put<FoodDetail>(this.url(`/${id}`), body);
  }

  hide(id: string): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(`/${id}/hide`), {});
  }

  unhide(id: string): Observable<FoodDetail> {
    return this.http.post<FoodDetail>(this.url(`/${id}/unhide`), {});
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`/${id}`));
  }
}
