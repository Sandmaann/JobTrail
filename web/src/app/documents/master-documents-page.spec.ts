import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { MasterDocumentsPage } from './master-documents-page';
import { formatSize, type MasterDocument } from './master-documents.service';

const cv: MasterDocument = {
  id: 'doc-1',
  name: 'Lebenslauf',
  kind: 'Cv',
  selectedByDefault: true,
  createdAt: '2026-12-01T08:00:00Z',
  versions: [
    {
      id: 'v-2',
      number: 2,
      fileName: 'Lebenslauf Erika.pdf',
      contentType: 'application/pdf',
      size: 250_000,
      uploadedAt: '2026-12-10T08:00:00Z',
    },
    {
      id: 'v-1',
      number: 1,
      fileName: 'cv-alt.pdf',
      contentType: 'application/pdf',
      size: 240_000,
      uploadedAt: '2026-12-01T08:00:00Z',
    },
  ],
};

const reference: MasterDocument = {
  id: 'doc-2',
  name: 'Arbeitszeugnis',
  kind: 'Reference',
  selectedByDefault: false,
  createdAt: '2026-12-02T08:00:00Z',
  versions: [
    {
      id: 'v-3',
      number: 1,
      fileName: 'zeugnis.docx',
      contentType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
      size: 30_000,
      uploadedAt: '2026-12-02T08:00:00Z',
    },
  ],
};

async function render(fake: FakeApiClient, confirmed = true) {
  TestBed.configureTestingModule({
    imports: [MasterDocumentsPage],
    providers: [{ provide: API_CLIENT, useValue: fake.asClient() }],
  });
  const dialog = vi
    .spyOn(TestBed.inject(MatDialog), 'open')
    .mockReturnValue({ afterClosed: () => of(confirmed) } as ReturnType<MatDialog['open']>);
  const fixture = TestBed.createComponent(MasterDocumentsPage);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const click = async (selector: string, root: ParentNode = element) => {
    root.querySelector<HTMLElement>(selector)!.click();
    await settle();
  };
  const pickFile = async (selector: string, file: File, root: ParentNode = element) => {
    const input = root.querySelector<HTMLInputElement>(selector)!;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    await settle();
  };
  const type = async (selector: string, value: string, root: ParentNode = element) => {
    const input = root.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  };
  const submit = async (selector: string) => {
    element.querySelector(selector)!.dispatchEvent(new Event('submit'));
    await settle();
  };
  return { element, dialog, click, pickFile, type, submit };
}

const pdf = () => new File(['%PDF-1.7'], 'Lebenslauf 2026.pdf', { type: 'application/pdf' });

describe('MasterDocumentsPage', () => {
  it('lists documents with their current version, default badge and links', async () => {
    const fake = new FakeApiClient().on('GET', '/api/master-documents', {
      status: 200,
      data: [cv, reference],
    });
    const { element } = await render(fake);

    const items = element.querySelectorAll('.document');
    expect(items.length).toBe(2);
    expect(items[0].querySelector('.document-name')?.textContent).toContain('Lebenslauf');
    expect(items[0].querySelector('.by-default')).not.toBeNull();
    expect(items[0].querySelector('.current')?.textContent).toContain('Version 2');
    expect(items[0].querySelector('.current')?.textContent).toContain('Lebenslauf Erika.pdf');
    expect(items[0].querySelector<HTMLAnchorElement>('.view')?.getAttribute('href')).toBe(
      '/api/master-documents/doc-1/versions/v-2/file',
    );
    expect(items[0].querySelector<HTMLAnchorElement>('.download')?.getAttribute('href')).toBe(
      '/api/master-documents/doc-1/versions/v-2/file?download=true',
    );
    // Word files cannot be shown in the browser, only downloaded
    expect(items[1].querySelector('.view')).toBeNull();
    expect(items[1].querySelector('.by-default')).toBeNull();
    expect(items[1].querySelector('.kind-label')?.textContent).toContain('Zeugnis');
  });

  it('shows a hint when there are no documents', async () => {
    const fake = new FakeApiClient().on('GET', '/api/master-documents', { status: 200, data: [] });
    const { element } = await render(fake);

    expect(element.querySelector('.empty')?.textContent).toContain(de.documents.empty);
  });

  it('uploads a new document as a form with the name taken from the file', async () => {
    let list: MasterDocument[] = [];
    const fake = new FakeApiClient()
      .on('GET', '/api/master-documents', () => ({ status: 200, data: list }))
      .on('POST', '/api/master-documents', () => {
        list = [cv];
        return { status: 201, data: cv };
      });
    const { element, click, pickFile, submit } = await render(fake);

    await click('.add');
    await pickFile('.new-file', pdf());
    expect(element.querySelector<HTMLInputElement>('.add-form .name')!.value).toBe(
      'Lebenslauf 2026',
    );
    await submit('.add-form');

    const body = fake.calls.find((c) => c.method === 'POST')?.body as FormData;
    expect(body).toBeInstanceOf(FormData);
    expect((body.get('file') as File).name).toBe('Lebenslauf 2026.pdf');
    expect(body.get('name')).toBe('Lebenslauf 2026');
    expect(body.get('kind')).toBe('Cv');
    expect(body.get('selectedByDefault')).toBe('false');
    expect(element.querySelector('.add-form')).toBeNull();
    expect(element.querySelectorAll('.document').length).toBe(1);
  });

  it('does not upload without a file', async () => {
    const fake = new FakeApiClient().on('GET', '/api/master-documents', { status: 200, data: [] });
    const { element, click, type, submit } = await render(fake);

    await click('.add');
    await type('.add-form .name', 'Lebenslauf');
    await submit('.add-form');

    expect(fake.calls.some((c) => c.method === 'POST')).toBe(false);
    expect(element.querySelector('.file-missing')).not.toBeNull();
  });

  it('shows why an upload was rejected', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/master-documents', { status: 200, data: [] })
      .on('POST', '/api/master-documents', { status: 422, error: { code: 'invalid_file' } });
    const { element, click, pickFile, submit } = await render(fake);

    await click('.add');
    await pickFile('.new-file', pdf());
    await submit('.add-form');

    expect(element.querySelector('.error[role=alert]')?.textContent).toContain(
      de.errors.invalid_file,
    );
    expect(element.querySelector('.add-form')).not.toBeNull();
  });

  it('uploads a new version of a document', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/master-documents', { status: 200, data: [cv] })
      .on('POST', '/api/master-documents/{id}/versions', { status: 200, data: cv });
    const { pickFile } = await render(fake);

    await pickFile('.version-file', pdf());

    const call = fake.calls.find((c) => c.method === 'POST');
    expect(call?.params?.path).toEqual({ id: 'doc-1' });
    expect(((call?.body as FormData).get('file') as File).name).toBe('Lebenslauf 2026.pdf');
  });

  it('changes name, kind and default selection', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/master-documents', { status: 200, data: [cv] })
      .on('PUT', '/api/master-documents/{id}', (body) => ({
        status: 200,
        data: { ...cv, ...(body as object) },
      }));
    const { click, type, submit } = await render(fake);

    await click('.edit');
    await type('.edit-form .name', ' CV deutsch ');
    await submit('.edit-form');

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      name: 'CV deutsch',
      kind: 'Cv',
      selectedByDefault: true,
    });
  });

  it('deletes a document after confirmation', async () => {
    const fake = new FakeApiClient()
      .on('GET', '/api/master-documents', { status: 200, data: [cv] })
      .on('DELETE', '/api/master-documents/{id}', { status: 204 });
    const { click, dialog } = await render(fake);

    await click('.delete');

    expect(dialog).toHaveBeenCalled();
    expect(fake.calls.find((c) => c.method === 'DELETE')?.params?.path).toEqual({ id: 'doc-1' });
  });

  it('keeps a document when deleting is cancelled', async () => {
    const fake = new FakeApiClient().on('GET', '/api/master-documents', {
      status: 200,
      data: [cv],
    });
    const { click } = await render(fake, false);

    await click('.delete');

    expect(fake.calls.some((c) => c.method === 'DELETE')).toBe(false);
  });

  it('shows all versions on request', async () => {
    const fake = new FakeApiClient().on('GET', '/api/master-documents', {
      status: 200,
      data: [cv],
    });
    const { element, click } = await render(fake);

    expect(element.querySelector('.versions')).toBeNull();
    await click('.toggle-versions');

    const versions = element.querySelectorAll('.version');
    expect(versions.length).toBe(2);
    expect(versions[1].textContent).toContain('cv-alt.pdf');
  });
});

describe('formatSize', () => {
  it('shows KB below one MB and MB with one decimal above', () => {
    expect(formatSize(300)).toBe('1 KB');
    expect(formatSize(250_000)).toBe('244 KB');
    expect(formatSize(1_300_000)).toBe('1,2 MB');
  });
});
