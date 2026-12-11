/** All user-visible texts of the extension, German first; one place so i18n can follow. */
export const texts = {
  name: 'Shukatsu',
  version: 'Version {version}',
  popup: {
    notConfigured: 'Die Erweiterung ist noch nicht mit JobTrail verbunden.',
    openOptions: 'Einstellungen öffnen',
  },
  options: {
    title: 'Shukatsu – Einstellungen',
    intro:
      'Die Erweiterung sendet die Stellenanzeige im aktiven Tab an dein JobTrail. Lege dafür in JobTrail unter Einstellungen → API-Tokens ein Token mit dem Bereich „Erfassung“ an.',
    serverUrl: 'JobTrail-Adresse',
    serverUrlHint: 'z. B. https://jobtrail.example.org oder http://192.168.1.20:8080',
    token: 'API-Token',
    save: 'Speichern und Verbindung testen',
    invalidUrl: 'Bitte eine gültige http- oder https-Adresse eingeben.',
    invalidToken: 'Das Token beginnt mit „jt_“. Bitte aus JobTrail kopieren.',
    insecure:
      'Achtung: Diese Adresse ist unverschlüsselt (http) und liegt nicht im lokalen Netz. Das Token würde lesbar übertragen. Besser https oder ein VPN verwenden.',
    permissionDenied:
      'Ohne Zugriffsrecht auf diese Adresse kann die Erweiterung JobTrail nicht erreichen.',
    testing: 'Verbindung wird getestet …',
    results: {
      ok: 'Gespeichert. Verbindung zu JobTrail funktioniert.',
      unauthorized:
        'Gespeichert, aber das Token wird nicht akzeptiert (ungültig, abgelaufen oder widerrufen).',
      forbidden: 'Gespeichert, aber das Token darf nicht erfassen.',
      unreachable: 'Gespeichert, aber JobTrail ist unter dieser Adresse nicht erreichbar.',
      error: 'Gespeichert, aber JobTrail hat mit einem Fehler geantwortet.',
    },
  },
} as const;
