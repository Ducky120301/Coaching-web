import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StatusBadgeComponent, initialsOf } from '@coaching/shared';
import { Observable, firstValueFrom } from 'rxjs';
import { PHASE_STATUS_LABEL, PHASE_STATUS_TONE, PhaseListItem, formatDateRange } from '../plans/plan.models';
import { PlansApi } from '../plans/plans.api';
import { AccountCardComponent } from './account-card.component';
import { CoachingStatusPanelComponent } from './coaching-status-panel.component';
import { formatVnDay, formatVnDayTime, formatVnFullDate } from './format';
import { PhaseCompareComponent } from './phase-compare.component';
import { PhaseProgressComponent } from './phase-progress.component';
import { ReviewDeadlineCardComponent } from './review-deadline-card.component';
import { StudentActivitiesComponent } from './student-activities.component';
import { FIELD_LABEL, FORM_SECTIONS, FieldDef } from './registration-fields';
import { ACCOUNT_STATUS_LABEL, ACCOUNT_STATUS_TONE, COACHING_STATUS_LABEL, COACHING_STATUS_TONE } from './student-status';
import { AccountState, CoachingStatus, PhaseProgress, StudentDetail } from './student.models';
import { StudentsApi } from './students.api';

interface StatusAction {
  label: string;
  to: CoachingStatus;
}

/** Nút theo trạng thái hiện tại — đổi được theo mọi chiều (@BR-f02-ho-so-hoc-vien-019), không đổi sang chính nó (@BR-f02-ho-so-hoc-vien-017). */
const ACTIONS: Record<CoachingStatus, StatusAction[]> = {
  Active: [{ label: 'Tạm dừng', to: 'Paused' }, { label: 'Kết thúc', to: 'Ended' }],
  Paused: [{ label: 'Tiếp tục coaching', to: 'Active' }, { label: 'Kết thúc', to: 'Ended' }],
  Ended: [{ label: 'Tiếp tục coaching', to: 'Active' }],
};

interface AccountAction {
  label: string;
  kind: 'credentials' | 'reset';
  done: string;
}

/** Nút phụ theo trạng thái tài khoản (tech-design F01-P1 UI): chưa gửi / đã gửi, hết hạn / đã kích hoạt. */
const ACCOUNT_ACTIONS: Record<AccountState, AccountAction> = {
  NotSent: { label: 'Gửi thông tin đăng nhập', kind: 'credentials', done: 'Đã gửi thông tin đăng nhập.' },
  Sent: { label: 'Gửi lại thông tin đăng nhập', kind: 'credentials', done: 'Đã gửi lại thông tin đăng nhập.' },
  TempPasswordExpired: { label: 'Gửi lại thông tin đăng nhập', kind: 'credentials', done: 'Đã gửi lại thông tin đăng nhập.' },
  Activated: { label: 'Gửi link đặt lại mật khẩu', kind: 'reset', done: 'Đã gửi link đặt lại mật khẩu.' },
};

/** Ba mục coach cần xem nhanh — đứng đầu khối Thông tin học viên (PO chốt 2026-11-26). */
const KEY_FIELDS = ['trainingGoal', 'sessionsPerWeek', 'mealAndTrainingTimes'];

/**
 * Đủ form đăng ký, hiển thị thẳng ở cột giữa (PO chốt 2026-12-05: thông tin học viên ra giữa, không để trống) —
 * bỏ họ tên, email (đã ở header), ba mục xem nhanh (đã ở đầu khối) và nhóm ghi chú.
 */
const REGISTRATION_SECTIONS = FORM_SECTIONS.filter((s) => s.id !== 'nb')
  .map((s) => ({ ...s, fields: s.fields.filter((f) => f.key !== 'fullName' && f.key !== 'email' && !KEY_FIELDS.includes(f.key)) }))
  .filter((s) => s.fields.length > 0);

type ProfileTab = 'tong' | 'ss' | 'tk';

/** Tab hồ sơ — nguyên văn prototype AdHoSo. */
const TABS: { key: ProfileTab; label: string }[] = [
  { key: 'tong', label: 'Tổng quan' },
  { key: 'ss', label: 'So sánh phase' },
  { key: 'tk', label: 'Tài khoản' },
];

/** Tech-design UI: phase đang chạy (hoặc tạm dừng), không có thì phase đã kết thúc gần nhất. */
function defaultPhase(list: PhaseListItem[]): PhaseListItem | null {
  return list.find((p) => p.status === 'Running')
    ?? list.find((p) => p.status === 'Paused')
    ?? [...list].filter((p) => p.status === 'Ended').sort((a, b) => (b.endedOn ?? b.endDate).localeCompare(a.endedOn ?? a.endDate))[0]
    ?? null;
}

@Component({
  selector: 'app-student-profile',
  imports: [RouterLink, StatusBadgeComponent, CoachingStatusPanelComponent, AccountCardComponent, PhaseProgressComponent, PhaseCompareComponent,
    StudentActivitiesComponent, ReviewDeadlineCardComponent],
  templateUrl: './student-profile.component.html',
  styleUrl: './student-profile.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StudentProfileComponent implements OnInit {
  /** Route param `:id`. */
  readonly id = input.required<string>();

  private readonly api = inject(StudentsApi);
  private readonly plansApi = inject(PlansApi);

  protected readonly detail = signal<StudentDetail | null>(null);
  /** Khối Chương trình và phase (AdHoSo) — null khi chưa tải xong hoặc tải lỗi. */
  protected readonly phases = signal<PhaseListItem[] | null>(null);
  protected readonly phasesFailed = signal(false);
  protected readonly phaseStatusLabel = PHASE_STATUS_LABEL;
  protected readonly phaseStatusTone = PHASE_STATUS_TONE;
  protected readonly phaseRange = (p: PhaseListItem) => formatDateRange(p.startDate, p.endDate);
  protected readonly tabs = TABS;
  protected readonly tab = signal<ProfileTab>('tong');

  /** Bàn phím cho tablist (WAI-ARIA): ←/→ chuyển vòng, Home/End về đầu/cuối; di chuyển focus và chọn tab. */
  protected onTabKey(event: KeyboardEvent, key: ProfileTab): void {
    const i = TABS.findIndex((t) => t.key === key);
    const next =
      event.key === 'ArrowRight' ? (i + 1) % TABS.length
      : event.key === 'ArrowLeft' ? (i - 1 + TABS.length) % TABS.length
      : event.key === 'Home' ? 0
      : event.key === 'End' ? TABS.length - 1
      : -1;
    if (next < 0) return;
    event.preventDefault();
    this.tab.set(TABS[next].key);
    (event.currentTarget as HTMLElement).parentElement?.querySelectorAll<HTMLElement>('[role="tab"]')[next]?.focus();
  }
  /** F08: tiến độ của phase đang xem (tab Tổng quan + So sánh phase). */
  protected readonly progress = signal<PhaseProgress | null>(null);
  protected readonly progressFailed = signal(false);
  protected readonly progressLoading = signal(false);
  /** Phase coach đang chọn (mặc định: đang chạy / kết thúc gần nhất) — ô chọn và nút Thử lại bám theo đây. */
  protected readonly selectedPhaseId = signal<string | null>(null);
  /** Phase chọn được trong khối tiến độ: Đang chạy / Tạm dừng / Đã kết thúc. */
  protected readonly compareStatus = computed(() => (this.progressFailed() ? 'failed' : this.progressLoading() ? 'loading' : 'ready') as 'ready' | 'loading' | 'failed');
  protected readonly progressPhases = computed(() => (this.phases() ?? []).filter((p) => p.status === 'Running' || p.status === 'Paused' || p.status === 'Ended'));
  /** Số thứ tự lần chọn phase mới nhất — bỏ qua phản hồi cũ khi coach đổi phase nhanh. */
  private progressRequest = 0;
  protected readonly loadFailed = signal(false);
  protected readonly conflict = signal(false);
  protected readonly busy = signal(false);
  protected readonly pending = signal<StatusAction | null>(null);
  protected readonly statusError = signal<string | null>(null);
  protected readonly editingNote = signal(false);
  protected readonly noteDraft = signal('');
  protected readonly noteError = signal<string | null>(null);
  protected readonly actions = computed(() => {
    const d = this.detail();
    return d ? ACTIONS[d.coachingStatus] : [];
  });
  protected readonly accountAction = computed(() => {
    const d = this.detail();
    return d ? ACCOUNT_ACTIONS[d.account.state] : null;
  });
  protected readonly accountMessage = signal<{ ok: boolean; text: string } | null>(null);
  protected readonly fullDate = formatVnFullDate;

  protected readonly sections = REGISTRATION_SECTIONS;
  protected readonly coachingLabel = COACHING_STATUS_LABEL;
  protected readonly coachingTone = COACHING_STATUS_TONE;
  protected readonly accountLabel = ACCOUNT_STATUS_LABEL;
  protected readonly accountTone = ACCOUNT_STATUS_TONE;
  protected readonly initials = initialsOf;
  protected readonly formatDay = formatVnDay;
  protected readonly formatDayTime = formatVnDayTime;

  ngOnInit(): void {
    // Câu báo do form Tạo hồ sơ chuyển sang (lưu được nhưng chưa gửi được thông tin đăng nhập)
    const notice = (history.state as { notice?: unknown } | null)?.notice;
    if (typeof notice === 'string') {
      this.accountMessage.set({ ok: false, text: notice });
      history.replaceState({ ...history.state, notice: undefined }, ''); // F5/Back không hiện lại câu báo cũ
    }
    void this.load();
    void this.loadPhases();
  }

  protected async loadPhases(): Promise<void> {
    try {
      const list = await firstValueFrom(this.plansApi.listPhases(this.id()));
      this.phases.set(list);
      this.phasesFailed.set(false);
      const first = defaultPhase(list);
      if (first) await this.selectPhase(first.id);
    } catch {
      this.phasesFailed.set(true);
    }
  }

  protected async selectPhase(phaseId: string): Promise<void> {
    const request = ++this.progressRequest;
    this.selectedPhaseId.set(phaseId);
    this.progressLoading.set(true);
    this.progressFailed.set(false);
    try {
      const result = await firstValueFrom(this.api.progress(this.id(), phaseId));
      if (request !== this.progressRequest) return; // phản hồi cũ
      this.progress.set(result);
      this.progressFailed.set(false);
    } catch {
      if (request === this.progressRequest) this.progressFailed.set(true);
    } finally {
      if (request === this.progressRequest) this.progressLoading.set(false);
    }
  }

  protected async load(): Promise<void> {
    this.conflict.set(false);
    try {
      this.detail.set(await firstValueFrom(this.api.get(this.id())));
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }

  protected openPanel(action: StatusAction): void {
    this.statusError.set(null);
    this.pending.set(action);
  }

  protected closePanel(): void {
    this.pending.set(null);
    this.statusError.set(null);
  }

  // @BR-f01-p1-tai-khoan-hoc-vien-001 @BR-f01-p1-tai-khoan-hoc-vien-006 @BR-f01-p1-tai-khoan-hoc-vien-017
  protected async runAccountAction(action: AccountAction): Promise<void> {
    const d = this.detail()!;
    this.busy.set(true);
    this.accountMessage.set(null);
    try {
      const request = action.kind === 'reset' ? this.api.sendResetLink(d.id) : this.api.sendCredentials(d.id);
      this.detail.set(await firstValueFrom(request));
      this.accountMessage.set({ ok: true, text: action.done });
    } catch (error) {
      this.accountMessage.set({
        ok: false,
        text: error instanceof HttpErrorResponse && typeof error.error?.title === 'string'
          ? error.error.title
          : 'Chưa gửi được email. Vui lòng thử lại sau.',
      });
      // 409 (đã kích hoạt / chưa kích hoạt): trạng thái đã đổi ở nơi khác → tải lại để nút đúng trạng thái
      if (error instanceof HttpErrorResponse && error.status === 409) await this.load();
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f02-ho-so-hoc-vien-017 @BR-f02-ho-so-hoc-vien-018 @BR-f02-ho-so-hoc-vien-020
  protected async changeStatus(to: CoachingStatus, reason: string): Promise<void> {
    const d = this.detail()!;
    const saved = await this.save(this.api.changeStatus(d.id, to, reason, d.version), (m) => this.statusError.set(m));
    if (saved) this.closePanel();
  }

  protected startNote(d: StudentDetail): void {
    this.noteDraft.set(d.internalNote ?? '');
    this.noteError.set(null);
    this.editingNote.set(true);
  }

  protected cancelNote(): void {
    this.noteError.set(null);
    this.editingNote.set(false);
  }

  // @BR-f02-ho-so-hoc-vien-014
  protected async saveNote(): Promise<void> {
    const d = this.detail()!;
    const saved = await this.save(this.api.updateNote(d.id, this.noteDraft(), d.version), (m) => this.noteError.set(m));
    if (saved) this.editingNote.set(false);
  }

  /** F09: thẻ Hạn review tuần lưu xong → hồ sơ mới nhất (version mới). @ADR-f09-review-tuan-010 */
  protected onSaved(student: StudentDetail): void {
    this.detail.set(student);
  }

  protected text(d: StudentDetail, key: string): string {
    const value = d.registration[key];
    return typeof value === 'string' && value ? value : 'Chưa có';
  }

  protected display(d: StudentDetail, field: FieldDef): string {
    const value = d.registration[field.key];
    if (value === null || value === undefined || value === '') return '—';
    return String(value); // PO đổi 2026-12-27: mọi mục là chữ tự do — hiện nguyên văn
  }

  /** "Link ảnh toàn thân" hiện thành link "Mở ảnh" chỉ khi là địa chỉ web http(s) — chữ khác hiện nguyên văn (@BR-f02-import-excel-006). */
  protected photoLink(d: StudentDetail, field: FieldDef): string | null {
    const value = d.registration[field.key];
    return field.type === 'url' && typeof value === 'string' && /^https?:\/\//i.test(value) ? value : null;
  }

  protected label(code: string): string {
    return FIELD_LABEL[code] ?? code;
  }

  /** Gửi lệnh sửa; 409 → yêu cầu tải lại (@BR-f02-ho-so-hoc-vien-015); lỗi khác → câu báo của server. */
  private async save(request: Observable<StudentDetail>, onError: (message: string) => void): Promise<boolean> {
    this.busy.set(true);
    try {
      this.detail.set(await firstValueFrom(request));
      return true;
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 409) {
        this.conflict.set(true); // giữ nguyên khung lý do / ô ghi chú để không mất chữ đã gõ; Tải lại chỉ làm mới dữ liệu + version
      } else {
        onError(error instanceof HttpErrorResponse && typeof error.error?.title === 'string'
          ? error.error.title
          : 'Không lưu được. Vui lòng thử lại.');
      }
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
