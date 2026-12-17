import { TestBed } from '@angular/core/testing';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient, type FakeResponse } from '../testing/fake-api-client';
import { CoverLetterLayoutSection } from './cover-letter-layout-section';
import type { CoverLetterLayout } from './cover-letter-layout.service';

const url = '/api/cover-letter-layout';

const stored: CoverLetterLayout = {
  settings: {
    senderName: 'Erika Beispiel',
    place: null,
    placeholderTitle: 'Anschreiben FIRMA',
    titleColor: '#1f4e79',
    textColor: '#222222',
    leftMargin: 25,
    rightMargin: 20,
    titlePosition: 20,
    datePosition: 75,
    bottomMargin: 20,
    signatureHeight: 15,
    titleSize: 18,
    textSize: 11,
    lineHeight: 16,
    paragraphSpacing: 26,
  },
  files: [
    { slot: 'Template', fileName: 'vorlage.pdf', size: 1000, uploadedAt: '2026-12-17T10:00:00Z' },
  ],
  isComplete: false,
};

function api(): FakeApiClient {
  return new FakeApiClient()
    .on('GET', url, { status: 200, data: stored })
    .on('PUT', url, (body) => ({ status: 200, data: { ...stored, settings: body } }));
}

async function render(fake: FakeApiClient) {
  TestBed.configureTestingModule({
    imports: [CoverLetterLayoutSection],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const fixture = TestBed.createComponent(CoverLetterLayoutSection);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const row = (slot: string) => element.querySelector<HTMLElement>(`[data-slot=${slot}]`)!;
  const type = async (name: string, value: string) => {
    const field = element.querySelector<HTMLInputElement>(`[formControlName=${name}], #${name}`)!;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await settle();
  };
  const choose = async (slot: string, file: File) => {
    const input = row(slot).querySelector<HTMLInputElement>('input[type=file]')!;
    Object.defineProperty(input, 'files', { value: [file] });
    input.dispatchEvent(new Event('change'));
    await settle();
  };
  const click = async (selector: string) => {
    element.querySelector<HTMLButtonElement>(selector)!.click();
    await settle();
  };
  return { element, row, type, choose, click, settle };
}

describe('CoverLetterLayoutSection', () => {
  afterEach(() => vi.restoreAllMocks());

  it('shows files and settings, and that something is missing', async () => {
    const { element, row } = await render(api());

    expect(row('Template').textContent).toContain('vorlage.pdf');
    expect(row('TitleFont').textContent).toContain(de.settings.layout.noFile);
    expect(row('TitleFont').querySelector('.remove')).toBeNull();
    expect(element.querySelector<HTMLInputElement>('input[type=number]')!.value).toBe('25');
    expect(element.querySelector('.incomplete')).not.toBeNull();
  });

  it('saves trimmed settings, empty texts as null', async () => {
    const fake = api();
    const { element, type, click } = await render(fake);

    await type('place', ' Musterstadt ');
    await type('placeholderTitle', ' ');
    await click('button[type=submit]');

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      ...stored.settings,
      place: 'Musterstadt',
      placeholderTitle: null,
    });
    expect(element.querySelector('.saved')).not.toBeNull();
  });

  it('does not save a number out of range', async () => {
    const fake = api();
    const { element, click, settle } = await render(fake);
    const margin = element.querySelector<HTMLInputElement>('input[type=number]')!;

    margin.value = '500';
    margin.dispatchEvent(new Event('input'));
    await settle();
    await click('button[type=submit]');

    expect(fake.calls.some((c) => c.method === 'PUT')).toBe(false);
    expect(element.textContent).toContain('Zwischen 0 und 150.');
  });

  it('uploads and removes files', async () => {
    const fake = api()
      .on('PUT', `${url}/files/{slot}`, { status: 200, data: { ...stored, isComplete: true } })
      .on('DELETE', `${url}/files/{slot}`, { status: 200, data: { ...stored, files: [] } });
    const { element, row, choose, click } = await render(fake);

    const file = new File(['x'], 'titel.ttf');
    await choose('TitleFont', file);

    const call = fake.calls.find((c) => c.path === `${url}/files/{slot}`)!;
    expect(call.params?.path).toEqual({ slot: 'TitleFont' });
    expect((call.body as FormData).get('file')).toBeInstanceOf(File);
    expect(element.querySelector('.incomplete')).toBeNull();

    await click('[data-slot=Template] .remove');
    expect(row('Template').textContent).toContain(de.settings.layout.noFile);
  });

  it('explains why an OTF font is rejected', async () => {
    const fake = api().on('PUT', `${url}/files/{slot}`, {
      status: 422,
      error: { code: 'font_otf_unsupported' },
    });
    const { element, choose } = await render(fake);

    await choose('TitleFont', new File(['x'], 'titel.otf'));

    expect(element.querySelector('.error')?.textContent).toContain(de.errors.font_otf_unsupported);
  });

  it('saves and opens the sample in a new tab', async () => {
    const open = vi.spyOn(window, 'open').mockReturnValue(null);
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:sample');
    const fake = api().on('POST', `${url}/sample`, { status: 200, data: new Blob(['%PDF']) });
    const { click } = await render(fake);

    await click('button.sample');

    expect(fake.calls.map((c) => c.method)).toEqual(['GET', 'PUT', 'POST']);
    expect(open).toHaveBeenCalledWith('blob:sample', '_blank', 'noopener');
  });

  it('says how many lines a text is too long', async () => {
    const problem: FakeResponse = {
      status: 422,
      error: { code: 'pdf_text_too_long', values: { lines: 3 } },
    };
    const { element, click } = await render(api().on('POST', `${url}/sample`, problem));

    await click('button.sample');

    expect(element.querySelector('.error')?.textContent).toContain('3');
    expect(element.querySelector('.error')?.textContent).not.toContain('{lines}');
  });
});
