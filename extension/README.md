# Shukatsu browser extension

Sends the job posting you are looking at to your own JobTrail with one click. Firefox is the main target; Chrome (and other Chromium browsers) work from the same code.

## What it does

1. You click the extension icon while viewing a job posting.
2. It reads the active tab: URL, page title, schema.org `JobPosting` data if the page has it, otherwise the visible main text.
3. It shows right away whether JobTrail already knows the posting, then the AI preview (company, title, location, remote, salary) for you to check and correct.
4. You save the posting alone or together with a new application. A link opens the record in JobTrail.

It reads **only the active tab and only when you click** (`activeTab`). It does not crawl, follow links or read other tabs. It talks only to the JobTrail address you configure; the browser asks you to allow access to that address once.

## A note on job portals

Some job portals' terms of use forbid browser extensions that read their content. Check the terms of the portals you use. JobTrail itself never fetches portal pages in the background.

## Install

The extension is not in the browser stores yet. Download `jobtrail-extension-firefox.zip` or `jobtrail-extension-chrome.zip` from the [latest release](https://github.com/Sandmaann/JobTrail/releases/latest) and unpack it to a folder where it can stay, or build it yourself (see below).

### Firefox

1. Open `about:debugging#/runtime/this-firefox`.
2. Click **Load Temporary Add-on…** and choose `manifest.json` in the unpacked `firefox` folder.

Firefox removes temporary add-ons when it restarts; load it again after a restart. (A signed, permanent version follows with the store release.)

### Chrome / Chromium

1. Open `chrome://extensions` and switch on **Developer mode**.
2. Click **Load unpacked** and choose the unpacked `chrome` folder.

## Set up

1. In JobTrail open **Einstellungen → Zugang und Tokens → API-Tokens** and create a token with the scope **Erfassung** (capture). Copy it; it is shown only once.
2. Open the extension's options (click the icon, then **Einstellungen öffnen**, or via the browser's add-on page).
3. Enter the JobTrail address (for example `https://jobtrail.example.org` or `http://192.168.1.20:8080`) and the token, then click **Speichern und Verbindung testen**.
4. Allow access to that address when the browser asks.

Use a token with the scope **Erfassung**, not **Voller Zugriff**: the extension only needs capture, and a capture token can do little harm if it is ever exposed. The token is stored in the browser's local extension storage (not synced). Revoke it in JobTrail at any time.

The options page warns if the address uses plain `http://` outside your local network, because the token would travel unencrypted. Use HTTPS or a VPN (for example Tailscale) for access from outside your home network.

## Develop

Run from `extension/`:

- `npm ci` – install
- `npm run build` – build Firefox and Chrome into `dist/firefox` and `dist/chrome`
- `npm run watch` – rebuild on changes
- `npm test`, `npm run lint`, `npm run format:check`
- `npm run generate:api` – regenerate the API client after `openapi/jobtrail.json` changed

The API client in `src/api/schema.d.ts` is generated; never edit it by hand.
