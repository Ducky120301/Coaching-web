import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { ClientShellComponent } from './client-shell.component';

describe('ClientShellComponent', () => {
  // @ADR-f11-hom-nay-lich-dinh-duong-009: rail và tab bar có 5 mục theo thứ tự prototype ("Tiến độ" thứ ba — F09), route tiếng Việt
  it('shows the five student sections in rail and tab bar', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const links = (selector: string) =>
      [...el.querySelectorAll<HTMLAnchorElement>(`${selector} a`)].map((a) => [a.textContent?.trim(), a.getAttribute('href')]);

    const expected = [['Hôm nay', '/hom-nay'], ['Lịch tập', '/lich-tap'], ['Tiến độ', '/tien-do'], ['Dinh dưỡng', '/dinh-duong'], ['Thuật ngữ', '/thuat-ngu']];
    expect(links('.rail nav')).toEqual(expected);
    expect(links('.tabbar')).toEqual(expected);
    expect(el.querySelectorAll('nav[aria-label="Điều hướng chính"]').length).toBe(2);
    expect(el.querySelector('.rail svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  // Lỗi staging 2026-12-15: <main> chỉ chứa <router-outlet> (cao 0) + trang; gap của main chèn 20px trước trang → lệch prototype
  it('does not add a gap between the router outlet and the page', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await fixture.whenStable();
    const main = (fixture.nativeElement as HTMLElement).querySelector('main')!;
    expect(main.firstElementChild?.tagName).toBe('ROUTER-OUTLET');
    // outlet ra khỏi bố cục flex → gap không áp trước trang; main vẫn gap 20px cho trang :host { display: contents }
    expect(getComputedStyle(main.firstElementChild!).display).toBe('none');
    expect(getComputedStyle(main).getPropertyValue('row-gap')).toBe('20px');
  });

  // @ADR-f12-nhat-ky-checkin-009: rail rộng có link-nút "Check-in hôm nay" giữa nav và khối người dùng (prototype HvHomNay); tab bar không có
  it('shows the "Check-in hôm nay" button in the rail only', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const cta = el.querySelector<HTMLAnchorElement>('.rail a.checkin-cta');
    expect(cta?.textContent?.trim()).toBe('Check-in hôm nay');
    expect(cta?.getAttribute('href')).toBe('/check-in');
    expect(cta?.previousElementSibling?.tagName).toBe('NAV');
    expect(cta?.nextElementSibling?.classList.contains('user-block')).toBe(true);
    expect(el.querySelector('.tabbar')?.textContent).not.toContain('Check-in hôm nay');
  });

  // @ADR-f12-nhat-ky-checkin-009: màn check-in thuộc nhóm "Hôm nay" (prototype HvCheckIn: S.side.homnay / S.tab.homnay active)
  it('marks "Hôm nay" active on the check-in screen', async () => {
    @Component({ template: '' })
    class Blank {}
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([{ path: 'check-in', component: Blank }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await TestBed.inject(Router).navigateByUrl('/check-in?ngay=2026-11-20');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const current = (selector: string) =>
      [...el.querySelectorAll<HTMLAnchorElement>(`${selector} a[aria-current="page"]`)].map((a) => a.textContent?.trim());
    expect(current('.rail nav')).toEqual(['Hôm nay']);
    expect(current('.tabbar')).toEqual(['Hôm nay']);
  });

  // @ADR-f12-nhat-ky-checkin-009: màn nhật ký thuộc nhóm "Lịch tập" (prototype HvNhatKy: S.side.lich / S.tab.lich active)
  it('marks "Lịch tập" active on the session log screen', async () => {
    @Component({ template: '' })
    class Blank {}
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([{ path: 'nhat-ky/:ngay', component: Blank }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await TestBed.inject(Router).navigateByUrl('/nhat-ky/2026-11-22');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const current = (selector: string) =>
      [...el.querySelectorAll<HTMLAnchorElement>(`${selector} a[aria-current="page"]`)].map((a) => a.textContent?.trim());
    expect(current('.rail nav')).toEqual(['Lịch tập']);
    expect(current('.tabbar')).toEqual(['Lịch tập']);
  });

  // @ADR-f09-review-tuan-012: màn review tuần thuộc nhóm "Tiến độ" (prototype HvReview: S.side.tiendo / S.tab.tiendo active)
  it('marks "Tiến độ" active on the weekly review screen', async () => {
    @Component({ template: '' })
    class Blank {}
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([{ path: 'review/:phaseId/:tuan', component: Blank }]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await TestBed.inject(Router).navigateByUrl('/review/p2/2');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    const current = (selector: string) =>
      [...el.querySelectorAll<HTMLAnchorElement>(`${selector} a[aria-current="page"]`)].map((a) => a.textContent?.trim());
    expect(current('.rail nav')).toEqual(['Tiến độ']);
    expect(current('.tabbar')).toEqual(['Tiến độ']);
  });

  // Yêu cầu PO 2026-12-23: trang dài thì chỉ nội dung cuộn — rail đứng yên (nút Đăng xuất luôn thấy), rail quá cao thì tự cuộn riêng
  it('keeps the rail fixed in the viewport while the page scrolls', async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'client' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ClientShellComponent);
    await fixture.whenStable();
    const rail = getComputedStyle((fixture.nativeElement as HTMLElement).querySelector('.rail')!);
    expect(rail.position).toBe('sticky');
    expect(rail.top).toBe('0px');
    expect(rail.height).toBe(`${window.innerHeight}px`); // 100vh
    expect(rail.overflowY).toBe('hidden');
    // menu dài hơn màn hình thì chỉ menu cuộn — khối người dùng (Đăng xuất) luôn ghim ở đáy rail
    const nav = getComputedStyle((fixture.nativeElement as HTMLElement).querySelector('.rail nav')!);
    expect(nav.overflowY).toBe('auto');
    expect(nav.minHeight).toBe('0px');
    expect(nav.flexShrink).toBe('1'); // co lại khi thiếu chỗ, không giãn (giữ vị trí nút Check-in như prototype)
    expect(rail.alignSelf).toBe('flex-start');
  });
});
