import { UpdateHint } from '../shared/update-hint';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import {
  applicationStatuses,
  ApplicationsService,
  type ApplicationStatus,
  type ApplicationSummary,
} from '../applications/applications.service';
import { de } from '../i18n/de';
import { InboxService, type InboxPosting } from '../inbox/inbox.service';
import { PostingsService, type SavedPostingSummary } from '../postings/postings.service';
import { addDays, formatDate, todayIso } from '../shared/dates';
import { EmptyState } from '../shared/empty-state';
import { PageHeader } from '../shared/page-header';
import { PlaceChips } from '../shared/place-chips';
import { problemMessage } from '../shared/problems';
import { ScoreBadge } from '../shared/score-badge';
import { StatusChip } from '../shared/status-chip';
import { CalendarView } from './calendar-view';

/** Days without contact after which an application counts as waiting for a reply. */
export const waitingAfterDays = 14;
/** Next steps due within this many days count as due soon. */
const dueWithinDays = 7;
const topInbox = 5;

const waitingStatuses: readonly ApplicationStatus[] = [
  'Applied',
  'Interview',
  'TechnicalInterview',
  'FurtherInterview',
];
const finalStatuses: readonly ApplicationStatus[] = ['Rejected', 'Withdrawn'];

/** The start page: open items, calendar, new inbox postings and applications by status. */
@Component({
  selector: 'app-dashboard-page',
  imports: [
    MatButtonModule,
    MatIconModule,
    RouterLink,
    CalendarView,
    EmptyState,
    PageHeader,
    PlaceChips,
    ScoreBadge,
    StatusChip,
    UpdateHint,
  ],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardPage implements OnInit {
  private readonly applicationsService = inject(ApplicationsService);
  private readonly inboxService = inject(InboxService);
  private readonly postingsService = inject(PostingsService);
  protected readonly t = de;
  protected readonly formatDate = formatDate;
  protected readonly today = todayIso();

  protected readonly applications = signal<ApplicationSummary[] | null>(null);
  protected readonly inbox = signal<InboxPosting[] | null>(null);
  protected readonly saved = signal<SavedPostingSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly overdue = computed(() =>
    this.withDue().filter((a) => a.nextStepDue! < this.today),
  );
  protected readonly dueSoon = computed(() =>
    this.withDue().filter(
      (a) => a.nextStepDue! >= this.today && a.nextStepDue! <= addDays(this.today, dueWithinDays),
    ),
  );
  /** Running applications without a planned step and without contact for a while. */
  protected readonly waiting = computed(() => {
    const limit = addDays(this.today, -waitingAfterDays);
    return (this.applications() ?? [])
      .filter((a) => waitingStatuses.includes(a.status) && !a.nextStepDue)
      .filter((a) => {
        const last = a.lastContactOn ?? a.appliedOn;
        return !!last && last < limit;
      });
  });
  protected readonly nothingOpen = computed(
    () =>
      this.overdue().length + this.dueSoon().length + this.waiting().length === 0 &&
      (this.saved()?.length ?? 0) === 0,
  );

  protected readonly topInbox = computed(() =>
    [...(this.inbox() ?? [])]
      .filter((p) => p.status === 'New')
      .sort((a, b) => (b.score?.value ?? -1) - (a.score?.value ?? -1))
      .slice(0, topInbox),
  );

  protected readonly statusCounts = computed(() => {
    const list = this.applications() ?? [];
    return applicationStatuses
      .map((status) => ({ status, count: list.filter((a) => a.status === status).length }))
      .filter((s) => s.count > 0);
  });

  protected readonly waitingTitle = de.dashboard.waiting.replace(
    '{days}',
    String(waitingAfterDays),
  );

  async ngOnInit(): Promise<void> {
    const [applications, inbox, saved] = await Promise.all([
      this.applicationsService.list(null, false),
      this.inboxService.list(false, null),
      this.postingsService.listSaved(false),
    ]);
    if (applications.ok) {
      this.applications.set(applications.data);
    }
    if (inbox.ok) {
      this.inbox.set(inbox.data);
    }
    if (saved.ok) {
      this.saved.set(saved.data);
    }
    const failed = [applications, inbox, saved].find((r) => !r.ok);
    if (failed && !failed.ok) {
      this.error.set(problemMessage(failed.error));
    }
  }

  protected lastContact(a: ApplicationSummary): string {
    return de.dashboard.lastContact.replace('{date}', formatDate(a.lastContactOn ?? a.appliedOn));
  }

  private withDue(): ApplicationSummary[] {
    return (this.applications() ?? [])
      .filter((a) => !!a.nextStepDue && !finalStatuses.includes(a.status))
      .sort((a, b) => a.nextStepDue!.localeCompare(b.nextStepDue!));
  }
}
