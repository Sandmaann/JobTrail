import { BreakpointObserver } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { addDays, todayIso } from '../shared/dates';
import { FakeApiClient } from '../testing/fake-api-client';
import { monthGrid, monthStart, shiftMonth } from './calendar-days';
import { CalendarView } from './calendar-view';
import type { CalendarEntry } from './calendar.service';

const today = todayIso();

function entry(overrides: Partial<CalendarEntry>): CalendarEntry {
  return {
    date: today,
    kind: 'NextStep',
    applicationId: 'app-1',
    companyName: 'Example Software GmbH',
    title: 'Developer',
    status: 'Applied',
    text: 'Call back',
    historyType: null,
    historyEntryId: null,
    ...overrides,
  };
}

async function render(entries: CalendarEntry[], compact = false) {
  const api = new FakeApiClient().on('GET', '/api/calendar', { status: 200, data: entries });
  TestBed.configureTestingModule({
    imports: [CalendarView],
    providers: [
      provideRouter([]),
      { provide: API_CLIENT, useValue: api.asClient() },
      {
        provide: BreakpointObserver,
        useValue: { observe: () => of({ matches: compact, breakpoints: {} }) },
      },
    ],
  });
  const fixture = TestBed.createComponent(CalendarView);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { api, fixture, el: fixture.nativeElement as HTMLElement, settle };
}

describe('CalendarView', () => {
  it('loads the weeks of the current month and marks today', async () => {
    const { api, el } = await render([]);
    const grid = monthGrid(monthStart(today));
    expect(api.calls.at(-1)?.params?.query).toEqual({
      from: grid[0].date,
      to: grid.at(-1)!.date,
    });
    expect(el.querySelectorAll('.day').length).toBe(grid.length);
    expect(el.querySelector('.day.today .number')?.textContent).toBe(
      String(Number(today.slice(8))),
    );
  });

  it('shows entries on their day with a link to the application', async () => {
    const { el } = await render([
      entry({ kind: 'History', historyType: 'Interview', text: 'Video call' }),
      entry({ companyName: 'Overdue AG', date: addDays(today, -1) }),
    ]);
    const link = el.querySelector<HTMLAnchorElement>('.day.today a.entry')!;
    expect(link.textContent).toContain('Example Software GmbH');
    expect(link.classList).toContain('tertiary');
    expect(link.getAttribute('href')).toBe('/applications/app-1');
    expect(link.getAttribute('title')).toContain('Video call');
  });

  it('collapses busy days to "+n more"', async () => {
    const { el } = await render(Array.from({ length: 5 }, () => entry({})));
    expect(el.querySelectorAll('.day.today a.entry').length).toBe(3);
    expect(el.querySelector('.day.today .more')?.textContent).toBe(
      de.calendar.more.replace('{count}', '2'),
    );
  });

  it('moves to the next month', async () => {
    const { api, el, settle } = await render([]);
    el.querySelector<HTMLButtonElement>('button.next')!.click();
    await settle();
    const grid = monthGrid(shiftMonth(monthStart(today), 1));
    expect(api.calls.at(-1)?.params?.query).toEqual({ from: grid[0].date, to: grid.at(-1)!.date });
  });

  it('shows an agenda list on small screens', async () => {
    const { el } = await render([entry({})], true);
    expect(el.querySelector('.grid')).toBeNull();
    expect(el.querySelector('.agenda .agenda-entry')?.textContent).toContain('Call back');
  });
});
