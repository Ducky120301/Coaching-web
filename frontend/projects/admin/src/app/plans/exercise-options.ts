import { Categories, ExerciseListItem } from '../exercises/exercise.models';

export interface LibraryItem {
  id: string;
  name: string;
}

/** Một `<optgroup>` của ô chọn bài (prototype LIBG: nhóm cơ → tên bài). */
export interface LibraryGroup {
  group: string;
  items: LibraryItem[];
}

/** Nhóm bài theo nhóm cơ; thứ tự nhóm theo danh mục (SortOrder), nhóm không có trong danh mục xếp cuối theo tên; bài giữ thứ tự tên của API. */
export function groupLibrary(items: readonly ExerciseListItem[], categories: Categories | null): LibraryGroup[] {
  const order = categories?.muscleGroups.map((c) => c.name) ?? [];
  const groups = new Map<string, LibraryItem[]>();
  for (const e of items) {
    const list = groups.get(e.muscleGroup) ?? [];
    list.push({ id: e.id, name: e.name });
    groups.set(e.muscleGroup, list);
  }
  const rank = (g: string) => {
    const i = order.indexOf(g);
    return i < 0 ? order.length : i;
  };
  return [...groups.entries()]
    .sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b, 'vi'))
    .map(([group, list]) => ({ group, items: list }));
}
