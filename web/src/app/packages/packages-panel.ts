import { Clipboard } from '@angular/cdk/clipboard';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  OnInit,
  output,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { canView, formatSize } from '../documents/master-documents.service';
import { de } from '../i18n/de';
import { DocumentSettingsService } from '../settings/document-settings.service';
import type { ApiResult } from '../shared/api-result';
import { problemMessage } from '../shared/problems';
import {
  CreatePackageDialog,
  type CreatePackageDialogData,
  type CreatePackageResult,
} from './create-package-dialog';
import {
  networkFolderPath,
  packageFileUrl,
  PackagesService,
  packageZipUrl,
  type DocumentPackage,
  type PackageFile,
} from './packages.service';

/** The document packages of an application: create, look into the folder, download, add files, mark as sent. */
@Component({
  selector: 'app-packages-panel',
  imports: [DatePipe, MatButtonModule, MatCheckboxModule, RouterLink],
  templateUrl: './packages-panel.html',
  styleUrls: ['../applications/detail-sections.scss', './packages-panel.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PackagesPanel implements OnInit {
  private readonly service = inject(PackagesService);
  private readonly settings = inject(DocumentSettingsService);
  private readonly clipboard = inject(Clipboard);
  private readonly dialog = inject(MatDialog);

  readonly applicationId = input.required<string>();
  /** A history entry was added to the application. */
  readonly historyChanged = output();

  protected readonly t = de;
  protected readonly fileUrl = packageFileUrl;
  protected readonly zipUrl = packageZipUrl;
  protected readonly canView = canView;
  protected readonly formatSize = formatSize;

  /** Newest first. */
  protected readonly packages = signal<DocumentPackage[] | null>(null);
  protected readonly networkPath = signal<string | null>(null);
  protected readonly notCombined = signal<string | null>(null);
  /** Id of the package whose path was copied last. */
  protected readonly copied = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const [packages, settings] = await Promise.all([
      this.service.list(this.applicationId()),
      this.settings.get(),
    ]);
    this.networkPath.set(settings.ok ? settings.data.networkPath : null);
    if (packages.ok) {
      this.packages.set(packages.data);
    } else {
      this.error.set(problemMessage(packages.error));
    }
  }

  protected async create(): Promise<void> {
    const ref = this.dialog.open<CreatePackageDialog, CreatePackageDialogData, CreatePackageResult>(
      CreatePackageDialog,
      { data: { applicationId: this.applicationId() }, width: '640px', maxWidth: '95vw' },
    );
    const created = await firstValueFrom(ref.afterClosed());
    if (!created) {
      return;
    }
    this.error.set(null);
    this.packages.update((list) => [created.package, ...(list ?? [])]);
    this.notCombined.set(created.notCombined.join(', ') || null);
    if (created.historyChanged) {
      this.historyChanged.emit();
    }
  }

  protected async upload(target: DocumentPackage, input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    // the same file can be chosen again after an error
    input.value = '';
    if (file) {
      await this.run(() => this.service.addFile(target.id, file));
    }
  }

  protected async markSent(
    target: DocumentPackage,
    sent: boolean,
    addHistoryEntry = false,
  ): Promise<void> {
    if (
      (await this.run(() => this.service.markSent(target.id, sent, addHistoryEntry))) &&
      addHistoryEntry
    ) {
      this.historyChanged.emit();
    }
  }

  protected copyPath(target: DocumentPackage, prefix: string): void {
    if (this.clipboard.copy(networkFolderPath(prefix, target.folderPath))) {
      this.copied.set(target.id);
    }
  }

  /** Where the file comes from, e.g. `Lebenslauf, Version 2`. */
  protected origin(file: PackageFile): string {
    return file.kind === 'MasterDocument' && file.documentName
      ? `${file.documentName}, ${de.documents.version.replace('{number}', String(file.documentVersion))}`
      : de.packages.kinds[file.kind];
  }

  private async run(action: () => Promise<ApiResult<DocumentPackage>>): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (result.ok) {
      const changed = result.data;
      this.packages.update((list) => list?.map((p) => (p.id === changed.id ? changed : p)) ?? null);
    } else {
      this.error.set(problemMessage(result.error));
    }
    return result.ok;
  }
}
