import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { basisLabel, groupLabel, unitLabel } from './food.models';
import { FoodsApi } from './foods.api';

describe('FoodsApi', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    return { api: TestBed.inject(FoodsApi), http: TestBed.inject(HttpTestingController) };
  }

  // @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011: tìm/lọc ở server, chỉ gửi điều kiện đã chọn
  it('lists without parameters by default and sends only the filters that are set', () => {
    const { api, http } = setup();
    api.list().subscribe();
    http.expectOne((r) => r.url === '/api/admin/foods' && r.params.keys().length === 0).flush([]);

    api.list({ q: '  uc ga ', group: 'Protein', hidden: false }).subscribe();
    const req = http.expectOne((r) => r.url === '/api/admin/foods' && r.params.keys().length > 0);
    expect(req.request.params.get('q')).toBe('uc ga');
    expect(req.request.params.get('group')).toBe('Protein');
    expect(req.request.params.has('hidden')).toBe(false);
    req.flush([]);

    api.list({ q: '   ', group: null, hidden: true }).subscribe();
    const hidden = http.expectOne((r) => r.url === '/api/admin/foods' && r.params.has('hidden'));
    expect(hidden.request.params.keys()).toEqual(['hidden']);
    expect(hidden.request.params.get('hidden')).toBe('true');
    hidden.flush([]);
  });

  it('calls the contract routes for get, create, update, hide, unhide and delete', () => {
    const { api, http } = setup();
    const body = { name: 'Ức gà (cân sống)', group: 'Protein' as const, unit: 'Gram' as const, kcal: 120, carb: 0, fat: 2.6, protein: 22.5 };

    api.get('f1').subscribe();
    http.expectOne({ method: 'GET', url: '/api/admin/foods/f1' });
    api.create(body).subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/foods' }).request.body).toEqual(body);
    api.update('f1', { ...body, version: 'AAAAAAAAB9E=' }).subscribe();
    expect(http.expectOne({ method: 'PUT', url: '/api/admin/foods/f1' }).request.body).toEqual({ ...body, version: 'AAAAAAAAB9E=' });
    api.hide('f1').subscribe();
    expect(http.expectOne({ method: 'POST', url: '/api/admin/foods/f1/hide' }).request.body).toEqual({});
    api.unhide('f1').subscribe();
    http.expectOne({ method: 'POST', url: '/api/admin/foods/f1/unhide' });
    api.remove('f1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/admin/foods/f1' });
  });
});

// @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @BR-f04-thu-vien-thuc-pham-005: nhãn nhóm, đơn vị, cơ sở số liệu
describe('food labels', () => {
  it('names the 6 groups and 5 units in Vietnamese', () => {
    expect(['Protein', 'Carb', 'Fat', 'Fruit', 'Vegetable', 'Other'].map(groupLabel))
      .toEqual(['Đạm', 'Tinh bột', 'Chất béo', 'Trái cây', 'Rau', 'Khác']);
    expect(['Gram', 'Piece', 'Scoop', 'Spoon', 'Teaspoon'].map(unitLabel)).toEqual(['gram', 'quả', 'scoop', 'muỗng', 'thìa']);
  });

  it('reads nutrition per 100g for gram foods and per 1 unit otherwise', () => {
    expect(['Gram', 'Piece', 'Scoop', 'Spoon', 'Teaspoon'].map(basisLabel)).toEqual(['100g', '1 quả', '1 scoop', '1 muỗng', '1 thìa']);
  });
});
