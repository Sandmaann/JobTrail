import { createApiClient, type ApiClient } from '../api/client.ts';
import { captureText, readActiveTab, type ReadResult } from '../page/active-tab.ts';
import { loadSettings, type Settings } from '../settings.ts';
import { texts } from '../texts.ts';
import {
  errorText,
  recordUrl,
  savedText,
  toCaptureRequest,
  type CaptureKnownResult,
  type CapturePreview,
  type EditedFields,
} from './capture.ts';

export interface PopupDeps {
  load(): Promise<Settings | null>;
  openOptions(): void;
  readTab(): Promise<ReadResult>;
  createClient(settings: Settings): ApiClient;
  openTab(url: string): void;
}

const t = texts.popup;

/**
 * The popup: reads the active tab, shows right away whether JobTrail knows the posting, then the AI preview with
 * editable main fields, and saves as posting alone or with an application.
 */
export async function renderPopup(root: HTMLElement, deps: PopupDeps): Promise<void> {
  const title = el('h1', texts.name);
  const body = el('div');
  root.replaceChildren(title, body);

  const settings = await deps.load();
  if (!settings) {
    const button = el('button', t.openOptions, 'open-options');
    button.addEventListener('click', () => deps.openOptions());
    body.replaceChildren(el('p', t.notConfigured), button);
    return;
  }

  body.replaceChildren(el('p', t.reading, 'muted'));
  const read = await deps.readTab();
  if (!read.ok) {
    body.replaceChildren(el('p', t.restricted, 'error'));
    return;
  }

  const client = deps.createClient(settings);
  const knownBox = el('div', '', 'known');
  const main = el('div');
  body.replaceChildren(knownBox, main);

  void showKnown(client, read.page.url, settings, knownBox, deps);
  await preview(client, read.page.url, captureText(read.page), settings, main, deps);
}

async function showKnown(
  client: ApiClient,
  url: string,
  settings: Settings,
  box: HTMLElement,
  deps: PopupDeps,
): Promise<void> {
  let known: CaptureKnownResult | undefined;
  try {
    ({ data: known } = await client.GET('/api/capture/known', { params: { query: { url } } }));
  } catch {
    return; // the preview reports connection problems
  }
  if (!known?.posting || !known.company) {
    return;
  }
  const posting = known.posting;
  const line = el(
    'p',
    t.known.replace('{title}', posting.title).replace('{company}', known.company.name),
  );
  const link = el('button', t.openKnown, 'link open-known');
  link.addEventListener('click', () =>
    deps.openTab(`${settings.serverUrl}/postings/${posting.id}`),
  );
  line.append(' ', link);
  box.replaceChildren(line);
  if (posting.applicationIds.length > 0) {
    box.append(
      el(
        'p',
        t.knownApplications.replace('{count}', String(posting.applicationIds.length)),
        'muted',
      ),
    );
  }
}

async function preview(
  client: ApiClient,
  url: string,
  text: string,
  settings: Settings,
  main: HTMLElement,
  deps: PopupDeps,
): Promise<void> {
  main.replaceChildren(el('p', t.analysing, 'muted'));
  let result: CapturePreview | undefined;
  let status: number | null = null;
  let error: unknown;
  try {
    const response = await client.POST('/api/capture/preview', { body: { url, text } });
    ({ data: result, error } = response);
    status = response.response.status;
  } catch (e) {
    error = e;
  }
  if (!result) {
    const retry = el('button', t.retry, 'retry');
    retry.addEventListener('click', () => void preview(client, url, text, settings, main, deps));
    const parts: HTMLElement[] = [el('p', errorText(status, error), 'error'), retry];
    if (status === 401 || status === 403) {
      const options = el('button', t.openOptions, 'open-options');
      options.addEventListener('click', () => deps.openOptions());
      parts.push(options);
    }
    main.replaceChildren(...parts);
    return;
  }
  renderForm(client, result, settings, main, deps);
}

function renderForm(
  client: ApiClient,
  preview: CapturePreview,
  settings: Settings,
  main: HTMLElement,
  deps: PopupDeps,
): void {
  const draft = preview.draft;
  const form = document.createElement('form');
  form.noValidate = true;
  const inputs: Record<keyof EditedFields, HTMLInputElement> = {
    company: input('company', draft.company),
    title: input('title', draft.title),
    location: input('location', draft.location),
    remote: input('remote', draft.remote),
    salary: input('salary', draft.salary),
  };
  for (const [name, field] of Object.entries(inputs)) {
    const label = el('label', t[name as keyof EditedFields]);
    label.append(field);
    form.append(label);
  }

  let addToKnown: HTMLInputElement | null = null;
  if (preview.existingPosting) {
    addToKnown = document.createElement('input');
    addToKnown.type = 'checkbox';
    addToKnown.name = 'addToKnown';
    addToKnown.checked = true;
    const label = el('label', '', 'checkbox');
    label.append(addToKnown, ` ${t.addToKnown}`);
    form.append(label);
  }

  const status = el('p', '', 'status');
  status.setAttribute('role', 'status');
  const saveSaved = el('button', t.saveSaved, 'save-posting');
  const saveApplication = el('button', t.saveWithApplication, 'save-application');
  saveSaved.setAttribute('type', 'button');
  saveApplication.setAttribute('type', 'button');
  const actions = el('div', '', 'actions');
  actions.append(saveSaved, saveApplication);

  const save = async (withApplication: boolean) => {
    const fields = Object.fromEntries(
      Object.entries(inputs).map(([name, field]) => [name, field.value]),
    ) as unknown as EditedFields;
    if (!fields.company.trim() || !fields.title.trim()) {
      setStatus(status, t.required, true);
      return;
    }
    saveSaved.toggleAttribute('disabled', true);
    saveApplication.toggleAttribute('disabled', true);
    setStatus(status, t.saving);
    const request = toCaptureRequest(
      preview,
      fields,
      addToKnown?.checked ?? false,
      withApplication,
    );
    try {
      const { data, error, response } = await client.POST('/api/capture', { body: request });
      if (data) {
        const open = el('button', t.openInJobTrail, 'open-record');
        open.addEventListener('click', () => deps.openTab(recordUrl(settings.serverUrl, data)));
        main.replaceChildren(el('p', savedText(data), 'success'), open);
        return;
      }
      setStatus(status, errorText(response.status, error), true);
    } catch (e) {
      setStatus(status, errorText(null, e), true);
    }
    saveSaved.toggleAttribute('disabled', false);
    saveApplication.toggleAttribute('disabled', false);
  };
  saveSaved.addEventListener('click', () => void save(false));
  saveApplication.addEventListener('click', () => void save(true));

  form.append(actions, status);
  main.replaceChildren(...(preview.inputTruncated ? [el('p', t.truncated, 'muted')] : []), form);
}

function input(name: string, value: string | null | undefined): HTMLInputElement {
  const field = document.createElement('input');
  field.name = name;
  field.value = value ?? '';
  return field;
}

function setStatus(status: HTMLElement, message: string, isError = false): void {
  status.textContent = message;
  status.classList.toggle('error', isError);
}

function el(tag: string, text = '', className?: string): HTMLElement {
  const element = document.createElement(tag);
  element.textContent = text;
  if (className) {
    element.className = className;
  }
  return element;
}

const root = document.getElementById('app');
if (root && typeof chrome !== 'undefined' && chrome.runtime?.id) {
  void renderPopup(root, {
    load: loadSettings,
    openOptions: () => {
      void chrome.runtime.openOptionsPage();
      window.close();
    },
    readTab: readActiveTab,
    createClient: (settings) => createApiClient(settings.serverUrl, settings.token),
    openTab: (url) => {
      void chrome.tabs.create({ url });
      window.close();
    },
  });
}
