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
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import {
  CompaniesService,
  companyKinds,
  type CompanyKind,
  type CompanySummary,
} from './companies.service';

/** List of companies with search, archived toggle and a short form for a new company. */
@Component({
  selector: 'app-companies-page',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    RouterLink,
  ],
  templateUrl: './companies-page.html',
  styleUrl: '../applications/applications-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CompaniesPage implements OnInit {
  private readonly service = inject(CompaniesService);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly kinds = companyKinds;
  protected readonly companies = signal<CompanySummary[] | null>(null);
  protected readonly search = signal('');
  protected readonly showArchived = signal(false);
  protected readonly creating = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly visible = computed(() => {
    const text = this.search().trim().toLowerCase();
    return (this.companies() ?? []).filter((c) => c.name.toLowerCase().includes(text));
  });

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    kind: new FormControl<CompanyKind>('Employer', { nonNullable: true }),
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected onSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  protected async setShowArchived(show: boolean): Promise<void> {
    this.showArchived.set(show);
    await this.load();
  }

  protected async create(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    const { name, kind } = this.form.getRawValue();
    this.busy.set(true);
    const result = await this.service.create({ name: name.trim(), kind });
    this.busy.set(false);
    if (result.ok) {
      await this.router.navigate(['/companies', result.data.id]);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async load(): Promise<void> {
    const result = await this.service.list(this.showArchived());
    if (result.ok) {
      this.companies.set(result.data);
      this.error.set(null);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
