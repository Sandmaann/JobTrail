import { Clipboard } from '@angular/cdk/clipboard';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { de } from '../i18n/de';
import { ApiTokensService, expiresAt } from '../settings/api-tokens.service';
import { problemMessage } from '../shared/problems';

/** Wizard step for the browser extension: where to get it, and the address and token it needs. */
@Component({
  selector: 'app-extension-step',
  imports: [MatButtonModule],
  template: `
    <section>
      <h2>{{ t.wizard.extension.title }}</h2>
      <p class="muted">{{ t.wizard.extension.intro }}</p>
      <ol>
        <li>
          {{ t.wizard.extension.install }}
          <a [href]="guideUrl" target="_blank" rel="noopener">{{ t.wizard.extension.guide }}</a>
        </li>
        <li>
          {{ t.wizard.extension.address }} <code class="address">{{ address }}</code>
        </li>
        <li>
          {{ t.wizard.extension.token }}
          @if (token(); as value) {
            <p>{{ t.settings.tokens.createdNote }}</p>
            <code class="token">{{ value }}</code>
            <button mat-button type="button" class="copy" (click)="copy(value)">
              {{ copied() ? t.settings.tokens.copied : t.settings.tokens.copy }}
            </button>
          } @else {
            <button
              mat-stroked-button
              type="button"
              class="create-token"
              [disabled]="busy()"
              (click)="createToken()"
            >
              {{ t.settings.tokens.create }}
            </button>
          }
        </li>
      </ol>
      @if (error(); as message) {
        <p class="error" role="alert">{{ message }}</p>
      }
    </section>
  `,
  styles: `
    li {
      margin-bottom: 12px;
    }

    code {
      overflow-wrap: anywhere;
      padding: 2px 6px;
      border-radius: 4px;
      background: var(--mat-sys-surface-container);
    }

    .muted {
      color: var(--mat-sys-on-surface-variant);
    }

    .error {
      color: var(--mat-sys-error);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExtensionStep {
  private readonly tokens = inject(ApiTokensService);
  private readonly clipboard = inject(Clipboard);

  protected readonly t = de;
  protected readonly guideUrl =
    'https://github.com/Sandmaann/JobTrail/blob/main/extension/README.md#install';
  protected readonly address = location.origin;
  protected readonly token = signal<string | null>(null);
  protected readonly copied = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async createToken(): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    const result = await this.tokens.create(
      de.wizard.extension.tokenName,
      'Capture',
      expiresAt('oneYear', ''),
    );
    this.busy.set(false);
    if (result.ok) {
      this.token.set(result.data.value);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected copy(value: string): void {
    this.copied.set(this.clipboard.copy(value));
  }
}
