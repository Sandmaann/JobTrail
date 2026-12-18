import { addDays, todayIso } from '../shared/dates';

export interface CalendarDay {
  date: string;
  day: number;
  inMonth: boolean;
}

/** First day of the month of an ISO date. */
export function monthStart(iso: string): string {
  return `${iso.slice(0, 7)}-01`;
}

/** First day of the month `months` before or after the month of `iso`. */
export function shiftMonth(iso: string, months: number): string {
  const [year, month] = iso.split('-').map(Number);
  return todayIso(new Date(year, month - 1 + months, 1));
}

/** The weeks (Monday to Sunday) that cover the month starting at `start`. */
export function monthGrid(start: string): CalendarDay[] {
  const [year, month] = start.split('-').map(Number);
  const first = new Date(year, month - 1, 1);
  const lead = (first.getDay() + 6) % 7; // days before the 1st back to Monday
  const daysInMonth = new Date(year, month, 0).getDate();
  const cells = Math.ceil((lead + daysInMonth) / 7) * 7;
  const gridStart = addDays(start, -lead);
  return Array.from({ length: cells }, (_, i) => {
    const date = addDays(gridStart, i);
    return { date, day: Number(date.slice(8)), inMonth: date.slice(0, 7) === start.slice(0, 7) };
  });
}
