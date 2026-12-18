import { Clipboard } from '@angular/cdk/clipboard';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { API_CLIENT } from '../api/api-client';
import { de } from '../i18n/de';
import { FakeApiClient } from '../testing/fake-api-client';
import { sampleFile, samplePackage } from '../testing/package-samples';
import type { CreatePackageResult } from './create-package-dialog';
import { PackagesPanel } from './packages-panel';
import type { DocumentPackage } from './packages.service';

const listPath = '/api/applications/{applicationId}/packages';

function api(packages: DocumentPackage[], networkPath: string | null = null): FakeApiClient {
  return new FakeApiClient()
    .on('GET', listPath, { status: 200, data: packages })
    .on('GET', '/api/document-settings', { status: 200, data: { networkPath } });
}

async function render(fake: FakeApiClient, created?: CreatePackageResult) {
  TestBed.configureTestingModule({
    imports: [PackagesPanel],
    providers: [provideRouter([]), { provide: API_CLIENT, useValue: fake.asClient() }],
  });
  vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({
    afterClosed: () => of(created),
  } as ReturnType<MatDialog['open']>);
  const copy = vi.spyOn(TestBed.inject(Clipboard), 'copy').mockReturnValue(true);
  const fixture = TestBed.createComponent(PackagesPanel);
  fixture.componentRef.setInput('applicationId', 'application-1');
  const historyChanged = vi.fn();
  fixture.componentInstance.historyChanged.subscribe(historyChanged);
  const settle = async () => {
    await fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const click = async (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    await settle();
  };
  return { element, click, settle, copy, historyChanged };
}

describe('PackagesPanel', () => {
  it('shows a hint when there are no packages', async () => {
    const { element } = await render(api([]));

    expect(element.querySelector('.empty')?.textContent).toContain(de.packages.empty);
  });

  it('shows why the packages could not be loaded', async () => {
    const fake = api([]).on('GET', listPath, { status: 404, error: { code: 'not_found' } });
    const { element } = await render(fake);

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.not_found);
    expect(element.querySelector('.empty')).toBeNull();
  });

  it('lists the files of a package with view, download and ZIP links', async () => {
    const docx = sampleFile({
      id: 'file-2',
      kind: 'Upload',
      documentName: null,
      documentVersion: null,
      fileName: 'notiz.docx',
      contentType: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
    });
    const { element } = await render(api([samplePackage({ files: [sampleFile(), docx] })]));

    const files = element.querySelectorAll('.file');
    expect(files.length).toBe(2);
    expect(files[0].textContent).toContain('Lebenslauf, Version 2');
    expect(files[0].querySelector('.view')?.getAttribute('href')).toBe(
      '/api/packages/package-1/files/file-1',
    );
    expect(files[0].querySelector('.download')?.getAttribute('href')).toBe(
      '/api/packages/package-1/files/file-1?download=true',
    );
    // Word files cannot be shown in the browser
    expect(files[1].querySelector('.view')).toBeNull();
    expect(files[1].textContent).toContain(de.packages.kinds.Upload);
    expect(element.querySelector('.zip')?.getAttribute('href')).toBe('/api/packages/package-1/zip');
  });

  it('opens only the newest package', async () => {
    const { element } = await render(api([samplePackage(), samplePackage({ id: 'package-0' })]));

    const open = [...element.querySelectorAll('details')].map((d) => d.open);
    expect(open).toEqual([true, false]);
  });

  it('copies the network path of the folder', async () => {
    const { click, copy, element } = await render(api([samplePackage()], '\\\\NAS\\Dokumente'));

    await click('.copy-path');

    expect(copy).toHaveBeenCalledWith(
      '\\\\NAS\\Dokumente\\Bewerbungen\\Muster GmbH\\Entwicklung_2026-12-17',
    );
    expect(element.querySelector('.copy-path')?.textContent).toContain(de.packages.copied);
  });

  it('links to the settings when there is no network path', async () => {
    const { element } = await render(api([samplePackage()]));

    expect(element.querySelector('.copy-path')).toBeNull();
    expect(element.querySelector('.set-path')?.getAttribute('href')).toBe('/settings/documents');
  });

  it('adds a created package on top and names the files left out of the combined PDF', async () => {
    const created: CreatePackageResult = {
      package: samplePackage({ id: 'package-2' }),
      notCombined: ['foto.png'],
      historyChanged: true,
    };
    const { click, element, historyChanged } = await render(api([samplePackage()]), created);

    await click('.create-package');

    const zips = [...element.querySelectorAll('.zip')].map((a) => a.getAttribute('href'));
    expect(zips).toEqual(['/api/packages/package-2/zip', '/api/packages/package-1/zip']);
    expect(element.querySelector('.not-combined')?.textContent).toContain('foto.png');
    expect(historyChanged).toHaveBeenCalledOnce();
  });

  it('changes nothing when the dialog is cancelled', async () => {
    const { click, element, historyChanged } = await render(api([samplePackage()]));

    await click('.create-package');

    expect(element.querySelectorAll('.package').length).toBe(1);
    expect(historyChanged).not.toHaveBeenCalled();
  });

  it('uploads an own file', async () => {
    const upload = sampleFile({ id: 'file-2', kind: 'Upload', fileName: 'notiz.pdf' });
    const fake = api([samplePackage()]).on('POST', '/api/packages/{id}/files', {
      status: 200,
      data: samplePackage({ files: [sampleFile(), upload] }),
    });
    const { element, settle } = await render(fake);

    const input = element.querySelector<HTMLInputElement>('.own-file')!;
    Object.defineProperty(input, 'files', {
      value: [new File(['%PDF-1.7'], 'notiz.pdf')],
      configurable: true,
    });
    input.dispatchEvent(new Event('change'));
    await settle();

    const call = fake.calls.find((c) => c.method === 'POST');
    expect(call?.params?.path).toEqual({ id: 'package-1' });
    expect(((call?.body as FormData).get('file') as File).name).toBe('notiz.pdf');
    expect(element.querySelectorAll('.file').length).toBe(2);
  });

  it('shows why an upload was rejected', async () => {
    const fake = api([samplePackage()]).on('POST', '/api/packages/{id}/files', {
      status: 422,
      error: { code: 'invalid_file' },
    });
    const { element, settle } = await render(fake);

    const input = element.querySelector<HTMLInputElement>('.own-file')!;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'a.exe')] });
    input.dispatchEvent(new Event('change'));
    await settle();

    expect(element.querySelector('[role=alert]')?.textContent).toContain(de.errors.invalid_file);
    expect(element.querySelectorAll('.file').length).toBe(1);
  });

  it('marks a package as sent with a history entry, and takes the mark back', async () => {
    const fake = api([samplePackage()]).on('PUT', '/api/packages/{id}/sent', (body) => ({
      status: 200,
      data: samplePackage({
        sentAt: (body as { sent: boolean }).sent ? '2026-12-17T11:00:00Z' : null,
      }),
    }));
    const { click, element, historyChanged } = await render(fake);

    await click('.mark-sent');
    expect(element.querySelector('.sent')?.textContent).toContain('17.12.2026');
    expect(historyChanged).toHaveBeenCalledOnce();

    await click('.unmark-sent');
    expect(element.querySelector('.sent')).toBeNull();
    expect(historyChanged).toHaveBeenCalledOnce();
    expect(fake.calls.filter((c) => c.method === 'PUT').map((c) => c.body)).toEqual([
      { sent: true, addHistoryEntry: true },
      { sent: false, addHistoryEntry: false },
    ]);
  });

  it('marks a package as sent without a history entry', async () => {
    const fake = api([samplePackage()]).on('PUT', '/api/packages/{id}/sent', {
      status: 200,
      data: samplePackage({ sentAt: '2026-12-17T11:00:00Z' }),
    });
    const { click, historyChanged } = await render(fake);

    await click('.record input');
    await click('.mark-sent');

    expect(fake.calls.find((c) => c.method === 'PUT')?.body).toEqual({
      sent: true,
      addHistoryEntry: false,
    });
    expect(historyChanged).not.toHaveBeenCalled();
  });
});
