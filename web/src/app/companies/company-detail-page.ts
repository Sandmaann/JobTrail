import { ActivitySection } from '../activity/activity-section';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApplicationsService, type ApplicationSummary } from '../applications/applications.service';
import { orNull, webUrlPattern } from '../applications/form-values';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { StatusChip } from '../shared/status-chip';
import { Stars } from '../shared/stars';
import { confirm } from '../shared/confirm-dialog';
import { formatDate } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import {
  CompaniesService,
  companyKinds,
  type CompanyKind,
  type CompanyResponse,
  type JobPostingSummary,
} from './companies.service';
import { ContactsCard } from './contacts-card';

/** Everything about one company: data, contacts, applications and postings. */
@Component({
  selector: 'app-company-detail-page',
  imports: [
    ActivitySection,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    PageHeader,
    Stars,
    StatusChip,
    MatSelectModule,
    RouterLink,
    ContactsCard,
  ],
  templateUrl: './company-detail-page.html',
  styleUrls: ['../applications/detail-sections.scss', './company-detail-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CompanyDetailPage implements OnInit {
  private readonly service = inject(CompaniesService);
  private readonly applicationsService = inject(ApplicationsService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly kinds = companyKinds;
  protected readonly ratings = [1, 2, 3, 4, 5];
  protected readonly formatDate = formatDate;

  protected readonly company = signal<CompanyResponse | null>(null);
  protected readonly applications = signal<ApplicationSummary[]>([]);
  protected readonly postings = signal<JobPostingSummary[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly saved = signal(false);
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);

  /** The API refuses to delete companies with related data; only offer it when there is none. */
  protected readonly canDelete = computed(
    () =>
      (this.company()?.contacts.length ?? 1) === 0 &&
      this.applications().length === 0 &&
      this.postings().length === 0,
  );

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    kind: new FormControl<CompanyKind>('Employer', { nonNullable: true }),
    location: new FormControl('', { nonNullable: true }),
    website: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(webUrlPattern)],
    }),
    rating: new FormControl<number | null>(null),
    notes: new FormControl('', { nonNullable: true }),
  });

  private get id(): string {
    return this.route.snapshot.paramMap.get('id') ?? '';
  }

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  protected async reload(): Promise<void> {
    const [company, applications, postings] = await Promise.all([
      this.service.get(this.id),
      this.applicationsService.listForCompany(this.id),
      this.service.postings(this.id),
    ]);
    if (!company.ok) {
      this.error.set(problemMessage(company.error));
      return;
    }
    this.show(company.data);
    this.applications.set(applications.ok ? applications.data : []);
    this.postings.set(postings.ok ? postings.data : []);
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.saved.set(false);
    const result = await this.service.update(this.id, {
      name: v.name.trim(),
      kind: v.kind,
      location: orNull(v.location),
      website: orNull(v.website),
      rating: v.rating,
      notes: orNull(v.notes),
    });
    this.busy.set(false);
    if (result.ok) {
      this.show(result.data);
      this.saved.set(true);
      this.editing.set(false);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected startEdit(): void {
    this.saved.set(false);
    this.editing.set(true);
  }

  protected cancelEdit(): void {
    const company = this.company();
    if (company) {
      this.show(company);
    }
    this.editing.set(false);
  }

  protected async archive(): Promise<void> {
    await this.runAndReload(() => this.service.archive(this.id));
  }

  protected async restore(): Promise<void> {
    await this.runAndReload(() => this.service.restore(this.id));
  }

  protected async remove(): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.companyDetail.deleteTitle,
      message: this.t.companyDetail.deleteMessage,
      confirm: this.t.common.delete,
    });
    if (!confirmed) {
      return;
    }
    const result = await this.service.delete(this.id);
    if (result.ok) {
      await this.router.navigateByUrl('/companies');
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected archivedSince(company: CompanyResponse): string {
    return this.t.companyDetail.archivedSince.replace(
      '{date}',
      formatDate(company.archivedAt?.substring(0, 10)),
    );
  }

  private async runAndReload(
    action: () => Promise<{ ok: boolean; error?: unknown }>,
  ): Promise<void> {
    this.error.set(null);
    const result = await action();
    if (result.ok) {
      await this.reload();
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private show(company: CompanyResponse): void {
    this.company.set(company);
    this.form.reset({
      name: company.name,
      kind: company.kind,
      location: company.location ?? '',
      website: company.website ?? '',
      rating: company.rating,
      notes: company.notes ?? '',
    });
  }
}
