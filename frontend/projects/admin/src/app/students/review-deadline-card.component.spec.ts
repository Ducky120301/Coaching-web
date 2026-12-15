import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { ReviewDeadlineCardComponent } from './review-deadline-card.component';

describe('ReviewDeadlineCardComponent', () => {
  // @BR-f09-review-tuan-055 @BR-f09-review-tuan-056 @ADR-f09-review-tuan-010
  it('hiện hạn mặc định và lưu hạn riêng', () => {
    TestBed.configureTestingModule({ providers: [
      { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
      { provide: CLIENT_APP, useValue: 'admin' },
      provideHttpClient(),
      provideHttpClientTesting(),
    ] });
    const fixture = TestBed.createComponent(ReviewDeadlineCardComponent);
    fixture.componentRef.setInput('student', { id: 's1', version: 'v1', reviewDeadline: null } as never);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Mặc định: 23:59 ngày cuối mỗi tuần phase.');
    el.querySelector<HTMLButtonElement>('button.edit')!.click();
    fixture.detectChanges();
    el.querySelector<HTMLSelectElement>('#rd-days')!.value = '1';
    el.querySelector<HTMLSelectElement>('#rd-days')!.dispatchEvent(new Event('change'));
    const emitted: unknown[] = [];
    fixture.componentInstance.changed.subscribe((s) => emitted.push(s));
    el.querySelector<HTMLButtonElement>('button.save')!.click();
    fixture.detectChanges();
    expect(el.querySelector<HTMLButtonElement>('button.cancel')!.disabled).toBe(true); // đang lưu
    const req = TestBed.inject(HttpTestingController).expectOne((r) => r.url.endsWith('/api/admin/students/s1/review-deadline'));
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ offsetDays: 1, time: '23:59', version: 'v1' });
    const saved = { id: 's1', version: 'v2', reviewDeadline: { offsetDays: 1, time: '23:59' } };
    req.flush(saved);
    expect(emitted).toEqual([saved]);
    fixture.componentRef.setInput('student', saved as never); // hồ sơ cha nhận hồ sơ mới
    fixture.detectChanges();
    expect(el.textContent).toContain('Riêng: 1 ngày sau ngày cuối tuần, 23:59.');
    expect(el.querySelector('button.save')).toBeNull();
  });

  // @BR-f09-review-tuan-056: bỏ hạn riêng → hạn mặc định; lỗi hiện câu của server (ProblemDetails.title)
  it('hiện hạn riêng, bỏ hạn riêng và báo lỗi của server', () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(ReviewDeadlineCardComponent);
    fixture.componentRef.setInput('student', { id: 's1', version: 'v2', reviewDeadline: { offsetDays: 1, time: '23:59' } } as never);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Riêng: 1 ngày sau ngày cuối tuần, 23:59.');
    el.querySelector<HTMLButtonElement>('button.edit')!.click();
    fixture.detectChanges();
    el.querySelector<HTMLButtonElement>('button.link-btn')!.click();
    const req = TestBed.inject(HttpTestingController)
      .expectOne((r) => r.method === 'DELETE' && r.url.endsWith('/api/admin/students/s1/review-deadline'));
    expect(req.request.params.get('version')).toBe('v2');
    req.flush({ title: 'Hồ sơ vừa được sửa ở nơi khác.', type: 'student.concurrency' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Hồ sơ vừa được sửa ở nơi khác.');
  });
  // BUG-09: thẻ nằm ở cột phụ hẹp — ô giờ không được co nhỏ hơn đủ chỗ cho "11:59 PM" (Chrome locale 12 giờ) + nút chọn giờ
  it('keeps the time input wide enough for a 12-hour time', () => {
    TestBed.configureTestingModule({ providers: [
      { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
      { provide: CLIENT_APP, useValue: 'admin' },
      provideHttpClient(),
      provideHttpClientTesting(),
    ] });
    const fixture = TestBed.createComponent(ReviewDeadlineCardComponent);
    fixture.componentRef.setInput('student', { id: 's1', version: 'v1', reviewDeadline: null } as never);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    el.querySelector<HTMLButtonElement>('button.edit')!.click();
    fixture.detectChanges();
    const time = el.querySelector<HTMLInputElement>('#rd-time')!;
    expect(parseFloat(getComputedStyle(time).minWidth)).toBeGreaterThanOrEqual(140);
  });
});
