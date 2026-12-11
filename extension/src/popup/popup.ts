import { texts } from '../texts.ts';

/** Renders the popup into the given root element. */
export function renderPopup(root: HTMLElement, version: string): void {
  const title = document.createElement('h1');
  title.textContent = texts.name;
  const info = document.createElement('p');
  info.className = 'muted';
  info.textContent = texts.version.replace('{version}', version);
  root.replaceChildren(title, info);
}

const root = document.getElementById('app');
if (root && typeof chrome !== 'undefined' && chrome.runtime?.getManifest) {
  renderPopup(root, chrome.runtime.getManifest().version);
}
