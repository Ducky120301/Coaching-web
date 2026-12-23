import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import { StudentDetail } from '../students/student.models';
import { StudentsApi } from '../students/students.api';
import {
  PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseListItem, SESSIONS_PER_WEEK_OPTIONS, STUDENT_ENDED_NOTICE, WEEK_OPTIONS, formatDateRange, todayIso,
} from './plan.models';
import { PhaseCloneComponent } from './phase-clone.component';
import { PlansApi } from './plans.api';

/** Màn Giáo án (*suy ra*, tech-design UI): danh sách phase + tạo phase nháp + xoá nháp. */
@Component({
  selector: 'app-phase-list',
  imports: [RouterLink, StatusBadgeComponent, PhaseCloneComponent],
  template: `
    <nav aria-label="Đường dẫn" class="crumbs">
      <a [routerLink]="['/hoc-vien', id()]">{{ student()?.fullName ?? 'Học viên' }}</a><span aria-hidden="true">/</span><span class="here">Giáo án</span>
    </nav>

    <header class="head">
      <div>
        <h1>Giáo án</h1>
        @if (student(); as s) {
          <p class="lead">Giáo án của {{ s.fullName }}.</p>
        }
      </div>
      <!-- @ADR-f05c-nhan-ban-phase-009: "Nhân bản phase cũ" sau "Tạo phase mới"; ẩn khi học viên Ended hoặc đang mở một panel -->
      @if (!readOnly() && !creating() && !cloning()) {
        <div class="head-actions">
          <button type="button" class="primary" (click)="openCreate()">Tạo phase mới</button>
          <button type="button" class="secondary" (click)="openClone()">Nhân bản phase cũ</button>
          <!-- @ADR-f15-import-giao-an-claude-009: nút thứ ba, ẩn khi học viên Ended như hai nút kia -->
          <a class="secondary link" [routerLink]="['/hoc-vien', id(), 'giao-an', 'import']">Import file Claude</a>
        </div>
      }
    </header>

    @if (readOnly()) {
      <p class="msg" role="status">{{ endedNotice }}</p>
    }
    @if (notice(); as n) {
      <p class="msg" [class.ok]="n.ok" [attr.role]="n.ok ? 'status' : 'alert'">{{ n.text }}</p>
    }

    @if (creating()) {
      <form class="card" aria-labelledby="h-new" (submit)="$event.preventDefault(); create()">
        <h2 id="h-new">Phase mới</h2>
        <div class="grid">
          <div class="field">
            <label for="np-name">Tên phase</label>
            <input id="np-name" class="ctl" maxlength="100" [value]="name()" (input)="name.set($any($event.target).value)">
          </div>
          <div class="field">
            <label for="np-start">Ngày bắt đầu</label>
            <input id="np-start" class="ctl" type="date" [value]="startDate()" (input)="startDate.set($any($event.target).value)">
          </div>
          <div class="field">
            <label for="np-weeks">Số tuần của phase</label>
            <select id="np-weeks" class="ctl" (change)="weeks.set(+$any($event.target).value)">
              @for (w of weekOptions; track w) {
                <option [value]="w" [selected]="w === weeks()">{{ w }} tuần</option>
              }
            </select>
          </div>
          <div class="field">
            <label for="np-n">Số buổi tập mỗi tuần</label>
            <select id="np-n" class="ctl" (change)="sessionsPerWeek.set(+$any($event.target).value)">
              @for (n of sessionOptions; track n) {
                <option [value]="n" [selected]="n === sessionsPerWeek()">{{ n }} buổi</option>
              }
            </select>
          </div>
        </div>
        @if (formError(); as e) {
          <p class="msg" role="alert">{{ e }}</p>
        }
        <div class="actions">
          <button type="submit" class="primary" [disabled]="busy()">Tạo phase</button>
          <button type="button" class="secondary" (click)="creating.set(false)">Huỷ</button>
        </div>
      </form>
    }

    @if (cloning()) {
      <app-phase-clone [studentId]="id()" [studentName]="student()?.fullName ?? 'học viên này'" (cancelled)="cloning.set(false)" />
    }

    @if (failed()) {
      <p class="msg" role="alert">Không tải được giáo án. <button type="button" class="reload" (click)="load()">Tải lại</button></p>
    }
    @if (phases(); as list) {
      @if (list.length === 0) {
        <p class="empty">{{ readOnly() ? 'Chưa có phase nào.' : 'Chưa có phase nào. Bấm Tạo phase mới để bắt đầu.' }}</p>
      } @else {
        <ul class="list">
          @for (p of list; track p.id) {
            <li class="phase">
              <div class="info">
                <a class="pname" [routerLink]="['/hoc-vien', id(), 'giao-an', p.id]">{{ p.name }}</a>
                <span class="meta num">{{ meta(p) }}</span>
              </div>
              <dbx-status-badge [tone]="statusTone[p.status]" [dense]="true">{{ statusLabel[p.status] }}</dbx-status-badge>
              @if (p.status === 'Draft' && !readOnly()) {
                <button type="button" class="danger" [attr.aria-label]="'Xoá phase ' + p.name" [disabled]="busy()" (click)="remove(p)">Xoá phase</button>
              }
              <!-- @ADR-f10-chuyen-phase-006 (tech-design §3 UI): kết thúc / gia hạn / tạm dừng / tiếp tục ở màn AD07; phase Đã kết thúc → xem, sửa kết luận
                   (BR-f10-chuyen-phase-006) — cả khi học viên đã kết thúc coaching (BR-f10-chuyen-phase-025) -->
              @if (p.status === 'Running' || p.status === 'Paused' || p.status === 'Ended') {
                <a class="secondary end" [routerLink]="['/hoc-vien', id(), 'giao-an', p.id, 'tong-ket']">{{ p.status === 'Ended' ? 'Xem tổng kết' : 'Tổng kết và chuyển phase' }}</a>
              }
            </li>
          }
        </ul>
      }
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; } /* AdSoanGiaoAn main */
    .crumbs { font-size: 14px; color: var(--muted); display: flex; gap: 8px; flex-wrap: wrap; }
    .crumbs a { color: var(--muted); }
    .crumbs .here { color: var(--ink); }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
    .head-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 43px; line-height: 1.05; }
    .lead { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
    .primary { display: inline-flex; align-items: center; height: 44px; padding: 0 20px; border-radius: 999px; border: 0; background: var(--primary);
      color: var(--onPrimary); font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary { height: 44px; padding: 0 22px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      font: inherit; font-weight: 600; font-size: 15px; cursor: pointer; }
    .secondary.end { height: 40px; box-sizing: border-box; display: inline-flex; align-items: center; text-decoration: none; } /* nút phụ trong dòng — 40px như control trong bảng */
    .secondary.link { box-sizing: border-box; display: inline-flex; align-items: center; text-decoration: none; } /* link dạng nút phụ 44px */
    .primary:disabled, .danger:disabled { opacity: .6; cursor: default; }
    .card { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 20px; display: flex; flex-direction: column; gap: 16px; }
    h2 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 28px; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 12px; }
    .field { display: flex; flex-direction: column; gap: 6px; }
    label { font-size: 14px; font-weight: 600; }
    .ctl { height: 44px; border-radius: 12px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
      font: inherit; font-size: 15px; box-sizing: border-box; width: 100%; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .msg.ok { background: var(--okBg); color: var(--okInk); }
    .reload { margin-left: 8px; height: 36px; padding: 0 14px; border-radius: 999px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); font: inherit; font-weight: 600; font-size: 14px; cursor: pointer; }
    .empty { margin: 0; font-size: 14px; color: var(--muted); }
    .list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 10px; }
    .phase { background: var(--surface); border: 1px solid var(--line); border-radius: 12px; padding: 16px 18px; display: flex; flex-wrap: wrap;
      align-items: center; gap: 12px; }
    .info { flex: 1 1 240px; min-width: 0; display: flex; flex-direction: column; gap: 4px; }
    .pname { font-size: 16px; font-weight: 600; text-decoration: none; }
    .meta { font-size: 13px; color: var(--muted); }
    .danger { height: 40px; padding: 0 12px; border: 0; background: transparent; color: var(--alert); font: inherit; font-weight: 600;
      font-size: 14px; text-decoration: underline; cursor: pointer; }
    @media (max-width: 879.98px) { h1 { font-size: 38px; } }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseListComponent implements OnInit {
  /** Route param `:id` (học viên). */
  readonly id = input.required<string>();

  private readonly api = inject(PlansApi);
  private readonly students = inject(StudentsApi);
  private readonly router = inject(Router);

  protected readonly student = signal<StudentDetail | null>(null);
  protected readonly phases = signal<PhaseListItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly creating = signal(false);
  // @ADR-f05c-nhan-ban-phase-009
  protected readonly cloning = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly notice = signal<{ ok: boolean; text: string } | null>(null);
  // @BR-f05a-phase-buoi-tap-031
  protected readonly readOnly = computed(() => this.student()?.coachingStatus === 'Ended');

  protected readonly name = signal('');
  protected readonly startDate = signal(todayIso());
  protected readonly weeks = signal(4);
  protected readonly sessionsPerWeek = signal(4);

  protected readonly weekOptions = WEEK_OPTIONS;
  protected readonly sessionOptions = SESSIONS_PER_WEEK_OPTIONS;
  protected readonly statusLabel = PHASE_STATUS_LABEL;
  protected readonly statusTone = PHASE_STATUS_TONE;
  protected readonly endedNotice = STUDENT_ENDED_NOTICE;

  ngOnInit(): void {
    // @BR-f15-import-giao-an-claude-007: câu báo do trang import chuyển sang ("Đã tạo N phase nháp")
    const notice = ((this.router.getCurrentNavigation()?.extras.state ?? history.state) as { notice?: unknown } | null)?.notice;
    if (typeof notice === 'string') {
      this.notice.set({ ok: true, text: notice });
      history.replaceState({ ...history.state, notice: undefined }, ''); // F5/Back không hiện lại câu báo cũ
    }
    void this.load();
    void this.loadStudent();
  }

  // @BR-f06a-phat-hanh-vong-doi-020: phase Kết thúc ghi khoảng thực tế tới ngày kết thúc thực tế và số tuần đã chạy
  // (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te); phase khác theo ngày kết thúc dự kiến và số tuần dự kiến
  protected meta(p: PhaseListItem): string {
    if (p.status === 'Ended' && p.endedOn) return `${formatDateRange(p.startDate, p.endedOn)} · ${p.endedWeeks ?? p.weeks} tuần`;
    return `${formatDateRange(p.startDate, p.endDate)} · ${p.weeks} tuần`;
  }

  protected async load(): Promise<void> {
    try {
      this.phases.set(await firstValueFrom(this.api.listPhases(this.id())));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  protected openCreate(): void {
    this.cloning.set(false); // @ADR-f05c-nhan-ban-phase-009: không mở cùng panel nhân bản
    this.name.set('');
    this.startDate.set(todayIso());
    this.weeks.set(4);
    this.sessionsPerWeek.set(4);
    this.formError.set(null);
    this.notice.set(null);
    this.creating.set(true);
  }

  // @ADR-f05c-nhan-ban-phase-009: mở panel nhân bản (đóng card "Phase mới" nếu đang mở)
  protected openClone(): void {
    this.creating.set(false);
    this.notice.set(null);
    this.cloning.set(true);
  }

  // @BR-f05a-phase-buoi-tap-002 @BR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-004 @BR-f05a-phase-buoi-tap-005: kiểm ở server, câu báo nguyên văn
  protected async create(): Promise<void> {
    this.formError.set(null);
    this.busy.set(true);
    try {
      const created = await firstValueFrom(this.api.createPhase(this.id(), {
        name: this.name().trim(),
        startDate: this.startDate() || null,
        weeks: this.weeks(),
        sessionsPerWeek: this.sessionsPerWeek(),
        goal: null,
        scheduleNote: null,
      }));
      await this.router.navigate(['/hoc-vien', this.id(), 'giao-an', created.id]);
    } catch (error) {
      this.formError.set(problemTitle(error, 'Không tạo được phase. Vui lòng thử lại.'));
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f05a-phase-buoi-tap-030
  protected async remove(p: PhaseListItem): Promise<void> {
    if (!window.confirm(`Xoá phase nháp "${p.name}"? Không hoàn tác được.`)) return;
    this.busy.set(true);
    this.notice.set(null);
    try {
      await firstValueFrom(this.api.deletePhase(p.id));
      this.notice.set({ ok: true, text: `Đã xoá phase ${p.name}.` });
    } catch (error) {
      this.notice.set({ ok: false, text: problemTitle(error, 'Không xoá được phase. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
    await this.load();
  }

  private async loadStudent(): Promise<void> {
    try {
      this.student.set(await firstValueFrom(this.students.get(this.id())));
    } catch {
      // Không có tên vẫn dùng được màn; server vẫn chặn học viên Đã kết thúc (409 phase.student_ended).
    }
  }
}
