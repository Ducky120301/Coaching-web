import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { APP_CONFIG, CLIENT_APP } from '@coaching/shared';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PhasePublishComponent } from './phase-publish.component';
import { PublishCheck } from './plan.models';

const settle = () => new Promise((resolve) => setTimeout(resolve, 0));
const CHECK = '/api/admin/phases/p1/publish-check';
const PUBLISH = '/api/admin/phases/p1/publish';

function check(overrides: Partial<PublishCheck> = {}): PublishCheck {
  return {
    phaseId: 'p1', phaseName: 'Phase 3', status: 'Draft', version: 'v1', today: '2026-12-04', startDate: '2026-12-08',
    endDate: '2027-01-04', weeks: 4, sessionsPerWeek: 5, programHasRunning: false, runningPhaseName: null, canPublish: true,
    items: [
      { level: 'ok', code: 'schedule_ok', text: 'Lịch đủ 5 buổi mỗi tuần, 4 tuần', sessions: [], exerciseId: null },
      { level: 'ok', code: 'checkin_ok', text: 'Chỉ tiêu check-in: bước, ngủ, cân nặng', sessions: [], exerciseId: null },
      { level: 'warn', code: 'exercise_without_video', text: 'Landmine press chưa có video mẫu.', sessions: [], exerciseId: 'x9' },
    ],
    preview: { date: '2026-12-08', session: { name: 'Pull', exerciseCount: 5, durationMinutes: 60 }, goal: 'Giữ nhịp giảm 0,2–0,3 kg/tuần.' },
    ...overrides,
  };
}

describe('PhasePublishComponent', () => {
  afterEach(() => vi.restoreAllMocks());

  async function setup(initial: PublishCheck = check()) {
    TestBed.configureTestingModule({
      providers: [
        { provide: APP_CONFIG, useValue: { apiBaseUrl: '' } },
        { provide: CLIENT_APP, useValue: 'admin' },
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const fixture = TestBed.createComponent(PhasePublishComponent);
    fixture.componentRef.setInput('id', 's1');
    fixture.componentRef.setInput('phaseId', 'p1');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(CHECK).flush(initial);
    http.expectOne('/api/admin/students/s1').flush({ id: 's1', fullName: 'Hoàng Minh Đức', coachingStatus: 'Active' });
    const el = fixture.nativeElement as HTMLElement;
    const render = async () => {
      await settle();
      fixture.detectChanges();
    };
    await render();
    const text = (selector: string) => el.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
    const button = (label: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined;
    const link = (label: string) => [...el.querySelectorAll('a')].find((a) => a.textContent?.trim() === label) as HTMLAnchorElement | undefined;
    const modes = () => [...el.querySelectorAll('fieldset label')].map((l) => ({
      title: l.querySelector('.m-title')?.textContent?.trim(),
      description: l.querySelector('.m-desc')?.textContent?.trim(),
      checked: (l.querySelector('input[type="radio"]') as HTMLInputElement).checked,
    }));
    const pick = async (title: string) => {
      const label = [...el.querySelectorAll('fieldset label')].find((l) => l.querySelector('.m-title')?.textContent?.trim() === title)!;
      (label.querySelector('input') as HTMLInputElement).click();
      await render();
    };
    return { fixture, http, el, render, text, button, link, modes, pick };
  }

  // @ADR-f06a-phat-hanh-vong-doi-013: tiêu đề, đường dẫn, khung điện thoại như prototype AdPhatHanh
  // PO chốt 2026-12-05: ngày bắt đầu sau hôm nay, chọn "Phát hành ngay" → khung điện thoại xem trước theo ngày hôm nay
  it('switches the phone preview to today when publish-now is picked for a future start', async () => {
    const { text, pick } = await setup(check({
      previewToday: { date: '2026-12-04', session: { name: 'Push', exerciseCount: 4, durationMinutes: null }, goal: 'Giữ nhịp giảm 0,2–0,3 kg/tuần.' },
    }));

    expect(text('.p-head')).toBe('Phase 3 bắt đầu 08/12');
    expect(text('.p-name')).toBe('Pull');

    await pick('Phát hành ngay');

    expect(text('.p-date')).toBe('Thứ Sáu, 04/12');
    expect(text('.p-head')).toBe('Phase 3 bắt đầu hôm nay');
    expect(text('.p-label')).toBe('Buổi hôm nay');
    expect(text('.p-name')).toBe('Push');
    expect(text('.p-count')).toBe('4 bài');
  });

  it('shows the breadcrumb, heading and the phone preview', async () => {
    const { el, text, link } = await setup();

    expect(text('h1')).toBe('Xem trước và phát hành Phase 3');
    expect([...el.querySelectorAll('.crumbs a')].map((a) => a.getAttribute('href'))).toEqual(['/hoc-vien/s1', '/hoc-vien/s1/giao-an/p1']);
    expect([...el.querySelectorAll('.crumbs a, .crumbs .here')].map((n) => n.textContent?.trim())).toEqual(['Hoàng Minh Đức', 'Soạn Phase 3', 'Phát hành']);
    expect(el.querySelector('section[aria-label="Xem trước như học viên"] h2')?.textContent?.trim()).toBe('Học viên sẽ thấy trên điện thoại');
    expect(text('.p-date')).toBe('Thứ Ba, 08/12');
    expect(text('.p-head')).toBe('Phase 3 bắt đầu 08/12');
    expect([text('.p-label'), text('.p-name'), text('.p-count')]).toEqual(['Buổi ngày đầu', 'Pull', '5 bài, khoảng 60 phút']);
    expect([text('.p-goal-label'), text('.p-goal-text')]).toEqual(['Mục tiêu Phase 3', 'Giữ nhịp giảm 0,2–0,3 kg/tuần.']);
    expect(link('Quay lại soạn')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an/p1');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): bắt đầu hôm nay → "bắt đầu hôm nay"; không buổi → "Ngày nghỉ";
  // không mục tiêu → ẩn thẻ; thiếu thời lượng → chỉ số bài
  it('adapts the preview to today, a rest day and a missing goal', async () => {
    const { el, text } = await setup(check({
      startDate: '2026-12-04', preview: { date: '2026-12-04', session: null, goal: null },
    }));

    expect(text('.p-head')).toBe('Phase 3 bắt đầu hôm nay');
    expect([text('.p-label'), text('.p-name')]).toEqual(['Buổi hôm nay', 'Ngày nghỉ']);
    expect(el.querySelector('.p-count')).toBeNull();
    expect(el.querySelector('.p-goal')).toBeNull();
  });

  // @BR-f06a-phat-hanh-vong-doi-012 (PO ủy quyền 2026-12-15): ngày bắt đầu đã qua → phase vào thẳng tuần đang chạy, không "bắt đầu hôm nay"
  it('says the phase already started and which week it is in when the start date has passed', async () => {
    const { text } = await setup(check({
      phaseName: 'QA Phase 1', today: '2026-12-15', startDate: '2026-12-08', endDate: '2027-01-04', weeks: 4,
      preview: { date: '2026-12-15', session: null, goal: null },
    }));

    expect(text('.p-date')).toBe('Thứ Ba, 15/12');
    expect(text('.p-head')).toBe('QA Phase 1 đã bắt đầu 08/12, đang tuần 2/4');
    expect([text('.p-label'), text('.p-name')]).toEqual(['Buổi hôm nay', 'Ngày nghỉ']);
  });

  // @BR-f06a-phat-hanh-vong-doi-006: đã qua cả ngày kết thúc dự kiến vẫn phát hành được — không ghi "tuần 10/4"
  it('says the expected end has passed when the whole phase lies in the past', async () => {
    const { text } = await setup(check({
      today: '2026-12-04', startDate: '2026-10-01', endDate: '2026-10-28', weeks: 4,
      preview: { date: '2026-12-04', session: null, goal: null },
    }));

    expect(text('.p-head')).toBe('Phase 3 đã bắt đầu 01/10, đã qua ngày kết thúc dự kiến 28/10');
  });

  it('shows only the exercise count when the session has no duration', async () => {
    const { text } = await setup(check({ preview: { date: '2026-12-08', session: { name: 'Pull', exerciseCount: 5, durationMinutes: null }, goal: null } }));

    expect(text('.p-count')).toBe('5 bài');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-008…011): dòng đạt có dấu check, cảnh báo có chấm vàng + "Thêm video"
  it('lists the checks with icons and the add-video link', async () => {
    const { el, link } = await setup();

    const rows = [...el.querySelectorAll('section[aria-labelledby="h-kt"] li')];
    expect(rows.slice(0, 2).map((r) => r.textContent?.trim())).toEqual(['Lịch đủ 5 buổi mỗi tuần, 4 tuần', 'Chỉ tiêu check-in: bước, ngủ, cân nặng']);
    expect(rows[2].textContent).toContain('Landmine press chưa có video mẫu.');
    expect(rows[0].querySelector('svg[aria-hidden="true"]')).not.toBeNull();
    expect(rows[2].querySelector('.dot[aria-hidden="true"]')?.classList.contains('block')).toBe(false);
    expect(link('Thêm video')?.getAttribute('href')).toBe('/thu-vien/bai-tap/x9/sua');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-014): ngày bắt đầu sau hôm nay → 3 lựa chọn, mặc định "Đặt ngày bắt đầu"
  it('offers three options for a future start and defaults to scheduling', async () => {
    const { modes, button } = await setup();

    expect(modes()).toEqual([
      { title: 'Phát hành ngay', description: 'Học viên thấy Phase 3 từ hôm nay; ngày bắt đầu đổi thành 04/12/2026.', checked: false },
      { title: 'Đặt ngày bắt đầu 08/12/2026', description: 'Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày 08/12.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Lên lịch phát hành')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (OQ-T4, BR-f06a-phat-hanh-vong-doi-013): còn phase đang chạy → ẩn "Phát hành ngay"; ngày bắt đầu sau
  // hôm nay → "Đặt ngày bắt đầu" (mặc định) + "Giữ ở dạng nháp"
  it('hides publish-now while another phase is running', async () => {
    const { modes, button } = await setup(check({ programHasRunning: true, runningPhaseName: 'Phase 2' }));

    expect(modes()).toEqual([
      { title: 'Đặt ngày bắt đầu 08/12/2026', description: 'Trạng thái Đã lên lịch. Tự chạy lúc 00:00 giờ Việt Nam ngày 08/12.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Lên lịch phát hành')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (OQ-T4, BR-f06a-phat-hanh-vong-doi-013): ngày bắt đầu ≤ hôm nay mà còn phase đang chạy → chỉ "Giữ ở
  // dạng nháp"; dòng chặn running_exists của server hiện trong "Kiểm tra trước khi phát hành"
  it('only keeps the draft when the start date has come while another phase is running', async () => {
    const running = 'Phase Phase 2 đang chạy. Kết thúc phase đó trước, hoặc đặt ngày bắt đầu sau hôm nay.';
    const { el, modes, button } = await setup(check({
      startDate: '2026-12-01', programHasRunning: true, runningPhaseName: 'Phase 2', canPublish: false,
      items: [{ level: 'block', code: 'running_exists', text: running, sessions: [], exerciseId: null }],
      preview: { date: '2026-12-04', session: null, goal: null },
    }));

    expect(modes()).toEqual([{ title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: true }]);
    expect(el.querySelector('section[aria-labelledby="h-kt"]')?.textContent).toContain(running);
    expect(button('Lưu nháp')?.disabled).toBe(false);
    expect(button('Phát hành ngay')).toBeUndefined();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): ngày bắt đầu ≤ hôm nay → chỉ "Phát hành ngay" (mặc định) + "Giữ nháp"
  it('offers only publish-now and keep-draft when the start date has come', async () => {
    const { modes, button } = await setup(check({ startDate: '2026-12-01', preview: { date: '2026-12-04', session: null, goal: null } }));

    expect(modes()).toEqual([
      { title: 'Phát hành ngay', description: 'Học viên thấy Phase 3 từ hôm nay.', checked: true },
      { title: 'Giữ ở dạng nháp', description: 'Chưa phát hành, học viên chưa thấy.', checked: false },
    ]);
    expect(button('Phát hành ngay')).toBeDefined();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-012): "Phát hành ngay" → startToday true; server trả Running →
  // "Đã phát hành", ẩn lựa chọn và nút chính, nút phụ "Về giáo án"
  it('publishes now and reports the running phase', async () => {
    const { el, http, button, link, pick, render, text } = await setup();

    await pick('Phát hành ngay');
    button('Phát hành ngay')!.click();
    const req = http.expectOne({ method: 'POST', url: PUBLISH });
    expect(req.request.body).toEqual({ version: 'v1', startToday: true });
    req.flush({ id: 'p1', name: 'Phase 3', status: 'Running', startDate: '2026-12-04', version: 'v2' });
    await render();

    expect(text('p[role="status"]')).toBe('Đã phát hành Phase 3.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect(button('Phát hành ngay')).toBeUndefined();
    expect(link('Về giáo án')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-014): "Lên lịch phát hành" → startToday false; thông báo theo server
  it('schedules the phase and shows the start date from the server', async () => {
    const { http, button, render, text } = await setup();

    button('Lên lịch phát hành')!.click();
    const req = http.expectOne({ method: 'POST', url: PUBLISH });
    expect(req.request.body).toEqual({ version: 'v1', startToday: false });
    req.flush({ id: 'p1', name: 'Phase 3', status: 'Scheduled', startDate: '2026-12-08', version: 'v2' });
    await render();

    expect(text('p[role="status"]')).toBe('Đã lên lịch Phase 3, bắt đầu 08/12/2026.');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013: "Giữ ở dạng nháp" không gọi API
  it('keeps the draft without calling the server', async () => {
    const { http, button, pick, render, text } = await setup();

    await pick('Giữ ở dạng nháp');
    button('Lưu nháp')!.click();
    await render();

    http.expectNone(PUBLISH);
    http.verify();
    expect(text('p[role="status"]')).toBe('Đã lưu nháp Phase 3.');
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-003…006): có dòng chặn → chấm đỏ, nút phát hành tắt; "Lưu nháp" vẫn bấm được
  it('disables publishing while a blocking issue remains', async () => {
    const { el, button, pick } = await setup(check({
      canPublish: false,
      items: [{ level: 'block', code: 'session_without_exercises', text: 'Buổi Pull, Legs chưa có bài.', sessions: ['Pull', 'Legs'], exerciseId: null }],
    }));

    expect(el.querySelector('section[aria-labelledby="h-kt"] .dot')?.classList.contains('block')).toBe(true);
    expect(button('Lên lịch phát hành')?.disabled).toBe(true);
    await pick('Phát hành ngay');
    expect(button('Phát hành ngay')?.disabled).toBe(true);
    await pick('Giữ ở dạng nháp');
    expect(button('Lưu nháp')?.disabled).toBe(false);
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-004): server từ chối → câu báo + danh sách issues, tải lại kiểm tra
  it('shows the server issues and reloads the check after a rejected publish', async () => {
    const { el, http, button, render } = await setup();

    button('Lên lịch phát hành')!.click();
    http.expectOne({ method: 'POST', url: PUBLISH }).flush(
      { code: 'phase.not_publishable', title: 'Phase chưa đủ điều kiện phát hành.',
        issues: [{ code: 'session_without_exercises', text: 'Buổi Pull, Legs chưa có bài.', sessions: ['Pull', 'Legs'] }] },
      { status: 400, statusText: 'Bad Request' },
    );
    await render();
    http.expectOne(CHECK).flush(check({ canPublish: false }));
    await render();

    const alert = el.querySelector('[role="alert"]')!;
    expect(alert.querySelector('.msg-line')?.textContent?.trim()).toBe('Phase chưa đủ điều kiện phát hành.');
    expect([...alert.querySelectorAll('.issues li')].map((li) => li.textContent?.trim())).toEqual(['Buổi Pull, Legs chưa có bài.']);
    expect(button('Lên lịch phát hành')?.disabled).toBe(true);
  });

  // @ADR-f06a-phat-hanh-vong-doi-011: phase vừa lưu ở nơi khác → "Tải lại" lấy bản mới và xoá câu báo
  it('offers a reload after a version conflict', async () => {
    const { el, http, button, render } = await setup();

    button('Lên lịch phát hành')!.click();
    http.expectOne({ method: 'POST', url: PUBLISH }).flush(
      { code: 'phase.version_conflict', title: 'Phase vừa được lưu ở nơi khác. Tải lại để xem bản mới nhất.' },
      { status: 409, statusText: 'Conflict' },
    );
    await render();
    http.expectOne(CHECK).flush(check());
    await render();
    button('Tải lại')!.click();
    http.expectOne(CHECK).flush(check({ version: 'v2' }));
    await render();

    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  // @ADR-f06a-phat-hanh-vong-doi-013 (BR-f06a-phat-hanh-vong-doi-001): phase không còn Nháp → chỉ thông báo + "Về giáo án"
  it('only explains the status when the phase is no longer a draft', async () => {
    const { el, text, link } = await setup(check({ status: 'Scheduled' }));

    expect(text('p[role="status"]')).toBe('Phase 3 đang ở trạng thái Đã lên lịch. Chỉ phát hành được phase Nháp.');
    expect(el.querySelector('fieldset')).toBeNull();
    expect(link('Về giáo án')?.getAttribute('href')).toBe('/hoc-vien/s1/giao-an');
  });
});
