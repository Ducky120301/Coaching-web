import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { GLOSSARY } from './glossary.data';

/**
 * Thuật ngữ (prototype HvThuatNgu) — /thuat-ngu. @BR-f11-hom-nay-lich-dinh-duong-024 @ADR-f11-hom-nay-lich-dinh-duong-008: nội dung tĩnh, xem được
 * khi chưa có phase; chip "Tất cả" + từng nhóm.
 */
@Component({
  selector: 'app-glossary-page',
  templateUrl: './glossary-page.component.html',
  styleUrl: './glossary-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GlossaryPageComponent {
  protected readonly cat = signal<string>('all');
  protected readonly cats = [{ key: 'all', label: 'Tất cả' }, ...GLOSSARY.map((g) => ({ key: g.cat, label: g.cat }))];
  protected readonly groups = computed(() => GLOSSARY.filter((g) => this.cat() === 'all' || g.cat === this.cat()));
}
