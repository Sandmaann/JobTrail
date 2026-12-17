import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import type { ApiResult } from '../shared/api-result';
import { problemMessage } from '../shared/problems';
import type { SavesChanges } from '../shared/saves-changes';
import { DocumentSettingsService, type DocumentSettings } from './document-settings.service';

/** Same limit as the API. */
export const maxNetworkPathLength = 500;

/** Settings section for the documents folder: the network path used to copy package paths. */
@Component({
  selector: 'app-document-settings-section',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <section class="document-settings">
      <h2>{{ t.settings.documentFolder.title }}</h2>
      <p class="muted">{{ t.settings.documentFolder.intro }}</p>
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      }
      <form [formGroup]="form" (ngSubmit)="save()" novalidate>
        <mat-form-field class="network-path">
          <mat-label>{{ t.settings.documentFolder.networkPath }}</mat-label>
          <input matInput formControlName="networkPath" [maxlength]="maxLength" />
          <mat-hint>{{ t.settings.documentFolder.networkPathHint }}</mat-hint>
        </mat-form-field>
        <div class="actions">
          <button mat-flat-button type="submit" [disabled]="busy()">{{ t.common.save }}</button>
          @if (saved()) {
            <span class="saved" role="status">{{ t.common.saved }}</span>
          }
        </div>
      </form>
    </section>
  `,
  styles: `
    .network-path {
      width: 100%;
      max-width: 40rem;
      margin-bottom: 8px;
    }
  `,
  styleUrl: './search-profile-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DocumentSettingsSection implements OnInit, SavesChanges {
  private readonly service = inject(DocumentSettingsService);

  protected readonly t = de;
  protected readonly maxLength = maxNetworkPathLength;
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = new FormGroup({
    networkPath: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(maxNetworkPathLength)],
    }),
  });

  async ngOnInit(): Promise<void> {
    await this.run(() => this.service.get());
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
      return;
    }
    const networkPath = this.form.controls.networkPath.value.trim() || null;
    this.saved.set(await this.run(() => this.service.update({ networkPath })));
  }

  private async run(action: () => Promise<ApiResult<DocumentSettings>>): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.form.setValue({ networkPath: result.data.networkPath ?? '' }, { emitEvent: false });
      this.form.markAsPristine();
    } else {
      this.error.set(problemMessage(result.error));
    }
    return result.ok;
  }
}
