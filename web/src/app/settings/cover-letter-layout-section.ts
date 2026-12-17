import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { de } from '../i18n/de';
import type { ApiResult } from '../shared/api-result';
import { openPdf } from '../shared/open-pdf';
import { problemMessage } from '../shared/problems';
import type { SavesChanges } from '../shared/saves-changes';
import {
  CoverLetterLayoutService,
  type CoverLetterFileSlot,
  type CoverLetterLayout,
  type CoverLetterLayoutFile,
} from './cover-letter-layout.service';

/** The file slots in display order, with what the file dialog offers. */
export const layoutFileSlots: readonly { slot: CoverLetterFileSlot; accept: string }[] = [
  { slot: 'Template', accept: '.pdf' },
  { slot: 'TitleFont', accept: '.ttf,.otf' },
  { slot: 'BodyFont', accept: '.ttf,.otf' },
  { slot: 'BoldFont', accept: '.ttf,.otf' },
  { slot: 'Signature', accept: '.png' },
];

/** Positions in millimetres and sizes in points, with the limits of the API. */
export const layoutNumbers = [
  { name: 'leftMargin', min: 0, max: 150 },
  { name: 'rightMargin', min: 0, max: 150 },
  { name: 'titlePosition', min: 0, max: 400 },
  { name: 'datePosition', min: 0, max: 400 },
  { name: 'bottomMargin', min: 0, max: 400 },
  { name: 'signatureHeight', min: 3, max: 60 },
  { name: 'titleSize', min: 6, max: 48 },
  { name: 'textSize', min: 6, max: 24 },
  { name: 'lineHeight', min: 6, max: 48 },
  { name: 'paragraphSpacing', min: 6, max: 96 },
] as const;

const maxTextLength = 200;

function text(): FormControl<string> {
  return new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(maxTextLength)],
  });
}

function color(): FormControl<string> {
  return new FormControl('#000000', { nonNullable: true });
}

function number(name: (typeof layoutNumbers)[number]['name']): FormControl<number> {
  const { min, max } = layoutNumbers.find((n) => n.name === name)!;
  return new FormControl(0, {
    nonNullable: true,
    validators: [Validators.required, Validators.min(min), Validators.max(max)],
  });
}

/** Settings section for the cover letter PDF: template, fonts, signature and positions. */
@Component({
  selector: 'app-cover-letter-layout-section',
  imports: [ReactiveFormsModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './cover-letter-layout-section.html',
  styleUrls: ['./search-profile-section.scss', './cover-letter-layout-section.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CoverLetterLayoutSection implements OnInit, SavesChanges {
  private readonly service = inject(CoverLetterLayoutService);

  protected readonly t = de;
  protected readonly slots = layoutFileSlots;
  protected readonly numbers = layoutNumbers;
  protected readonly layout = signal<CoverLetterLayout | null>(null);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    senderName: text(),
    place: text(),
    placeholderTitle: text(),
    titleColor: color(),
    textColor: color(),
    leftMargin: number('leftMargin'),
    rightMargin: number('rightMargin'),
    titlePosition: number('titlePosition'),
    datePosition: number('datePosition'),
    bottomMargin: number('bottomMargin'),
    signatureHeight: number('signatureHeight'),
    titleSize: number('titleSize'),
    textSize: number('textSize'),
    lineHeight: number('lineHeight'),
    paragraphSpacing: number('paragraphSpacing'),
  });

  async ngOnInit(): Promise<void> {
    if (await this.run(() => this.service.get())) {
      this.fill();
    }
    this.form.valueChanges.subscribe(() => this.saved.set(false));
  }

  protected file(slot: CoverLetterFileSlot): CoverLetterLayoutFile | undefined {
    return this.layout()?.files.find((f) => f.slot === slot);
  }

  protected async upload(slot: CoverLetterFileSlot, input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    // the same file can be chosen again after an error
    input.value = '';
    if (file) {
      await this.run(() => this.service.setFile(slot, file));
    }
  }

  protected async remove(slot: CoverLetterFileSlot): Promise<void> {
    await this.run(() => this.service.removeFile(slot));
  }

  async saveChanges(): Promise<boolean> {
    return this.form.dirty ? this.save() : true;
  }

  protected async save(): Promise<boolean> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return false;
    }
    const f = this.form.getRawValue();
    const ok = await this.run(() =>
      this.service.update({
        ...f,
        senderName: f.senderName.trim() || null,
        place: f.place.trim() || null,
        placeholderTitle: f.placeholderTitle.trim() || null,
      }),
    );
    if (ok) {
      this.fill();
      this.saved.set(true);
    }
    return ok;
  }

  /** Saves the settings and opens a sample letter in a new tab. */
  protected async showSample(): Promise<void> {
    if (!(await this.save())) {
      return;
    }
    this.busy.set(true);
    const result = await this.service.sample();
    this.busy.set(false);
    if (result.ok) {
      openPdf(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private async run(action: () => Promise<ApiResult<CoverLetterLayout>>): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      this.layout.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
    return result.ok;
  }

  private fill(): void {
    const settings = this.layout()?.settings;
    if (settings) {
      this.form.patchValue(
        {
          ...settings,
          senderName: settings.senderName ?? '',
          place: settings.place ?? '',
          placeholderTitle: settings.placeholderTitle ?? '',
        },
        { emitEvent: false },
      );
      this.form.markAsPristine();
    }
  }
}
