import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { ApplicationStatus } from '../applications/applications.service';
import { de } from '../i18n/de';

type Tone = 'neutral' | 'primary' | 'tertiary' | 'success' | 'danger';

const tones: Record<ApplicationStatus, Tone> = {
  Preparing: 'neutral',
  Applied: 'primary',
  Interview: 'tertiary',
  TechnicalInterview: 'tertiary',
  FurtherInterview: 'tertiary',
  Offer: 'success',
  Rejected: 'danger',
  Withdrawn: 'neutral',
};

/** An application status as a coloured chip. */
@Component({
  selector: 'app-status-chip',
  template: `<span class="chip" [class]="tone()">{{ label() }}</span>`,
  styles: `
    :host {
      display: inline-flex;
    }
    .chip {
      display: inline-flex;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusChip {
  readonly status = input.required<ApplicationStatus>();
  protected readonly label = computed(() => de.applicationStatus[this.status()]);
  protected readonly tone = computed(() => tones[this.status()]);
}
