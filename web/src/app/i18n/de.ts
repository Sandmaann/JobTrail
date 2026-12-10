/**
 * All user-facing texts of the web app (German). Keep every UI string here so
 * that i18n can be added later without hunting through templates.
 */
export const de = {
  app: {
    name: 'Shukatsu',
  },
  home: {
    title: 'Willkommen bei Shukatsu',
    intro: 'Hier entsteht dein Bewerbungs-Tracker.',
  },
} as const;

export type Texts = typeof de;
