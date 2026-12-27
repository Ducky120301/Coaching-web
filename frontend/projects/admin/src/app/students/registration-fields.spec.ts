import { describe, expect, it } from 'vitest';
import {
  FIELD_LABEL, FORM_FIELDS, FORM_SECTIONS, REGISTRATION_FIELDS, toFormValues, toPayload,
} from './registration-fields';
import { StudentDetail } from './student.models';

const REMOVED = ['availability', 'equipment', 'bodyFatPercent', 'bodyFatMethod', 'weightBeforeLiftingKg', 'heightThenCm',
  'photoFrontUrl', 'photoBackUrl', 'photoLeftUrl', 'photoRightUrl'];

describe('registration fields', () => {
  // @BR-f02-import-excel-001 @BR-f02-import-excel-003 @BR-f02-import-excel-004 @BR-f02-import-excel-005 @BR-f02-import-excel-006 @BR-f02-import-excel-007
  it('follows the Google Form: no Lịch rảnh / Dụng cụ, merged items, one full-body photo link, without Gán giáo án', () => {
    expect(FORM_SECTIONS.map((s) => s.title)).toEqual([
      'Tài khoản và gói', 'Số đo cơ thể hiện tại', 'Tập luyện hiện tại', 'Ăn uống, sinh hoạt và môi trường sống',
      'Chương trình tập sắp tới', 'Kỳ vọng và cảm nhận', 'Chỉ coach thấy',
    ]);
    const labels = FORM_FIELDS.map((f) => f.label);
    for (const gone of ['Lịch rảnh', 'Dụng cụ', 'Gán giáo án', 'Cách đo mỡ', 'Chiều cao khi đó', 'Ảnh mặt trước (link)']) {
      expect(labels).not.toContain(gone);
    }
    for (const key of REMOVED) expect(FORM_FIELDS.some((f) => f.key === key)).toBe(false);

    const byKey = Object.fromEntries(FORM_FIELDS.map((f) => [f.key, f]));
    expect(byKey['trainingYears']).toMatchObject({ label: 'Số năm tập luyện', type: 'text', required: true });
    expect(byKey['trainingYears'].options).toBeUndefined();
    expect(byKey['bodyFatAndMethod']).toMatchObject({ label: 'Mỡ cơ thể và cách đo', type: 'text', required: false });
    expect(byKey['weightHeightBeforeLifting'])
      .toMatchObject({ label: 'Cân nặng và chiều cao trước khi tập tạ', type: 'area', required: true, wide: true });
    expect(byKey['bodyPhotoUrl']).toMatchObject({ label: 'Link ảnh toàn thân', type: 'url', required: true, wide: true });
    expect(FORM_SECTIONS[1].fields.at(-1)?.key).toBe('bodyFatAndMethod');
    expect(FORM_SECTIONS[2].fields.map((f) => f.key)).toEqual([
      'trainingYears', 'weeklyTrainingTime', 'weightHeightBeforeLifting', 'trainingGoal', 'currentTraining', 'medicalHistory',
    ]);
    expect(FORM_SECTIONS[4].fields.map((f) => f.key)).toEqual(['sessionsPerWeek', 'programStyle', 'bodyPhotoUrl']);

    expect(REGISTRATION_FIELDS).toHaveLength(37);
    expect(FORM_FIELDS.filter((f) => f.required)).toHaveLength(26);
    expect(FIELD_LABEL['bodyPhotoUrl']).toBe('Link ảnh toàn thân');
  });

  // @BR-f02-ho-so-hoc-vien-008 (PO đổi 2026-12-26): giá, cân nặng, số đo là chữ tự do một dòng, không đơn vị
  it('makes price, weight and girths free one-line text without a unit', () => {
    const byKey = Object.fromEntries(FORM_FIELDS.map((f) => [f.key, f]));
    for (const key of ['price', 'weightKg', 'chestCm', 'bellyCm', 'waistCm', 'hipCm', 'rightArmCm', 'leftArmCm', 'rightThighCm', 'leftThighCm']) {
      expect(byKey[key].type).toBe('text');
      expect(byKey[key].unit).toBeUndefined();
    }
    expect(byKey['price'].required).toBe(true);
    expect(byKey['weightKg'].required).toBe(true);
  });

  // PO đổi 2026-12-27: mọi mục là chữ tự do — tuổi, chiều cao, ngày là ô chữ; mục có danh sách là ô chữ kèm gợi ý
  it('makes every registration field free text, lists become suggestions', () => {
    const byKey = Object.fromEntries(FORM_FIELDS.map((f) => [f.key, f]));
    for (const key of ['age', 'heightCm', 'transferDate']) {
      expect(byKey[key].type).toBe('text');
      expect(byKey[key].unit).toBeUndefined();
    }
    for (const key of ['pack', 'foodBudgetReadiness', 'activityLevel', 'stressLevel', 'sleepDuration', 'sessionsPerWeek', 'programStyle']) {
      expect(byKey[key].type).toBe('suggest');
      expect(byKey[key].options!.length).toBeGreaterThan(0);
    }
    expect(REGISTRATION_FIELDS.every((f) => ['text', 'area', 'suggest', 'url'].includes(f.type))).toBe(true);
  });

  it('builds the API payload with every value as trimmed text', () => {
    const { payload, errors } = toPayload({ fullName: ' Lan ', email: 'lan@gmail.com', weightKg: '72,5', age: ' khoảng 30 ', pack: 'Gói VIP', transferDate: 'đầu tháng 12', internalNote: ' Gối phải ' });
    expect(payload.fullName).toBe('Lan');
    expect(payload.registration['weightKg']).toBe('72,5');
    expect(payload.registration['age']).toBe('khoảng 30');
    expect(payload.registration['pack']).toBe('Gói VIP');
    expect(payload.registration['transferDate']).toBe('đầu tháng 12');
    expect(payload.registration['trainingGoal']).toBeNull();
    expect(payload.internalNote).toBe('Gối phải');
    expect(errors).toEqual({});
  });

  // @BR-f02-import-excel-003 @BR-f02-import-excel-004 @BR-f02-import-excel-005 @BR-f02-import-excel-006: chữ giữ nguyên văn (chỉ trim), không đổi sang số
  it('sends the merged text items verbatim and never sends removed keys', () => {
    const { payload, errors } = toPayload({
      trainingYears: '1', bodyFatAndMethod: '18% đo InBody', weightHeightBeforeLifting: '60kg, 1m70',
      bodyPhotoUrl: ' https://drive.google.com/open?id=abc ', availability: 'T3–T7 buổi tối',
    });
    expect(errors).toEqual({});
    expect(payload.registration['trainingYears']).toBe('1');
    expect(payload.registration['bodyFatAndMethod']).toBe('18% đo InBody');
    expect(payload.registration['weightHeightBeforeLifting']).toBe('60kg, 1m70');
    expect(payload.registration['bodyPhotoUrl']).toBe('https://drive.google.com/open?id=abc');
    for (const key of REMOVED) expect(key in payload.registration).toBe(false);
    expect(Object.keys(payload.registration)).toHaveLength(37);
  });

  it('shows stored text verbatim in the form', () => {
    const values = toFormValues({ fullName: 'Lan', email: 'lan@gmail.com', internalNote: null,
      registration: { heightCm: '172,5', weightKg: 'khoảng 72kg', age: '28', transferDate: '25/11/2026', trainingYears: '2 năm' } } as unknown as StudentDetail);
    expect(values['heightCm']).toBe('172,5');
    expect(values['weightKg']).toBe('khoảng 72kg');
    expect(values['age']).toBe('28');
    expect(values['transferDate']).toBe('25/11/2026');
    expect(values['trainingYears']).toBe('2 năm');
    expect(values['internalNote']).toBe('');
  });
});
