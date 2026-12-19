import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { de } from '../i18n/de';
import { type AppVersion, VersionService, updateGuideUrl } from './version.service';

/** A note that a new version is out, with release notes and update steps; can be hidden until the next version. */
@Component({
  selector: 'app-update-hint',
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (shown(); as v) {
      <aside class="update-hint" role="status">
        <mat-icon>new_releases</mat-icon>
        <p>
          {{ text() }}
          <a [href]="v.latest!.url" target="_blank" rel="noopener noreferrer">{{
            t.update.releaseNotes
          }}</a>
          ·
          <a [href]="guideUrl" target="_blank" rel="noopener noreferrer">{{ t.update.guide }}</a>
        </p>
        <button mat-button type="button" class="hide" (click)="hide(v)">{{ t.update.hide }}</button>
      </aside>
    }
  `,
  styles: `
    .update-hint {
      display: flex;
      align-items: center;
      gap: var(--app-space-2);
      padding: var(--app-space-2) var(--app-space-3);
      margin-bottom: var(--app-space-3);
      border-radius: 12px;
      background: var(--mat-sys-primary-container);
      color: var(--mat-sys-on-primary-container);
    }
    p {
      flex: 1;
      margin: 0;
    }
    a {
      color: inherit;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UpdateHint implements OnInit {
  private readonly service = inject(VersionService);

  protected readonly t = de;
  protected readonly guideUrl = updateGuideUrl;
  private readonly version = signal<AppVersion | null>(null);
  private readonly hidden = signal(false);

  protected readonly shown = computed(() => {
    const v = this.version();
    return v?.updateAvailable && v.latest && !this.hidden() ? v : null;
  });

  protected readonly text = computed(() => {
    const v = this.shown();
    return v
      ? this.t.update.available
          .replace('{latest}', v.latest!.version)
          .replace('{current}', v.version)
      : '';
  });

  async ngOnInit(): Promise<void> {
    const result = await this.service.get();
    if (result.ok) {
      this.hidden.set(
        result.data.latest ? this.service.isHidden(result.data.latest.version) : false,
      );
      this.version.set(result.data);
    }
  }

  protected hide(v: AppVersion): void {
    if (v.latest) {
      this.service.hide(v.latest.version);
    }
    this.hidden.set(true);
  }
}
