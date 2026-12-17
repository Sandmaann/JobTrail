import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { WizardPage } from './wizard-page';

const searchProfile = {
  searchTerms: ['Softwareentwicklung'],
  location: null,
  radiusKm: null,
  requiredWords: [],
  excludedWords: [],
  profile: null,
};

function api(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', '/api/services', {
      status: 200,
      data: { ai: true, mailbox: false, adzuna: false },
    })
    .on('GET', '/api/search-profile', { status: 200, data: searchProfile })
    .on('PUT', '/api/search-profile', (body) => ({ status: 200, data: body }));
}

async function render(fake: FakeApiClient, url = '/welcome') {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([{ path: 'welcome', component: WizardPage }]),
      { provide: API_CLIENT, useValue: fake.asClient() },
    ],
  });
  const harness = await RouterTestingHarness.create();
  await harness.navigateByUrl(url);
  const settle = async () => {
    await harness.fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  };
  await settle();
  const element = harness.routeNativeElement!;
  const click = async (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    await settle();
  };
  const type = async (name: string, value: string) => {
    const input = element.querySelector<HTMLInputElement>(`[formControlName=${name}]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const puts = () => fake.calls.filter((c) => c.method === 'PUT').map((c) => c.body);
  return { element, click, type, puts, url: () => TestBed.inject(Router).url };
}

describe('WizardPage', () => {
  it('shows which services are set up', async () => {
    const { element } = await render(api());

    expect(element.querySelector('.ai')?.textContent).toContain(de.wizard.start.on);
    expect(element.querySelector('.mailbox')?.textContent).toContain(de.wizard.start.off);
    expect(element.querySelector('.adzuna')?.classList).toContain('missing');
    expect(element.querySelector('.back')).toBeNull();
  });

  it('saves the entered values when going on', async () => {
    const { element, click, type, puts, url } = await render(api());

    await click('.next-step');
    expect(element.querySelector('.progress')?.textContent).toContain('Schritt 1 von 6');
    await type('location', 'Musterstadt');
    await click('.next-step');

    expect(puts()).toEqual([{ ...searchProfile, location: 'Musterstadt' }]);
    expect(url()).toBe('/welcome?step=3');
    expect(element.querySelector('app-cover-letter-section')).not.toBeNull();
  });

  it.each([
    ['3', 'cv', '/api/cover-letter-profile', { cv: null, guidance: null, sampleLetter: null }],
    ['6', 'networkPath', '/api/document-settings', { networkPath: null }],
  ] as const)('step %s saves %s when going on', async (step, name, path, empty) => {
    const fake = api()
      .on('GET', path, { status: 200, data: empty })
      .on('PUT', path, (body) => ({ status: 200, data: body }));
    const { click, type, puts, url } = await render(fake, `/welcome?step=${step}`);

    await type(name, 'Text');
    await click('.next-step');

    expect(puts()).toEqual([{ ...empty, [name]: 'Text' }]);
    expect(url()).toBe(`/welcome?step=${Number(step) + 1}`);
  });

  it('saves nothing when nothing was entered', async () => {
    const { click, puts, url } = await render(api(), '/welcome?step=2');

    await click('.next-step');

    expect(puts()).toEqual([]);
    expect(url()).toBe('/welcome?step=3');
  });

  it('stays on the step when the values are invalid, but can be skipped', async () => {
    const { element, click, type, puts, url } = await render(api(), '/welcome?step=2');

    await type('radiusKm', '999');
    await click('.next-step');
    expect(url()).toBe('/welcome?step=2');
    expect(element.textContent).toContain(de.settings.searchProfile.radiusError);

    await click('.skip');
    expect(url()).toBe('/welcome?step=3');
    expect(puts()).toEqual([]);
  });

  it('stays on the step when saving fails', async () => {
    const fake = api().on('PUT', '/api/search-profile', {
      status: 400,
      error: { code: 'out_of_range' },
    });
    const { element, click, type, url } = await render(fake, '/welcome?step=2');

    await type('location', 'Musterstadt');
    await click('.next-step');

    expect(url()).toBe('/welcome?step=2');
    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.out_of_range);
  });

  it('goes back', async () => {
    const { click, url } = await render(api(), '/welcome?step=2');

    await click('.back');

    expect(url()).toBe('/welcome?step=1');
  });

  it.each([
    ['2', 'app-search-profile-section'],
    ['3', 'app-cover-letter-section'],
    ['4', 'app-master-documents-page'],
    ['5', 'app-cover-letter-layout-section'],
    ['6', 'app-document-settings-section'],
    ['7', 'app-extension-step'],
    ['8', '.next'],
    ['9', '.services'],
    ['x', '.services'],
  ])('step %s shows %s', async (step, selector) => {
    const { element } = await render(api(), `/welcome?step=${step}`);

    expect(element.querySelector(selector)).not.toBeNull();
  });

  it('creates a capture token for the extension', async () => {
    const fake = api().on('POST', '/api/tokens', {
      status: 201,
      data: { value: 'jt_sample', token: {} },
    });
    const { element, click } = await render(fake, '/welcome?step=7');
    const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);

    await click('.create-token');
    await click('.copy');

    expect(fake.calls.find((c) => c.method === 'POST')?.body).toMatchObject({
      name: de.wizard.extension.tokenName,
      scope: 'Capture',
      mcpFunctions: [],
    });
    expect(element.querySelector('.token')?.textContent).toBe('jt_sample');
    expect(copy).toHaveBeenCalledWith('jt_sample');
    expect(element.querySelector('.address')?.textContent).toBe(location.origin);
  });
});
