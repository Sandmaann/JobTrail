# Salary estimate and cover letters

Two AI features that run only when you click. Both need an Anthropic API key (`JOBTRAIL_AI_CLAUDE_API_KEY`); without it the buttons are disabled. Every call appears in the AI log with its cost.

## Salary estimate

On a posting (*Gemerkte Stellen → Stelle*), *Gehalt schätzen* asks the AI what the job probably pays: a yearly gross range in euros for full time, with a short reasoning and the pages it used.

- The AI searches the web for salary surveys, collective agreements and statements of the employer. Job portals are blocked, as for the [web research](alert-mails.md#web-research) (same list, `Research__BlockedDomains__0`, …, and the same maximum of searches, `JOBTRAIL_RESEARCH_MAX_SEARCHES`).
- If the posting states a salary, the AI uses it as the main source. The stated salary stays visible next to the estimate.
- *Neu schätzen* replaces the estimate.
- There is no daily limit, because nothing runs automatically. A call with web search costs more than scoring a posting, roughly a few cents.

An estimate is a guide, not a fact: check the sources before you use it in a salary negotiation.

## Cover letters

### Set up once

*Einstellungen → Anschreiben*:

- **Lebenslauf**: your CV as text (copy it from your CV document). The AI uses only facts from here and from your profile.
- **Hinweise**: salutation, length, tone, what to mention or avoid.
- **Beispielanschreiben** (optional): a letter you wrote before. The AI follows its style and structure but not its content.

The profile text of the search profile is used as well.

### Write a letter

On an application, section *Anschreiben*:

1. Optional: enter instructions for this letter, e.g. "Umzug nach Leipzig erwähnen".
2. *Anschreiben erstellen*. The AI writes the letter from your CV, guidance, sample letter and the posting of the application. For an unsolicited application without a posting it uses the company's name, place and website. Your private notes on the company are not sent.
3. Edit the text, *Speichern*, *Kopieren*.

*Neu erstellen* writes a new draft and replaces the current text, also your changes; JobTrail asks first. The letter is plain text from salutation to signature, without address block, date or subject line, so you can paste it into your own template.
