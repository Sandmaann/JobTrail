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
  auth: {
    email: 'E-Mail',
    password: 'Passwort',
    logout: 'Abmelden',
    login: {
      title: 'Anmelden',
      rememberMe: 'Angemeldet bleiben',
      submit: 'Anmelden',
    },
    setup: {
      title: 'Ersteinrichtung',
      intro:
        'Lege den Benutzer für diese Installation an. Danach ist die Einrichtung abgeschlossen.',
      passwordHint: 'Mindestens 12 Zeichen',
      passwordRepeat: 'Passwort wiederholen',
      submit: 'Benutzer anlegen',
    },
    errors: {
      required: 'Pflichtfeld',
      email: 'Bitte eine gültige E-Mail-Adresse eingeben.',
      passwordTooShort: 'Das Passwort muss mindestens 12 Zeichen lang sein.',
      passwordMismatch: 'Die Passwörter stimmen nicht überein.',
      invalidCredentials: 'E-Mail oder Passwort ist falsch.',
      lockedOut: 'Zu viele Fehlversuche. Bitte in 15 Minuten erneut versuchen.',
      setupCompleted: 'Die Einrichtung ist bereits abgeschlossen.',
      invalidInput: 'Die Eingaben wurden nicht akzeptiert. Bitte prüfen.',
      network: 'Der Server ist nicht erreichbar.',
      unknown: 'Etwas ist schiefgelaufen. Bitte erneut versuchen.',
    },
  },
} as const;

export type Texts = typeof de;
