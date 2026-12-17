import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MasterDocumentsPage } from '../documents/master-documents-page';
import { de } from '../i18n/de';
import { CoverLetterLayoutSection } from '../settings/cover-letter-layout-section';
import { CoverLetterSection } from '../settings/cover-letter-section';
import { DocumentSettingsSection } from '../settings/document-settings-section';
import { SearchProfileSection } from '../settings/search-profile-section';
import type { SavesChanges } from '../shared/saves-changes';
import { ExtensionStep } from './extension-step';
import { ServiceStatusService, type ServiceStatus } from './service-status.service';

export const wizardSteps = [
  'start',
  'search',
  'coverLetter',
  'documents',
  'layout',
  'network',
  'extension',
  'done',
] as const;

/**
 * Guides through the settings after the account was created, one step at a time. Every step can be skipped, and the
 * page can be opened again at any time. The step is in the address, so reload and the back button work.
 */
@Component({
  selector: 'app-wizard-page',
  imports: [
    MatButtonModule,
    RouterLink,
    CoverLetterLayoutSection,
    CoverLetterSection,
    DocumentSettingsSection,
    ExtensionStep,
    MasterDocumentsPage,
    SearchProfileSection,
  ],
  templateUrl: './wizard-page.html',
  styleUrl: './wizard-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WizardPage implements OnInit {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly status = inject(ServiceStatusService);

  protected readonly t = de;
  protected readonly services = signal<ServiceStatus | null>(null);
  protected readonly busy = signal(false);

  private readonly query = toSignal(this.route.queryParamMap);
  protected readonly index = computed(() => {
    const step = Number(this.query()?.get('step') ?? 1);
    return Number.isInteger(step) && step >= 1 && step <= wizardSteps.length ? step - 1 : 0;
  });
  protected readonly step = computed(() => wizardSteps[this.index()]);
  /** Steps with something to fill in; first and last step are only text. */
  protected readonly count = wizardSteps.length - 2;

  private readonly form = viewChild<SavesChanges>('form');

  async ngOnInit(): Promise<void> {
    const result = await this.status.get();
    if (result.ok) {
      this.services.set(result.data);
    }
  }

  protected progress(): string {
    return de.wizard.progress
      .replace('{step}', String(this.index()))
      .replace('{count}', String(this.count));
  }

  /** Goes on or back after saving what was entered; stays when that is not possible. */
  protected async go(offset: number): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    const saved = (await this.form()?.saveChanges()) ?? true;
    this.busy.set(false);
    if (saved) {
      await this.skip(offset);
    }
  }

  /** Leaves the step without saving. */
  protected async skip(offset = 1): Promise<void> {
    await this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { step: this.index() + 1 + offset },
    });
  }
}
