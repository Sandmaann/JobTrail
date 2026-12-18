import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatRadioModule } from '@angular/material/radio';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router } from '@angular/router';
import { ApplicationsService } from '../applications/applications.service';
import { de } from '../i18n/de';
import { confirm } from '../shared/confirm-dialog';
import { PageHeader } from '../shared/page-header';
import { problemMessage } from '../shared/problems';
import { CompaniesService, type CompanyResponse, type CompanySummary } from './companies.service';
import {
  defaultChoices,
  fieldValue,
  joinableFields,
  mergedInput,
  mergeFields,
  type MergeChoice,
  type MergeChoices,
  type MergeField,
} from './merge-values';

interface OtherCompany {
  company: CompanyResponse;
  postings: number;
  applications: number;
}

/**
 * Merges another company into this one: pick the other company, choose per field which value to keep, then everything
 * of the other company moves here and it is deleted.
 */
@Component({
  selector: 'app-merge-company-page',
  imports: [
    PageHeader,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatRadioModule,
    MatSelectModule,
  ],
  templateUrl: './merge-company-page.html',
  styleUrl: './merge-company-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MergeCompanyPage implements OnInit {
  private readonly service = inject(CompaniesService);
  private readonly applications = inject(ApplicationsService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly fields = mergeFields;
  protected readonly target = signal<CompanyResponse | null>(null);
  protected readonly candidates = signal<CompanySummary[]>([]);
  protected readonly other = signal<OtherCompany | null>(null);
  protected readonly choices = signal<MergeChoices | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly otherId = new FormControl<string | null>(null);

  protected get id(): string {
    return this.route.snapshot.paramMap.get('id') ?? '';
  }

  async ngOnInit(): Promise<void> {
    const [target, list] = await Promise.all([this.service.get(this.id), this.service.list(true)]);
    if (!target.ok) {
      this.error.set(problemMessage(target.error));
      return;
    }
    this.target.set(target.data);
    this.candidates.set(list.ok ? list.data.filter((c) => c.id !== this.id) : []);
    this.otherId.valueChanges.subscribe((id) => void this.loadOther(id));
  }

  protected value(company: CompanyResponse, field: MergeField): string {
    const value = fieldValue(company, field);
    if (value === null || value === '') {
      return '—';
    }
    return field === 'kind' ? this.t.companyKind[company.kind] : String(value);
  }

  protected joinable(field: MergeField): boolean {
    return joinableFields.includes(field);
  }

  protected choose(field: MergeField, choice: MergeChoice): void {
    const current = this.choices();
    if (current) {
      this.choices.set({ ...current, [field]: choice });
    }
  }

  protected async merge(): Promise<void> {
    const target = this.target();
    const other = this.other();
    const choices = this.choices();
    if (!target || !other || !choices || this.busy()) {
      return;
    }
    const confirmed = await confirm(this.dialog, {
      title: this.t.mergeCompany.confirmTitle,
      message: this.t.mergeCompany.confirmMessage.replace('{other}', other.company.name),
      confirm: this.t.mergeCompany.merge,
    });
    if (!confirmed) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.merge(target.id, {
      sourceId: other.company.id,
      result: mergedInput(target, other.company, choices),
    });
    this.busy.set(false);
    if (result.ok) {
      await this.router.navigate(['/companies', target.id]);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async loadOther(id: string | null): Promise<void> {
    this.other.set(null);
    this.choices.set(null);
    const target = this.target();
    if (!id || !target) {
      return;
    }
    const [company, postings, applications] = await Promise.all([
      this.service.get(id),
      this.service.postings(id),
      this.applications.listForCompany(id),
    ]);
    if (!company.ok) {
      this.error.set(problemMessage(company.error));
      return;
    }
    this.other.set({
      company: company.data,
      postings: postings.ok ? postings.data.length : 0,
      applications: applications.ok ? applications.data.length : 0,
    });
    this.choices.set(defaultChoices(target, company.data));
  }
}
