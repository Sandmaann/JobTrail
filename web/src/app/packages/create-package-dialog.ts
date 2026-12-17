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
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { CoverLetterService } from '../applications/cover-letter.service';
import { orNull } from '../applications/form-values';
import {
  formatSize,
  MasterDocumentsService,
  type MasterDocument,
} from '../documents/master-documents.service';
import { de } from '../i18n/de';
import { CoverLetterLayoutService } from '../settings/cover-letter-layout.service';
import { todayIso } from '../shared/dates';
import { openPdf } from '../shared/open-pdf';
import { problemMessage } from '../shared/problems';
import { PackagesService, type CoverLetterPdfInput, type CreatedPackage } from './packages.service';

export interface CreatePackageDialogData {
  applicationId: string;
}

/** What {@link CreatePackageDialog} closes with after a package was created. */
export interface CreatePackageResult extends CreatedPackage {
  historyChanged: boolean;
}

const pdf = 'application/pdf';

function text(): FormControl<string> {
  return new FormControl('', { nonNullable: true });
}

/**
 * Puts a package together: master documents in their current version (the defaults are preselected), the saved cover
 * letter as PDF, and everything in one PDF on request. Closes with the new package, or with nothing when cancelled.
 */
@Component({
  selector: 'app-create-package-dialog',
  imports: [
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  templateUrl: './create-package-dialog.html',
  styleUrl: './create-package-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreatePackageDialog implements OnInit {
  private readonly service = inject(PackagesService);
  private readonly masterDocuments = inject(MasterDocumentsService);
  private readonly letters = inject(CoverLetterService);
  private readonly layouts = inject(CoverLetterLayoutService);
  private readonly ref =
    inject<MatDialogRef<CreatePackageDialog, CreatePackageResult>>(MatDialogRef);
  private readonly data = inject<CreatePackageDialogData>(MAT_DIALOG_DATA);

  protected readonly t = de;
  protected readonly formatSize = formatSize;
  protected readonly documents = signal<MasterDocument[] | null>(null);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  /** Why there is no cover letter PDF; null when it can be made. */
  protected readonly letterProblem = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = new FormGroup({
    coverLetter: new FormControl(false, { nonNullable: true }),
    title: text(),
    subject: text(),
    date: new FormControl(todayIso(), { nonNullable: true, validators: [Validators.required] }),
    coverLetterFileName: text(),
    combine: new FormControl(true, { nonNullable: true }),
    combinedFileName: text(),
    addHistoryEntry: new FormControl(true, { nonNullable: true }),
  });
  protected readonly withLetter = toSignal(this.form.controls.coverLetter.valueChanges, {
    initialValue: false,
  });

  private readonly chosen = computed(() =>
    (this.documents() ?? []).filter((d) => this.selected().has(d.id)).map((d) => d.versions[0]),
  );
  protected readonly nothingSelected = computed(
    () => !this.withLetter() && this.chosen().length === 0,
  );
  /** One PDF needs at least one PDF to put into it. */
  protected readonly canCombine = computed(
    () => this.withLetter() || this.chosen().some((v) => v.contentType === pdf),
  );
  /** Files that cannot go into the combined PDF. */
  protected readonly notCombined = computed(() =>
    this.chosen()
      .filter((v) => v.contentType !== pdf)
      .map((v) => v.fileName)
      .join(', '),
  );

  async ngOnInit(): Promise<void> {
    const [documents, letter, layout] = await Promise.all([
      this.masterDocuments.list(),
      this.letters.get(this.data.applicationId),
      this.layouts.get(),
    ]);
    if (!letter.ok) {
      this.letterProblem.set(problemMessage(letter.error));
    } else if (!letter.data.text) {
      this.letterProblem.set(de.packages.create.noLetter);
    } else if (!layout.ok) {
      this.letterProblem.set(problemMessage(layout.error));
    } else if (!layout.data.isComplete) {
      this.letterProblem.set(de.errors.cover_letter_layout_incomplete);
    }
    if (this.letterProblem()) {
      this.form.controls.coverLetter.disable();
    } else {
      this.form.controls.coverLetter.setValue(true);
    }
    if (documents.ok) {
      this.selected.set(
        new Set(documents.data.filter((d) => d.selectedByDefault).map((d) => d.id)),
      );
      this.documents.set(documents.data);
    } else {
      this.error.set(problemMessage(documents.error));
    }
  }

  protected toggle(id: string, on: boolean): void {
    const next = new Set(this.selected());
    if (on) {
      next.add(id);
    } else {
      next.delete(id);
    }
    this.selected.set(next);
  }

  protected versionLabel(number: number): string {
    return de.documents.version.replace('{number}', String(number));
  }

  protected async preview(): Promise<void> {
    if (this.busy() || this.dateMissing()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.previewCoverLetter(
      this.data.applicationId,
      this.letterInput(),
    );
    this.busy.set(false);
    if (result.ok) {
      openPdf(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected async create(): Promise<void> {
    if (this.busy() || this.nothingSelected() || this.dateMissing()) {
      return;
    }
    const f = this.form.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    const result = await this.service.create(this.data.applicationId, {
      documentVersionIds: this.chosen().map((v) => v.id),
      coverLetter: f.coverLetter ? this.letterInput() : null,
      combine: f.combine && this.canCombine(),
      addHistoryEntry: f.addHistoryEntry,
      coverLetterFileName: orNull(f.coverLetterFileName),
      combinedFileName: orNull(f.combinedFileName),
    });
    this.busy.set(false);
    if (result.ok) {
      this.ref.close({ ...result.data, historyChanged: f.addHistoryEntry });
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  private dateMissing(): boolean {
    const { coverLetter, date } = this.form.controls;
    date.markAsTouched();
    return coverLetter.value && date.invalid;
  }

  private letterInput(): CoverLetterPdfInput {
    const f = this.form.getRawValue();
    return { title: orNull(f.title), subject: orNull(f.subject), date: f.date };
  }
}
