# Salary estimate, cover letters and replies

Three AI features that run only when you click. Both need an Anthropic API key (`JOBTRAIL_AI_CLAUDE_API_KEY`); without it the buttons are disabled. Every call appears in the AI log with its cost.

## Salary estimate

On a posting (*Gemerkte Stellen → Stelle*), *Gehalt schätzen* asks the AI what the job probably pays: a yearly gross range in euros for full time, with a short reasoning and the pages it used.

- The AI searches the web for salary surveys, collective agreements and statements of the employer. Job portals are blocked, as for the [web research](alert-mails.md#web-research) (same list, `Research__BlockedDomains__0`, …, and the same maximum of searches, `JOBTRAIL_RESEARCH_MAX_SEARCHES`).
- If the posting states a salary, the AI uses it as the main source. The stated salary stays visible next to the estimate.
- *Neu schätzen* replaces the estimate.
- There is no daily limit, because nothing runs automatically. A call with web search costs more than scoring a posting, roughly a few cents.

An estimate is a guide, not a fact: check the sources before you use it in a salary negotiation.

## Cover letters

### Set up once

*Einstellungen → Dokumente und Anschreiben → Anschreiben*:

- **Lebenslauf**: your CV as text (copy it from your CV document). The AI uses only facts from here and from your profile.
- **Hinweise**: salutation, length, tone, what to mention or avoid.
- **Beispielanschreiben** (optional): a letter you wrote before. The AI follows its style and structure but not its content.

The profile text of the search profile is used as well.

### Write a letter

On an application, section *Anschreiben*:

1. Optional: enter instructions for this letter, e.g. "Umzug nach Leipzig erwähnen".
2. *Anschreiben erstellen*. The AI writes the letter from your CV, guidance, sample letter and the posting of the application. For an unsolicited application without a posting it uses the company's name, place and website. Your private notes on the company are not sent.
3. Edit the text, *Speichern*, *Kopieren*.

*Neu erstellen* writes a new draft and replaces the current text, also your changes; JobTrail asks first. The letter is plain text from salutation to signature, without address block, date or subject line, so you can paste it into your own template. JobTrail can also make a PDF of it in your layout, see [documents.md](documents.md#cover-letter-layout).

## Replies

On an application, *Antwort entwerfen* opens a page for answering a message about that application: an email from the company or a recruiter, or your notes of a call.

### Draft a reply

1. Paste the message.
2. Optional: enter instructions, e.g. "Termin am Dienstag zusagen" or "freundlich absagen".
3. *Entwurf erstellen*. The AI writes a reply in the language and tone of the message and follows the guidance from *Einstellungen → Dokumente und Anschreiben → Anschreiben*. Where your decision is needed and the instructions do not say, it leaves a placeholder in square brackets, e.g. `[Terminvorschlag]`.
4. Edit subject and text. *Neu erstellen* replaces the draft (JobTrail asks first).

What the AI gets: the message, your instructions, the company name and position, the status of the application, the last 10 history entries, the names and roles of the company's contacts, and your CV and guidance from the cover letter settings if you set them up. It does not get your notes on the company or the application, the reflection field of history entries, or the email addresses and phone numbers of contacts.

### Send and record

*Kopieren* copies the text; *Per Mail öffnen* opens your mail program with subject, text and, if the AI recognised the sender among the contacts and the contact has an email address, the recipient. Either way, the dialog *Verlauf eintragen* opens next. You can also open it with the button of the same name.

The dialog suggests:

- **Eingehende Nachricht eintragen** (on): a history entry for the message, with date, type (e.g. *Gespräch* for an interview invitation, *Absage* for a rejection), contact, and the next step with due date. The next step also becomes the application's next step.
- **Antwort eintragen** (on): an outgoing entry with your reply (subject and text), linked to the message entry.
- **Status**: a new status if the message changes it, e.g. *Erstgespräch* after an invitation; otherwise *Nicht ändern*.

The suggestions come from the AI; check them before you click *Eintragen*. All parts are saved together or not at all. *Abbrechen* saves nothing and you stay on the page.

### What is stored

Nothing until you click *Eintragen*: drafts are not saved. If you leave the page with a message or draft you have not recorded, JobTrail asks first. Each draft appears in the AI log, including the text that was sent. There is no daily limit.

Without an AI key you can still record a message and a reply written elsewhere with *Verlauf eintragen*.

