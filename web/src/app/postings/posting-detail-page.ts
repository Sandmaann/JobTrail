import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { PostingCard } from '../applications/posting-card';
import type { JobPostingResponse } from '../applications/applications.service';
import { CompaniesService } from '../companies/companies.service';
import { PostingsService } from './postings.service';

/** One saved posting: company, details, description and links (editable), create application, archive. */
@Component({
  selector: 'app-posting-detail-page',
  imports: [MatButtonModule, PostingCard, RouterLink],
  templateUrl: './posting-detail-page.html',
  styleUrl: '../applications/application-detail-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PostingDetailPage implements OnInit {
  private readonly service = inject(PostingsService);
  private readonly companies = inject(CompaniesService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly t = de;
  protected readonly posting = signal<JobPostingResponse | null>(null);
  protected readonly companyName = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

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
