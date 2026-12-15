import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { PhaseCompareComponent } from './phase-compare.component';
import { PhaseProgress } from './student.models';
import { PROGRESS } from './testing/progress.fixtures';

const COMPARED: PhaseProgress = {
  ...PROGRESS,
  comparison: [
    { code: 'weight', exerciseId: null, name: null, previous: 73.4, current: 72.6, change: -0.8, unit: 'kg' },
    { code: 'steps', exerciseId: null, name: null, previous: 9400, current: 10230, change: 830, unit: 'steps' },
    { code: 'sleep', exerciseId: null, name: null, previous: null, current: 7, change: null, unit: 'hours' },
    { code: 'volume', exerciseId: 'e1', name: 'Lat pulldown', previous: 1480, current: 1638, change: 10.7, unit: '%' },
  ],
};

describe('PhaseCompareComponent', () => {
  function setup(progress: PhaseProgress | null) {
    const fixture = TestBed.createComponent(PhaseCompareComponent);
    fixture.componentRef.setInput('progress', progress);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const rows = (el: HTMLElement) => [...el.querySelectorAll('tbody tr')].map((tr) => [...tr.children].map((c) => c.textContent?.trim()));

  // @BR-f08-dashboard-tien-do-026 @BR-f08-dashboard-tien-do-027: chênh lệch kèm đơn vị, % volume, hai tỉ lệ buổi, không nhãn đánh giá
  it('compares the phase with the previous one without any judgement label', () => {
    const el = setup(COMPARED);

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('So sánh Phase 1 và Phase 2');
    expect([...el.querySelectorAll('thead th')].map((th) => th.textContent?.trim()))
      .toEqual(['Chỉ số', 'Phase 1 (4 tuần)', 'Phase 2 (2/4 tuần)', 'Thay đổi']);
    expect(rows(el)).toEqual([
      ['Cân nặng TB', '73,4 kg', '72,6 kg', '−0,8 kg'],
      ['Bước TB', '9.400', '10.230', '+830'],
      ['Ngủ TB', '—', '7,0 giờ', '—'], // @BR-f14-chinh-hanh-vi-nho-018
      ['Volume Lat pulldown / tuần', '1.480 kg', '1.638 kg', '+10,7%'],
      ['Buổi hoàn thành', '19/20', '9/10', '19/20 → 9/10'],
    ]);
    expect(el.textContent).not.toContain('Giữ ổn định');
  });

  // @BR-f08-dashboard-tien-do-026: phase đầu tiên
  it('says the first phase has nothing to compare with', () => {
    const el = setup({ ...PROGRESS, previous: null });

    expect(el.textContent).toContain('Phase 2 là phase đầu tiên, chưa có phase trước để so sánh.');
    expect(el.querySelector('table')).toBeNull();
  });
});

describe('PhaseCompareComponent states', () => {
  it('distinguishes loading and failed from having nothing to compare', () => {
    const render = (status: 'loading' | 'failed' | 'ready') => {
      const f = TestBed.createComponent(PhaseCompareComponent);
      f.componentRef.setInput('progress', null);
      f.componentRef.setInput('status', status);
      f.detectChanges();
      return (f.nativeElement as HTMLElement).textContent ?? '';
    };
    expect(render('loading')).toContain('Đang tải…');
    expect(render('failed')).toContain('Không tải được dữ liệu so sánh');
    expect(render('ready')).toContain('Chưa có phase đang chạy');
  });
});
