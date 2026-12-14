import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { SearchProfileSection } from './search-profile-section';
import { lines, type SearchProfile } from './search-profile.service';

const stored: SearchProfile = {
  searchTerms: ['Backend Developer', '.NET'],
  location: 'Example City',
  radiusKm: 30,
  requiredWords: ['C#'],
  excludedWords: ['Praktikum'],
  profile: 'Five years of C#.',
};

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [SearchProfileSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(SearchProfileSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const field = <T extends HTMLInputElement | HTMLTextAreaElement>(name: string) =>
    element.querySelector<T>(`[formControlName=${name}]`)!;
  const type = async (name: string, value: string) => {
    const input = field(name);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { element, field, type, submit };
}

describe('SearchProfileSection', () => {
  it('splits text areas into trimmed lines', () => {
    expect(lines(' Backend Developer \n\n  .NET\n ')).toEqual(['Backend Developer', '.NET']);
  });

  it('shows the stored profile with one entry per line', async () => {
    const fake = new FakeApiClient().on('GET', '/api/search-profile', {
      status: 200,
      data: stored,
    });
    const { field } = await render(fake);

    expect(field<HTMLTextAreaElement>('searchTerms').value).toBe('Backend Developer\n.NET');
    expect(field('location').value).toBe('Example City');
    expect(field('radiusKm').value).toBe('30');
    expect(field<HTMLTextAreaElement>('excludedWords').value).toBe('Praktikum');
    expect(field<HTMLTextAreaElement>('profile').value).toBe('Five years of C#.');
  });

  it('saves the profile with lists and empty fields as null', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/search-profile', { status: 200, data: stored })
      .on('PUT', '/api/search-profile', (body) => ({ status: 200, data: body }));
    const { element, type, submit } = await render(fake);

    await type('searchTerms', 'Data Engineer\n\n Python Developer ');
    await type('location', '  ');
    await type('profile', '');
    await submit();

    const put = fake.calls.find((c) => c.method === 'PUT');
    expect(put?.body).toEqual({
      searchTerms: ['Data Engineer', 'Python Developer'],
      location: null,
      radiusKm: 30,
      requiredWords: ['C#'],
      excludedWords: ['Praktikum'],
      profile: null,
    });
    expect(element.querySelector('.saved')?.textContent).toContain(de.settings.searchProfile.saved);
  });

  it('does not save an invalid radius', async () => {
    const fake = new FakeApiClient().on('GET', '/api/search-profile', {
      status: 200,
      data: stored,
    });
    const { type, submit } = await render(fake);

    await type('radiusKm', '500');
    await submit();

    expect(fake.calls.some((c) => c.method === 'PUT')).toBe(false);
  });

  it('shows the error when saving fails', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/search-profile', { status: 200, data: stored })
      .on('PUT', '/api/search-profile', { status: 400, error: { code: 'out_of_range' } });
    const { element, submit } = await render(fake);

    await submit();

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.out_of_range);
  });
});
