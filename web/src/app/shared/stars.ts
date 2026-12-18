import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A 1–5 rating as stars, with the number for screen readers. */
@Component({
  selector: 'app-stars',
  template: `
    <span class="stars" [attr.title]="label()">
      @for (n of steps; track n) {
        <span class="star" [class.on]="n <= (value() ?? 0)" aria-hidden="true">★</span>
      }
      <span class="visually-hidden">{{ label() }}</span>
    </span>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Stars {
  readonly value = input<number | null | undefined>(null);
  readonly max = input(5);
  protected readonly steps = [1, 2, 3, 4, 5];
  protected readonly label = computed(() => `${this.value() ?? 0}/${this.max()}`);
}
