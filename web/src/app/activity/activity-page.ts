import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { de } from '../i18n/de';
import { EmptyState } from '../shared/empty-state';
import { problemMessage } from '../shared/problems';
import { ActivityTable } from './activity-table';
import {
  activityActions,
  activityAreas,
  ActivityService,
  type ActivityAction,
  type ActivityArea,
  type ActivityPage as Page,
} from './activity.service';

const pageSize = 50;

/** The activity history with filters and paging. */
@Component({
  selector: 'app-activity-page',
  imports: [
    EmptyState,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    ActivityTable,
  ],
  templateUrl: './activity-page.html',
  styleUrl: '../ai-log/ai-log-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityPage implements OnInit {
  private readonly service = inject(ActivityService);

  protected readonly t = de;
  protected readonly areas = activityAreas;
  protected readonly actions = activityActions;
  protected readonly page = signal<Page | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly error = signal<string | null>(null);

  protected readonly filters = new FormGroup({
    area: new FormControl<ActivityArea | null>(null),
    action: new FormControl<ActivityAction | null>(null),
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
    search: new FormControl('', { nonNullable: true }),
  });

  protected readonly pageCount = computed(() => {
    const p = this.page();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  protected readonly retentionText = computed(() =>
    this.t.activity.retention.replace('{days}', String(this.page()?.retentionDays ?? '')),
  );

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async applyFilters(): Promise<void> {
    this.pageNumber.set(1);
    await this.load();
  }

  protected async resetFilters(): Promise<void> {
    this.filters.reset({ area: null, action: null, from: '', to: '', search: '' });
    await this.applyFilters();
  }

  protected async goTo(page: number): Promise<void> {
    this.pageNumber.set(page);
    await this.load();
  }

  private async load(): Promise<void> {
    const f = this.filters.getRawValue();
    const result = await this.service.list({
      area: f.area,
      action: f.action,
      from: f.from || null,
      to: f.to || null,
      search: f.search || null,
      page: this.pageNumber(),
      pageSize,
    });
    if (result.ok) {
      this.error.set(null);
      this.page.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
