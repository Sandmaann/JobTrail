import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { PostingDataBadge } from '../postings/posting-data-badge';
import { PostingsService } from '../postings/postings.service';
import { SourceRunsService } from '../settings/source-runs.service';
import { EmptyState } from '../shared/empty-state';
import { PageHeader } from '../shared/page-header';
import { PlaceChips } from '../shared/place-chips';
import { problemMessage } from '../shared/problems';
import { ScoreBadge } from '../shared/score-badge';
import {
  InboxService,
  type AiBudgets,
  type AiBudgetStatus,
  type InboxPosting,
  type PostingStatus,
} from './inbox.service';

export const minScores = [40, 60, 75] as const;
export const maxDistances = [25, 50, 100] as const;

/** Filters kept in the URL so they survive a reload. */
interface Filters {
  dismissed: boolean;
  source: string | null;
  minScore: number | null;
  remoteOnly: boolean;
  maxKm: number | null;
}

/** New postings from the job sources as compact cards, best score first, with filters and a short AI status. */
@Component({
  selector: 'app-inbox-page',
  imports: [
    DatePipe,
    EmptyState,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatMenuModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatTooltipModule,
    PageHeader,
    PlaceChips,
    PostingDataBadge,
    RouterLink,
    ScoreBadge,
  ],
  templateUrl: './inbox-page.html',
  styleUrl: './inbox-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InboxPage implements OnInit {
  private readonly service = inject(InboxService);
  private readonly postings = inject(PostingsService);
  private readonly runs = inject(SourceRunsService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly t = de;
  protected readonly minScores = minScores;
  protected readonly maxDistances = maxDistances;
  protected readonly items = signal<InboxPosting[] | null>(null);
  protected readonly budgets = signal<AiBudgets | null>(null);
  protected readonly sources = signal<string[]>([]);
  protected readonly filters = signal<Filters>(readFilters(this.route.snapshot.queryParamMap));
  protected readonly expanded = signal<ReadonlySet<string>>(new Set());
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  /** The list after the filters that run in the browser (score, remote, distance). */
  protected readonly shown = computed(() => {
    const { minScore, remoteOnly, maxKm } = this.filters();
    return (this.items() ?? []).filter(
      (p) =>
        (minScore == null || (p.score?.value ?? -1) >= minScore) &&
        (!remoteOnly || !!p.remote) &&
        // postings without a known distance stay; they cannot be judged
        (maxKm == null || p.distanceKm == null || p.distanceKm <= maxKm),
    );
  });
  protected readonly filtered = computed(() => {
    const f = this.filters();
    return f.minScore != null || f.remoteOnly || f.maxKm != null || f.source != null;
  });
  protected readonly countLabel = computed(() =>
    this.t.inbox.filters.count
      .replace('{shown}', String(this.shown().length))
      .replace('{total}', String(this.items()?.length ?? 0)),
  );

  /** One short line per AI budget kind for the status bar. */
  protected readonly budgetLine = computed(() =>
    (this.budgets()?.budgets ?? []).map((b) => this.budgetText(b)),
  );

  async ngOnInit(): Promise<void> {
    await Promise.all([this.load(), this.loadScoring(), this.loadSources()]);
  }

  protected async setShowDismissed(value: boolean): Promise<void> {
    this.update({ dismissed: value });
    await this.load();
  }

  protected async setSource(value: string | null): Promise<void> {
    this.update({ source: value });
    await this.load();
  }

  protected setMinScore(value: number | null): void {
    this.update({ minScore: value });
  }

  protected setRemoteOnly(value: boolean): void {
    this.update({ remoteOnly: value });
  }

  protected setMaxKm(value: number | null): void {
    this.update({ maxKm: value });
  }

  protected async resetFilters(): Promise<void> {
    const reloadNeeded = this.filters().source != null;
    this.update({ source: null, minScore: null, remoteOnly: false, maxKm: null });
    if (reloadNeeded) {
      await this.load();
    }
  }

  protected kmLabel(km: number): string {
    return this.t.inbox.filters.km.replace('{km}', String(km));
  }

  protected isExpanded(id: string): boolean {
    return this.expanded().has(id);
  }

  protected toggle(id: string): void {
    this.expanded.update((ids) => {
      const next = new Set(ids);
      if (!next.delete(id)) {
        next.add(id);
      }
      return next;
    });
  }

  protected filterReason(posting: InboxPosting): string | null {
    const filter = posting.filter;
    if (!filter) {
      return null;
    }
    return this.t.inbox.filter[filter.reason].replace('{detail}', filter.detail ?? '');
  }

  /** Research is offered until the original was found; postings with their full text need none. */
  protected canResearch(posting: InboxPosting): boolean {
    return posting.data.state !== 'NotRequired' && posting.data.state !== 'Found';
  }

  protected async research(posting: InboxPosting): Promise<void> {
    await this.change(() => this.postings.research(posting.id));
  }

  protected async setStatus(posting: InboxPosting, status: PostingStatus): Promise<void> {
    await this.change(() => this.service.changeStatus(posting.id, status));
  }

  protected async createApplication(posting: InboxPosting): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await this.postings.createApplication(posting);
    this.busy.set(false);
    if (result.ok) {
      await this.service.refreshCount();
      await this.router.navigate(['/applications', result.data.id]);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private budgetText(b: AiBudgetStatus): string {
    const usage = this.t.inbox.status.usage
      .replace('{title}', this.t.inbox.budgets.kinds[b.kind].title)
      .replace('{used}', String(b.used))
      .replace('{limit}', String(b.limit));
    return b.waiting > 0
      ? `${usage} ${this.t.inbox.status.waiting.replace('{waiting}', String(b.waiting))}`
      : usage;
  }

  private update(change: Partial<Filters>): void {
    const next = { ...this.filters(), ...change };
    this.filters.set(next);
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: true,
      queryParams: {
        dismissed: next.dismissed || null,
        source: next.source,
        minScore: next.minScore,
        remote: next.remoteOnly || null,
        maxKm: next.maxKm,
      },
    });
  }

  private async change(action: () => Promise<{ ok: boolean; error?: unknown }>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      await Promise.all([this.load(), this.loadScoring()]);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async load(): Promise<void> {
    const { dismissed, source } = this.filters();
    const result = await this.service.list(dismissed, source);
    if (result.ok) {
      this.error.set(null);
      this.items.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
    await this.service.refreshCount();
  }

  private async loadScoring(): Promise<void> {
    const result = await this.service.budgets();
    if (result.ok) {
      this.budgets.set(result.data);
    }
  }

  private async loadSources(): Promise<void> {
    const result = await this.runs.latest();
    if (result.ok) {
      this.sources.set(result.data.map((r) => r.source));
    }
  }
}

function readFilters(params: { get(name: string): string | null }): Filters {
  const number = (name: string) => {
    const value = Number(params.get(name));
    return params.get(name) !== null && Number.isFinite(value) && value > 0 ? value : null;
  };
  return {
    dismissed: params.get('dismissed') === 'true',
    source: params.get('source'),
    minScore: number('minScore'),
    remoteOnly: params.get('remote') === 'true',
    maxKm: number('maxKm'),
  };
}
