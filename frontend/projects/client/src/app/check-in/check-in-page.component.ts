import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { EMPTY as NEVER_EMITS, catchError, switchMap, tap } from 'rxjs';
import { ddMM, formatNumber, weekdayLong, weekdayShort } from '../plan/plan-format';
import { MyTrackingApi } from '../tracking/my-tracking.api';
import { MyCheckIn, MyCheckInDay } from '../tracking/my-tracking.models';
import { parseNumber, problemText } from '../tracking/number-input';

// *(suy ra)* câu theo mã lỗi khi check-in chỉ xem (TrainingLogPolicy.CheckCheckIn)
const BLOCKED: Record<string, string> = {
  'training_log.coaching_ended': 'Bạn đã kết thúc coaching.',
  'training_log.future_day': 'Chưa tới ngày này.',
};
const NUMBER_INVALID = 'Số không hợp lệ.'; // *(suy ra)*
const LOAD_FAILED = 'Không tải được check-in. Thử lại sau.'; // *(suy ra)*
const EMPTY = 'chưa nhập';

// @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044: trạng thái buổi thực tế — prototype chỉ có ngày nghỉ, các câu còn lại *(suy ra)*
const SESSION_STATUS: Record<string, (name: string) => string> = {
  Completed: (n) => `${n}, hoàn thành.`,
  Draft: (n) => `${n}, lưu dở.`,
  Skipped: (n) => `${n}, bỏ buổi.`,
  NotLogged: (n) => `${n} (theo lịch, chưa ghi nhật ký).`,
};

/** Hôm nay theo giờ Việt Nam, dạng yyyy-MM-dd. */
const vnToday = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date());
/** Cân, ngủ, vòng eo: một chữ số thập phân như prototype ("72,2", "7,0"), tối đa 2 (BR-f12-nhat-ky-checkin-031/032/034). */
const decimal = (v: number) => v.toLocaleString('vi-VN', { minimumFractionDigits: 1, maximumFractionDigits: 2 });
const text = (v: number | null, format: (n: number) => string) => (v == null ? '' : format(v));

/**
 * HV04 "Check-in ngày" (prototype HvCheckIn) — /check-in?ngay=yyyy-MM-dd (mặc định hôm nay).
 * @ADR-f12-nhat-ky-checkin-009 @ADR-f12-nhat-ky-checkin-006: lưu bằng một PUT thay toàn bộ giá trị (BR-f12-nhat-ky-checkin-029); quyền ghi do server
 * quyết (`canEdit`/`blockedCode`) — web chỉ khoá ô và hiện lý do. Không có hàng đợi offline (câu "Chưa lưu. Nếu mất mạng…" của prototype ngoài phạm vi).
 */
@Component({
  selector: 'app-check-in-page',
  imports: [RouterLink],
  templateUrl: './check-in-page.component.html',
  styleUrl: './check-in-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckInPageComponent {
  private readonly api = inject(MyTrackingApi);
  readonly today = vnToday();
  readonly date = signal(this.today);
  readonly data = signal<MyCheckIn | null>(null);
  readonly weight = signal('');
  readonly steps = signal('');
  readonly sleep = signal('');
  readonly waist = signal('');
  readonly note = signal('');
  readonly training = signal<number | null>(null);
  readonly diet = signal<number | null>(null);
  readonly saved = signal(false);
  readonly error = signal<string | null>(null);

  protected readonly scale = Array.from({ length: 10 }, (_, i) => i + 1);

  readonly title = computed(() => (this.date() === this.today ? 'Check-in hôm nay' : `Check-in ${ddMM(this.date())}`));
  readonly subtitle = computed(() => {
    const d = this.data();
    if (!d) return '';
    const week = d.weekNumber ? `, tuần ${d.weekNumber}` : '';
    const day = d.actualSession ? `Buổi ${d.actualSession.name}.` : 'Ngày nghỉ theo lịch.';
    return `${weekdayLong(d.date)} ${ddMM(d.date)}${week}. ${day}`;
  });
  readonly sessionText = computed(() => {
    const s = this.data()?.actualSession;
    // (suy ra): ngày khác hôm nay → "Buổi tập ngày dd/MM:"
    const label = this.date() === this.today ? 'Buổi tập hôm nay:' : `Buổi tập ngày ${ddMM(this.date())}:`;
    if (!s) return `${label} ngày nghỉ (lấy từ lịch). Nếu bạn có tập bù, hãy ghi trong nhật ký buổi tập.`;
    return `${label} ${(SESSION_STATUS[s.status] ?? SESSION_STATUS['NotLogged'])(s.name)}`;
  });
  readonly canEdit = computed(() => this.data()?.canEdit ?? false);
  readonly blockedText = computed(() => {
    const code = this.data()?.blockedCode;
    return code ? (BLOCKED[code] ?? null) : null;
  });
  readonly askWaist = computed(() => this.data()?.metrics.includes('Waist') ?? false);
  /** Bảng "7 ngày gần nhất": API trả cũ → mới, prototype hiện mới nhất trước. */
  readonly recent = computed(() =>
    [...(this.data()?.recent ?? [])].reverse().map((r: MyCheckInDay) => ({
      date: r.date,
      day: `${weekdayShort(r.date)} ${ddMM(r.date)}`,
      kg: r.weightKg == null ? EMPTY : decimal(r.weightKg),
      steps: r.steps == null ? EMPTY : formatNumber(r.steps),
      sleep: r.sleepHours == null ? EMPTY : decimal(r.sleepHours),
    })));

  constructor() {
    // @BR-f12-nhat-ky-checkin-039: bấm dòng bảng → ?ngay= đổi → tải check-in ngày đó (sửa / ghi bù ngày đã qua)
    // switchMap huỷ lần tải ngày cũ: phản hồi chậm của ngày trước không được điền vào form của ngày hiện tại
    inject(ActivatedRoute).queryParamMap.pipe(
      tap((q) => {
        this.date.set(q.get('ngay') || this.today);
        this.data.set(null);
        this.saved.set(false);
        this.error.set(null);
      }),
      switchMap(() => this.api.checkIn(this.date()).pipe(
        catchError(() => {
          this.error.set(LOAD_FAILED);
          return NEVER_EMITS;
        }),
      )),
      takeUntilDestroyed(),
    ).subscribe((d) => this.fill(d));
  }

  private fill(d: MyCheckIn): void {
    this.data.set(d);
    this.weight.set(text(d.values.weightKg, decimal));
    this.steps.set(text(d.values.steps, (n) => formatNumber(n)));
    this.sleep.set(text(d.values.sleepHours, decimal));
    this.waist.set(text(d.values.waistCm, decimal));
    this.note.set(d.note ?? '');
    this.training.set(d.values.trainingAdherence);
    this.diet.set(d.values.dietAdherence);
  }

  // @BR-f12-nhat-ky-checkin-029: gửi đủ các chỉ số — ô trống thành chưa nhập (null); giới hạn từng chỉ số do server kiểm (BR 030–035)
  save(event: Event): void {
    event.preventDefault();
    if (!this.canEdit()) return;
    this.saved.set(false);
    this.error.set(null);
    const weightKg = parseNumber(this.weight());
    const steps = parseNumber(this.steps());
    const sleepHours = parseNumber(this.sleep());
    const waistCm = this.askWaist() ? parseNumber(this.waist()) : (this.data()?.values.waistCm ?? null);
    if ([weightKg, steps, sleepHours, waistCm].some((n) => n != null && Number.isNaN(n))) {
      this.error.set(`Chưa lưu được: ${NUMBER_INVALID}`);
      return;
    }
    const date = this.date();
    this.api.saveCheckIn(date, {
      weightKg, steps, sleepHours, trainingAdherence: this.training(), dietAdherence: this.diet(), waistCm, note: this.note().trim() || null,
    }).subscribe({
      next: (d) => {
        if (date !== this.date()) return; // đã chuyển sang ngày khác trong lúc lưu
        this.fill(d);
        this.saved.set(true);
      },
      error: (err: HttpErrorResponse) => {
        if (date !== this.date()) return; // đã chuyển sang ngày khác trong lúc lưu
        this.error.set(`Chưa lưu được: ${problemText(err)}`);
      },
    });
  }

  protected value(event: Event): string {
    return (event.target as HTMLInputElement | HTMLTextAreaElement).value;
  }

  protected ddMM = ddMM;
}
