import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { describe, expect, it } from 'vitest';
import { StudentActivitiesComponent } from './student-activities.component';
import { Activity } from './student.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));

const base: Activity = {
  at: '', kind: 'reviewSubmitted', actor: 'student', week: null, date: null, session: null, sessionStatus: null, phaseName: null, action: null,
  label: null, to: null, accountEvent: null,
};

describe('StudentActivitiesComponent', () => {
  async function setup(items: Activity[]) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(StudentActivitiesComponent);
    fixture.componentRef.setInput('studentId', 's1');
    fixture.detectChanges();
    const request = TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/admin/students/s1/activities');
    expect(request.request.params.get('take')).toBe('20');
    request.flush(items);
    await settle();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  // @BR-f08-dashboard-tien-do-028: học viên, coach, hệ thống — mới nhất trước như server trả
  it('lists student, coach and system activities newest first', async () => {
    const el = await setup([
      { ...base, at: '2026-11-23T07:30:00+07:00', kind: 'reviewSubmitted', week: 2 },
      { ...base, at: '2026-11-17T20:15:00+07:00', kind: 'reviewResponded', actor: 'coach', week: 1 },
      { ...base, at: '2026-11-10T00:00:00+07:00', kind: 'phase', actor: 'system', phaseName: 'Phase 2', action: 'phase.activated', to: 'Running' },
    ]);

    expect([...el.querySelectorAll('li')].map((li) => [li.querySelector('.time')?.textContent?.trim(), li.querySelector('.text')?.textContent?.trim()]))
      .toEqual([
        ['23/11 07:30', 'Nộp review tuần 2'],
        ['17/11 20:15', 'Coach phản hồi review tuần 1'],
        ['10/11 00:00', 'Phase 2 bắt đầu chạy'],
      ]);
    expect(el.querySelector('h2')?.textContent?.trim()).toBe('Hoạt động gần đây');
  });

  it('says there is no activity yet', async () => {
    const el = await setup([]);

    expect(el.textContent).toContain('Chưa có hoạt động');
  });
});
