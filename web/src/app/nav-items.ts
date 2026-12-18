import { de } from './i18n/de';

export interface NavItem {
  path: string;
  label: string;
  icon: string;
  /** Shorter label for the bottom bar. */
  short?: string;
  /** Shows the number of new inbox postings. */
  inboxBadge?: boolean;
  /** Shown in the bottom bar on small screens. */
  primary?: boolean;
  /** Active only on exactly this path (for the start page). */
  exact?: boolean;
}

export interface NavGroup {
  label: string;
  items: NavItem[];
}

const nav = de.nav;

/** The navigation of the app shell, grouped for the side navigation. */
export const navGroups: readonly NavGroup[] = [
  {
    label: nav.groups.work,
    items: [
      { path: '/', label: nav.overview, icon: 'dashboard', primary: true, exact: true },
      { path: '/applications', label: nav.applications, icon: 'work', primary: true },
      { path: '/inbox', label: nav.inbox, icon: 'inbox', inboxBadge: true, primary: true },
      {
        path: '/postings',
        label: nav.savedPostings,
        icon: 'bookmark',
        short: nav.savedPostingsShort,
      },
      {
        path: '/capture',
        label: nav.capture,
        icon: 'add_link',
        short: nav.captureShort,
        primary: true,
      },
    ],
  },
  {
    label: nav.groups.data,
    items: [
      { path: '/companies', label: nav.companies, icon: 'apartment' },
      { path: '/documents', label: nav.documents, icon: 'description' },
      { path: '/activity', label: nav.activity, icon: 'history' },
    ],
  },
  {
    label: nav.groups.system,
    items: [
      { path: '/import', label: nav.import, icon: 'upload_file' },
      { path: '/ai-log', label: nav.aiLog, icon: 'smart_toy' },
      { path: '/server-log', label: nav.serverLog, icon: 'terminal' },
      { path: '/settings', label: nav.settings, icon: 'settings' },
    ],
  },
];

export const primaryNavItems: readonly NavItem[] = navGroups.flatMap((g) =>
  g.items.filter((i) => i.primary),
);

/** Everything that is not in the bottom bar, for its "More" menu. */
export const secondaryNavGroups: readonly NavGroup[] = navGroups
  .map((g) => ({ ...g, items: g.items.filter((i) => !i.primary) }))
  .filter((g) => g.items.length > 0);
