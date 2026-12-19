import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { VersionLine } from './version-line';

async function render(fake: FakeApiClient): Promise<HTMLElement> {
  TestBed.configureTestingModule({
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(VersionLine);
  await fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('VersionLine', () => {
  it('shows the version', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/version', {
        status: 200,
        data: { version: '1.2.3', updateCheck: true, latest: null, updateAvailable: false },
      }),
    );

    expect(element.textContent).toContain('Shukatsu 1.2.3');
    expect(element.querySelector('a')?.href).toContain('/releases');
  });

  it('shows the newest version with the update guide when it is newer', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/version', {
        status: 200,
        data: {
          version: '1.2.3',
          updateCheck: true,
          latest: {
            version: '1.3.0',
            url: 'https://github.com/Sandmaann/JobTrail/releases/tag/v1.3.0',
            publishedAt: null,
          },
          updateAvailable: true,
        },
      }),
    );

    expect(element.textContent).toContain('Neueste Version: 1.3.0');
    expect(element.querySelector('.check a')?.textContent).toContain(de.update.guide);
  });

  it('says when the update check is off', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/version', {
        status: 200,
        data: { version: '1.2.3', updateCheck: false, latest: null, updateAvailable: false },
      }),
    );

    expect(element.textContent).toContain(de.update.checkOff);
  });

  it('shows nothing when the version is not available', async () => {
    const element = await render(
      new FakeApiClient().on('GET', '/api/version', { status: 500, error: {} }),
    );

    expect(element.textContent?.trim()).toBe('');
  });
});
