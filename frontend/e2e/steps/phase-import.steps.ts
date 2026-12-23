import { Given, Then, When } from '@cucumber/cucumber';
import { claudePlanHtml } from '../support/claude-plan';
import { ADMIN_URL } from '../support/env';
import { expect } from '../support/expect';
import { E2EWorld } from '../support/world';

/**
 * F15 — import giáo án Claude (@ADR-f15-import-giao-an-claude-009). Học viên của scenario do step "học viên {string} đang coaching"
 * (phase-clone.steps.ts) tạo qua API và ghi vào `world.cloneStudents`.
 */
const DEFAULT_PHASES = ['Phase 2: Accumulation 2', 'Phase 3: Intensification 1'];

function useFile(world: E2EWorld, phases: string[], startDate = '2026-11-10'): void {
  world.claudePlanPhases = phases;
  world.claudePlan = claudePlanHtml(phases.map((name) => ({ name, weeks: 4 })), startDate);
}

// @BR-f15-import-giao-an-claude-006 (Given)
Given('coach có file giáo án Claude với hai phase {string} và {string}', function (this: E2EWorld, first: string, second: string) {
  useFile(this, [first, second]);
});

// @BR-f15-import-giao-an-claude-008 (Given)
Given(/^coach có file giáo án Claude ghi ngày bắt đầu (\d\d)\/(\d\d)\/(\d{4})$/,
  function (this: E2EWorld, day: string, month: string, year: string) {
    useFile(this, DEFAULT_PHASES, `${year}-${month}-${day}`);
  });

// @ADR-f15-import-giao-an-claude-009: danh sách phase → "Import file Claude" → chọn file → chờ bản xem trước
When('coach nạp file đó cho học viên {string}', async function (this: E2EWorld, fullName: string) {
  const studentId = this.cloneStudents[fullName];
  if (!studentId) throw new Error(`Scenario chưa tạo học viên "${fullName}".`);
  await this.page.goto(`${ADMIN_URL}/hoc-vien/${studentId}/giao-an`);
  await this.page.getByRole('link', { name: 'Import file Claude', exact: true }).click();
  await expect(this.page.getByRole('heading', { name: 'Import giáo án Claude', level: 1 })).toBeVisible();
  const [response] = await Promise.all([
    this.page.waitForResponse((r) => r.url().endsWith('/phase-imports/preview') && r.request().method() === 'POST'),
    this.page.getByLabel('Chọn file .html').setInputFiles(this.claudePlan!),
  ]);
  expect(response.status()).toBe(200);
});

// @BR-f15-import-giao-an-claude-006: mặc định mọi phase của file đều được chọn
Then('cả hai phase đều đang được chọn để import', async function (this: E2EWorld) {
  expect(this.claudePlanPhases).toHaveLength(2);
  for (const name of this.claudePlanPhases) {
    await expect(this.page.getByRole('checkbox', { name, exact: true })).toBeChecked();
  }
});

// @BR-f15-import-giao-an-claude-008: ngày gợi ý = ngày bắt đầu ghi trong file
Then(/^ngày bắt đầu được gợi ý là (\d\d)\/(\d\d)\/(\d{4})$/, async function (this: E2EWorld, day: string, month: string, year: string) {
  await expect(this.page.getByLabel('Ngày bắt đầu phase đầu')).toHaveValue(`${year}-${month}-${day}`);
});
