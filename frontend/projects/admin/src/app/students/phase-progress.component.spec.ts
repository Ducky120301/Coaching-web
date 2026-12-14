import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { PhaseListItem } from '../plans/plan.models';
import { PhaseProgressComponent } from './phase-progress.component';
import { PhaseProgress } from './student.models';
import { PROGRESS } from './testing/progress.fixtures';

const PHASES: PhaseListItem[] = [
  { id: 'p1', name: 'Phase 1', startDate: '2026-10-13', endDate: '2026-11-09', weeks: 4, status: 'Ended', endedOn: '2026-11-09' },
  { id: 'p2', name: 'Phase 2', startDate: '2026-11-10', endDate: '2026-12-07', weeks: 4, status: 'Running', endedOn: null },
];

describe('PhaseProgressComponent', () => {
  function setup(progress: PhaseProgress = PROGRESS, phases: PhaseListItem[] = PHASES) {
    const fixture = TestBed.createComponent(PhaseProgressComponent);
    fixture.componentRef.setInput('progress', progress);
    fixture.componentRef.setInput('phases', phases);
    fixture.detectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const cells = (tr: Element) => [...tr.children].map((c) => c.textContent?.trim().replace(/\s+/g, ' '));

  // @BR-f08-dashboard-tien-do-023 @BR-f08-dashboard-tien-do-020 @BR-f08-dashboard-tien-do-024: mỗi tuần đã bắt đầu, chỉ tiêu, trung bình + số ngày, TB phase trước
  it('shows a column per started week, the target and the previous phase average', () => {
    const { el } = setup();

    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 2');
    expect(cells(el.querySelector('thead tr')!)).toEqual(['Chỉ số', 'Chỉ tiêu', 'Tuần 1', 'Tuần 2', 'TB phase 1']);
    expect(el.querySelector('thead th.now')?.textContent?.trim()).toBe('Tuần 2');
    const rows = [...el.querySelectorAll('tbody tr')].map(cells);
    expect(rows[0]).toEqual(['Buổi tập', '5 buổi/tuần', '5', '4', '4,8']);
    expect(rows[1]).toEqual(['Cân nặng TB', 'Giảm 0,2–0,4 kg/tuần', '72,7 kg 5/7 ngày', '72,4 kg 6/7 ngày', '73,4 kg']);
    expect(rows[2]).toEqual(['Bước TB', '10.000–12.000', '9.620 5/7 ngày', '— 0/7 ngày', '9.400']);
    expect(rows[3]).toEqual(['Tuân thủ ăn', '—', '8,2 5/7 ngày', '7,9 6/7 ngày', '8,0']); // @BR-f14-chinh-hanh-vi-nho-018
  });

  // @BR-f14-chinh-hanh-vi-nho-017: tiêu đề theo phase vừa chọn khi số liệu chưa về / lỗi
  it('titles the progress with the selected phase while loading or failed', async () => {
    const { fixture, el } = setup(); // progress của "Phase 2", phases [Phase 1, Phase 2]
    fixture.componentRef.setInput('selectedId', 'p1');
    fixture.componentRef.setInput('failed', true);
    fixture.detectChanges();
    expect(el.querySelector('#h-ss')?.textContent?.trim()).toBe('Chỉ tiêu và thực tế phase 1');
  });

  it('lets the coach pick another running or ended phase', () => {
    const { fixture, el } = setup();
    const picked: string[] = [];
    fixture.componentInstance.selected.subscribe((id) => picked.push(id));

    const select = el.querySelector('select') as HTMLSelectElement;
    select.value = 'p1';
    select.dispatchEvent(new Event('change'));

    expect(picked).toEqual(['p1']);
  });

  it('says the phase has not started a week yet', () => {
    const { el } = setup({ ...PROGRESS, weeks: [] }, [PHASES[1]]);

    expect(el.textContent).toContain('Phase chưa bắt đầu tuần nào.');
    expect(el.querySelector('select')).toBeNull();
  });
});
