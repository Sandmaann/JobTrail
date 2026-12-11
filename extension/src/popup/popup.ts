import { loadSettings, type Settings } from '../settings.ts';
import { texts } from '../texts.ts';

export interface PopupDeps {
  version: string;
  load(): Promise<Settings | null>;
  openOptions(): void;
}

/** Renders the popup: without settings a link to the options page. */
export async function renderPopup(root: HTMLElement, deps: PopupDeps): Promise<void> {
  const title = document.createElement('h1');
  title.textContent = texts.name;
  const settings = await deps.load();
  if (!settings) {
    const message = document.createElement('p');
    message.textContent = texts.popup.notConfigured;
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'open-options';
    button.textContent = texts.popup.openOptions;
    button.addEventListener('click', () => deps.openOptions());
    root.replaceChildren(title, message, button);
    return;
  }
  const info = document.createElement('p');
  info.className = 'muted';
  info.textContent = texts.version.replace('{version}', deps.version);
  root.replaceChildren(title, info);
}

const root = document.getElementById('app');
if (root && typeof chrome !== 'undefined' && chrome.runtime?.getManifest) {
  void renderPopup(root, {
    version: chrome.runtime.getManifest().version,
    load: loadSettings,
    openOptions: () => {
      void chrome.runtime.openOptionsPage();
      window.close();
    },
  });
}
