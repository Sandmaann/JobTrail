import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { map } from 'rxjs';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { compactQuery } from '../shared/breakpoints';
import { EmptyState } from '../shared/empty-state';
import { PageHeader } from '../shared/page-header';
import { problemMessage } from '../shared/problems';
import { PostingsService, type SavedPostingSummary } from './postings.service';

/** Interesting postings without an application. */
@Component({
  selector: 'app-saved-postings-page',
  imports: [
    DatePipe,
    EmptyState,
    MatButtonModule,
    MatIconModule,
    MatSlideToggleModule,
    MatTooltipModule,
    PageHeader,
    RouterLink,
  ],
  templateUrl: './saved-postings-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SavedPostingsPage implements OnInit {
  private readonly service = inject(PostingsService);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly compact = toSignal(
    inject(BreakpointObserver)
      .observe(compactQuery)
      .pipe(map((s) => s.matches)),
    { initialValue: false },
  );
  protected readonly postings = signal<SavedPostingSummary[] | null>(null);
  protected readonly showArchived = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async setShowArchived(value: boolean): Promise<void> {
    this.showArchived.set(value);
    await this.load();
  }

  protected async createApplication(posting: SavedPostingSummary): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await this.service.createApplication(posting);
    this.busy.set(false);
    if (result.ok) {
      await this.router.navigate(['/applications', result.data.id]);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected async archive(posting: SavedPostingSummary): Promise<void> {
    await this.change(() =>
      posting.archivedAt ? this.service.restore(posting.id) : this.service.archive(posting.id),
    );
  }

  private async change(action: () => Promise<{ ok: boolean; error?: unknown }>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async load(): Promise<void> {
    const result = await this.service.listSaved(this.showArchived());
    if (result.ok) {
      this.error.set(null);
      this.postings.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
