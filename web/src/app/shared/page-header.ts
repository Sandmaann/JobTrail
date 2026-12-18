import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { de } from '../i18n/de';

/** Page title with an optional back link; actions are projected to the right. */
@Component({
  selector: 'app-page-header',
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    <header class="page-header">
      <div class="title">
        @if (back(); as link) {
          <a mat-icon-button class="back" [routerLink]="link" [attr.aria-label]="backLabel()">
            <mat-icon>arrow_back</mat-icon>
          </a>
        }
        <div>
          <h1>{{ heading() }}</h1>
          <ng-content select="[subtitle]" />
        </div>
      </div>
      <div class="row">
        <ng-content />
      </div>
    </header>
  `,
  styles: `
    .title {
      display: flex;
      align-items: center;
      gap: var(--app-space-2);
      min-width: 0;
    }
    h1 {
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PageHeader {
  readonly heading = input.required<string>();
  readonly back = input<string | readonly unknown[] | null>(null);
  readonly backLabel = input<string>(de.common.back);
}
