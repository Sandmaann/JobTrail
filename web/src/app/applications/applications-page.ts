import { BreakpointObserver } from '@angular/cdk/layout';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { de } from '../i18n/de';
import { compactQuery } from '../shared/breakpoints';
import { formatDate, todayIso } from '../shared/dates';
import { EmptyState } from '../shared/empty-state';
import { PageHeader } from '../shared/page-header';
import { problemMessage } from '../shared/problems';
import { StatusChip } from '../shared/status-chip';
import {
  ApplicationsService,
  applicationStatuses,
  type ApplicationStatus,
  type ApplicationSummary,
} from './applications.service';

export type SortKey = 'due' | 'company' | 'status' | 'appliedOn' | 'interest';
export const sortKeys: readonly SortKey[] = ['due', 'company', 'status', 'appliedOn', 'interest'];

interface ListState {
  search: string;
  status: ApplicationStatus | null;
  archived: boolean;
  sort: SortKey;
  desc: boolean;
}

const collator = new Intl.Collator('de', { sensitivity: 'base' });

/** All applications: search, filter by status, sort; a table on wide screens and cards on phones. */
@Component({
  selector: 'app-applications-page',
  imports: [
    EmptyState,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    PageHeader,
    RouterLink,
    StatusChip,
  ],
  templateUrl: './applications-page.html',
  styleUrl: './applications-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApplicationsPage implements OnInit {
  private readonly service = inject(ApplicationsService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly t = de;
  protected readonly formatDate = formatDate;
  protected readonly sortKeys = sortKeys;
  protected readonly compact = toSignal(
    inject(BreakpointObserver)
      .observe(compactQuery)
      .pipe(map((s) => s.matches)),
    { initialValue: false },
  );

  protected readonly state = signal<ListState>(readState(this.route.snapshot.queryParamMap));
  protected readonly applications = signal<ApplicationSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);

  private readonly today = todayIso();

  /** Applications matching the search, before the status filter (for the counts). */
  private readonly searched = computed(() => {
    const term = this.state().search.trim().toLocaleLowerCase('de');
    const list = this.applications() ?? [];
    return term
      ? list.filter((a) =>
          `${a.companyName} ${a.title ?? ''}`.toLocaleLowerCase('de').includes(term),
        )
      : list;
  });

  protected readonly statusCounts = computed(() =>
    applicationStatuses
      .map((status) => ({
        status,
        count: this.searched().filter((a) => a.status === status).length,
      }))
      .filter((s) => s.count > 0 || s.status === this.state().status),
  );

  protected readonly shown = computed(() => {
    const { status, sort, desc } = this.state();
    const list = this.searched().filter((a) => status === null || a.status === status);
    const sorted = [...list].sort((a, b) => compare(a, b, sort));
    return desc ? sorted.reverse() : sorted;
  });

  protected readonly countLabel = computed(() =>
    this.t.applications.count
      .replace('{shown}', String(this.shown().length))
      .replace('{total}', String(this.applications()?.length ?? 0)),
  );

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected setSearch(search: string): void {
    this.update({ search });
  }

  protected setStatus(status: ApplicationStatus | null): void {
    this.update({ status });
  }

  protected async setShowArchived(archived: boolean): Promise<void> {
    this.update({ archived });
    await this.load();
  }

  protected setSort(sort: SortKey): void {
    const current = this.state();
    this.update({ sort, desc: current.sort === sort ? !current.desc : false });
  }

  protected sortIcon(key: SortKey): string | null {
    const { sort, desc } = this.state();
    return sort === key ? (desc ? 'arrow_downward' : 'arrow_upward') : null;
  }

  protected ariaSort(key: SortKey): string | null {
    const { sort, desc } = this.state();
    return sort === key ? (desc ? 'descending' : 'ascending') : null;
  }

  protected isOverdue(application: ApplicationSummary): boolean {
    return (
      !!application.nextStepDue && application.nextStepDue < this.today && !application.archivedAt
    );
  }

  protected interestLabel(value: number): string {
    return this.t.applications.interestOf.replace('{value}', String(value));
  }

  private update(change: Partial<ListState>): void {
    const next = { ...this.state(), ...change };
    this.state.set(next);
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: true,
      queryParams: {
        q: next.search || null,
        status: next.status,
        archived: next.archived || null,
        sort: next.sort === 'due' ? null : next.sort,
        desc: next.desc || null,
      },
    });
  }

  private async load(): Promise<void> {
    const result = await this.service.list(null, this.state().archived);
    if (result.ok) {
      this.applications.set(result.data);
      this.error.set(null);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}

/** Ascending order; empty values last. */
function compare(a: ApplicationSummary, b: ApplicationSummary, key: SortKey): number {
  const byCompany = collator.compare(a.companyName, b.companyName);
  switch (key) {
    case 'company':
      return byCompany || collator.compare(a.title ?? '', b.title ?? '');
    case 'status':
      return (
        applicationStatuses.indexOf(a.status) - applicationStatuses.indexOf(b.status) || byCompany
      );
    case 'appliedOn':
      return compareOptional(a.appliedOn, b.appliedOn) || byCompany;
    case 'interest':
      return compareOptional(b.interest, a.interest) || byCompany;
    case 'due':
      return compareOptional(a.nextStepDue, b.nextStepDue) || byCompany;
  }
}

function compareOptional<T extends string | number>(
  a: T | null | undefined,
  b: T | null | undefined,
): number {
  if (a == null || b == null) {
    return a == null ? (b == null ? 0 : 1) : -1;
  }
  return a < b ? -1 : a > b ? 1 : 0;
}

function readState(params: { get(name: string): string | null }): ListState {
  const status = params.get('status') as ApplicationStatus | null;
  const sort = params.get('sort') as SortKey | null;
  return {
    search: params.get('q') ?? '',
    status: status && applicationStatuses.includes(status) ? status : null,
    archived: params.get('archived') === 'true',
    sort: sort && sortKeys.includes(sort) ? sort : 'due',
    desc: params.get('desc') === 'true',
  };
}
