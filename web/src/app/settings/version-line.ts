import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { de } from '../i18n/de';
import { type AppVersion, VersionService, updateGuideUrl } from '../shared/version.service';

/** The running version with a link to the release notes, and the newest version when the update check is on. */
@Component({
  selector: 'app-version-line',
  template: `
    @if (version(); as v) {
      <p>
        {{ t.app.name }} {{ v.version }} ·
        <a [href]="releasesUrl" target="_blank" rel="noopener">{{ t.settings.releaseNotes }}</a>
      </p>
      @if (!v.updateCheck) {
        <p class="check">{{ t.update.checkOff }}</p>
      } @else if (v.latest; as latest) {
        <p class="check">
          {{ t.update.latest.replace('{latest}', latest.version) }} ·
          @if (v.updateAvailable) {
            <a [href]="guideUrl" target="_blank" rel="noopener">{{ t.update.guide }}</a>
          } @else {
            {{ t.update.upToDate }}
          }
        </p>
      }
    }
  `,
  styles: `
    p {
      margin: 32px 0 0;
      color: var(--mat-sys-on-surface-variant);
    }
    p.check {
      margin-top: 4px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VersionLine implements OnInit {
  private readonly service = inject(VersionService);

  protected readonly t = de;
  protected readonly releasesUrl = 'https://github.com/Sandmaann/JobTrail/releases';
  protected readonly guideUrl = updateGuideUrl;
  protected readonly version = signal<AppVersion | null>(null);

  async ngOnInit(): Promise<void> {
    const result = await this.service.get();
    if (result.ok) {
      this.version.set(result.data);
    }
  }
}
