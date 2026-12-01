import { describe, expect, it } from 'vitest';
import { customerHistoryStart, staffHistoryStart } from './history';

describe('staffHistoryStart', () => {
  it('lùi 3 năm, 29/02 về 28/02', () => {
    expect(staffHistoryStart(new Date(2026, 11, 1))).toBe('2023-12-01');
    expect(staffHistoryStart(new Date(2028, 1, 29))).toBe('2025-02-28');
  });
});

describe('customerHistoryStart', () => {
  it('lùi 6 tháng', () => {
    expect(customerHistoryStart(new Date(2026, 11, 1))).toBe('2026-06-01');
    expect(customerHistoryStart(new Date(2026, 2, 15))).toBe('2025-09-15');
  });

  it('cuối tháng lùi về ngày cuối tháng đích', () => {
    expect(customerHistoryStart(new Date(2026, 7, 31))).toBe('2026-02-28');
  });
});
