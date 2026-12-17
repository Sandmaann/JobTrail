import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import type { SavesChanges } from '../shared/saves-changes';
import { lines, SearchProfileService, type SearchProfile } from './search-profile.service';

const maxRadiusKm = 200;
const maxProfileLength = 5000;

/** Settings section for the search profile: search terms, place and radius, filter words, profile text. */
@Component({
  selector: 'app-search-profile-section',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './search-profile-section.html',
  styleUrl: './search-profile-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchProfileSection implements OnInit, SavesChanges {
  private readonly service = inject(SearchProfileService);

  protected readonly t = de;
  protected readonly loaded = signal(false);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    searchTerms: new FormControl('', { nonNullable: true }),
    location: new FormControl('', { nonNullable: true }),
    radiusKm: new FormControl<number | null>(null, [
      Validators.min(0),
      Validators.max(maxRadiusKm),
    ]),
    requiredWords: new FormControl('', { nonNullable: true }),
    excludedWords: new FormControl('', { nonNullable: true }),
    profile: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(maxProfileLength)],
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
      searchTerms: lines(f.searchTerms),
      location: f.location.trim() || null,
      radiusKm: f.radiusKm,
      requiredWords: lines(f.requiredWords),
      excludedWords: lines(f.excludedWords),
      profile: f.profile.trim() || null,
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

  private fill(profile: SearchProfile): void {
    this.form.setValue(
      {
        searchTerms: profile.searchTerms.join('\n'),
        location: profile.location ?? '',
        radiusKm: profile.radiusKm ?? null,
        requiredWords: profile.requiredWords.join('\n'),
        excludedWords: profile.excludedWords.join('\n'),
        profile: profile.profile ?? '',
      },
      { emitEvent: false },
    );
    this.form.markAsPristine();
  }
}
