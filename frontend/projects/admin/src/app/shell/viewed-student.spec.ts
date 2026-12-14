import { describe, expect, it } from 'vitest';
import { viewedSection, viewedStudentId } from './viewed-student';

describe('viewedStudentId', () => {
  it.each([
    ['/hoc-vien/s1', 's1'],
    ['/hoc-vien/s1/sua', 's1'],
    ['/hoc-vien/s1/giao-an', 's1'],
    ['/hoc-vien/s1/giao-an/p1/them-buoi', 's1'],
    ['/hoc-vien/s1?tab=x', 's1'],
    ['/hoc-vien/s1#a', 's1'],
  ])('reads the student of %s', (url, id) => {
    expect(viewedStudentId(url)).toBe(id);
  });

  it.each(['/hoc-vien/moi', '/dashboard', '/thu-vien/bai-tap', '/', '/hoc-vien'])('has no student on %s', (url) => {
    expect(viewedStudentId(url)).toBeNull();
  });
});

// @ADR-f10-chuyen-phase-006: rail đánh dấu "Tổng kết và chuyển phase" trên màn AD07, "Giáo án" trên các màn giáo án khác
describe('viewedSection', () => {
  it('tells which student item is open', () => {
    expect(viewedSection('/hoc-vien/s1/giao-an/p2/tong-ket')).toBe('tong-ket');
    expect(viewedSection('/hoc-vien/s1/giao-an/p2')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1/giao-an')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1/giao-an?x=1')).toBe('giao-an');
    expect(viewedSection('/hoc-vien/s1')).toBeNull();
  });

  // @ADR-f09-review-tuan-012: rail đánh dấu "Review tuần" trên /hoc-vien/:id/review/**
  it('marks Review tuần on the review screens', () => {
    expect(viewedSection('/hoc-vien/s1/review/p2/2')).toBe('review');
    expect(viewedSection('/hoc-vien/s1/review')).toBe('review');
    expect(viewedSection('/hoc-vien/s1/review/p2/2?ban=1')).toBe('review');
    expect(viewedSection('/hoc-vien/s1/reviewx')).toBeNull();
  });
});
