import { buildManifest } from './manifest.ts';

describe('buildManifest', () => {
  it('builds a Manifest V3 with the popup and only activeTab', () => {
    for (const browser of ['firefox', 'chrome'] as const) {
      const manifest = buildManifest(browser, '1.2.3');
      expect(manifest.manifest_version).toBe(3);
      expect(manifest.version).toBe('1.2.3');
      expect(manifest.action?.default_popup).toBe('popup.html');
      expect(manifest.permissions).toEqual(['activeTab']);
      expect(manifest.host_permissions).toBeUndefined();
    }
  });

  it('adds the add-on id and minimum version for Firefox only', () => {
    const firefox = buildManifest('firefox', '1.0.0') as unknown as Record<string, unknown>;
    const chromeManifest = buildManifest('chrome', '1.0.0') as unknown as Record<string, unknown>;

    expect(firefox['browser_specific_settings']).toEqual({
      gecko: { id: 'jobtrail@jobtrail.invalid', strict_min_version: '128.0' },
    });
    expect(chromeManifest['browser_specific_settings']).toBeUndefined();
  });
});
