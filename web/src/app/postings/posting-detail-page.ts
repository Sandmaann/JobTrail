import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { problemMessage } from '../shared/problems';
import { PostingCard } from '../applications/posting-card';
import type { JobPostingResponse } from '../applications/applications.service';
import { CompaniesService, type CompanySummary } from '../companies/companies.service';
import { confirm } from '../shared/confirm-dialog';
import { PostingDataBadge } from './posting-data-badge';
import { InboxService, type PostingStatus } from '../inbox/inbox.service';
import { PostingsService } from './postings.service';
import { SalaryEstimatePanel } from './salary-estimate-panel';

/**
 * One posting: company, details, description and links (editable), create application, archive (saved postings) or
 * the inbox actions (postings still in the inbox), assign to another company.
 */
@Component({
  selector: 'app-posting-detail-page',
  imports: [
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatSelectModule,
    PageHeader,
    PostingCard,
    PostingDataBadge,
    ReactiveFormsModule,
    RouterLink,
    SalaryEstimatePanel,
  ],
  templateUrl: './posting-detail-page.html',
  styleUrls: ['../applications/detail-sections.scss', './posting-detail-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PostingDetailPage implements OnInit {
  private readonly service = inject(PostingsService);
  private readonly companies = inject(CompaniesService);
  private readonly inbox = inject(InboxService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);

  protected readonly t = de;
  protected readonly posting = signal<JobPostingResponse | null>(null);
  protected readonly companyName = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Companies to choose from while assigning the posting to another company; null while not assigning. */
  protected readonly moveTargets = signal<CompanySummary[] | null>(null);
  protected readonly moveTo = new FormControl<string | null>(null);

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    const result = await this.service.get(id);
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
      return;
    }
    this.posting.set(result.data);
    const company = await this.companies.get(result.data.companyId);
    if (company.ok) {
      this.companyName.set(company.data.name);
    }
  }

  protected async createApplication(posting: JobPostingResponse): Promise<void> {
    await this.run(async () => {
      const result = await this.service.createApplication(posting);
      if (result.ok) {
        await this.router.navigate(['/applications', result.data.id]);
      }
      return result;
    });
  }

  protected async research(posting: JobPostingResponse): Promise<void> {
    await this.run(async () => {
      const result = await this.service.research(posting.id);
      if (result.ok) {
        this.posting.set(result.data);
      }
      return result;
    });
  }

  protected async toggleArchive(posting: JobPostingResponse): Promise<void> {
    await this.run(async () => {
      const result = posting.archivedAt
        ? await this.service.restore(posting.id)
        : await this.service.archive(posting.id);
      if (result.ok) {
        const reloaded = await this.service.get(posting.id);
        if (reloaded.ok) {
          this.posting.set(reloaded.data);
        }
      }
      return result;
    });
  }

  /** Inbox actions for a posting that is still in the inbox (not marked interesting). */
  protected async setStatus(posting: JobPostingResponse, status: PostingStatus): Promise<void> {
    await this.run(async () => {
      const result = await this.inbox.changeStatus(posting.id, status);
      if (result.ok) {
        await this.inbox.refreshCount();
        const reloaded = await this.service.get(posting.id);
        if (reloaded.ok) {
          this.posting.set(reloaded.data);
        }
      }
      return result;
    });
  }

  protected async startMove(posting: JobPostingResponse): Promise<void> {
    const list = await this.companies.list(false);
    if (!list.ok) {
      this.error.set(problemMessage(list.error));
      return;
    }
    this.moveTo.reset();
    this.moveTargets.set(list.data.filter((c) => c.id !== posting.companyId));
  }

  protected cancelMove(): void {
    this.moveTargets.set(null);
  }

  protected async move(posting: JobPostingResponse): Promise<void> {
    const companyId = this.moveTo.value;
    if (!companyId) {
      return;
    }
    const previousName = this.companyName();
    await this.run(async () => {
      const result = await this.service.move(posting.id, companyId);
      if (result.ok) {
        this.posting.set(result.data.posting);
        this.companyName.set(this.moveTargets()?.find((c) => c.id === companyId)?.name ?? null);
        this.moveTargets.set(null);
        if (result.data.previousCompanyIsEmpty) {
          await this.offerDelete(result.data.previousCompanyId, previousName);
        }
      }
      return result;
    });
  }

  private async offerDelete(companyId: string, name: string | null): Promise<void> {
    const confirmed = await confirm(this.dialog, {
      title: this.t.postingDetail.deleteEmptyTitle,
      message: this.t.postingDetail.deleteEmptyMessage.replace('{name}', name ?? ''),
      confirm: this.t.common.delete,
    });
    if (confirmed) {
      const deleted = await this.companies.delete(companyId);
      if (!deleted.ok) {
        this.error.set(problemMessage(deleted.error));
      }
    }
  }

  private async run(action: () => Promise<{ ok: boolean; error?: unknown }>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await action();
    this.busy.set(false);
    if (!result.ok) {
      this.error.set(problemMessage(result.error));
    }
  }
}
