import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Clipboard } from '@angular/cdk/clipboard';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { de } from '../i18n/de';
import { SearchProfileSection } from './search-profile-section';
import { CoverLetterSection } from './cover-letter-section';
import { RouterLink } from '@angular/router';
import { MailSection } from './mail-section';
import { SourceRunsSection } from './source-runs-section';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import {
  ApiTokensService,
  expiresAt,
  type ApiTokenScope,
  type ApiTokenSummary,
  type CreatedApiToken,
  type ExpiryChoice,
} from './api-tokens.service';

/** Settings: search profile, job source status and personal API tokens. */
@Component({
  selector: 'app-settings-page',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MailSection,
    RouterLink,
    SearchProfileSection,
    CoverLetterSection,
    SourceRunsSection,
  ],
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage implements OnInit {
  private readonly service = inject(ApiTokensService);
  private readonly dialog = inject(MatDialog);
  private readonly clipboard = inject(Clipboard);

  protected readonly t = de;
  protected readonly tokens = signal<ApiTokenSummary[] | null>(null);
  protected readonly created = signal<CreatedApiToken | null>(null);
  protected readonly copied = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(100)],
    }),
    scope: new FormControl<ApiTokenScope>('Capture', { nonNullable: true }),
    expiry: new FormControl<ExpiryChoice>('oneYear', { nonNullable: true }),
    customDate: new FormControl('', { nonNullable: true }),
  });

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected status(token: ApiTokenSummary): string {
    if (token.revokedAt) {
      return this.t.settings.tokens.status.revoked;
    }
    return token.isActive
      ? this.t.settings.tokens.status.active
      : this.t.settings.tokens.status.expired;
  }

  protected async create(): Promise<void> {
    const f = this.form.getRawValue();
    if (this.form.invalid || !f.name.trim() || (f.expiry === 'custom' && !f.customDate)) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    const result = await this.service.create(
      f.name.trim(),
      f.scope,
      expiresAt(f.expiry, f.customDate),
    );
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.copied.set(false);
      this.created.set(result.data);
      this.form.reset();
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected copy(value: string): void {
    this.copied.set(this.clipboard.copy(value));
  }

  protected dismissCreated(): void {
    this.created.set(null);
  }

  protected async revoke(token: ApiTokenSummary): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.settings.tokens.revokeTitle,
      message: this.t.settings.tokens.revokeMessage.replace('{name}', token.name),
      confirm: this.t.settings.tokens.revoke,
    });
    if (!confirmed) {
      return;
    }
    const result = await this.service.revoke(token.id);
    if (result.ok) {
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async load(): Promise<void> {
    const result = await this.service.list();
    if (result.ok) {
      this.tokens.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
