import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { EMPTY, Subject, catchError, switchMap, tap } from 'rxjs';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyPhase, MySession, MyToday, MyWeek } from '../plan/my-plan.models';
import { ddMM, doseText, upcomingText, weekdayLong, weekdayShort } from '../plan/plan-format';
import {
  BADGE_TEXT, currentWeekOf, dayBadge, dayMeta, dayName, defaultDay, gearLine, initialWeek, moveOptionLabel, movedFromText, phaseLine, restDayText,
  sessionWhen, visibleWeeks, weekChipLabel,
} from './schedule.models';

const LOAD_ERROR = 'Không tải được lịch tập. Thử lại sau.'; // *(suy ra)*
const MOVE_ERROR = 'Không dời được buổi. Thử lại sau.'; // *(suy ra)*

/**
 * HV02 "Lịch và giáo án" (prototype HvLich) — /lich-tap?tuan=n. Lịch tuần lấy từ API (@ADR-f11-hom-nay-lich-dinh-duong-001: buổi theo phiên bản
 * từng ngày, buổi dời giữ nội dung ngày gốc). Ngày dời được do server tính (@ADR-f11-hom-nay-lich-dinh-duong-005) — web không tự kiểm luật dời.
 */
@Component({
  selector: 'app-schedule-page',
  imports: [RouterLink],
  templateUrl: './schedule-page.component.html',
  styleUrl: './schedule-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SchedulePageComponent implements OnInit {
  private readonly api = inject(MyPlanApi);
  private readonly router = inject(Router);
  /** Mỗi lần tải tuần huỷ lần trước — phản hồi cũ không ghi đè tuần mới chọn. */
  private readonly weekLoad = new Subject<{ phaseId: string; n: number; select?: string }>();
  /** @ADR-f14-chinh-hanh-vi-nho-004: tuần học viên vừa chọn (chip đang chọn theo đây, không theo tuần đã tải). */
  protected readonly requested = signal<number | null>(null);

  constructor() {
    this.weekLoad.pipe(
      switchMap(({ phaseId, n, select }) => this.api.week(phaseId, n).pipe(
        tap((w) => {
          this.week.set(w);
          this.selected.set(select ?? defaultDay(w.days));
          this.loaded.set(true);
        }),
        catchError(() => {
          // @BR-f14-chinh-hanh-vi-nho-009: không giữ lịch tuần cũ dưới nhãn tuần mới
          this.week.set(null);
          this.loaded.set(true);
          this.error.set(LOAD_ERROR);
          return EMPTY;
        }),
      )),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe();
  }

  /** ?tuan= (withComponentInputBinding). */
  readonly tuan = input<string | undefined>();

  protected readonly todayData = signal<MyToday | null>(null);
  protected readonly week = signal<MyWeek | null>(null);
  protected readonly selected = signal<string | null>(null);
  protected readonly loaded = signal(false);
  protected readonly moving = signal(false);
  protected readonly status = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  /** ?tuan= không phải tuần xem được của phase → câu báo ngắn cạnh chip tuần (change doc 2026-12-15-lich-tuan-ngoai-phase). */
  protected readonly weekNotice = signal<string | null>(null);

  protected readonly phase = computed<MyPhase | null>(() => this.week()?.phase ?? this.todayData()?.phase ?? null);
  protected readonly weekNumbers = computed(() => {
    const p = this.phase();
    return p ? Array.from({ length: visibleWeeks(p) }, (_, i) => i + 1) : [];
  });
  /** @BR-f14-chinh-hanh-vi-nho-005: tuần hiện tại kể cả tuần quá hạn (weekNumber null). */
  protected readonly currentWeek = computed(() => {
    const d = this.todayData();
    const p = this.phase();
    if (p?.status === 'Ended') return null; // phase đã kết thúc không còn tuần hiện tại (change doc 2026-12-15-phase-ket-thuc-som-khoang-thuc-te)
    return d?.phase?.weekNumber ?? (p && d ? currentWeekOf(p, d.today) : null);
  });
  /** Ngày hôm nay theo server (giờ Việt Nam) — "Mở nhật ký buổi" chỉ cho ngày ≤ hôm nay (tech-design §3 UI HvLich). */
  protected readonly todayDate = computed(() => this.todayData()?.today ?? null);
  protected readonly selectedDay = computed(() => this.week()?.days.find((d) => d.date === this.selected()) ?? null);
  /** @BR-f14-chinh-hanh-vi-nho-010: chỉ tiêu của chính ngày nghỉ đang chọn. */
  protected readonly restText = computed(() => {
    const t = this.selectedDay()?.targets;
    return restDayText(t?.steps ?? null, t?.water ?? null);
  });

  /**
   * @BR-f11-hom-nay-lich-dinh-duong-002 @BR-f11-hom-nay-lich-dinh-duong-004: server không gửi phase Đã lên lịch ở `phase` (GetMyToday: phase null + upcoming) —
   * có upcoming thì báo tên + ngày hẹn; chỉ khi không có cả hai mới "đang chuẩn bị". Lỗi tải today → không hiện câu này (đã có thông báo lỗi).
   */
  protected readonly emptyText = computed(() => {
    const d = this.todayData();
    if (!d || d.phase) return null;
    return d.upcoming ? upcomingText(d.upcoming) : 'Coach đang chuẩn bị giáo án cho bạn.';
  });

  protected readonly badgeText = BADGE_TEXT;
  protected readonly dayBadge = dayBadge;
  protected readonly dayName = dayName;
  protected readonly dayMeta = dayMeta;
  protected readonly ddMM = ddMM;
  protected readonly weekdayShort = weekdayShort;
  protected readonly weekdayLong = weekdayLong;
  protected readonly doseText = doseText;
  protected readonly gearLine = gearLine;
  protected readonly movedFromText = movedFromText;
  protected readonly moveOptionLabel = moveOptionLabel;
  protected readonly sessionWhen = sessionWhen;
  protected readonly phaseLine = phaseLine;
  protected readonly weekChipLabel = weekChipLabel;

  ngOnInit(): void {
    this.api.today().subscribe({
      next: (today) => {
        this.todayData.set(today);
        const p = today.phase;
        if (!p) {
          this.loaded.set(true);
          return;
        }
        const requested = this.tuan()?.trim();
        const n = initialWeek(p, requested, today.today);
        // so theo số (?tuan=02 là tuần 2); chữ / số ngoài phase → NaN hoặc khác n → báo
        if (requested && Number(requested) !== n) {
          // tuần ngoài phase (server từ chối plan.week_invalid) → mở tuần mặc định, báo và sửa URL về tuần đang xem
          this.weekNotice.set(`Phase này không có tuần ${requested}. Đang xem tuần ${n}.`);
          this.router.navigate([], { queryParams: { tuan: n }, queryParamsHandling: 'merge', replaceUrl: true }).catch(() => false);
        }
        this.load(p.id, n);
      },
      error: () => {
        this.loaded.set(true);
        this.error.set(LOAD_ERROR);
      },
    });
  }

  protected pickWeek(n: number): void {
    const p = this.phase();
    // tuần đang chọn đã tải xong thì bỏ qua; tuần vừa tải lỗi thì bấm lại để thử lại (@BR-f14-chinh-hanh-vi-nho-009)
    if (!p || (n === this.requested() && this.week()?.number === n)) return;
    this.status.set(null);
    this.error.set(null);
    this.weekNotice.set(null);
    this.router.navigate([], { queryParams: { tuan: n }, queryParamsHandling: 'merge', replaceUrl: true }).catch(() => false);
    this.load(p.id, n);
  }

  protected pickDay(date: string): void {
    this.selected.set(date);
  }

  /** @BR-f11-hom-nay-lich-dinh-duong-017 @BR-f11-hom-nay-lich-dinh-duong-018: gửi lệnh dời, tải lại tuần, chọn ngày mới. */
  protected move(session: MySession, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const to = select.value;
    const p = this.phase();
    const w = this.week();
    if (!to || !p || !w || this.moving()) return;
    this.moving.set(true);
    this.status.set(null);
    this.error.set(null);
    this.api.move(p.id, session.date, to).subscribe({
      next: () => {
        this.moving.set(false);
        this.status.set(`Đã dời ${session.name} sang ${weekdayLong(to)} ${ddMM(to)}.`);
        this.load(p.id, w.number, to);
      },
      error: (e: unknown) => {
        this.moving.set(false);
        select.value = '';
        this.error.set(e instanceof HttpErrorResponse && typeof e.error?.title === 'string' ? e.error.title : MOVE_ERROR);
      },
    });
  }

  private load(phaseId: string, n: number, select?: string): void {
    this.requested.set(n);
    this.weekLoad.next({ phaseId, n, select });
  }
}
