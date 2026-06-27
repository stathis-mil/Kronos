import { describe, expect, it } from 'vitest';

import { deepMerge } from './deep-merge';

describe('deepMerge', () => {
  it('αναδρομικά ενώνει nested αντικείμενα χωρίς επικάλυψη', () => {
    const a = { x: { a: 1 }, y: 2 } as Record<string, unknown>;
    const b = { x: { b: 3 } } as Record<string, unknown>;
    expect(deepMerge(a, b)).toEqual({ x: { a: 1, b: 3 }, y: 2 });
  });

  it('αντικαθιστά πεδίο με τελικό scalar', () => {
    const a = { x: { n: 1 } } as Record<string, unknown>;
    const b = { x: 'replaced' } as Record<string, unknown>;
    expect(deepMerge(a, b)).toEqual({ x: 'replaced' });
  });

  it('αντικαθιστά arrays στο σύνολο (όχι στοιχείο-προς-στοιχείο)', () => {
    const a = { tags: [1, 2] } as Record<string, unknown>;
    const b = { tags: [3] } as Record<string, unknown>;
    expect(deepMerge(a, b)).toEqual({ tags: [3] });
  });

  it('αγνοεί κλειδιά του override με τιμή undefined', () => {
    const a = { k: 1 } as Record<string, unknown>;
    const b = { k: undefined };
    expect(deepMerge(a, b)).toEqual({ k: 1 });
  });
});
