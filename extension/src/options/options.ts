import { testConnection, type ConnectionResult } from '../connection.ts';
import {
  isInsecure,
  loadSettings,
  normalizeServerUrl,
  originPattern,
  saveSettings,
  type Settings,
} from '../settings.ts';
import { texts } from '../texts.ts';

/** Browser and network access of the options page; replaced in tests. */
export interface OptionsDeps {
  load(): Promise<Settings | null>;
  save(settings: Settings): Promise<void>;
  /** Must be called directly from the click handler: browsers only grant permissions on a user action. */
  requestPermission(pattern: string): Promise<boolean>;
  removePermission(pattern: string): Promise<void>;
  test(settings: Settings): Promise<ConnectionResult>;
}

export const browserDeps: OptionsDeps = {
  load: loadSettings,
  save: saveSettings,
  requestPermission: (pattern) => chrome.permissions.request({ origins: [pattern] }),
  removePermission: async (pattern) => {
    await chrome.permissions.remove({ origins: [pattern] });
  },
  test: (settings) => testConnection(settings),
};

/** Renders the options form: server URL and API token, saved together with a connection test. */
export async function renderOptions(root: HTMLElement, deps: OptionsDeps): Promise<void> {
  const t = texts.options;
  const saved = await deps.load();
  let current = saved;

  const form = document.createElement('form');
  form.noValidate = true;
  const heading = element('h1', t.title);
  const intro = element('p', t.intro);

  const urlLabel = element('label', t.serverUrl);
  const urlInput = document.createElement('input');
  urlInput.type = 'url';
  urlInput.name = 'serverUrl';
  urlInput.value = saved?.serverUrl ?? '';
  urlLabel.append(urlInput);
  const urlHint = element('p', t.serverUrlHint, 'hint');
  const warning = element('p', t.insecure, 'warning');
  warning.setAttribute('role', 'alert');

  const tokenLabel = element('label', t.token);
  const tokenInput = document.createElement('input');
  tokenInput.type = 'password';
  tokenInput.name = 'token';
  tokenInput.autocomplete = 'off';
  tokenInput.value = saved?.token ?? '';
  tokenLabel.append(tokenInput);

  const button = element('button', t.save);
  button.setAttribute('type', 'submit');
  const status = element('p', '', 'status');
  status.setAttribute('role', 'status');

  const updateWarning = () => {
    const url = normalizeServerUrl(urlInput.value);
    warning.hidden = !(url && isInsecure(url));
  };
  urlInput.addEventListener('input', updateWarning);
  updateWarning();

  const show = (message: string, isError = false) => {
    status.textContent = message;
    status.classList.toggle('error', isError);
  };

  form.addEventListener('submit', (event) => {
    event.preventDefault();
    const serverUrl = normalizeServerUrl(urlInput.value);
    const token = tokenInput.value.trim();
    if (!serverUrl) {
      show(t.invalidUrl, true);
      return;
    }
    if (!token.startsWith('jt_')) {
      show(t.invalidToken, true);
      return;
    }
    // first call in the handler, so the browser sees the user action
    const granted = deps.requestPermission(originPattern(serverUrl));
    void (async () => {
      if (!(await granted)) {
        show(t.permissionDenied, true);
        return;
      }
      const settings = { serverUrl, token };
      await deps.save(settings);
      // the old server no longer needs access
      if (current && originPattern(current.serverUrl) !== originPattern(serverUrl)) {
        await deps.removePermission(originPattern(current.serverUrl)).catch(() => undefined);
      }
      current = settings;
      urlInput.value = serverUrl;
      show(t.testing);
      const result = await deps.test(settings);
      show(t.results[result], result !== 'ok');
    })();
  });

  form.append(urlLabel, urlHint, warning, tokenLabel, button, status);
  root.replaceChildren(heading, intro, form);
}

function element(tag: string, text: string, className?: string): HTMLElement {
  const el = document.createElement(tag);
  el.textContent = text;
  if (className) {
    el.className = className;
  }
  return el;
}

const root = document.getElementById('app');
if (root && typeof chrome !== 'undefined' && chrome.storage) {
  void renderOptions(root, browserDeps);
}
