import { monthGrid, monthStart, shiftMonth } from './calendar-days';

describe('calendar days', () => {
  it('covers whole weeks from Monday to Sunday', () => {
    // December 2026 starts on a Tuesday and ends on a Thursday
    const grid = monthGrid('2026-12-01');
    expect(grid.length).toBe(35);
    expect(grid[0]).toEqual({ date: '2026-11-30', day: 30, inMonth: false });
    expect(grid[1]).toEqual({ date: '2026-12-01', day: 1, inMonth: true });
    expect(grid.at(-1)).toEqual({ date: '2027-01-03', day: 3, inMonth: false });
  });

  it('needs six weeks for long months starting late', () => {
    // August 2027 starts on a Sunday
    expect(monthGrid('2027-08-01').length).toBe(42);
  });

  it('moves between months across years', () => {
    expect(monthStart('2026-12-18')).toBe('2026-12-01');
    expect(shiftMonth('2026-12-01', 1)).toBe('2027-01-01');
    expect(shiftMonth('2026-01-01', -1)).toBe('2025-12-01');
  });
});
