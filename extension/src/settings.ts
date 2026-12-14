/** Connection settings of the extension, kept in extension local storage (never sync storage). */
export interface Settings {
  /** Base URL of the JobTrail server without trailing slash, e.g. `https://jobtrail.example.org`. */
  serverUrl: string;
  /** Personal API token (`jt_…`); never logged. */
  token: string;
}

const storageKey = 'settings';

/**
 * Checks and normalizes a server URL: absolute http(s), no query or fragment, no trailing slash. A path is kept
 * (JobTrail behind a reverse proxy under a sub-path). Returns null for anything else.
 */
export function normalizeServerUrl(value: string): string | null {
  let url: URL;
  try {
    url = new URL(value.trim());
  } catch {
    return null;
  }
  if ((url.protocol !== 'https:' && url.protocol !== 'http:') || url.username || url.password) {
    return null;
  }
  return `${url.origin}${url.pathname.replace(/\/+$/, '')}`;
}

/** The match pattern for the host permission of the server, e.g. `https://jobtrail.example.org/*`. */
export function originPattern(serverUrl: string): string {
  return `${new URL(serverUrl).origin}/*`;
}

/**
 * True when the token would travel unencrypted over a network: plain http to a host that is not this machine or a
 * private network (RFC 1918, link-local, Tailscale's 100.64.0.0/10, `.local`/`.lan` names).
 */
export function isInsecure(serverUrl: string): boolean {
  const url = new URL(serverUrl);
  return url.protocol === 'http:' && !isLocalHost(url.hostname);
}

function isLocalHost(host: string): boolean {
  const name = host.toLowerCase().replace(/^\[|\]$/g, '');
  if (name === 'localhost' || name.endsWith('.localhost') || name === '::1') {
    return true;
  }
  if (name.endsWith('.local') || name.endsWith('.lan') || name.endsWith('.home.arpa')) {
    return true;
  }
  if (/^f[cd][0-9a-f]{2}:/.test(name) || name.startsWith('fe80:')) {
    return true;
  }
  const octets = name.split('.').map(Number);
  if (octets.length !== 4 || octets.some((o) => !Number.isInteger(o) || o < 0 || o > 255)) {
    return false;
  }
  const [a, b] = octets as [number, number, number, number];
  return (
    a === 127 ||
    a === 10 ||
    (a === 172 && b >= 16 && b <= 31) ||
    (a === 192 && b === 168) ||
    (a === 169 && b === 254) ||
    (a === 100 && b >= 64 && b <= 127)
  );
}

export async function loadSettings(): Promise<Settings | null> {
  const stored = (await chrome.storage.local.get(storageKey))[storageKey] as
    Partial<Settings> | undefined;
  return stored?.serverUrl && stored.token
    ? { serverUrl: stored.serverUrl, token: stored.token }
    : null;
}

export async function saveSettings(settings: Settings): Promise<void> {
  await chrome.storage.local.set({ [storageKey]: settings });
}
