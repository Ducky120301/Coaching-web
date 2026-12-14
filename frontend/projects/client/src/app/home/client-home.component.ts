import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { MyPlanApi } from '../plan/my-plan.api';
import { MyToday } from '../plan/my-plan.models';
import { TargetField, ddMM, formatNumber, targetText, upcomingText, weekRange, weekdayLong, weekdayShort } from '../plan/plan-format';

interface TargetCard {
  title: string;
  text: string;
}

const LOG_HINT = 'Ghi tạ và reps từng set ngay sau mỗi bài.'; // prototype HvHomNay, câu cuối mô tả thẻ buổi hôm nay

const TARGET_TITLE: Record<Exclude<TargetField, 'sleep' | 'steps'>, string> = {
  water: 'Nước hôm nay', // (suy ra) — prototype chỉ có thẻ bước
  salt: 'Muối hôm nay', // (suy ra)
};

/** Thẻ việc còn thiếu (prototype HvHomNay cột phải). */
interface TodoCard {
  title: string;
  text: string;
  link: string[];
  dot: 'warn' | 'primary';
}

/**
 * Prototype HvHomNay (`.kv/sdd/f11-prototype-HvHomNay.txt`) — @ADR-f11-hom-nay-lich-dinh-duong-009 `/hom-nay`. Gọi đúng một API
 * (NFR-f11-hom-nay-lich-dinh-duong-004). Mọi quyết định (phase hiện tại, buổi hôm nay theo phiên bản, buổi kế tiếp) ở server; màn chỉ trình bày.
 * F12 (@ADR-f12-nhat-ky-checkin-007): thẻ "Buổi hôm nay" mở nhật ký, cột "Việc còn thiếu", thẻ bước chân, chấm trạng thái dải tuần — số liệu do server tính.
 */
@Component({
  selector: 'app-client-home',
  imports: [RouterLink],
  templateUrl: './client-home.component.html',
  styleUrl: './client-home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientHomeComponent implements OnInit {
  private readonly api = inject(MyPlanApi);

  protected readonly data = signal<MyToday | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly ddMM = ddMM;
  protected readonly weekdayShort = weekdayShort;

  protected readonly dateLine = computed(() => {
    const d = this.data();
    return d ? `${weekdayLong(d.today)}, ${ddMM(d.today)}` : '';
  });

  /** "Chào Quân, hôm nay tập Push" / "…, hôm nay nghỉ" (phase Đang chạy, không có buổi) / "Chào Quân". */
  protected readonly greeting = computed(() => {
    const d = this.data();
    if (!d) return '';
    const hello = `Chào ${d.greetingName}`;
    if (d.session) return `${hello}, hôm nay tập ${d.session.name}`;
    return d.phase?.status === 'Running' ? `${hello}, hôm nay nghỉ` : hello;
  });

  /** Dòng phase cạnh lời chào — chỉ phase Đang chạy (prototype); quá ngày kết thúc dự kiến *(suy ra)*. */
  protected readonly phaseLine = computed(() => {
    const d = this.data();
    const p = d?.phase;
    if (!d || !p || p.status !== 'Running') return null;
    if (p.weekNumber !== null && d.week) return { name: p.name, rest: `, tuần ${p.weekNumber}/${p.weeks} (${weekRange(d.week.start, d.week.end)})` };
    if (d.today > p.endDate) return { name: p.name, rest: `, đã qua ngày kết thúc dự kiến ${ddMM(p.endDate)}` };
    return { name: p.name, rest: '' };
  });

  /** Câu trạng thái *(suy ra — tech-design §3 UI)*. */
  protected readonly state = computed(() => {
    const d = this.data();
    if (!d) return null;
    const p = d.phase;
    // Server không gửi phase Đã lên lịch ở `phase` (GetMyToday: phase null + upcoming) — chỉ báo "đang chuẩn bị" khi không có cả upcoming.
    if (!p) return d.upcoming ? null : 'Coach đang chuẩn bị giáo án cho bạn.';
    if (p.status === 'Paused' && p.pausedSince) return `${p.name} đang tạm dừng từ ${ddMM(p.pausedSince)}.`;
    if (p.status === 'Ended' && p.endedOn) return `${p.name} đã kết thúc ngày ${ddMM(p.endedOn)}.`;
    return null;
  });

  /** Phase Đã lên lịch (phase hiện tại hoặc phase tiếp theo) — chỉ tên + ngày hẹn (BR-f11-hom-nay-lich-dinh-duong-002). */
  protected readonly upcoming = computed(() => {
    const u = this.data()?.upcoming;
    return u ? upcomingText(u) : null;
  });

  /**
   * "Mở đầu bằng A, B, C." khi buổi không có ghi chú (prototype dùng 3 bài đầu), rồi câu prototype "Ghi tạ và reps từng set ngay sau mỗi bài."
   * (F12 có nhật ký — PO uỷ quyền 14/12/2026 khôi phục câu này).
   */
  protected readonly sessionText = computed(() => {
    const s = this.data()?.session;
    if (!s) return '';
    const first = s.exercises.slice(0, 3).map((e) => e.name);
    const intro = s.note ? s.note.trim() : first.length ? `Mở đầu bằng ${first.join(', ')}.` : '';
    // @BR-f14-chinh-hanh-vi-nho-022: chỉ hướng dẫn ghi set khi buổi Chưa ghi hoặc Lưu dở
    const hint = s.logStatus === 'Completed' || s.logStatus === 'Skipped' ? '' : LOG_HINT;
    return [intro, hint].filter(Boolean).join(' ');
  });

  protected readonly targets = computed<TargetCard[]>(() => {
    const t = this.data()?.targets;
    if (!t) return [];
    return (['water', 'salt'] as const)
      .filter((k) => t[k])
      .map((k) => ({ title: TARGET_TITLE[k], text: `Chỉ tiêu ${targetText(k, t[k])}` }));
  });

  /** @BR-f12-nhat-ky-checkin-040 @BR-f12-nhat-ky-checkin-041: việc còn thiếu do server tính; câu "Lưu dở, n/m bài." *(suy ra)*. */
  protected readonly todos = computed<TodoCard[]>(() => {
    const t = this.data()?.todos;
    if (!t) return [];
    const cards: TodoCard[] = [];
    if (t.log) {
      const progress = `${t.log.logged}/${t.log.total} bài`;
      cards.push({
        title: `Nhật ký buổi ${t.log.sessionName}`,
        text: t.log.status === 'Draft' ? `Lưu dở, ${progress}.` : `Chưa ghi ${progress}. Ghi sau khi tập xong.`,
        link: ['/nhat-ky', t.log.date],
        dot: 'warn',
      });
    }
    if (t.checkIn) {
      cards.push({ title: 'Check-in hôm nay', text: 'Cân nặng lúc vừa thức dậy, bước chân, giấc ngủ', link: ['/check-in'], dot: 'primary' });
    }
    return cards;
  });

  /** @BR-f12-nhat-ky-checkin-042: thẻ "Bước chân hôm nay" — "còn N" và thanh chỉ khi có chỉ tiêu tối thiểu. */
  protected readonly steps = computed(() => {
    const d = this.data();
    if (!d) return null;
    const s = d.steps;
    const target = targetText('steps', d.targets?.steps ?? null);
    return {
      target: target ? `Chỉ tiêu ${target}` : null,
      count: formatNumber(s.today),
      rest: s.min !== null && s.remaining !== null ? `bước, còn ${formatNumber(s.remaining)}` : 'bước',
      percent: s.min !== null ? s.percent : null,
    };
  });

  /** Chip thẻ "Buổi hôm nay": Lưu dở *(suy ra)* "Ghi tiếp buổi tập"; Hoàn thành / Bỏ buổi *(suy ra)* "Xem nhật ký buổi". */
  protected readonly sessionCta = computed(() => {
    const status = this.data()?.session?.logStatus;
    if (status === 'Draft') return 'Ghi tiếp buổi tập';
    if (status === 'Completed' || status === 'Skipped') return 'Xem nhật ký buổi';
    return 'Bắt đầu ghi buổi tập';
  });

  protected readonly menuText = computed(() => {
    const m = this.data()?.menu;
    return m ? `${formatNumber(m.kcal)} kcal, protein ${formatNumber(m.protein)} g` : null;
  });

  /** Prototype: "Pull, thứ ba 01/12" (thứ viết thường). */
  protected readonly nextText = computed(() => {
    const n = this.data()?.nextSession;
    return n ? `${n.name}, ${weekdayLong(n.date).toLowerCase()} ${ddMM(n.date)}` : null;
  });

  /** Prototype: "Push: Ngực + Vai + Tay sau". */
  protected readonly sessionTitle = computed(() => {
    const s = this.data()?.session;
    return s ? (s.muscleGroups ? `${s.name}: ${s.muscleGroups}` : s.name) : '';
  });

  protected readonly stripColumns = computed(() => `repeat(${this.data()?.week?.days.length ?? 7}, minmax(0, 1fr))`);

  ngOnInit(): void {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.today()));
      this.loadFailed.set(false);
    } catch {
      this.loadFailed.set(true);
    }
  }
}
