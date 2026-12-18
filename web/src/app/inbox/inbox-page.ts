import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { PostingDataBadge } from '../postings/posting-data-badge';
import { PostingsService } from '../postings/postings.service';
import { SourceRunsSection } from '../settings/source-runs-section';
import { SourceRunsService } from '../settings/source-runs.service';
import { problemMessage } from '../shared/problems';
import {
  InboxService,
  type AiBudgets,
  type InboxPosting,
  type PostingStatus,
} from './inbox.service';
import { AiBudgetsPanel } from './ai-budgets-panel';

/** New postings from the job sources, best score first, with their data state, the AI limits and the last fetch runs. */
@Component({
  selector: 'app-inbox-page',
  imports: [
    AiBudgetsPanel,
    DatePipe,
    MatButtonModule,
    MatFormFieldModule,
    MatSelectModule,
    MatSlideToggleModule,
    PostingDataBadge,
    RouterLink,
    SourceRunsSection,
  ],
  templateUrl: './inbox-page.html',
  styleUrls: ['../applications/applications-page.scss', './inbox-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InboxPage implements OnInit {
  private readonly service = inject(InboxService);
  private readonly postings = inject(PostingsService);
  private readonly runs = inject(SourceRunsService);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly items = signal<InboxPosting[] | null>(null);
  protected readonly budgets = signal<AiBudgets | null>(null);
  protected readonly sources = signal<string[]>([]);
  protected readonly showDismissed = signal(false);
  protected readonly source = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await Promise.all([this.load(), this.loadScoring(), this.loadSources()]);
  }

  protected async setShowDismissed(value: boolean): Promise<void> {
    this.showDismissed.set(value);
    await this.load();
  }

  protected async setSource(value: string | null): Promise<void> {
    this.source.set(value);
    await this.load();
  }

  protected budgetsChanged(budgets: AiBudgets): void {
    this.budgets.set(budgets);
  }

  protected filterReason(posting: InboxPosting): string | null {
    const filter = posting.filter;
    if (!filter) {
      return null;
    }
    return this.t.inbox.filter[filter.reason].replace('{detail}', filter.detail ?? '');
  }

  /** "NRW, 35 km" from the place list; null when the place is unknown. */
  protected placeDetails(posting: InboxPosting): string | null {
    const parts = [
      posting.state,
      posting.distanceKm == null
        ? null
        : this.t.inbox.distance.replace('{km}', String(posting.distanceKm)),
    ].filter((part): part is string => !!part);
    return parts.length ? parts.join(', ') : null;
  }

  protected remoteLabel(remote: string): string {
    return this.t.inbox.remote.replace('{remote}', remote);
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
    const result = await this.service.list(this.showDismissed(), this.source());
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
