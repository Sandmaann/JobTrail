import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { de } from '../i18n/de';
import { EmptyState } from '../shared/empty-state';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import {
  canView,
  formatSize,
  masterDocumentKinds,
  MasterDocumentsService,
  versionFileUrl,
  type MasterDocument,
  type MasterDocumentKind,
} from './master-documents.service';

/** Same limit as the API. */
export const maxNameLength = 200;

function documentForm() {
  return new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(maxNameLength)],
    }),
    kind: new FormControl<MasterDocumentKind>('Cv', { nonNullable: true }),
    selectedByDefault: new FormControl(false, { nonNullable: true }),
  });
}

/** Master documents: upload, new versions, name/kind/default, versions with view and download, delete. */
@Component({
  selector: 'app-master-documents-page',
  imports: [
    EmptyState,
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
  ],
  templateUrl: './master-documents-page.html',
  styleUrl: './master-documents-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MasterDocumentsPage implements OnInit {
  private readonly service = inject(MasterDocumentsService);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly kinds = masterDocumentKinds;
  protected readonly fileUrl = versionFileUrl;
  protected readonly canView = canView;
  protected readonly formatSize = formatSize;

  protected readonly documents = signal<MasterDocument[] | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly adding = signal(false);
  protected readonly newFile = signal<File | null>(null);
  protected readonly editing = signal<string | null>(null);
  protected readonly expanded = signal<ReadonlySet<string>>(new Set());

  protected readonly addForm = documentForm();
  protected readonly editForm = documentForm();

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  protected startAdding(): void {
    this.addForm.reset();
    this.newFile.set(null);
    this.adding.set(true);
  }

  protected pickNewFile(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0] ?? null;
    this.newFile.set(file);
    if (file && !this.addForm.controls.name.value.trim()) {
      this.addForm.controls.name.setValue(file.name.replace(/\.[^.]+$/, ''));
    }
  }

  protected async add(): Promise<void> {
    const file = this.newFile();
    if (this.addForm.invalid || !file) {
      this.addForm.markAllAsTouched();
      return;
    }
    const f = this.addForm.getRawValue();
    await this.run(
      () => this.service.create({ ...f, name: f.name.trim() }, file),
      () => {
        this.adding.set(false);
        this.newFile.set(null);
      },
    );
  }

  protected async uploadVersion(document: MasterDocument, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) {
      await this.run(() => this.service.addVersion(document.id, file));
    }
  }

  protected startEditing(document: MasterDocument): void {
    this.editForm.setValue({
      name: document.name,
      kind: document.kind,
      selectedByDefault: document.selectedByDefault,
    });
    this.editing.set(document.id);
  }

  protected async saveEdit(document: MasterDocument): Promise<void> {
    if (this.editForm.invalid) {
      this.editForm.markAllAsTouched();
      return;
    }
    const f = this.editForm.getRawValue();
    await this.run(
      () => this.service.update(document.id, { ...f, name: f.name.trim() }),
      () => this.editing.set(null),
    );
  }

  protected async remove(document: MasterDocument): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: de.documents.deleteTitle,
      message: de.documents.deleteMessage.replace('{name}', document.name),
      confirm: de.documents.delete,
    });
    if (confirmed) {
      await this.run(() => this.service.delete(document.id));
    }
  }

  protected toggleVersions(id: string): void {
    const next = new Set(this.expanded());
    if (!next.delete(id)) {
      next.add(id);
    }
    this.expanded.set(next);
  }

  protected versionLabel(number: number): string {
    return de.documents.version.replace('{number}', String(number));
  }

  /** Runs a change, then reloads the list; shows the problem if it fails. */
  private async run(change: () => Promise<{ ok: boolean; error?: unknown }>, done?: () => void) {
    this.busy.set(true);
    const result = await change();
    if (result.ok) {
      this.error.set(null);
      done?.();
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
    this.busy.set(false);
  }

  private async load(): Promise<void> {
    const result = await this.service.list();
    if (result.ok) {
      this.documents.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
