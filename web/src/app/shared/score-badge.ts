import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { de } from '../i18n/de';

/** The 0–100 match score as a round badge; colour rises with the score. */
@Component({
  selector: 'app-score-badge',
  template: `
    <span class="badge" [class]="level()" [attr.aria-label]="label()" [attr.title]="label()">{{
      value() ?? '–'
    }}</span>
  `,
  styles: `
    .badge {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 40px;
      height: 40px;
      border-radius: 50%;
      font: var(--mat-sys-title-small);
      background: var(--mat-sys-surface-container-high);
      color: var(--mat-sys-on-surface-variant);
    }
    .high {
      background: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
    }
    .medium {
      background: var(--mat-sys-primary-container);
      color: var(--mat-sys-on-primary-container);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScoreBadge {
  readonly value = input<number | null | undefined>(null);
  protected readonly level = computed(() => {
    const v = this.value();
    if (v == null) {
      return 'none';
    }
    return v >= 70 ? 'high' : v >= 40 ? 'medium' : 'low';
  });
  protected readonly label = computed(() => {
    const v = this.value();
    return v == null ? de.score.unscored : de.score.label.replace('{value}', String(v));
  });
}
