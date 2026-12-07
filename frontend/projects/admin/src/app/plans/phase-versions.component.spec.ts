import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { PhaseStatus, PhaseVersionItem } from './plan.models';
import { PhaseVersionsComponent } from './phase-versions.component';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const URL = '/api/admin/phases/p1/versions';

const ITEMS: PhaseVersionItem[] = [
  { id: 'v3', number: 3, effectiveDate: '2026-11-30', reason: 'nhầm', changes: ['Đổi mục tiêu'], status: 'cancelled', createdBy: 'Coach Duobexiuuu',
    createdAt: '2026-11-25T08:00:00+07:00' },
  { id: 'v2', number: 2, effectiveDate: '2026-11-24', reason: 'vai trái mỏi', changes: ['Machine shoulder press: 3 → 4 set', 'Đổi tên phase'],
    status: 'applied', createdBy: 'Coach Duobexiuuu', createdAt: '2026-11-23T10:40:00+07:00' },
  { id: 'v1', number: 1, effectiveDate: '2026-11-10', reason: 'Phát hành ban đầu', changes: ['Phát hành ban đầu'], status: 'superseded',
    createdBy: 'Hệ thống', createdAt: '2026-11-08T09:00:00+07:00' },
];

describe('PhaseVersionsComponent', () => {
  async function setup(status: PhaseStatus = 'Running') {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhaseVersionsComponent);
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.componentRef.setInput('phaseName', 'Phase 2');
    fixture.componentRef.setInput('phaseStatus', status);
    fixture.componentRef.setInput('version', 'AAAAAAAAB9E=');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    return { fixture, http, el, render };
  }

  // @ADR-f06b-phien-ban-giao-an-007: prototype AdPhatHanh — tiêu đề, câu dẫn, mỗi dòng "Bản n, hiệu lực …" + chip; mới → cũ; bản đang áp dụng nền soft
  it('lists the versions newest first with the prototype sentences and status chips', async () => {
    const s = await setup();
    s.http.expectOne({ method: 'GET', url: URL }).flush(ITEMS);
    await s.render();

    expect(s.el.querySelector('h2')?.textContent?.trim()).toBe('Phiên bản giáo án Phase 2 đang chạy');
    expect(s.el.querySelector('.lead')?.textContent?.trim())
      .toBe('Chỉnh phần chưa diễn ra bằng phiên bản mới có ngày hiệu lực. Các buổi đã ghi giữ chỉ tiêu cũ.');
    const rows = [...s.el.querySelectorAll('li')];
    expect(rows.map((r) => r.querySelector('.text')?.textContent?.trim())).toEqual([
      'Bản 3, hiệu lực 30/11. Đổi mục tiêu. Lý do: nhầm. Coach Duobexiuuu sửa 25/11 08:00.',
      'Bản 2, hiệu lực 24/11. Machine shoulder press: 3 → 4 set; Đổi tên phase. Lý do: vai trái mỏi. Coach Duobexiuuu sửa 23/11 10:40.',
      'Bản 1, hiệu lực 10/11. Phát hành ban đầu, 08/11.',
    ]);
    expect(rows.map((r) => r.querySelector('strong')?.textContent)).toEqual(['Bản 3', 'Bản 2', 'Bản 1']);
    expect(rows.map((r) => r.querySelector('dbx-status-badge')?.textContent?.trim())).toEqual(['Đã huỷ', 'Đang áp dụng', 'Đã thay']);
    expect(rows.map((r) => r.classList.contains('now'))).toEqual([false, true, false]);
  });

  // Final review F06b (PO 05/12): phase đã kết thúc — bản đã áp dụng lúc kết thúc là "Áp dụng đến khi kết thúc" (tone ended), không còn "Đang áp dụng"
  it('labels the last applied version of an ended phase as applied until the end', async () => {
    const s = await setup('Ended');
    s.http.expectOne({ method: 'GET', url: URL }).flush(ITEMS);
    await s.render();

    const badges = [...s.el.querySelectorAll('li dbx-status-badge')];
    expect(badges.map((b) => b.textContent?.trim())).toEqual(['Đã huỷ', 'Áp dụng đến khi kết thúc', 'Đã thay']);
    expect(badges[1].querySelector('.badge')?.classList.contains('ended')).toBe(true);
  });

  // @ADR-f06b-phien-ban-giao-an-007: lưu / huỷ phiên bản đổi version của phase → nạp lại danh sách
  it('reloads when the phase version changes', async () => {
    const s = await setup();
    s.http.expectOne(URL).flush(ITEMS.slice(1));
    await s.render();

    s.fixture.componentRef.setInput('version', 'AAAAAAAAB9I=');
    s.fixture.detectChanges();
    s.http.expectOne(URL).flush(ITEMS);
    await s.render();

    expect(s.el.querySelectorAll('li')).toHaveLength(3);
  });

  // (suy ra): phase Kết thúc — tiêu đề "đã kết thúc"; danh sách rỗng; lỗi tải có "Tải lại"
  it('titles an ended phase, says when there is no version and retries after an error', async () => {
    const s = await setup('Ended');
    s.http.expectOne(URL).flush({ title: 'Lỗi' }, { status: 500, statusText: 'Server Error' });
    await s.render();

    expect(s.el.querySelector('h2')?.textContent?.trim()).toBe('Phiên bản giáo án Phase 2 đã kết thúc');
    expect(s.el.querySelector('[role="alert"]')?.textContent).toContain('Không tải được các phiên bản.');

    (s.el.querySelector('button.reload') as HTMLButtonElement).click();
    s.http.expectOne(URL).flush([]);
    await s.render();
    expect(s.el.querySelector('.empty')?.textContent?.trim()).toBe('Phase chưa có phiên bản nào.');
  });

  // Final review F06b T7-5: lưu / huỷ phiên bản đổi rowversion của phase → khối nạp lại danh sách
  it('reloads the list when the phase version changes after a save or cancel', async () => {
    const s = await setup();
    s.http.expectOne(URL).flush(ITEMS.slice(1));
    await s.render();

    s.fixture.componentRef.setInput('version', 'AAAAAAAAB+A=');
    s.fixture.detectChanges();
    s.http.expectOne(URL).flush(ITEMS);
    await s.render();

    expect(s.el.querySelectorAll('li')).toHaveLength(3);
  });

  // Final review F06b T7-1: hai lần nạp chồng nhau — kết quả của lần cũ về sau không ghi đè danh sách mới
  it('ignores a stale response that arrives after a newer one', async () => {
    const s = await setup();
    const first = s.http.expectOne(URL);
    s.fixture.componentRef.setInput('version', 'AAAAAAAAB+A=');
    s.fixture.detectChanges();
    const second = s.http.expectOne(URL);

    second.flush(ITEMS);
    await s.render();
    first.flush(ITEMS.slice(2));
    await s.render();

    expect(s.el.querySelectorAll('li')).toHaveLength(3);
  });
});
