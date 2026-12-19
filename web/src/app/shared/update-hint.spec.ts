import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { UpdateHint } from './update-hint';

const latest = {
  version: '1.3.0',
  url: 'https://github.com/Sandmaann/JobTrail/releases/tag/v1.3.0',
  publishedAt: '2026-12-20T10:00:00Z',
};

async function render(data: unknown) {
  TestBed.configureTestingModule({
    providers: [
      {
        provide: API_CLIENT,
        useValue: new FakeApiClient().on('GET', '/api/version', { status: 200, data }).asClient(),
      },
    ],
  });
  const fixture = TestBed.createComponent(UpdateHint);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  return { element: fixture.nativeElement as HTMLElement, settle };
}

describe('UpdateHint', () => {
  beforeEach(() => localStorage.clear());

  it('shows a newer version with release notes and update guide', async () => {
    const { element } = await render({
      version: '1.2.3',
      updateCheck: true,
      latest,
      updateAvailable: true,
    });

    expect(element.textContent).toContain('Version 1.3.0 ist verfügbar. Du nutzt 1.2.3.');
    const links = [...element.querySelectorAll('a')].map((a) => a.getAttribute('href'));
    expect(links[0]).toBe(latest.url);
    expect(links[1]).toContain('installation.md#update');
  });

  it('shows nothing when the app is up to date', async () => {
    const { element } = await render({
      version: '1.3.0',
      updateCheck: true,
      latest,
      updateAvailable: false,
    });

    expect(element.querySelector('.update-hint')).toBeNull();
  });

  it('stays hidden for this version once hidden, and comes back for the next', async () => {
    const first = await render({
      version: '1.2.3',
      updateCheck: true,
      latest,
      updateAvailable: true,
    });
    first.element.querySelector<HTMLButtonElement>('button.hide')!.click();
    await first.settle();
    expect(first.element.textContent).not.toContain(de.update.releaseNotes);

    TestBed.resetTestingModule();
    const again = await render({
      version: '1.2.3',
      updateCheck: true,
      latest,
      updateAvailable: true,
    });
    expect(again.element.querySelector('.update-hint')).toBeNull();

    TestBed.resetTestingModule();
    const next = await render({
      version: '1.2.3',
      updateCheck: true,
      latest: { ...latest, version: '1.4.0' },
      updateAvailable: true,
    });
    expect(next.element.querySelector('.update-hint')).not.toBeNull();
  });
});
