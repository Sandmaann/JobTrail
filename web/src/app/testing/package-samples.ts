import type { DocumentPackage, PackageFile } from '../packages/packages.service';

/** Invented sample data for the package tests. */
export function sampleFile(overrides: Partial<PackageFile> = {}): PackageFile {
  return {
    id: 'file-1',
    kind: 'MasterDocument',
    documentName: 'Lebenslauf',
    documentVersion: 2,
    fileName: 'cv.pdf',
    contentType: 'application/pdf',
    size: 250_000,
    addedAt: '2026-12-17T10:00:00Z',
    ...overrides,
  };
}

export function samplePackage(overrides: Partial<DocumentPackage> = {}): DocumentPackage {
  return {
    id: 'package-1',
    applicationId: 'application-1',
    folderPath: 'Bewerbungen/Muster GmbH/Entwicklung_2026-12-17',
    createdAt: '2026-12-17T10:00:00Z',
    sentAt: null,
    files: [sampleFile()],
    ...overrides,
  };
}
