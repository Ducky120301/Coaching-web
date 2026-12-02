import { afterEach, describe, expect, it, vi } from 'vitest';
import { UNSAVED_CHANGES_PROMPT, unsavedChangesGuard } from './unsaved-changes.guard';

// NFR-f05a-phase-buoi-tap-003
describe('unsavedChangesGuard', () => {
  afterEach(() => vi.restoreAllMocks());
  const leave = (dirty: boolean) => unsavedChangesGuard({ hasUnsavedChanges: () => dirty }, null!, null!, null!);

  it('lets the coach leave without asking when nothing changed', () => {
    const confirm = vi.spyOn(window, 'confirm');
    expect(leave(false)).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
  });

  it('asks before leaving with unsaved changes and stays when the coach cancels', () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    expect(leave(true)).toBe(false);
    expect(leave(true)).toBe(true);
    expect(confirm).toHaveBeenCalledWith(UNSAVED_CHANGES_PROMPT);
  });
});
