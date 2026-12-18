import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { todayIso } from '../shared/dates';
import { problemMessage } from '../shared/problems';
import { orNull, webUrlPattern } from '../applications/form-values';
import { applicationStatuses, type ApplicationStatus } from '../applications/applications.service';
import { CaptureService, type CapturePreview, type CaptureRequest } from './capture.service';

/** Problem codes after which the user should paste the posting text instead of the link. */
const pasteTextCodes = ['link_not_allowed', 'link_fetch_failed', 'link_no_content'];

/**
 * Capture of a posting: link and/or text → AI suggestion → review → save the posting, optionally with an
 * application. Manual entry works without AI.
 */
@Component({
  selector: 'app-capture-page',
  imports: [
    MatIconModule,
    PageHeader,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    RouterLink,
  ],
  templateUrl: './capture-page.html',
  styleUrl: './capture-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CapturePage implements OnInit {
  private readonly service = inject(CaptureService);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly statuses = applicationStatuses;
  protected readonly aiAvailable = signal<boolean | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** The link could not be loaded: ask for the pasted text. */
  protected readonly askForText = signal(false);
  /** The review form is shown (after a preview or for manual entry). */
  protected readonly reviewing = signal(false);
  protected readonly preview = signal<CapturePreview | null>(null);

  protected readonly source = new FormGroup({
    url: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(webUrlPattern)],
    }),
    text: new FormControl('', { nonNullable: true }),
  });

  protected readonly form = new FormGroup({
    company: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    title: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    location: new FormControl('', { nonNullable: true }),
    remote: new FormControl('', { nonNullable: true }),
    salary: new FormControl('', { nonNullable: true }),
    source: new FormControl('', { nonNullable: true }),
    url: new FormControl('', {
      nonNullable: true,
      validators: [Validators.pattern(webUrlPattern)],
    }),
    description: new FormControl('', { nonNullable: true }),
    addToKnownPosting: new FormControl(true, { nonNullable: true }),
    withApplication: new FormControl(false, { nonNullable: true }),
    status: new FormControl<ApplicationStatus>('Preparing', { nonNullable: true }),
    appliedOn: new FormControl('', { nonNullable: true }),
    nextStep: new FormControl('', { nonNullable: true }),
    nextStepDue: new FormControl('', { nonNullable: true }),
  });

  protected readonly withApplication = toSignal(this.form.controls.withApplication.valueChanges, {
    initialValue: false,
  });

  async ngOnInit(): Promise<void> {
    const result = await this.service.aiStatus();
    this.aiAvailable.set(result.ok ? result.data.available : false);
  }

  protected async createPreview(): Promise<void> {
    const { url, text } = this.source.getRawValue();
    if (this.source.invalid || this.busy()) {
      this.source.markAllAsTouched();
      return;
    }
    if (!url.trim() && !text.trim()) {
      this.error.set(this.t.capture.needInput);
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    this.askForText.set(false);
    const result = await this.service.preview({ url: orNull(url), text: orNull(text) });
    this.busy.set(false);
    if (!result.ok) {
      const code = (result.error as { code?: string } | null)?.code ?? '';
      this.askForText.set(pasteTextCodes.includes(code));
      this.error.set(problemMessage(result.error));
      return;
    }

    const preview = result.data;
    const d = preview.draft;
    this.preview.set(preview);
    this.form.patchValue({
      company: preview.existingCompany?.name ?? d.company,
      title: d.title,
      location: d.location ?? '',
      remote: d.remote ?? '',
      salary: d.salary ?? '',
      source: d.source ?? '',
      url: d.url ?? url.trim(),
      description: d.description ?? '',
      addToKnownPosting: true,
    });
    this.reviewing.set(true);
  }

  protected startManual(): void {
    const { url, text } = this.source.getRawValue();
    this.preview.set(null);
    this.error.set(null);
    this.form.patchValue({ url: url.trim(), description: text.trim() });
    this.reviewing.set(true);
  }

  protected startOver(): void {
    this.reviewing.set(false);
    this.preview.set(null);
    this.error.set(null);
    this.askForText.set(false);
    this.form.reset();
    this.source.reset();
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.save(this.toRequest());
    this.busy.set(false);
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
      return;
    }

    const saved = result.data;
    if (saved.applicationId) {
      await this.router.navigate(['/applications', saved.applicationId]);
    } else {
      await this.router.navigate(['/postings', saved.postingId]);
    }
  }

  protected onWithApplicationChange(checked: boolean): void {
    if (
      checked &&
      !this.form.controls.appliedOn.value &&
      this.form.controls.status.value !== 'Preparing'
    ) {
      this.form.controls.appliedOn.setValue(todayIso());
    }
  }

  private toRequest(): CaptureRequest {
    const v = this.form.getRawValue();
    const preview = this.preview();
    const known = preview?.existingPosting && v.addToKnownPosting ? preview.existingPosting : null;
    const knownCompany = preview?.existingCompany;
    const sameCompany = knownCompany && knownCompany.name === v.company.trim();
    return {
      companyName: v.company.trim(),
      companyId: sameCompany ? knownCompany.id : null,
      existingPostingId: sameCompany && known ? known.id : null,
      title: v.title.trim(),
      location: orNull(v.location),
      remote: orNull(v.remote),
      salary: orNull(v.salary),
      source: orNull(v.source),
      url: orNull(v.url),
      description: orNull(v.description),
      aiLogId: preview?.aiLogId ?? null,
      application: v.withApplication
        ? {
            status: v.status,
            appliedOn: orNull(v.appliedOn),
            nextStep: orNull(v.nextStep),
            nextStepDue: orNull(v.nextStepDue),
          }
        : null,
    };
  }
}
