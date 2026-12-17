import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import type { SavesChanges } from '../shared/saves-changes';
import { CoverLetterProfileService, type CoverLetterProfile } from './cover-letter-profile.service';

/** Same limits as the API. */
export const coverLetterLimits = { cv: 20000, guidance: 5000, sampleLetter: 10000 } as const;

/** Settings section for cover letters: CV as text, guidance and an optional sample letter. */
@Component({
  selector: 'app-cover-letter-section',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './cover-letter-section.html',
  styleUrl: './search-profile-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoverLetterSection implements OnInit, SavesChanges {
  private readonly service = inject(CoverLetterProfileService);

  protected readonly t = de;
  protected readonly limits = coverLetterLimits;
  protected readonly loaded = signal(false);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    cv: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(coverLetterLimits.cv)],
    }),
    guidance: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(coverLetterLimits.guidance)],
    }),
    sampleLetter: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(coverLetterLimits.sampleLetter)],
    }),
  });

  async ngOnInit(): Promise<void> {
    const result = await this.service.get();
    if (result.ok) {
      this.fill(result.data);
      this.loaded.set(true);
    } else {
      this.error.set(problemMessage(result.error));
    }
    this.form.valueChanges.subscribe(() => this.saved.set(false));
  }

  async saveChanges(): Promise<boolean> {
    if (this.form.dirty) {
      await this.save();
      return this.saved();
    }
    return true;
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const f = this.form.getRawValue();
    this.busy.set(true);
    const result = await this.service.update({
      cv: f.cv.trim() || null,
      guidance: f.guidance.trim() || null,
      sampleLetter: f.sampleLetter.trim() || null,
    });
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.fill(result.data);
      this.saved.set(true);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private fill(profile: CoverLetterProfile): void {
    this.form.setValue(
      {
        cv: profile.cv ?? '',
        guidance: profile.guidance ?? '',
        sampleLetter: profile.sampleLetter ?? '',
      },
      { emitEvent: false },
    );
    this.form.markAsPristine();
  }
}
