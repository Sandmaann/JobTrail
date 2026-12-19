import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { de } from '../i18n/de';
import { LicensesPage } from './licenses-page';

const server = [
  {
    name: 'PdfPig',
    version: '0.1.16',
    license: 'Apache-2.0',
    url: 'https://github.com/UglyToad/PdfPig',
  },
  {
    name: 'MailKit',
    version: '4.0.0',
    license: 'MIT',
    url: 'https://github.com/jstedfast/MailKit',
  },
];
const web = [
  { name: 'marked', version: '18.4.2', license: 'MIT', url: 'https://marked.js.org' },
  { name: 'evil', version: '1.0.0', license: 'MIT', url: 'javascript:alert(1)' },
];

function respond(files: Record<string, unknown>) {
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const body = files[String(input)];
    return body === undefined
      ? new Response('', { status: 404 })
      : new Response(JSON.stringify(body), { status: 200 });
  });
}

async function render() {
  TestBed.configureTestingModule({ imports: [LicensesPage], providers: [provideRouter([])] });
  const fixture = TestBed.createComponent(LicensesPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const names = () =>
    [...element.querySelectorAll('tbody tr td:first-child')].map((c) => c.textContent?.trim());
  return { element, settle, names };
}

describe('LicensesPage', () => {
  afterEach(() => vi.restoreAllMocks());

  it('lists server and web packages with version, license and part, plus runtime and data', async () => {
    respond({ '/third-party-licenses/server.json': server, '/third-party-licenses/web.json': web });
    const { element, names } = await render();

    expect(names()).toEqual([
      'MailKit',
      'marked',
      'PdfPig',
      '.NET und ASP.NET Core (Laufzeit)',
      'GeoNames (Ortsdaten)',
    ]);
    const first = element.querySelector('tbody tr')!;
    expect([...first.querySelectorAll('td')].map((c) => c.textContent?.trim())).toEqual([
      'MailKit',
      '4.0.0',
      'MIT',
      de.licenses.parts.server,
    ]);
    expect(first.querySelector('a')?.getAttribute('href')).toBe(
      'https://github.com/jstedfast/MailKit',
    );
    expect(element.querySelector('.missing')).toBeNull();
  });

  it('searches by name and license', async () => {
    respond({ '/third-party-licenses/server.json': server, '/third-party-licenses/web.json': web });
    const { element, settle, names } = await render();

    const input = element.querySelector<HTMLInputElement>('input')!;
    input.value = 'apache';
    input.dispatchEvent(new Event('input'));
    await settle();

    expect(names()).toEqual(['PdfPig']);
    expect(element.textContent).toContain('1 Einträge');
  });

  it('says when a list is missing, e.g. in development', async () => {
    respond({ '/third-party-licenses/web.json': web });
    const { element, names } = await render();

    expect(element.querySelector('.missing')?.textContent).toContain(
      de.licenses.missing.slice(0, 20),
    );
    expect(names()).toContain('marked');
  });
});
