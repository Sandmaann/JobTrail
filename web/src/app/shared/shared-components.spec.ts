import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { EmptyState } from './empty-state';
import { PageHeader } from './page-header';
import { PlaceChips } from './place-chips';
import { ScoreBadge } from './score-badge';
import { StatusChip } from './status-chip';
import type { ApplicationStatus } from '../applications/applications.service';

@Component({
  imports: [EmptyState, PageHeader, PlaceChips, ScoreBadge, StatusChip],
  template: `
    <app-page-header heading="Bewerbungen" [back]="back()">
      <button type="button" class="action">Neu</button>
    </app-page-header>
    <app-status-chip [status]="status()" />
    <app-score-badge [value]="score()" />
    <app-place-chips
      [location]="location()"
      state="Bayern"
      [distanceKm]="distance()"
      [remoteShare]="remote()"
    />
    <app-empty-state icon="work" message="Nichts da" />
  `,
})
class Host {
  readonly back = signal<string | null>(null);
  readonly status = signal<ApplicationStatus>('Offer');
  readonly score = signal<number | null>(82);
  readonly location = signal<string | null>('Musterstadt');
  readonly distance = signal<number | null>(12);
  readonly remote = signal<string | null>(null);
}

async function render() {
  TestBed.configureTestingModule({ imports: [Host], providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, el: fixture.nativeElement as HTMLElement };
}

describe('shared components', () => {
  it('renders the page header with projected actions and an optional back link', async () => {
    const { fixture, host, el } = await render();
    expect(el.querySelector('h1')?.textContent).toBe('Bewerbungen');
    expect(el.querySelector('.page-header .action')).not.toBeNull();
    expect(el.querySelector('a.back')).toBeNull();

    host.back.set('/applications');
    await fixture.whenStable();
    expect(el.querySelector('a.back')?.getAttribute('href')).toBe('/applications');
  });

  it('colours the status chip by status', async () => {
    const { fixture, host, el } = await render();
    const chip = () => el.querySelector('app-status-chip .chip')!;
    expect(chip().textContent).toBe('Angebot');
    expect(chip().classList).toContain('success');

    host.status.set('Rejected');
    await fixture.whenStable();
    expect(chip().textContent).toBe('Absage');
    expect(chip().classList).toContain('danger');
  });

  it('shows the score level and a dash without a score', async () => {
    const { fixture, host, el } = await render();
    const badge = () => el.querySelector('app-score-badge .badge')!;
    expect(badge().textContent?.trim()).toBe('82');
    expect(badge().classList).toContain('high');

    host.score.set(null);
    await fixture.whenStable();
    expect(badge().textContent?.trim()).toBe('–');
    expect(badge().getAttribute('aria-label')).toBe('ohne Bewertung');
  });

  it('shows place, distance and remote only when known', async () => {
    const { fixture, host, el } = await render();
    expect(el.querySelector('.place')?.textContent).toContain('Musterstadt, Bayern');
    expect(el.querySelector('.distance')?.textContent).toContain('12 km');
    expect(el.querySelector('.remote')).toBeNull();

    host.distance.set(null);
    host.remote.set('teilweise');
    await fixture.whenStable();
    expect(el.querySelector('.distance')).toBeNull();
    expect(el.querySelector('.remote')?.textContent).toContain('Remote: teilweise');
  });

  it('renders the empty state message', async () => {
    const { el } = await render();
    expect(el.querySelector('app-empty-state p')?.textContent).toBe('Nichts da');
  });
});
