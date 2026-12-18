import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { RouterLink } from '@angular/router';
import { applicationStatuses, type ApplicationStatus } from '../applications/applications.service';
import { MatIconModule } from '@angular/material/icon';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { formatDate } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import {
  ImportService,
  toBase64,
  type ImportHistoryRow,
  type ImportPreview,
  type ImportProblem,
  type ImportRequest,
  type ImportSummary,
} from './import.service';

type SummaryKey = keyof ImportSummary;

/** Import of the spreadsheet tracker: choose files → preview with decisions → import. */
@Component({
  selector: 'app-import-page',
  imports: [
    MatIconModule,
    PageHeader,
    MatButtonModule,
    MatFormFieldModule,
    MatSelectModule,
    RouterLink,
  ],
  templateUrl: './import-page.html',
  styleUrl: './import-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImportPage {
  private readonly service = inject(ImportService);

  protected readonly t = de;
  protected readonly statuses = applicationStatuses;
  protected readonly formatDate = formatDate;
  protected readonly summaryKeys = Object.keys(de.import.summaryItems) as SummaryKey[];

  protected readonly applicationsFile = signal<File | null>(null);
  protected readonly historyFile = signal<File | null>(null);
  protected readonly preview = signal<ImportPreview | null>(null);
  protected readonly result = signal<ImportSummary | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly statusMappings = signal<Record<string, ApplicationStatus>>({});
  /** History row → application row; null means "do not import". */
  protected readonly assignments = signal<Record<number, number | null>>({});

  /** Labels of application rows, for the choice of history assignments. */
  protected readonly rowLabels = computed(() => {
    const labels = new Map<number, string>();
    for (const row of this.preview()?.applications ?? []) {
      labels.set(
        row.row,
        `${this.t.import.row} ${row.row}: ${row.title ?? this.t.applications.unsolicited}`,
      );
    }
    return labels;
  });

  private request: Omit<ImportRequest, 'statusMappings' | 'historyAssignments'> | null = null;

  protected chooseFile(kind: 'applications' | 'history', event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0] ?? null;
    (kind === 'applications' ? this.applicationsFile : this.historyFile).set(file);
    this.preview.set(null);
    this.request = null;
  }

  protected async showPreview(): Promise<void> {
    const applications = this.applicationsFile();
    if (!applications || this.busy()) {
      return;
    }
    const history = this.historyFile();
    this.request = {
      applications: await toBase64(applications),
      history: history ? await toBase64(history) : null,
    };
    this.statusMappings.set({});
    this.assignments.set({});
    await this.refresh();
  }

  protected async mapStatus(value: string, status: ApplicationStatus): Promise<void> {
    this.statusMappings.update((m) => ({ ...m, [value]: status }));
    await this.refresh();
  }

  protected async assign(historyRow: number, applicationRow: number | null): Promise<void> {
    this.assignments.update((a) => ({ ...a, [historyRow]: applicationRow }));
    await this.refresh();
  }

  protected async runImport(): Promise<void> {
    if (!this.request || !this.preview()?.canImport || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.import(this.fullRequest());
    this.busy.set(false);
    if (result.ok) {
      this.result.set(result.data);
      this.preview.set(null);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected reset(): void {
    this.result.set(null);
    this.preview.set(null);
    this.applicationsFile.set(null);
    this.historyFile.set(null);
    this.request = null;
  }

  protected problemText(problem: ImportProblem): string {
    const template =
      (this.t.import.problems as Record<string, string>)[problem.code] ?? problem.code;
    return template
      .replace('{column}', problem.column ?? '')
      .replace('{value}', problem.value ?? '');
  }

  protected assignedValue(row: ImportHistoryRow): number | null | undefined {
    const assignments = this.assignments();
    return row.row in assignments ? assignments[row.row] : (row.applicationRow ?? undefined);
  }

  private fullRequest(): ImportRequest {
    const assignments = Object.entries(this.assignments()).map(([historyRow, applicationRow]) => ({
      historyRow: Number(historyRow),
      applicationRow,
    }));
    return {
      ...this.request!,
      statusMappings: this.statusMappings(),
      historyAssignments: assignments,
    };
  }

  private async refresh(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.preview(this.fullRequest());
    this.busy.set(false);
    if (result.ok) {
      this.preview.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
