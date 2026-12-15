import { Clipboard } from '@angular/cdk/clipboard';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  OnInit,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { CaptureService } from '../capture/capture.service';
import { de } from '../i18n/de';
import { CoverLetterProfileService } from '../settings/cover-letter-profile.service';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import { CoverLetterService, type CoverLetter } from './cover-letter.service';

/** Same limits as the API. */
export const coverLetterTextLimits = { letter: 20000, instructions: 2000 } as const;

/**
 * The cover letter of an application: the AI writes a draft from profile, CV, guidance and posting; the text can be
 * edited, saved and copied. Drafting needs AI and a CV in the settings.
 */
@Component({
  selector: 'app-cover-letter-panel',
  imports: [
    DatePipe,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './cover-letter-panel.html',
  styleUrls: ['./detail-sections.scss', './cover-letter-panel.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoverLetterPanel implements OnInit {
  private readonly service = inject(CoverLetterService);
  private readonly profiles = inject(CoverLetterProfileService);
  private readonly capture = inject(CaptureService);
  private readonly clipboard = inject(Clipboard);
  private readonly dialog = inject(MatDialog);

  readonly applicationId = input.required<string>();

  protected readonly t = de;
  protected readonly letter = signal<CoverLetter | null>(null);
  protected readonly aiAvailable = signal<boolean | null>(null);
  protected readonly hasCv = signal<boolean | null>(null);
  protected readonly busy = signal(false);
  protected readonly drafting = signal(false);
  protected readonly saved = signal(false);
  protected readonly copied = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly canDraft = computed(
    () => this.aiAvailable() === true && this.hasCv() === true && !this.busy(),
  );

  protected readonly text = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(coverLetterTextLimits.letter)],
  });
  protected readonly instructions = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(coverLetterTextLimits.instructions)],
  });

  async ngOnInit(): Promise<void> {
    const [letter, status, profile] = await Promise.all([
      this.service.get(this.applicationId()),
      this.capture.aiStatus(),
      this.profiles.get(),
    ]);
    this.aiAvailable.set(status.ok ? status.data.available : false);
    this.hasCv.set(profile.ok ? !!profile.data.cv : false);
    if (letter.ok) {
      this.show(letter.data);
    } else {
      this.error.set(problemMessage(letter.error));
    }
    this.text.valueChanges.subscribe(() => {
      this.saved.set(false);
      this.copied.set(false);
    });
  }

  protected async draft(): Promise<void> {
    if (this.instructions.invalid || !this.canDraft()) {
      return;
    }
    if (this.text.value.trim()) {
      const confirmed = await confirm(this.dialog, {
        title: this.t.coverLetter.replaceTitle,
        message: this.t.coverLetter.replaceMessage,
        confirm: this.t.coverLetter.replaceConfirm,
      });
      if (!confirmed) {
        return;
      }
    }
    this.drafting.set(true);
    await this.run(() =>
      this.service.draft(this.applicationId(), this.instructions.value.trim() || null),
    );
    this.drafting.set(false);
  }

  protected async save(): Promise<void> {
    if (this.text.invalid) {
      this.text.markAsTouched();
      return;
    }
    if (
      await this.run(() =>
        this.service.update(this.applicationId(), this.text.value.trim() || null),
      )
    ) {
      this.saved.set(true);
    }
  }

  protected copy(): void {
    this.copied.set(this.clipboard.copy(this.text.value));
  }

  private async run(
    action: () => Promise<{ ok: true; data: CoverLetter } | { ok: false; error: unknown }>,
  ): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.show(result.data);
      return true;
    }
    this.error.set(problemMessage(result.error));
    return false;
  }

  private show(letter: CoverLetter): void {
    this.letter.set(letter);
    this.text.setValue(letter.text ?? '', { emitEvent: false });
    this.saved.set(false);
    this.copied.set(false);
  }
}
