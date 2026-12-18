import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { ActivityTable } from './activity-table';
import { ActivityService, type ActivitySummary } from './activity.service';

const pageSize = 20;

/** The activity of one application or company, newest first, with "load more". */
@Component({
  selector: 'app-activity-section',
  imports: [MatButtonModule, ActivityTable],
  template: `
    <section class="card">
      <h2>{{ t.activity.sectionTitle }}</h2>
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      } @else if (items().length === 0) {
        <p class="muted">{{ t.activity.emptySection }}</p>
      } @else {
        <div class="table-scroll">
          <app-activity-table [items]="items()" />
        </div>
        @if (items().length < total()) {
          <button mat-button type="button" class="more" (click)="loadMore()">
            {{ t.activity.more }}
          </button>
        }
      }
    </section>
  `,
  styleUrl: '../applications/detail-sections.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivitySection {
  private readonly service = inject(ActivityService);

  readonly applicationId = input<string | null>(null);
  readonly companyId = input<string | null>(null);

  protected readonly t = de;
  protected readonly items = signal<ActivitySummary[]>([]);
  protected readonly total = signal(0);
  protected readonly error = signal<string | null>(null);
  private page = 1;

  constructor() {
    effect(() => {
      const applicationId = this.applicationId();
      const companyId = this.companyId();
      untracked(() => void this.load(applicationId, companyId, 1));
    });
  }

  protected async loadMore(): Promise<void> {
    await this.load(this.applicationId(), this.companyId(), this.page + 1);
  }

  private async load(applicationId: string | null, companyId: string | null, page: number) {
    if (!applicationId && !companyId) {
      return;
    }
    const result = await this.service.list({ applicationId, companyId, page, pageSize });
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
      return;
    }
    this.page = page;
    this.total.set(result.data.totalCount);
    this.items.set(page === 1 ? result.data.items : [...this.items(), ...result.data.items]);
  }
}
