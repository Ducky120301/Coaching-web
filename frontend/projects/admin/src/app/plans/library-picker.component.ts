import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';

export const LIBRARY_PICKER_PLACEHOLDER = '— Chọn —';
export const LIBRARY_PICKER_SEARCH = 'Tìm trong thư viện';
export const LIBRARY_PICKER_EMPTY = 'Không có mục khớp';

/** Một lựa chọn: `search` = chữ dùng để tìm (mặc định là nhãn), vd. "tên dụng cụ nhóm cơ". */
export interface PickerOption {
  value: string;
  label: string;
  search?: string;
}

/** Khoá tìm: bỏ dấu, đ → d, chữ thường, gộp khoảng trắng — gõ "uc ga" hay "đùi" đều tìm được. */
export function librarySearchKey(text: string): string {
  return text.replace(/đ/g, 'd').replace(/Đ/g, 'D').normalize('NFD').replace(/[̀-ͯ]/g, '')
    .toLowerCase().replace(/\s+/g, ' ').trim();
}

/** Lựa chọn khớp mọi từ đã gõ (thứ tự bất kỳ); `keep` (mục đang chọn) và mục `pinned` luôn giữ. */
export function filterOptions(options: readonly PickerOption[], query: string, keep: string, pinned: readonly string[] = []): PickerOption[] {
  const words = librarySearchKey(query).split(' ').filter((w) => w.length > 0);
  if (words.length === 0) return [...options];
  return options.filter((o) => o.value === keep || pinned.includes(o.value)
    || words.every((w) => librarySearchKey(o.search ?? o.label).includes(w)));
}

let nextId = 0;

/**
 * Ô chọn có tìm kiếm (combobox): bấm mở danh sách, ô tìm nằm đầu danh sách, gõ để lọc, ↑/↓ + Enter hoặc bấm để chọn, Esc / rời ô để đóng.
 * Dùng cho cột "Mục thư viện" khi import giáo án Claude (@BR-f15-import-giao-an-claude-014, PO bổ sung 2026-12-27).
 */
@Component({
  selector: 'app-library-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="lp" (focusout)="onFocusOut($event)" (keydown.escape)="close(true)">
      <button #trigger type="button" class="trigger" [class.placeholder]="!current()" aria-haspopup="listbox"
        [attr.aria-expanded]="open()" [attr.aria-label]="label()" (click)="toggle()">
        <span class="text">{{ current()?.label ?? placeholder }}</span>
        <svg viewBox="0 0 24 24" width="16" height="16" aria-hidden="true"><path d="M6 9l6 6 6-6" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>
      </button>
      @if (open()) {
        <div class="panel" [style.top.px]="place().top" [style.left.px]="place().left" [style.width.px]="place().width">
          <input #search class="find" type="search" autocomplete="off" role="combobox" aria-autocomplete="list" aria-expanded="true"
            [attr.aria-controls]="listId" [attr.aria-activedescendant]="activeId()" [attr.aria-label]="'Tìm — ' + label()"
            [placeholder]="searchText" [value]="query()" (input)="onQuery($any($event.target).value)" (keydown)="onKey($event)">
          <ul class="list" role="listbox" [id]="listId" [attr.aria-label]="label()">
            @for (o of filtered(); track o.value; let i = $index) {
              <li role="option" [id]="listId + '-' + i" [attr.aria-selected]="o.value === value()" [class.active]="i === active()"
                [class.selected]="o.value === value()" (mousedown)="$event.preventDefault()" (click)="pick(o)" (mouseenter)="active.set(i)">{{ o.label }}</li>
            }
            @if (noMatch()) {
              <li class="empty" aria-disabled="true">{{ emptyText }}</li>
            }
          </ul>
        </div>
      }
    </div>
  `,
  styles: `
    :host { display: block; min-width: 220px; }
    .lp { position: relative; }
    .trigger { width: 100%; height: 40px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink);
      padding: 0 10px; font: inherit; font-size: 14px; display: flex; align-items: center; justify-content: space-between; gap: 8px; cursor: pointer;
      text-align: left; }
    .trigger.placeholder { color: var(--muted); }
    .trigger .text { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .trigger svg { flex: 0 0 auto; color: var(--muted); }
    .panel { position: fixed; z-index: 50; min-width: 260px; box-sizing: border-box; background: var(--surface);
      border: 1px solid var(--line); border-radius: 12px; box-shadow: 0 8px 24px rgba(36, 18, 29, .12); padding: 8px; display: flex;
      flex-direction: column; gap: 6px; }
    .find { height: 40px; border-radius: 10px; border: 1px solid var(--field); background: var(--surface); color: var(--ink); padding: 0 10px;
      font: inherit; font-size: 14px; width: 100%; box-sizing: border-box; }
    .find::placeholder { color: var(--faint); }
    .list { list-style: none; margin: 0; padding: 0; max-height: 280px; overflow-y: auto; }
    .list li { padding: 8px 10px; border-radius: 10px; font-size: 14px; line-height: 1.4; cursor: pointer; color: var(--ink); }
    .list li.active { background: var(--rowHover); }
    .list li.selected { font-weight: 600; color: var(--primary); }
    .list li.empty { cursor: default; color: var(--muted); }
  `,
})
export class LibraryPickerComponent {
  readonly options = input.required<readonly PickerOption[]>();
  readonly value = input('');
  readonly label = input('');
  /** Luôn hiện dù đang tìm (vd. "Bỏ"). */
  readonly pinned = input<readonly string[]>([]);
  readonly picked = output<string>();

  protected readonly placeholder = LIBRARY_PICKER_PLACEHOLDER;
  protected readonly searchText = LIBRARY_PICKER_SEARCH;
  protected readonly emptyText = LIBRARY_PICKER_EMPTY;
  protected readonly listId = `lp-${++nextId}`;
  protected readonly open = signal(false);
  protected readonly query = signal('');
  protected readonly active = signal(0);
  /** Panel dùng position: fixed để không bị bảng (overflow-x: auto) cắt mất. */
  protected readonly place = signal({ top: 0, left: 0, width: 260 });

  private readonly host = inject(ElementRef<HTMLElement>);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.close(false));
  }
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('trigger');
  private readonly search = viewChild<ElementRef<HTMLInputElement>>('search');

  protected readonly current = computed(() => this.options().find((o) => o.value === this.value() && o.value !== '') ?? null);
  protected readonly filtered = computed(() => filterOptions(this.options(), this.query(), this.value(), this.pinned()));
  /** Không còn mục nào ngoài mục luôn hiện (“Bỏ”). */
  protected readonly noMatch = computed(() => this.filtered().every((o) => this.pinned().includes(o.value)));
  protected readonly activeId = computed(() => (this.filtered().length > 0 ? `${this.listId}-${this.active()}` : null));

  protected toggle(): void {
    if (this.open()) {
      this.close(false);
      return;
    }
    this.query.set('');
    const at = this.filtered().findIndex((o) => o.value === this.value());
    this.active.set(at < 0 ? 0 : at);
    const rect = this.trigger()?.nativeElement.getBoundingClientRect();
    if (rect) this.place.set({ top: rect.bottom + 4, left: rect.left, width: Math.max(rect.width, 260) });
    this.open.set(true);
    document.addEventListener('scroll', this.onScroll, true);
    window.addEventListener('resize', this.onResize);
    setTimeout(() => {
      this.search()?.nativeElement.focus();
      this.scrollActive();
    });
  }

  protected onQuery(value: string): void {
    this.query.set(value);
    this.active.set(0);
  }

  protected onKey(event: KeyboardEvent): void {
    const count = this.filtered().length;
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (count === 0) return;
      const step = event.key === 'ArrowDown' ? 1 : -1;
      this.active.set((this.active() + step + count) % count);
      this.scrollActive();
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const option = this.filtered()[this.active()];
      if (option) this.pick(option);
    }
  }

  protected pick(option: PickerOption): void {
    this.close(true);
    if (option.value !== this.value()) this.picked.emit(option.value);
  }

  protected close(refocus: boolean): void {
    if (!this.open()) return;
    this.open.set(false);
    document.removeEventListener('scroll', this.onScroll, true);
    window.removeEventListener('resize', this.onResize);
    if (refocus) this.trigger()?.nativeElement.focus();
  }

  protected onFocusOut(event: FocusEvent): void {
    const next = event.relatedTarget as Node | null;
    if (!next || !(this.host.nativeElement as HTMLElement).contains(next)) this.close(false);
  }

  /** Cuộn trang (không phải cuộn trong danh sách) → đóng, vì panel cố định theo vị trí lúc mở. */
  private readonly onScroll = (event: Event): void => {
    const target = event.target;
    if (target instanceof Node && (this.host.nativeElement as HTMLElement).contains(target)) return;
    this.close(false);
  };

  private readonly onResize = (): void => this.close(false);

  private scrollActive(): void {
    setTimeout(() => document.getElementById(`${this.listId}-${this.active()}`)?.scrollIntoView?.({ block: 'nearest' }));
  }
}
