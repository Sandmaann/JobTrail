import { BreakpointObserver } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';
import { filter, map } from 'rxjs';
import { AuthService } from './auth/auth.service';
import { de } from './i18n/de';
import { InboxService } from './inbox/inbox.service';
import { navGroups, primaryNavItems, secondaryNavGroups } from './nav-items';
import { themeModes, ThemeService } from './shared/theme.service';

/** Below this width the side navigation becomes a bottom bar. */
export const compactQuery = '(max-width: 599.98px)';
/** Between compact and this width the side navigation starts collapsed. */
export const mediumQuery = '(max-width: 959.98px)';

const collapsedKey = 'shukatsu.nav-collapsed';

@Component({
  selector: 'app-root',
  imports: [
    MatButtonModule,
    MatDividerModule,
    MatIconModule,
    MatMenuModule,
    NgTemplateOutlet,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  private readonly router = inject(Router);
  private readonly breakpoints = inject(BreakpointObserver);
  protected readonly auth = inject(AuthService);
  protected readonly inbox = inject(InboxService);
  protected readonly theme = inject(ThemeService);
  protected readonly themeModes = themeModes;
  protected readonly themeIcons = {
    system: 'brightness_auto',
    light: 'light_mode',
    dark: 'dark_mode',
  } as const;
  protected readonly navGroups = navGroups;
  protected readonly primaryItems = primaryNavItems;
  protected readonly secondaryGroups = secondaryNavGroups;
  protected readonly t = de;

  protected readonly compact = toSignal(
    this.breakpoints.observe(compactQuery).pipe(map((s) => s.matches)),
    { initialValue: this.breakpoints.isMatched(compactQuery) },
  );
  protected readonly collapsed = signal(readCollapsed(this.breakpoints.isMatched(mediumQuery)));

  constructor() {
    // the count of new postings changes with the worker; refresh it on every page change
    effect(() => {
      if (this.auth.isLoggedIn()) {
        void this.inbox.refreshCount();
      }
    });
    this.router.events
      .pipe(
        filter((e) => e instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        if (this.auth.isLoggedIn()) {
          void this.inbox.refreshCount();
        }
      });
  }

  protected toggleCollapsed(): void {
    const next = !this.collapsed();
    this.collapsed.set(next);
    try {
      localStorage.setItem(collapsedKey, String(next));
    } catch {
      // storage can be blocked; the choice then lasts for this visit only
    }
  }

  protected async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigateByUrl('/login');
  }
}

function readCollapsed(fallback: boolean): boolean {
  try {
    const stored = localStorage.getItem(collapsedKey);
    return stored === null ? fallback : stored === 'true';
  } catch {
    return fallback;
  }
}
