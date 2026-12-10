import { addDays, formatDate, todayIso } from './dates';

describe('dates', () => {
  it('formats ISO dates the German way', () => {
    expect(formatDate('2026-12-03')).toBe('03.12.2026');
    expect(formatDate(null)).toBe('');
  });

  it('returns the local date as ISO date', () => {
    expect(todayIso(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05');
  });

  it('adds days across month ends', () => {
    expect(addDays('2026-12-30', 3)).toBe('2027-01-02');
  });
});
