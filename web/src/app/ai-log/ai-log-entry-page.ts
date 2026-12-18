import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { problemMessage } from '../shared/problems';
import { AiLogService, relatedLink, type AiLogEntry } from './ai-log.service';

/** Pretty-prints JSON text; anything else is returned unchanged. */
export function prettyJson(text: string | null | undefined): string {
  if (!text) {
    return '';
  }
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text;
  }
}

/** One AI call in full: instructions, input, response, metadata. */
@Component({
  selector: 'app-ai-log-entry-page',
  imports: [PageHeader, DatePipe, DecimalPipe, RouterLink],
  templateUrl: './ai-log-entry-page.html',
  styleUrl: './ai-log-entry-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiLogEntryPage implements OnInit {
  private readonly service = inject(AiLogService);
  private readonly route = inject(ActivatedRoute);

  protected readonly t = de;
  protected readonly entry = signal<AiLogEntry | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly response = computed(() => prettyJson(this.entry()?.response));
  protected readonly related = computed(() =>
    relatedLink(this.entry()?.relatedEntityType, this.entry()?.relatedEntityId),
  );

  async ngOnInit(): Promise<void> {
    const result = await this.service.get(this.route.snapshot.paramMap.get('id') ?? '');
    if (result.ok) {
      this.entry.set(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected purposeLabel(purpose: string): string {
    const labels: Record<string, string> = this.t.aiLog.purposes;
    return labels[purpose] ?? purpose;
  }
}
