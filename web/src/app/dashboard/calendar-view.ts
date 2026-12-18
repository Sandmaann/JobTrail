import { BreakpointObserver } from '@angular/cdk/layout';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { de } from '../i18n/de';
import { formatDate, todayIso } from '../shared/dates';
import { compactQuery } from '../shared/breakpoints';
import { problemMessage } from '../shared/problems';
import { monthGrid, monthStart, shiftMonth } from './calendar-days';
import { CalendarService, type CalendarEntry } from './calendar.service';

/** Entries shown per day in the month grid before "+n more". */
const perDay = 3;

const monthName = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric' });
const dayName = new Intl.DateTimeFormat('de-DE', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
});

/** Month calendar of due next steps and history entries; an agenda list on small screens. */
@Component({
  selector: 'app-calendar-view',
  imports: [MatButtonModule, MatIconModule, RouterLink],
  templateUrl: './calendar-view.html',
  styleUrl: './calendar-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CalendarView {
  private readonly service = inject(CalendarService);
  protected readonly t = de;
  protected readonly perDay = perDay;
  protected readonly today = todayIso();

  protected readonly compact = toSignal(
    inject(BreakpointObserver)
      .observe(compactQuery)
      .pipe(map((s) => s.matches)),
    { initialValue: false },
  );
  protected readonly month = signal(monthStart(this.today));
  protected readonly days = computed(() => monthGrid(this.month()));
  protected readonly title = computed(() => {
    const [year, month] = this.month().split('-').map(Number);
    return monthName.format(new Date(year, month - 1, 1));
  });
  protected readonly entries = signal<CalendarEntry[] | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly byDate = computed(() => {
    const groups = new Map<string, CalendarEntry[]>();
    for (const entry of this.entries() ?? []) {
      groups.set(entry.date, [...(groups.get(entry.date) ?? []), entry]);
    }
    return groups;
  });

  /** Days of the shown month that have entries, for the agenda list. */
  protected readonly agenda = computed(() =>
    [...this.byDate().entries()]
      .filter(([date]) => date.startsWith(this.month().slice(0, 7)))
      .map(([date, entries]) => ({ date, entries })),
  );

  constructor() {
    effect(() => {
      const days = this.days();
      void this.load(days[0].date, days[days.length - 1].date);
    });
  }

  protected previous(): void {
    this.month.update((m) => shiftMonth(m, -1));
  }

  protected next(): void {
    this.month.update((m) => shiftMonth(m, 1));
  }

  protected goToday(): void {
    this.month.set(monthStart(this.today));
  }

  protected tone(entry: CalendarEntry): string {
    if (entry.kind === 'NextStep') {
      return entry.date < this.today ? 'danger' : 'primary';
    }
    switch (entry.historyType) {
      case 'Interview':
      case 'Call':
        return 'tertiary';
      case 'Offer':
        return 'success';
      default:
        return 'neutral';
    }
  }

  protected icon(entry: CalendarEntry): string {
    if (entry.kind === 'NextStep') {
      return 'flag';
    }
    switch (entry.historyType) {
      case 'Interview':
        return 'groups';
      case 'Call':
        return 'call';
      case 'Mail':
        return 'mail';
      default:
        return 'event_note';
    }
  }

  protected kindLabel(entry: CalendarEntry): string {
    return entry.kind === 'NextStep'
      ? this.t.calendar.nextStep
      : entry.historyType
        ? this.t.historyType[entry.historyType]
        : '';
  }

  protected describe(entry: CalendarEntry): string {
    return [
      formatDate(entry.date),
      this.kindLabel(entry),
      entry.companyName,
      entry.title,
      entry.text,
    ]
      .filter((part) => !!part)
      .join(' · ');
  }

  protected dayLabel(iso: string): string {
    const [year, month, day] = iso.split('-').map(Number);
    return dayName.format(new Date(year, month - 1, day));
  }

  protected moreLabel(count: number): string {
    return this.t.calendar.more.replace('{count}', String(count));
  }

  private async load(from: string, to: string): Promise<void> {
    const result = await this.service.list(from, to);
    // a later month may have been chosen meanwhile
    const days = this.days();
    if (days[0].date !== from) {
      return;
    }
    if (result.ok) {
      this.entries.set(result.data);
      this.error.set(null);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
