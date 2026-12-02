import { describe, expect, it } from 'vitest';
import { Categories, ExerciseListItem } from '../exercises/exercise.models';
import { groupLibrary } from './exercise-options';

const item = (id: string, name: string, muscleGroup: string): ExerciseListItem =>
  ({ id, name, muscleGroup, equipment: 'Máy', hasVideo: false, isHidden: false });

describe('groupLibrary', () => {
  const items = [
    item('x1', 'Arnold Press', 'Vai'),
    item('x2', 'Barbell Bench Press', 'Ngực'),
    item('x3', 'Hip Thrust', 'Mông'),
    item('x4', 'Pec Deck', 'Ngực'),
    item('x5', 'Wrist Curl', 'Cẳng tay'),
  ];

  it('groups by muscle group in category order, groups the coach added later go last, items keep the name order', () => {
    const categories: Categories = {
      muscleGroups: [{ id: 'g1', name: 'Ngực' }, { id: 'g2', name: 'Vai' }, { id: 'g3', name: 'Mông' }],
      equipment: [],
    };

    expect(groupLibrary(items, categories)).toEqual([
      { group: 'Ngực', items: [{ id: 'x2', name: 'Barbell Bench Press' }, { id: 'x4', name: 'Pec Deck' }] },
      { group: 'Vai', items: [{ id: 'x1', name: 'Arnold Press' }] },
      { group: 'Mông', items: [{ id: 'x3', name: 'Hip Thrust' }] },
      { group: 'Cẳng tay', items: [{ id: 'x5', name: 'Wrist Curl' }] },
    ]);
  });

  it('falls back to alphabetical groups without categories', () => {
    expect(groupLibrary(items, null).map((g) => g.group)).toEqual(['Cẳng tay', 'Mông', 'Ngực', 'Vai']);
  });
});
