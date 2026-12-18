import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { CoverLetterPanel } from './cover-letter-panel';

const drafted = {
  text: 'Sehr geehrte Damen und Herren,\n\n...',
  updatedAt: '2026-12-15T09:00:00Z',
};

function api(options: { text?: string | null; ai?: boolean; cv?: string | null } = {}) {
  return new FakeApiClient()
    .on('GET', '/api/applications/{id}/cover-letter', {
      status: 200,
      data: { text: options.text ?? null, updatedAt: options.text ? '2026-12-14T09:00:00Z' : null },
    })
    .on('GET', '/api/ai/status', {
      status: 200,
      data: { available: options.ai ?? true, provider: 'Claude', model: 'fake' },
    })
    .on('GET', '/api/cover-letter-profile', {
      status: 200,
      data: {
        cv: options.cv === undefined ? 'Lebenslauf' : options.cv,
        guidance: null,
        sampleLetter: null,
      },
    })
    .on('POST', '/api/applications/{id}/cover-letter/draft', { status: 200, data: drafted })
    .on('PUT', '/api/applications/{id}/cover-letter', (body) => ({
      status: 200,
      data: { text: (body as { text: string | null }).text, updatedAt: '2026-12-15T10:00:00Z' },
    }));
}

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [CoverLetterPanel],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({
    afterClosed: () => of(confirmed),
  } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(CoverLetterPanel);
  fixture.componentRef.setInput('applicationId', 'app-1');
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const button = (name: string) => element.querySelector<HTMLButtonElement>(`button.${name}`)!;
  const textarea = () => element.querySelector<HTMLTextAreaElement>('textarea')!;
  const type = async (selector: string, value: string) => {
    const field = element.querySelector<HTMLInputElement | HTMLTextAreaElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await settle();
  };
  return { element, button, textarea, type, settle, open };
}

describe('CoverLetterPanel', () => {
  it('creates a draft with the instructions and shows it', async () => {
    const fake = api();
    const { button, textarea, type, settle, open } = await render(fake);

    expect(button('create').textContent).toContain(de.coverLetter.create);
    await type('input', ' Umzug erwähnen ');
    button('create').click();
    await settle();

    expect(open).not.toHaveBeenCalled();
    expect(fake.calls.find((c) => c.method === 'POST')?.body).toEqual({
      instructions: 'Umzug erwähnen',
    });
    expect(textarea().value).toBe(drafted.text);
    expect(button('create').textContent).toContain(de.coverLetter.again);
  });

  it('asks before replacing an existing letter', async () => {
    const fake = api({ text: 'Mein Text' });
    const { button, textarea, settle, open } = await render(fake, false);

    button('create').click();
    await settle();

    expect(open).toHaveBeenCalled();
    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
    expect(textarea().value).toBe('Mein Text');
  });

  it('saves the edited text and copies it', async () => {
    const fake = api({ text: 'Mein Text' });
    const { element, button, type, settle } = await render(fake);
    const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);

    await type('textarea', ' Geänderter Text ');
    button('save').click();
    await settle();
    button('copy').click();
    await settle();

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({ text: 'Geänderter Text' });
    expect(element.querySelector('.saved')?.textContent).toContain(de.coverLetter.saved);
    expect(copy).toHaveBeenCalledWith('Geänderter Text');
    expect(button('copy').textContent).toContain(de.coverLetter.copied);
  });

  it('cannot draft without AI', async () => {
    const { element, button } = await render(api({ ai: false }));

    expect(button('create').disabled).toBe(true);
    expect(element.querySelector('.ai-off')?.textContent).toContain(de.coverLetter.aiOff);
  });

  it('cannot draft without a CV and links to the settings', async () => {
    const { element, button } = await render(api({ cv: null }));

    expect(button('create').disabled).toBe(true);
    expect(element.querySelector('.no-cv a')?.getAttribute('href')).toBe('/settings/documents');
  });
});
