import { CanDeactivateFn } from '@angular/router';

export interface HasUnsavedChanges {
  hasUnsavedChanges(): boolean;
}

export const UNSAVED_CHANGES_PROMPT = 'Có thay đổi chưa lưu. Rời trang và bỏ các thay đổi này?';

/** NFR-f05a-phase-buoi-tap-003: rời màn soạn khi còn thay đổi chưa lưu thì hỏi xác nhận (điều hướng trong app). */
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) =>
  !component.hasUnsavedChanges() || window.confirm(UNSAVED_CHANGES_PROMPT);
