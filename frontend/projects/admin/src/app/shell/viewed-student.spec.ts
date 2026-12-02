import { describe, expect, it } from 'vitest';
import { viewedStudentId } from './viewed-student';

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
