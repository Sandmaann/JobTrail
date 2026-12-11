/** The browsers the extension is built for. Firefox is the main target. */
export type Browser = 'firefox' | 'chrome';

export const browsers: readonly Browser[] = ['firefox', 'chrome'];

/** Add-on id for Firefox; needed for storage and permissions of an unsigned temporary add-on. */
export const firefoxId = 'jobtrail@jobtrail.invalid';

/** Lowest Firefox version: Manifest V3 with optional host permissions requested at runtime. */
export const firefoxMinVersion = '128.0';

/**
 * The manifest for one browser. Both share one code base; they differ only in how the background script is declared
 * and in Firefox's add-on settings.
 */
export function buildManifest(browser: Browser, version: string): chrome.runtime.ManifestV3 {
  const manifest: chrome.runtime.ManifestV3 = {
    manifest_version: 3,
    name: 'Shukatsu (JobTrail)',
    description: 'Sends the job posting in the active tab to your own JobTrail.',
    version,
    action: {
      default_title: 'An JobTrail senden',
      default_popup: 'popup.html',
    },
    options_ui: { page: 'options.html', open_in_tab: true },
    // activeTab + scripting: read the active tab on click only; storage for the settings. The host permission for
    // the user's own server is requested at runtime.
    permissions: ['activeTab', 'scripting', 'storage'],
    optional_host_permissions: ['https://*/*', 'http://*/*'],
  };
  if (browser === 'firefox') {
    return {
      ...manifest,
      browser_specific_settings: {
        gecko: { id: firefoxId, strict_min_version: firefoxMinVersion },
      },
    } as chrome.runtime.ManifestV3;
  }
  return manifest;
}
