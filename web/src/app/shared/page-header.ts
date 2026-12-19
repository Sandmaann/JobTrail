import { Location } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Router } from '@angular/router';

/** Angular keeps the id of the navigation in the history state; the first page of the app has id 1. */
function cameFromWithinApp(state: unknown): boolean {
  const id = (state as { navigationId?: unknown } | null)?.navigationId;
  return typeof id === 'number' && id > 1;
}
import { de } from '../i18n/de';

/**
 * Page title with an optional back link; actions are projected to the right. The back link returns to the page the
 * user came from within the app (e.g. the inbox with its filters); <c>back</c> is where it leads when the page was
 * opened directly (link, reload, new tab).
 */
@Component({
  selector: 'app-page-header',
  imports: [MatButtonModule, MatIconModule],
  template: `
    <header class="page-header">
      <div class="title">
        @if (backHref(); as href) {
          <a
            mat-icon-button
            class="back"
            [attr.href]="href"
            [attr.aria-label]="backLabel()"
            (click)="goBack($event)"
          >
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

  private readonly location = inject(Location);
  private readonly router = inject(Router);

  private readonly backTree = computed(() => {
    const link = this.back();
    if (link === null) {
      return null;
    }
    return typeof link === 'string'
      ? this.router.parseUrl(link)
      : this.router.createUrlTree([...link]);
  });

  protected readonly backHref = computed(() => {
    const tree = this.backTree();
    return tree ? this.location.prepareExternalUrl(this.router.serializeUrl(tree)) : null;
  });

  protected goBack(event: MouseEvent): void {
    // Ctrl/middle click opens the fallback in a new tab as usual.
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
      return;
    }
    event.preventDefault();
    const tree = this.backTree();
    if (cameFromWithinApp(this.location.getState())) {
      this.location.back();
    } else if (tree) {
      void this.router.navigateByUrl(tree);
    }
  }
}
