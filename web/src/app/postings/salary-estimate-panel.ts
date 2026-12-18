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
import type { JobPostingResponse } from '../applications/applications.service';
import { CaptureService } from '../capture/capture.service';
import { de } from '../i18n/de';
import { problemMessage } from '../shared/problems';
import { PostingsService } from './postings.service';

const euro = new Intl.NumberFormat('de-DE', {
  style: 'currency',
  currency: 'EUR',
  maximumFractionDigits: 0,
});

/** Formats a yearly salary range in euros, e.g. "55.000 € – 68.000 €". */
export function formatSalaryRange(min: number, max: number): string {
  return min === max ? euro.format(min) : `${euro.format(min)} – ${euro.format(max)}`;
}

/**
 * The AI salary estimate of a posting next to the advertised salary; estimates on click. Disabled without AI.
 */
@Component({
  selector: 'app-salary-estimate-panel',
  imports: [DatePipe, MatButtonModule],
  template: `
    <section class="salary-panel">
      <h2>{{ t.salaryEstimate.title }}</h2>
      @if (posting().salary; as advertised) {
        <p class="advertised">{{ t.salaryEstimate.advertised }}: {{ advertised }}</p>
      }
      @if (posting().salaryEstimate; as estimate) {
        <p class="range">{{ range(estimate.min, estimate.max) }}</p>
        <p class="hint">{{ t.salaryEstimate.yearlyGross }}</p>
        @if (estimate.reasoning; as reasoning) {
          <p class="reasoning">{{ reasoning }}</p>
        }
        @if (estimate.sources.length > 0) {
          <ul class="sources">
            @for (source of estimate.sources; track source) {
              <li>
                <a [href]="source" target="_blank" rel="noopener noreferrer">{{ source }}</a>
              </li>
            }
          </ul>
        }
        <p class="date">
          {{
            t.salaryEstimate.estimatedAt.replace(
              '{date}',
              (estimate.estimatedAt | date: 'dd.MM.yyyy HH:mm') ?? ''
            )
          }}
        </p>
      } @else {
        <p class="hint">{{ t.salaryEstimate.none }}</p>
      }
      <button
        mat-stroked-button
        type="button"
        class="estimate"
        [disabled]="busy() || aiAvailable() !== true"
        (click)="estimate()"
      >
        {{
          busy()
            ? t.salaryEstimate.running
            : posting().salaryEstimate
              ? t.salaryEstimate.again
              : t.salaryEstimate.estimate
        }}
      </button>
      @if (aiAvailable() === false) {
        <p class="hint ai-off">{{ t.salaryEstimate.aiOff }}</p>
      }
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      }
    </section>
  `,
  styles: `
    .salary-panel {
      margin-bottom: var(--app-space-4);
      padding: var(--app-space-4);
      border-radius: var(--app-radius);
      border: 1px solid var(--mat-sys-outline-variant);
      background: var(--mat-sys-surface-container-low);
    }
    h2 {
      font: var(--mat-sys-title-medium);
      margin: 0 0 var(--app-space-2);
    }
    .range {
      font-size: 1.25rem;
      font-weight: 500;
      margin: 0;
    }
    .hint,
    .date {
      color: var(--mat-sys-on-surface-variant);
      font-size: 0.875rem;
    }
    .sources {
      padding-left: 20px;
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SalaryEstimatePanel implements OnInit {
  private readonly postings = inject(PostingsService);
  private readonly capture = inject(CaptureService);

  readonly posting = input.required<JobPostingResponse>();
  readonly changed = output<JobPostingResponse>();

  protected readonly t = de;
  protected readonly range = formatSalaryRange;
  protected readonly aiAvailable = signal<boolean | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const status = await this.capture.aiStatus();
    this.aiAvailable.set(status.ok ? status.data.available : false);
  }

  protected async estimate(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await this.postings.estimateSalary(this.posting().id);
    this.busy.set(false);
    if (result.ok) {
      this.changed.emit(result.data);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }
}
