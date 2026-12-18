import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { DatePipe, KeyValuePipe } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { de } from '../i18n/de';
import { EmptyState } from '../shared/empty-state';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import {
  ServerLogService,
  type ServerLogLevel,
  type ServerLogPage as Page,
  type ServerLogSource,
} from './server-log.service';

const pageSize = 50;

/** Warnings and errors of app and worker, with filters, details per entry and paging; delete all. */
@Component({
  selector: 'app-server-log-page',
  imports: [
    EmptyState,
    DatePipe,
    KeyValuePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatSelectModule,
  ],
  templateUrl: './server-log-page.html',
  styleUrl: './server-log-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ServerLogPage implements OnInit {
  private readonly service = inject(ServerLogService);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly page = signal<Page | null>(null);
  protected readonly pageNumber = signal(1);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly open = signal<ReadonlySet<string>>(new Set());

  protected readonly filters = new FormGroup({
    minLevel: new FormControl<ServerLogLevel | null>(null),
    source: new FormControl<ServerLogSource | null>(null),
    category: new FormControl<string | null>(null),
  });

  protected readonly pageCount = computed(() => {
    const p = this.page();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  protected readonly introText = computed(() => {
    const p = this.page();
    return this.t.serverLog.intro
      .replace('{days}', String(p?.retentionDays ?? ''))
      .replace('{max}', String(p?.maxEntries ?? ''));
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async applyFilters(): Promise<void> {
    this.pageNumber.set(1);
    await this.load();
  }

  protected async goTo(page: number): Promise<void> {
    this.pageNumber.set(page);
    await this.load();
  }

  protected toggle(id: string): void {
    const next = new Set(this.open());
    if (!next.delete(id)) {
      next.add(id);
    }
    this.open.set(next);
  }

  /** The class name without its namespace, e.g. `FetchPostingsJob`. */
  protected shortCategory(category: string): string {
    return category.substring(category.lastIndexOf('.') + 1);
  }

  protected async deleteAll(): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.serverLog.deleteAllTitle,
      message: this.t.serverLog.deleteAllMessage,
      confirm: this.t.serverLog.deleteAll,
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
    const result = await this.service.list({ ...f, page: this.pageNumber(), pageSize });
    if (result.ok) {
      this.error.set(null);
      this.page.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
