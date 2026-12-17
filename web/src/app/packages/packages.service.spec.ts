import { networkFolderPath } from './packages.service';

describe('networkFolderPath', () => {
  const folder = 'Bewerbungen/Muster GmbH/Entwicklung_2026-12-17';

  it('uses backslashes for Windows shares', () => {
    expect(networkFolderPath('\\\\NAS\\Dokumente', folder)).toBe(
      '\\\\NAS\\Dokumente\\Bewerbungen\\Muster GmbH\\Entwicklung_2026-12-17',
    );
  });

  it('keeps slashes for other paths', () => {
    expect(networkFolderPath('smb://nas/dokumente', folder)).toBe(
      'smb://nas/dokumente/Bewerbungen/Muster GmbH/Entwicklung_2026-12-17',
    );
  });
});
