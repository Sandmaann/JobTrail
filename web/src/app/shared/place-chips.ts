import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { de } from '../i18n/de';

/** Place, state, distance and remote share of a posting as small chips. */
@Component({
  selector: 'app-place-chips',
  imports: [MatIconModule],
  template: `
    @if (place(); as p) {
      <span class="chip place"><mat-icon>location_on</mat-icon>{{ p }}</span>
    }
    @if (distance(); as d) {
      <span class="chip distance"><mat-icon>straighten</mat-icon>{{ d }}</span>
    }
    @if (remote(); as r) {
      <span class="chip primary remote"><mat-icon>home_work</mat-icon>{{ r }}</span>
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      flex-wrap: wrap;
      gap: var(--app-space-1);
    }
    mat-icon {
      width: 16px;
      height: 16px;
      font-size: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlaceChips {
  readonly location = input<string | null | undefined>(null);
  readonly state = input<string | null | undefined>(null);
  readonly distanceKm = input<number | null | undefined>(null);
  readonly remoteShare = input<string | null | undefined>(null);

  protected readonly place = computed(() => {
    const parts = [this.location(), this.state()].filter((part): part is string => !!part);
    return parts.length ? parts.join(', ') : null;
  });
  protected readonly distance = computed(() => {
    const km = this.distanceKm();
    return km == null ? null : de.place.distance.replace('{km}', String(km));
  });
  protected readonly remote = computed(() => {
    const r = this.remoteShare();
    return r ? de.place.remote.replace('{remote}', r) : null;
  });
}
