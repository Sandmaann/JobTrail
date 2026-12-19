import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { todayIso } from '../shared/dates';
import { orNull, webUrlPattern } from './form-values';
import { problemMessage } from '../shared/problems';
import { CompaniesService, type CompanySummary } from '../companies/companies.service';
import {
  ApplicationsService,
  applicationStatuses,
  type ApplicationStatus,
  type CreateApplicationInput,
} from './applications.service';

/** Form for a new application: company (existing or new), optional posting, status and next step. */
@Component({
  selector: 'app-new-application-page',
  imports: [
    PageHeader,
    ReactiveFormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    RouterLink,
  ],
  templateUrl: './new-application-page.html',
  styleUrl: './new-application-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewApplicationPage implements OnInit {
  private readonly service = inject(ApplicationsService);
  private readonly companiesService = inject(CompaniesService);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly statuses = applicationStatuses;
  protected readonly interests = [1, 2, 3, 4, 5];
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly companies = signal<CompanySummary[]>([]);

  protected readonly form = new FormGroup({
    company: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    withPosting: new FormControl(true, { nonNullable: true }),
    postingTitle: new FormControl('', { nonNullable: true }),
    postingUrl: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(webUrlPattern)],
    }),
    postingSource: new FormControl('', { nonNullable: true }),
    postingLocation: new FormControl('', { nonNullable: true }),
    postingRemote: new FormControl('', { nonNullable: true }),
    postingSalary: new FormControl('', { nonNullable: true }),
    postingDescription: new FormControl('', { nonNullable: true }),
    status: new FormControl<ApplicationStatus>('Applied', { nonNullable: true }),
    appliedOn: new FormControl(todayIso(), { nonNullable: true }),
    interest: new FormControl<number | null>(null),
    nextStep: new FormControl('', { nonNullable: true }),
    nextStepDue: new FormControl('', { nonNullable: true }),
    notes: new FormControl('', { nonNullable: true }),
  });

  private readonly companyText = toSignal(this.form.controls.company.valueChanges, {
    initialValue: '',
  });
  protected readonly withPosting = toSignal(this.form.controls.withPosting.valueChanges, {
    initialValue: true,
  });

  /** Companies matching the typed text, for the autocomplete. */
  protected readonly matchingCompanies = computed(() => {
    const text = this.companyText().trim().toLowerCase();
    return this.companies()
      .filter((c) => c.name.toLowerCase().includes(text))
      .slice(0, 10);
  });

  /** The existing company with exactly the typed name, if any. */
  private readonly selectedCompany = computed(() => {
    const text = this.companyText().trim().toLowerCase();
    return this.companies().find((c) => c.name.toLowerCase() === text) ?? null;
  });

  protected readonly newCompanyHint = computed(() => {
    const name = this.companyText().trim();
    return name && !this.selectedCompany()
      ? this.t.newApplication.newCompanyHint.replace('{name}', name)
      : null;
  });

  async ngOnInit(): Promise<void> {
    const result = await this.companiesService.list();
    if (result.ok) {
      this.companies.set(result.data);
    }
  }

  protected async submit(): Promise<void> {
    const postingTitle = this.form.controls.postingTitle;
    postingTitle.setValidators(this.form.controls.withPosting.value ? [Validators.required] : []);
    postingTitle.updateValueAndValidity();
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.create(this.toInput());
    this.busy.set(false);
    if (result.ok) {
      await this.router.navigate(['/applications', result.data.id], { replaceUrl: true });
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private toInput(): CreateApplicationInput {
    const v = this.form.getRawValue();
    const company = this.selectedCompany();
    return {
      status: v.status,
      companyId: company?.id ?? null,
      newCompany: company ? null : { name: v.company.trim() },
      newPosting: v.withPosting
        ? {
            title: v.postingTitle.trim(),
            url: orNull(v.postingUrl),
            source: orNull(v.postingSource),
            location: orNull(v.postingLocation),
            remote: orNull(v.postingRemote),
            salary: orNull(v.postingSalary),
            description: orNull(v.postingDescription),
          }
        : null,
      details: {
        appliedOn: orNull(v.appliedOn),
        interest: v.interest,
        nextStep: orNull(v.nextStep),
        nextStepDue: orNull(v.nextStepDue),
        notes: orNull(v.notes),
      },
    };
  }
}
