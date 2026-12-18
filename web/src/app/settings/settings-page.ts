import { AiBudgetsSection } from './ai-budgets-section';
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
import { VersionLine } from './version-line';
import { CoverLetterLayoutSection } from './cover-letter-layout-section';
import { CoverLetterSection } from './cover-letter-section';
import { DocumentSettingsSection } from './document-settings-section';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { map } from 'rxjs';
import { PageHeader } from '../shared/page-header';
import { settingsAreas, toSettingsArea } from './settings-areas';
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
  type McpFunction,
  type McpFunctionInfo,
} from './api-tokens.service';
import { McpFunctionPicker } from './mcp-function-picker';

/** Settings in areas (search profile, AI, sources, documents, access, system), each with its own URL. */
@Component({
  selector: 'app-settings-page',
  imports: [
    AiBudgetsSection,
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    PageHeader,
    MatSelectModule,
    MailSection,
    McpFunctionPicker,
    RouterLink,
    SearchProfileSection,
    VersionLine,
    CoverLetterLayoutSection,
    CoverLetterSection,
    DocumentSettingsSection,
    SourceRunsSection,
  ],
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage implements OnInit {
  private readonly service = inject(ApiTokensService);

  protected readonly areas = settingsAreas;
  protected readonly area = toSignal(
    inject(ActivatedRoute).paramMap.pipe(map((p) => toSettingsArea(p.get('area')))),
    { initialValue: 'profile' as const },
  );
  private readonly dialog = inject(MatDialog);
  private readonly clipboard = inject(Clipboard);

  protected readonly t = de;
  protected readonly tokens = signal<ApiTokenSummary[] | null>(null);
  protected readonly created = signal<CreatedApiToken | null>(null);
  protected readonly copied = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly mcpFunctions = signal<McpFunctionInfo[]>([]);
  /** MCP functions for the token being created. */
  protected readonly newMcpFunctions = signal<McpFunction[]>([]);
  /** Token whose MCP functions are being edited, with the current choice. */
  protected readonly editingMcp = signal<{ id: string; functions: McpFunction[] } | null>(null);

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
    const functions = await this.service.mcpFunctions();
    if (functions.ok) {
      this.mcpFunctions.set(functions.data);
    }
    await this.load();
  }

  protected mcpCount(token: ApiTokenSummary): string {
    return token.mcpFunctions.length === 0
      ? this.t.settings.tokens.mcp.none
      : this.t.settings.tokens.mcp.count
          .replace('{count}', String(token.mcpFunctions.length))
          .replace('{total}', String(this.mcpFunctions().length));
  }

  protected editMcp(token: ApiTokenSummary): void {
    this.editingMcp.set({ id: token.id, functions: [...token.mcpFunctions] });
  }

  protected setEditingMcp(functions: McpFunction[]): void {
    const editing = this.editingMcp();
    if (editing) {
      this.editingMcp.set({ ...editing, functions });
    }
  }

  protected async saveMcp(): Promise<void> {
    const editing = this.editingMcp();
    if (!editing || this.busy()) {
      return;
    }
    this.busy.set(true);
    const result = await this.service.setMcpFunctions(editing.id, editing.functions);
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.editingMcp.set(null);
      await this.load();
    } else {
      this.error.set(problemMessage(result.error));
    }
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
      this.newMcpFunctions(),
    );
    this.busy.set(false);
    if (result.ok) {
      this.error.set(null);
      this.copied.set(false);
      this.created.set(result.data);
      this.form.reset();
      this.newMcpFunctions.set([]);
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
