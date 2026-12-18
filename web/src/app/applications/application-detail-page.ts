import { ActivitySection } from '../activity/activity-section';
import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { CompaniesService, type ContactResponse } from '../companies/companies.service';
import { de } from '../i18n/de';
import { PackagesPanel } from '../packages/packages-panel';
import { confirm } from '../shared/confirm-dialog';
import { formatDate, todayIso } from '../shared/dates';
import { PageHeader } from '../shared/page-header';
import { StatusChip } from '../shared/status-chip';
import { problemMessage } from '../shared/problems';
import {
  ApplicationsService,
  type ApplicationInput,
  type ApplicationResponse,
  type ApplicationStatus,
  type JobPostingResponse,
} from './applications.service';
import { HistoryTimeline } from './history-timeline';
import { numberOrNull, orNull } from './form-values';
import { CoverLetterPanel } from './cover-letter-panel';
import { PostingCard } from './posting-card';

/** A contact to choose as contact person or recruiter, labelled with its company. */
interface ContactChoice {
  id: string;
  label: string;
}

const money = new Intl.NumberFormat('de-DE', {
  style: 'currency',
  currency: 'EUR',
  maximumFractionDigits: 0,
});

/** Everything about one application: history on the left, details, posting and documents on the right. */
@Component({
  selector: 'app-application-detail-page',
  imports: [
    ActivitySection,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatSelectModule,
    RouterLink,
    HistoryTimeline,
    PostingCard,
    CoverLetterPanel,
    PackagesPanel,
    PageHeader,
    StatusChip,
  ],
  templateUrl: './application-detail-page.html',
  styleUrls: ['./detail-sections.scss', './application-detail-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApplicationDetailPage implements OnInit {
  private readonly service = inject(ApplicationsService);
  private readonly companies = inject(CompaniesService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly formatDate = formatDate;
  protected readonly interests = [1, 2, 3, 4, 5];

  protected readonly application = signal<ApplicationResponse | null>(null);
  protected readonly contacts = signal<ContactChoice[]>([]);
  protected readonly recruiters = signal<ContactChoice[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly editing = signal(false);
  private readonly today = todayIso();
  protected readonly busy = signal(false);

  protected readonly form = new FormGroup({
    source: new FormControl('', { nonNullable: true }),
    contactPersonId: new FormControl<string | null>(null),
    recruiterContactId: new FormControl<string | null>(null),
    postedSalary: new FormControl<number | null>(null, { validators: [Validators.min(0)] }),
    salaryExpectation: new FormControl<number | null>(null, { validators: [Validators.min(0)] }),
    appliedOn: new FormControl('', { nonNullable: true }),
    interest: new FormControl<number | null>(null),
    nextStep: new FormControl('', { nonNullable: true }),
    nextStepDue: new FormControl('', { nonNullable: true }),
    documentsSent: new FormControl('', { nonNullable: true }),
    notes: new FormControl('', { nonNullable: true }),
  });

  private get id(): string {
    return this.route.snapshot.paramMap.get('id') ?? '';
  }

  async ngOnInit(): Promise<void> {
    const result = await this.service.get(this.id);
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
      return;
    }
    this.show(result.data);
    await this.loadContacts(result.data.company.id);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    await this.run(() => this.service.update(this.id, this.toInput()), true);
    if (this.saved()) {
      this.editing.set(false);
    }
  }

  protected startEdit(): void {
    this.saved.set(false);
    this.editing.set(true);
  }

  protected cancelEdit(): void {
    const application = this.application();
    if (application) {
      this.show(application);
    }
    this.editing.set(false);
  }

  protected isOverdue(application: ApplicationResponse): boolean {
    return !!application.nextStepDue && application.nextStepDue < this.today;
  }

  protected contactLabel(id: string | null | undefined): string | null {
    return this.contacts().find((c) => c.id === id)?.label ?? null;
  }

  protected recruiterLabel(id: string | null | undefined): string | null {
    return this.recruiters().find((c) => c.id === id)?.label ?? null;
  }

  protected formatMoney(value: number): string {
    return money.format(value);
  }

  protected async changeStatus(status: ApplicationStatus): Promise<void> {
    await this.run(() => this.service.changeStatus(this.id, status));
  }

  protected async archive(): Promise<void> {
    await this.runAndReload(() => this.service.archive(this.id));
  }

  protected async restore(): Promise<void> {
    await this.runAndReload(() => this.service.restore(this.id));
  }

  protected async remove(): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.applicationDetail.deleteTitle,
      message: this.t.applicationDetail.deleteMessage,
      confirm: this.t.common.delete,
    });
    if (!confirmed) {
      return;
    }
    const result = await this.service.delete(this.id);
    if (result.ok) {
      await this.router.navigateByUrl('/applications');
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  /** History changes come back as the whole application (next step and last contact may change). */
  protected historyChanged(application: ApplicationResponse): void {
    this.show(application);
  }

  /** After an entry was added on the server; the form stays as it is, it may have unsaved changes. */
  protected async reloadHistory(): Promise<void> {
    const result = await this.service.get(this.id);
    if (result.ok) {
      this.application.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected postingChanged(posting: JobPostingResponse): void {
    const current = this.application();
    if (current) {
      this.application.set({ ...current, posting });
    }
  }

  protected archivedSince(application: ApplicationResponse): string {
    return this.t.applicationDetail.archivedSince.replace(
      '{date}',
      formatDate(application.archivedAt?.substring(0, 10)),
    );
  }

  private show(application: ApplicationResponse): void {
    this.application.set(application);
    this.form.reset({
      source: application.source ?? '',
      contactPersonId: application.contactPersonId,
      recruiterContactId: application.recruiterContactId,
      postedSalary: application.postedSalary,
      salaryExpectation: application.salaryExpectation,
      appliedOn: application.appliedOn ?? '',
      interest: application.interest,
      nextStep: application.nextStep ?? '',
      nextStepDue: application.nextStepDue ?? '',
      documentsSent: application.documentsSent ?? '',
      notes: application.notes ?? '',
    });
  }

  /** Contact persons come from the application's company, recruiters from agencies. */
  private async loadContacts(companyId: string): Promise<void> {
    const company = await this.companies.get(companyId);
    if (company.ok) {
      this.contacts.set(company.data.contacts.map((c) => choice(c)));
    }
    const all = await this.companies.list();
    if (!all.ok) {
      return;
    }
    const agencies = await Promise.all(
      all.data.filter((c) => c.kind === 'Agency').map((c) => this.companies.get(c.id)),
    );
    this.recruiters.set(
      agencies.flatMap((a) => (a.ok ? a.data.contacts.map((c) => choice(c, a.data.name)) : [])),
    );
  }

  private async run(
    action: () => Promise<{ ok: true; data: ApplicationResponse } | { ok: false; error: unknown }>,
    showSaved = false,
  ): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    this.saved.set(false);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.show(result.data);
      this.saved.set(showSaved);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async runAndReload(
    action: () => Promise<{ ok: boolean; error?: unknown }>,
  ): Promise<void> {
    await this.run(async () => {
      const result = await action();
      return result.ok ? this.service.get(this.id) : { ok: false, error: result.error };
    });
  }

  private toInput(): ApplicationInput {
    const v = this.form.getRawValue();
    return {
      source: orNull(v.source),
      contactPersonId: v.contactPersonId,
      recruiterContactId: v.recruiterContactId,
      postedSalary: numberOrNull(v.postedSalary),
      salaryExpectation: numberOrNull(v.salaryExpectation),
      appliedOn: orNull(v.appliedOn),
      interest: v.interest,
      nextStep: orNull(v.nextStep),
      nextStepDue: orNull(v.nextStepDue),
      documentsSent: orNull(v.documentsSent),
      notes: orNull(v.notes),
    };
  }
}

function choice(contact: ContactResponse, company?: string): ContactChoice {
  const role = contact.role ? ` (${contact.role})` : '';
  return {
    id: contact.id,
    label: company ? `${contact.name}${role} – ${company}` : `${contact.name}${role}`,
  };
}
