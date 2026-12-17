import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { apiCall } from '../shared/api-result';

/** The running version, with a link to the release notes. */
@Component({
  selector: 'app-version-line',
  template: `
    @if (version(); as v) {
      <p>
        {{ t.app.name }} {{ v }} ·
        <a [href]="releasesUrl" target="_blank" rel="noopener">{{ t.settings.releaseNotes }}</a>
      </p>
    }
  `,
  styles: `
    p {
      margin-top: 32px;
      color: var(--mat-sys-on-surface-variant);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VersionLine implements OnInit {
  private readonly api = inject(API_CLIENT);

  protected readonly t = de;
  protected readonly releasesUrl = 'https://github.com/Sandmaann/JobTrail/releases';
  protected readonly version = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const result = await apiCall(() => this.api.GET('/api/version'));
    if (result.ok) {
      this.version.set(result.data.version);
    }
  }
}
