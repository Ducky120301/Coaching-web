import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { MyNutrition } from '../plan/my-plan.models';
import { NutritionPageComponent } from './nutrition-page.component';
import { EMPTY_NUTRITION, NUTRITION } from './nutrition.fixtures';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/client/me/nutrition';

describe('NutritionPageComponent', () => {
  async function setup(respond: (req: import('@angular/common/http/testing').TestRequest) => void) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(NutritionPageComponent);
    fixture.detectChanges();
    respond(TestBed.inject(HttpTestingController).expectOne(URL));
    await settle();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }
  const load = (body: MyNutrition) => setup((req) => req.flush(body));

  // prototype HvDinhDuong: tiêu đề, dòng áp dụng, "Mục tiêu mỗi ngày" 2.204 kcal + 3 macro, thực đơn theo bữa, thực phẩm bổ sung theo nhóm
  it('renders targets, meals and supplements like the prototype', async () => {
    const el = await load(NUTRITION);

    expect(el.querySelector('h1')?.textContent?.trim()).toBe('Dinh dưỡng');
    expect(el.querySelector('header p')?.textContent?.trim())
      .toBe('Áp dụng từ 30/11 trong Phase 1, ngày tập và ngày nghỉ ăn như nhau. Mỗi ngày: 3 lít nước, 5 g muối.');
    // @BR-f11-hom-nay-lich-dinh-duong-022: mục tiêu = tổng các món tính được macro (server tính), "2.204 kcal"
    expect(el.querySelector('#h-macro')?.textContent?.trim()).toBe('Mục tiêu mỗi ngày');
    expect(el.querySelector('.kcal')?.textContent?.trim()).toBe('2.204 kcal');
    expect([...el.querySelectorAll('.macros dt')].map((d) => d.textContent?.trim())).toEqual(['Protein', 'Carb', 'Fat']);
    const meals = el.querySelectorAll('section.meal');
    expect(meals.length).toBe(2);
    expect(meals[1].querySelector('h3')?.textContent?.trim()).toBe('Bữa sáng');
    expect(meals[1].querySelector('.time')?.textContent?.trim()).toBe('07:00–08:00');
    // món không tính được macro vẫn hiện kèm lượng
    expect(meals[1].textContent).toContain('Cà phê đen');
    expect(meals[1].textContent).toContain('1 thìa');
    expect(meals[1].querySelector('.mnote')?.textContent?.trim()).toBe('Khoảng 758 kcal, protein 51 g');
    expect(meals[0].querySelector('.mnote')?.textContent?.trim()).toBe('Không tính vào macro trong ngày');
    const groups = el.querySelectorAll('section.supp');
    // @BR-f14-chinh-hanh-vi-nho-011
    expect([...groups].map((g) => g.querySelector('h3')?.textContent?.trim())).toEqual(['Pre-workout', 'Post-workout', 'Vitamin']);
    expect(groups[0].querySelector('.when')?.textContent?.trim()).toBe('Pre-workout, Chỉ ngày tập');
    expect(groups[2].querySelector('.when')?.textContent?.trim()).toBe('Vitamin, Mỗi ngày');
    expect([...groups[0].querySelectorAll('th')].map((t) => t.textContent?.trim())).toEqual(['Sản phẩm', 'Liều', 'Dùng lúc']);
    expect(groups[0].querySelector('tbody tr')?.textContent).toContain('Trước buổi tập');
  });

  // @BR-f11-hom-nay-lich-dinh-duong-022 *(suy ra)*: thực đơn trống → không có mục tiêu kcal; @BR-f11-hom-nay-lich-dinh-duong-023: không có bổ sung
  it('shows the empty states', async () => {
    const el = await load({ ...NUTRITION, totals: null, meals: [], supplements: [] });
    expect(el.querySelector('#h-macro')).toBeNull();
    expect(el.querySelector('.no-menu')?.textContent?.trim()).toBe('Coach chưa thêm thực đơn cho phase này.');
    expect(el.querySelector('.no-supp')?.textContent?.trim()).toBe('Phase này không có thực phẩm bổ sung.');
  });

  // payload thật của backend khi chưa có phase hiện tại / phase Đã lên lịch: MyNutritionDto.Empty (phase null, effectiveFrom null)
  it('tells the coach is preparing when the backend returns the empty payload', async () => {
    const el = await load(EMPTY_NUTRITION);
    expect(el.querySelector('.empty')?.textContent?.trim()).toBe('Coach đang chuẩn bị giáo án cho bạn.');
    expect(el.querySelector('header p')).toBeNull();
    expect(el.querySelector('#h-macro')).toBeNull();
  });

  it('shows an error when loading fails', async () => {
    const el = await setup((req) => req.flush({}, { status: 500, statusText: 'Server Error' }));
    expect(el.querySelector('[role="alert"]')?.textContent?.trim()).toBe('Không tải được dinh dưỡng. Thử lại sau.');
  });
});
