import { de } from '../i18n/de';

/** The areas of the settings page; each has its own URL (/settings/<id>). */
export const settingsAreas = [
  { id: 'profile', label: de.settings.areas.profile, icon: 'person_search' },
  { id: 'ai', label: de.settings.areas.ai, icon: 'auto_awesome' },
  { id: 'sources', label: de.settings.areas.sources, icon: 'rss_feed' },
  { id: 'documents', label: de.settings.areas.documents, icon: 'description' },
  { id: 'access', label: de.settings.areas.access, icon: 'key' },
  { id: 'system', label: de.settings.areas.system, icon: 'tune' },
] as const;

export type SettingsArea = (typeof settingsAreas)[number]['id'];

/** The area for a URL segment; unknown or missing segments show the search profile. */
export function toSettingsArea(value: string | null): SettingsArea {
  return settingsAreas.find((a) => a.id === value)?.id ?? 'profile';
}
