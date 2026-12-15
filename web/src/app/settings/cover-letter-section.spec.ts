import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { coverLetterLimits, CoverLetterSection } from './cover-letter-section';
import type { CoverLetterProfile } from './cover-letter-profile.service';

const stored: CoverLetterProfile = {
  cv: 'Erika Beispiel\nSoftwareentwicklerin',
  guidance: 'Kurz, per Sie',
  sampleLetter: null,
};

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [CoverLetterSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(CoverLetterSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const field = (name: string) =>
    element.querySelector<HTMLTextAreaElement>(`[formControlName=${name}]`)!;
  const type = async (name: string, value: string) => {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const submit = async () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { element, field, type, submit };
}

describe('CoverLetterSection', () => {
  it('shows the stored texts', async () => {
    const fake = new FakeApiClient().on('GET', '/api/cover-letter-profile', {
      status: 200,
      data: stored,
    });
    const { field } = await render(fake);

    expect(field('cv').value).toBe('Erika Beispiel\nSoftwareentwicklerin');
    expect(field('guidance').value).toBe('Kurz, per Sie');
    expect(field('sampleLetter').value).toBe('');
  });

  it('saves trimmed texts, empty ones as null', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/cover-letter-profile', { status: 200, data: stored })
      .on('PUT', '/api/cover-letter-profile', (body) => ({ status: 200, data: body }));
    const { element, type, submit } = await render(fake);

    await type('guidance', '   ');
    await type('sampleLetter', ' Sehr geehrte Damen und Herren ');
    await submit();

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      cv: 'Erika Beispiel\nSoftwareentwicklerin',
      guidance: null,
      sampleLetter: 'Sehr geehrte Damen und Herren',
    });
    expect(element.querySelector('.saved')?.textContent).toContain(de.settings.coverLetter.saved);
  });

  it('does not save a too long CV', async () => {
    const fake = new FakeApiClient().on('GET', '/api/cover-letter-profile', {
      status: 200,
      data: stored,
    });
    const { element, type, submit } = await render(fake);

    await type('cv', 'x'.repeat(coverLetterLimits.cv + 1));
    await submit();

    expect(fake.calls.some((c) => c.method === 'PUT')).toBe(false);
    expect(element.textContent).toContain('Höchstens 20000 Zeichen.');
  });
});
