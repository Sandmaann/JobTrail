import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { EmptyState } from '../shared/empty-state';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import {
  AiLogService,
  relatedLink,
  type AiLogPage as Page,
  type AiLogSummary,
} from './ai-log.service';

const pageSize = 50;

/** List of AI calls with filters and paging; delete all. */
@Component({
  selector: 'app-ai-log-page',
  imports: [
    EmptyState,
    DatePipe,
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    RouterLink,
  ],
  templateUrl: './ai-log-page.html',
  styleUrl: './ai-log-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiLogPage implements OnInit {
  private readonly service = inject(AiLogService);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly page = signal<Page | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly relatedLink = relatedLink;

  protected readonly filters = new FormGroup({
    purpose: new FormControl<string | null>(null),
    result: new FormControl<'ok' | 'error' | null>(null),
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
  });

  protected readonly pageCount = computed(() => {
    const p = this.page();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  protected readonly retentionText = computed(() =>
    this.t.aiLog.retention.replace('{days}', String(this.page()?.retentionDays ?? '')),
  );

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async applyFilters(): Promise<void> {
    this.pageNumber.set(1);
    await this.load();
  }

  protected async resetFilters(): Promise<void> {
    this.filters.reset({ purpose: null, result: null, from: '', to: '' });
    await this.applyFilters();
  }

  protected async goTo(page: number): Promise<void> {
    this.pageNumber.set(page);
    await this.load();
  }

  protected purposeLabel(purpose: string): string {
    const labels: Record<string, string> = this.t.aiLog.purposes;
    return labels[purpose] ?? purpose;
  }

  protected readonly totalRows = computed(() => {
    const p = this.page();
    if (!p || p.totalCount === 0) {
      return [];
    }
    const rows = p.totalsByPurpose.map((row) => ({
      label: this.purposeLabel(row.purpose),
      totals: row.totals,
      overall: false,
    }));
    return [{ label: this.t.aiLog.totals.all, totals: p.totals, overall: true }, ...rows];
  });

  /** Seconds below a minute, else minutes and seconds. */
  protected duration(ms: number): string {
    const seconds = Math.round(ms / 100) / 10;
    if (seconds < 60) {
      return `${seconds.toLocaleString('de-DE')} s`;
    }
    const whole = Math.round(seconds);
    return `${Math.floor(whole / 60)} min ${whole % 60} s`;
  }

  protected tokens(item: AiLogSummary): string {
    return item.inputTokens == null && item.outputTokens == null
      ? ''
      : `${item.inputTokens ?? 0} / ${item.outputTokens ?? 0}`;
  }

  protected async deleteAll(): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.aiLog.deleteAllTitle,
      message: this.t.aiLog.deleteAllMessage,
      confirm: this.t.aiLog.deleteAll,
    });
    if (!confirmed) {
      return;
    }
    this.busy.set(true);
    const result = await this.service.deleteAll();
    this.busy.set(false);
    if (result.ok) {
      this.pageNumber.set(1);
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async load(): Promise<void> {
    const f = this.filters.getRawValue();
    const result = await this.service.list({
      purpose: f.purpose,
      succeeded: f.result === null ? null : f.result === 'ok',
      from: f.from || null,
      to: f.to || null,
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
