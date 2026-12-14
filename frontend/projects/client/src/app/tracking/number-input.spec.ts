import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { OFFLINE, parseNumber, problemText } from './number-input';

describe('parseNumber', () => {
  it('reads decimal comma, decimal point and thousands dots; empty → null; text → NaN', () => {
    const cases: [string, number | null][] = [
      ['', null], ['  ', null], ['72,2', 72.2], ['22.5', 22.5], ['22,5', 22.5], ['7', 7],
      ['1.320', 1320], ['4.210', 4210], ['10.900', 10900], ['100.000', 100000], ['1.320,5', 1320.5],
      // '.' chỉ là phân cách nghìn khi đúng dạng [1-9]\d{0,2}(\.\d{3})+ — "0.500" là 0,5 chứ không phải 500
      ['0.500', 0.5], ['1.5', 1.5], ['72.25', 72.25],
    ];
    for (const [text, expected] of cases) expect(parseNumber(text), text).toBe(expected);
    expect(parseNumber('abc')).toBeNaN();
  });
});

describe('problemText', () => {
  it('takes the ProblemDetails title, then detail, else the offline line', () => {
    expect(problemText(new HttpErrorResponse({ status: 400, error: { title: 'A', detail: 'B' } }))).toBe('A');
    expect(problemText(new HttpErrorResponse({ status: 400, error: { detail: 'B' } }))).toBe('B');
    expect(problemText(new HttpErrorResponse({ status: 0 }))).toBe(OFFLINE);
    expect(problemText(new HttpErrorResponse({ status: 500 }))).toBe(OFFLINE);
    expect(problemText(new HttpErrorResponse({ status: 0 }), 'Lỗi riêng')).toBe(OFFLINE);
    expect(problemText(new HttpErrorResponse({ status: 500 }), 'Lỗi riêng')).toBe('Lỗi riêng');
    expect(OFFLINE).toBe('Không kết nối được máy chủ. Thử lại sau.');
  });
});
