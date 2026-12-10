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
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { formatDate, todayIso } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import {
  ApplicationsService,
  applicationStatuses,
  type ApplicationStatus,
  type ApplicationSummary,
} from './applications.service';

/** Start page: active applications sorted by due date, overdue next steps highlighted. */
@Component({
  selector: 'app-applications-page',
  imports: [MatButtonModule, MatFormFieldModule, MatSelectModule, MatSlideToggleModule, RouterLink],
  templateUrl: './applications-page.html',
  styleUrl: './applications-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApplicationsPage implements OnInit {
  private readonly service = inject(ApplicationsService);

  protected readonly t = de;
  protected readonly statuses = applicationStatuses;
  protected readonly formatDate = formatDate;

  protected readonly status = signal<ApplicationStatus | null>(null);
  protected readonly showArchived = signal(false);
  protected readonly applications = signal<ApplicationSummary[] | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly filtered = computed(() => this.status() !== null || this.showArchived());

  private readonly today = todayIso();

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected async setStatus(status: ApplicationStatus | null): Promise<void> {
    this.status.set(status);
    await this.load();
  }

  protected async setShowArchived(show: boolean): Promise<void> {
    this.showArchived.set(show);
    await this.load();
  }

  protected isOverdue(application: ApplicationSummary): boolean {
    return (
      !!application.nextStepDue && application.nextStepDue < this.today && !application.archivedAt
    );
  }

  private async load(): Promise<void> {
    const result = await this.service.list(this.status(), this.showArchived());
    if (result.ok) {
      this.applications.set(result.data);
      this.error.set(null);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
