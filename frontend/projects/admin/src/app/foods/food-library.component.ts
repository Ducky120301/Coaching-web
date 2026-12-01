import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { ICONS, StatusBadgeComponent } from '@coaching/shared';
import { firstValueFrom } from 'rxjs';
import { problemTitle } from '../exercises/exercises.api';
import { FOOD_GROUPS, FoodGroup, FoodListItem, basisLabel, groupLabel } from './food.models';
import { FoodsApi } from './foods.api';
import { formatNutrition } from './nutrition-format';

const ALL = 'all';
const HIDDEN = 'hidden';
type ChipId = typeof ALL | typeof HIDDEN | FoodGroup;
type Tone = 'ok' | 'warn';

/**
 * Thư viện thực phẩm — prototype chưa có màn này; khung AdThuVien như F03, bảng đầy đủ không aside (PO chọn 2026-11-30).
 * Chip "Đã ẩn" xem thực phẩm đã ẩn (@BR-f04-thu-vien-thuc-pham-008); tìm/lọc ở server (@BR-f04-thu-vien-thuc-pham-010, 011).
 */
@Component({
  selector: 'app-food-library',
  imports: [RouterLink, StatusBadgeComponent],
  template: `
    <header class="head">
      <div>
        <h1>Thư viện thực phẩm</h1>
        <p class="summary">{{ summary() }}</p>
      </div>
      <a class="create" routerLink="/thu-vien/thuc-pham/moi">
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"
             stroke-linecap="round" [innerHTML]="plusIcon"></svg>Thêm thực phẩm</a>
    </header>

    <div class="search-row">
      <div class="search">
        <label for="q" class="sr-only">Tìm thực phẩm</label>
        <input id="q" type="search" placeholder="Tìm theo tên thực phẩm, gõ xong bấm Enter"
               (keydown.enter)="onSearch($any($event.target).value)" (change)="onSearch($any($event.target).value)" />
      </div>
    </div>

    <div role="tablist" aria-label="Nhóm thực phẩm" class="groups">
      @for (c of chips(); track c.id) {
        <button type="button" role="tab" class="chip" [class.on]="chip() === c.id" [attr.aria-selected]="chip() === c.id"
                (click)="pickChip(c.id)">{{ c.label }}</button>
      }
    </div>

    @if (message(); as m) {
      <p class="msg" [class.ok]="m.tone === 'ok'" role="status">{{ m.text }}</p>
    }

    <div class="table-wrap">
      @if (table(); as list) {
        @if (list.length > 0) {
          <table>
            <thead>
              <tr>
                <th scope="col">Thực phẩm</th>
                <th scope="col">Nhóm</th>
                <th scope="col">Tính trên</th>
                <th scope="col" class="num">kcal</th>
                <th scope="col" class="num">Carb</th>
                <th scope="col" class="num">Fat</th>
                <th scope="col" class="num">Pro</th>
                <th scope="col"><span class="sr-only">Thao tác</span></th>
              </tr>
            </thead>
            <tbody>
              @for (r of list; track r.id) {
                <tr>
                  <th scope="row">
                    <span class="name">{{ r.name }}</span>
                    @if (r.isHidden) {
                      <dbx-status-badge class="hidden-badge" tone="paused" [dense]="true">Đã ẩn</dbx-status-badge>
                    }
                  </th>
                  <td class="text">{{ r.groupText }}</td>
                  <td class="text">{{ r.basis }}</td>
                  <td class="num">{{ r.kcalText }}</td>
                  <td class="num">{{ r.carbText }}</td>
                  <td class="num">{{ r.fatText }}</td>
                  <td class="num">{{ r.proteinText }}</td>
                  <td>
                    <div class="row-actions">
                      <a class="row-btn" [routerLink]="['/thu-vien/thuc-pham', r.id, 'sua']">Sửa</a>
                      <button type="button" class="row-btn" [disabled]="busy()" (click)="toggleHidden(r)">{{ r.isHidden ? 'Bỏ ẩn' : 'Ẩn' }}</button>
                      <button type="button" class="danger" [disabled]="busy()" (click)="remove(r)">Xoá</button>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p class="empty">{{ emptyText() }}</p>
        }
      } @else if (failed()) {
        <p class="empty" role="alert">Không tải được thư viện thực phẩm. Vui lòng tải lại trang.</p>
      }
    </div>
  `,
  styles: `
    /* Khung AdThuVien (giá trị nguyên văn như exercise-library.component.ts F03) */
    :host { display: flex; flex-direction: column; gap: 22px; box-sizing: border-box; padding: 28px clamp(16px, 3vw, 44px) 48px; }
    .head { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 16px; align-items: flex-end; }
    h1 { margin: 0; font-family: var(--font-head); font-weight: 800; font-size: 46px; line-height: 1.05; }
    .summary { margin: 6px 0 0; font-size: 14px; color: var(--ink2); }
    .create { height: 50px; padding: 0 26px; border-radius: 999px; border: 0; background: var(--primary); color: var(--onPrimary);
      font-family: var(--font-head); font-weight: 700; font-size: 20px; cursor: pointer; display: inline-flex; align-items: center; gap: 8px;
      text-decoration: none; box-sizing: border-box; }
    .create:hover { color: var(--onPrimary); }
    .search-row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .search { flex: 1 1 280px; }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    #q { box-sizing: border-box; width: 100%; height: 48px; border-radius: 14px; border: 1px solid var(--field); background: var(--surface);
      color: var(--ink); padding: 0 14px; font: inherit; font-size: 15px; }
    .groups { display: flex; flex-wrap: wrap; gap: 8px; }
    .chip { height: 40px; padding: 0 16px; border-radius: 999px; font: inherit; font-size: 14px; cursor: pointer;
      background: var(--surface); color: var(--ink); border: 1px solid var(--field); }
    .chip.on { background: var(--primary); color: var(--onPrimary); border: 0; font-weight: 600; }
    .msg { margin: 0; border-radius: 12px; padding: 10px 14px; font-size: 14px; font-weight: 600; background: var(--warnBg); color: var(--warn); }
    .msg.ok { background: var(--okBg); color: var(--okInk); }
    .table-wrap { position: relative; min-width: 0; overflow-x: auto; border: 1px solid var(--line); border-radius: 12px; background: var(--tableBg); }
    table { width: 100%; min-width: 760px; border-collapse: collapse; font-size: 14px; }
    thead th { padding: 12px 14px; font-weight: 500; font-size: 13px; color: var(--muted); text-align: left; border-bottom: 1px solid var(--line); }
    tbody th, tbody td { padding: 11px 14px; border-bottom: 1px solid var(--rowLine); }
    tbody th { text-align: left; font-weight: 600; color: var(--ink); }
    tbody tr:hover { background: var(--rowHover); }
    .hidden-badge { display: inline-block; margin-left: 8px; vertical-align: middle; }
    td.text { color: var(--ink2); white-space: nowrap; }
    /* Số liệu: Barlow Condensed tabular-nums, căn phải như cột cuối bảng AdThuVien */
    thead th.num { text-align: right; }
    td.num { text-align: right; color: var(--ink2); white-space: nowrap; font-family: var(--font-head); font-weight: 600; font-size: 16px;
      font-variant-numeric: tabular-nums; }
    .row-actions { display: flex; justify-content: flex-end; align-items: center; gap: 6px; }
    .row-btn { box-sizing: border-box; display: inline-flex; align-items: center; height: 36px; padding: 0 14px; border-radius: 999px;
      border: 1px solid var(--field); background: var(--surface); color: var(--ink); font: inherit; font-weight: 600; font-size: 14px;
      cursor: pointer; text-decoration: none; white-space: nowrap; }
    .row-btn:hover { color: var(--ink); }
    .danger { height: 36px; padding: 0 8px; border: 0; background: transparent; color: var(--alert); font: inherit; font-weight: 600;
      font-size: 14px; text-decoration: underline; cursor: pointer; }
    .row-btn:disabled, .danger:disabled { opacity: .6; cursor: default; }
    .empty { margin: 0; padding: 32px; text-align: center; color: var(--muted); }
    @media (max-width: 879.98px) {
      h1 { font-size: 38px; }
      /* 390px: bảng cuộn ngang trong khung, cột tên dính trái (tech-design §7) */
      thead th:first-child, tbody th { position: sticky; left: 0; z-index: 1; background: var(--tableBg); box-shadow: inset -1px 0 0 var(--line); }
      tbody tr:hover th { background: var(--rowHover); }
      tbody th { min-width: 150px; }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FoodLibraryComponent implements OnInit {
  private readonly api = inject(FoodsApi);
  private readonly sanitizer = inject(DomSanitizer);
  /** Chống trả lời đến trễ khi coach bấm chip/tìm liên tiếp. */
  private listSeq = 0;

  protected readonly plusIcon = this.sanitizer.bypassSecurityTrustHtml(ICONS.plus);

  /** Thực phẩm không ẩn, không lọc — để đếm theo nhóm và dòng tóm tắt. */
  protected readonly all = signal<FoodListItem[]>([]);
  protected readonly rows = signal<FoodListItem[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly chip = signal<ChipId>(ALL);
  protected readonly query = signal('');
  protected readonly message = signal<{ tone: Tone; text: string } | null>(null);
  protected readonly busy = signal(false);

  protected readonly filtered = computed(() => this.chip() !== ALL || this.query() !== '');

  protected readonly chips = computed(() => {
    const all = this.all();
    return [
      { id: ALL as ChipId, label: `Tất cả (${all.length})` },
      ...FOOD_GROUPS.map((g) => ({ id: g.value as ChipId, label: `${g.label} (${all.filter((x) => x.group === g.value).length})` })),
      { id: HIDDEN as ChipId, label: 'Đã ẩn' },
    ];
  });

  /** @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-007: "100g"/"1 quả"; số 1 chữ số thập phân; không tính macro "—". */
  protected readonly table = computed(() => this.rows()?.map((r) => ({
    ...r,
    groupText: groupLabel(r.group),
    basis: basisLabel(r.unit),
    kcalText: formatNutrition(r.kcal),
    carbText: formatNutrition(r.carb),
    fatText: formatNutrition(r.fat),
    proteinText: formatNutrition(r.protein),
  })) ?? null);

  protected readonly summary = computed(() => {
    let text = `${this.all().length} thực phẩm.`;
    const rows = this.rows();
    if (this.filtered() && rows) text += ` Đang hiện ${rows.length} thực phẩm.`;
    return text;
  });

  protected readonly emptyText = computed(() => {
    if (this.chip() === HIDDEN && !this.query()) return 'Chưa có thực phẩm nào đang ẩn.';
    return this.filtered()
      ? 'Không tìm thấy thực phẩm phù hợp.'
      : 'Chưa có thực phẩm nào trong thư viện. Bấm Thêm thực phẩm để thêm thực phẩm đầu tiên.';
  });

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  protected pickChip(id: ChipId): void {
    this.chip.set(id);
    void this.reload();
  }

  protected onSearch(value: string): void {
    const q = value.trim();
    if (q === this.query()) return; // Enter rồi rời ô cùng từ khoá: không tìm lại
    this.query.set(q);
    void this.reload();
  }

  // @BR-f04-thu-vien-thuc-pham-008: ẩn / bỏ ẩn rồi tải lại danh sách đang xem và số đếm
  protected async toggleHidden(r: FoodListItem): Promise<void> {
    this.busy.set(true);
    this.message.set(null);
    try {
      const updated = await firstValueFrom(r.isHidden ? this.api.unhide(r.id) : this.api.hide(r.id));
      this.message.set({
        tone: 'ok',
        text: updated.isHidden
          ? `Đã ẩn thực phẩm "${updated.name}". Xem lại ở mục Đã ẩn.`
          : `Đã bỏ ẩn thực phẩm "${updated.name}".`,
      });
      await this.refresh();
    } catch (error) {
      this.message.set({ tone: 'warn', text: problemTitle(error, 'Không lưu được. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
  }

  // @BR-f04-thu-vien-thuc-pham-009: hỏi xác nhận; 409 food.in_use → câu của server (gợi ý ẩn)
  protected async remove(r: FoodListItem): Promise<void> {
    if (!window.confirm(`Xoá thực phẩm "${r.name}" khỏi thư viện? Không hoàn tác được.`)) return;
    this.busy.set(true);
    this.message.set(null);
    try {
      await firstValueFrom(this.api.remove(r.id));
      this.message.set({ tone: 'ok', text: `Đã xoá thực phẩm "${r.name}".` });
      await this.refresh();
    } catch (error) {
      this.message.set({ tone: 'warn', text: problemTitle(error, 'Không xoá được thực phẩm. Vui lòng thử lại.') });
    } finally {
      this.busy.set(false);
    }
  }

  /** Tải lại danh sách đang xem; khi đang lọc thì tải thêm danh sách mặc định để đếm. */
  private async refresh(): Promise<void> {
    await Promise.all([this.reload(), this.filtered() ? this.reloadCounts() : Promise.resolve()]);
  }

  private countsLoaded = false;

  private async reloadCounts(): Promise<void> {
    try {
      this.all.set(await firstValueFrom(this.api.list()));
      this.countsLoaded = true;
    } catch {
      /* giữ số đếm cũ */
    }
  }

  private async reload(): Promise<void> {
    const seq = ++this.listSeq;
    const chip = this.chip();
    let rows: FoodListItem[];
    try {
      rows = await firstValueFrom(this.api.list({
        q: this.query(),
        group: chip === ALL || chip === HIDDEN ? null : chip,
        hidden: chip === HIDDEN,
      }));
    } catch {
      if (seq === this.listSeq) {
        this.rows.set(null);
        this.failed.set(true);
      }
      return;
    }
    if (seq !== this.listSeq) return;
    this.failed.set(false);
    this.rows.set(rows);
    if (!this.filtered()) {
      this.all.set(rows);
      this.countsLoaded = true;
    } else if (!this.countsLoaded) {
      await this.reloadCounts(); // lọc trước khi danh sách đầu tiên về: vẫn phải có số đếm
    }
  }
}
