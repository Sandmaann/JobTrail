# Alert mails and web research

Job portals send job alerts by mail. JobTrail can read these mails from a mailbox of its own, take the postings into the **Inbox**, look for the original posting on the employer's website, and score it like the postings from the [job sources](job-sources.md).

## How it works

1. **Mailbox** (job `FetchAlertMails`, every 30 minutes). The worker reads new mails in a mailbox that exists only for JobTrail.
2. **Sender check without AI.** Only mails from a sender on the allowlist go on. For a forwarded mail, the original sender in the forwarded header counts ("Von:" / "From:"); for a mail through an alias service, the original sender the alias names (see [Alias domains](#alias-domains)). All other mails are moved to the folder `JobTrail/Nicht erkannt` and nobody reads them.
3. **Reading with AI** (limit `JOBTRAIL_MAIL_DAILY_LIMIT`). The AI takes title, company, place, remote share, link and the short text of each posting from the mail.
   - Mails with postings are moved to `JobTrail/Verarbeitet`.
   - Mails without postings (newsletters, confirmations) are moved to `JobTrail/Nicht erkannt`.
   - Mails above today's limit stay in the mailbox for the next day.
   - JobTrail never deletes mails; your mail program or a rule there can empty the folders.
4. **Intake.** Same as for the job sources: known postings are skipped, the same job from another source becomes a sighting, and your filters (excluded words, required words) apply.
5. **Web research** (job `ResearchPostings`, every 10 minutes, limit `JOBTRAIL_RESEARCH_DAILY_LIMIT`). Alert mails and Adzuna deliver only a short text. The AI looks for the original posting on the web, see [Web research](#web-research).
6. **Scoring.** As for the job sources. A posting that waits for research is scored after its research, as long as research is left today, and at the latest after a day.

The settings page (*Einstellungen → Quellen und Mail → Alert-Mails*) shows the address of the mailbox with a button to copy it (after the first run), and the last run of the mailbox: how many mails it found, how many the AI read, how many it did not recognize, how many postings it found and how many were new, or the error.

### Reading "not recognized" mails again

After you changed the allowlist or the alias domains, *Nicht erkannte Mails neu verarbeiten* on the settings page reads the mails in `JobTrail/Nicht erkannt` again. The web app has no access to the mailbox, so the button only stores the request; the worker job `ReprocessAlertMails` looks for it every minute (a database query, no mailbox connection) and then:

1. moves every mail from `JobTrail/Nicht erkannt` back to the source folder and forgets that it was handled,
2. runs the normal mail run: sender check with the current settings, then the AI within today's limit.

Mails that still fail the sender check go back to `JobTrail/Nicht erkannt` without an AI call. Mails the AI read before without finding postings (newsletters) are read again and cost one call each. The request ends with the run, also when the mailbox cannot be opened; the error shows in the last run.

## Setting up the mailbox

Use a mailbox that exists **only for JobTrail**, never your personal mailbox. JobTrail stores the password of this mailbox, and the AI reads mails from it. Your personal mail stays where it is; only the alerts reach JobTrail.

### Choose a provider with IMAP

JobTrail reads mail through IMAP with user name and password. Things to know, as of the time of writing (check your provider's help pages):

| Provider | IMAP with password | Notes |
|---|---|---|
| Posteo, mailbox.org | yes | Works with the account password or an app password |
| GMX, WEB.DE | yes | Turn on "POP3/IMAP Abruf" in the mail settings first; with two-factor sign-in, create an app password |
| Gmail | with app password | Needs two-factor sign-in; create an app password under *Google-Konto → Sicherheit* |
| Outlook.com / Hotmail | no | Microsoft allows only OAuth sign-in for IMAP; JobTrail does not support that |
| Proton Mail | only through Proton Mail Bridge | The bridge runs on a computer, not in JobTrail's containers |
| Tuta | no | No IMAP |

Prefer an app password where the provider offers one. You can revoke it at any time without changing the account password.

### Settings in `.env`

| Setting | Default | Meaning |
|---|---|---|
| `JOBTRAIL_MAIL_IMAP_HOST` | empty | IMAP server, e.g. `imap.example.org`. Without host, user and password the mail source is off |
| `JOBTRAIL_MAIL_IMAP_PORT` | `993` | `993` with `Tls`, or `143` with `StartTls` |
| `JOBTRAIL_MAIL_IMAP_SECURITY` | `Tls` | `Tls` or `StartTls`; unencrypted connections are not supported |
| `JOBTRAIL_MAIL_IMAP_USER` | empty | Usually the mail address |
| `JOBTRAIL_MAIL_ADDRESS` | empty | Address shown in the settings for copying; only needed when the user name is not the mail address |
| `JOBTRAIL_MAIL_IMAP_PASSWORD` | empty | Secret: keep it only in `.env` |
| `JOBTRAIL_MAIL_IMAP_FOLDER` | `INBOX` | Folder the alerts arrive in |
| `JOBTRAIL_MAIL_CRON` | `*/30 * * * *` | How often the mailbox is read |

Only the worker gets these settings; the web app never sees the mailbox password. After a change, run `docker compose up -d`. The folders `JobTrail/Verarbeitet` and `JobTrail/Nicht erkannt` are created on the first run.

## Getting the alerts into the mailbox

There are two ways, and both can be combined:

- **Subscribe directly.** Create the job alerts at the portals (StepStone, Indeed, LinkedIn, …) with the address of the JobTrail mailbox. This is the cleanest way: your personal mailbox is not involved at all.
- **Forward by sender.** Keep the alerts you already have and add a rule in your personal mailbox that forwards only mails from the portals' senders. Examples:
  - **Gmail:** *Einstellungen → Weiterleitung und POP/IMAP* → add the JobTrail address and confirm it. Then create a filter with *Von:* `stepstone.de OR indeed.com …` → *Weiterleiten an* the JobTrail address.
  - **GMX / WEB.DE:** *Einstellungen → Filterregeln* → new rule: if *Absender enthält* `stepstone.de` → *weiterleiten an* the JobTrail address. One rule per portal, or several conditions with "eine der Bedingungen".
  - **Outlook.com:** *Einstellungen → E-Mail → Regeln* → condition *Von* with the portal addresses → action *Weiterleiten an*.
  - **Thunderbird or other mail programs:** a message filter can forward too, but only while the program is running.

Forward by **sender only**, never everything: the rule decides what leaves your personal mailbox. JobTrail recognizes forwarded mails by the original sender in the forwarded header. If a forwarded mail lands in `JobTrail/Nicht erkannt`, add its original sender to the allowlist.

## Sender allowlist

*Einstellungen → Quellen und Mail → Alert-Mails → Erlaubte Absender*: one address (`jobs@example.com`) or domain (`stepstone.de`, which also covers subdomains such as `mail.stepstone.de`) per line. The list starts with the common German job portals.

The allowlist is a filter for costs and privacy, not a security boundary: anyone who knows the address of the JobTrail mailbox can send a mail that claims to be forwarded from a portal. Keep the address to yourself. The worst such a mail can do is put postings into your inbox and cost one AI call.

## Alias domains

Alias services hide your real address and rewrite the sender of every mail. Proton Pass turns `jobs@mail.example.com` into a reverse alias such as `jobs_at_mail_example_com_abcde@passmail.net`. The allowlist alone would only see `passmail.net`.

*Einstellungen → Quellen und Mail → Alert-Mails → Alias-Domains*: one domain per line. A sender on one of these domains (also in a forwarded header) is checked by the original address its reverse alias names: the part before `_at_` is the local part, the rest with `_` read as `.` the domain, without the random suffix at the end. The list starts with the Proton Pass domains `passmail.net`, `passmail.com`, `passinbox.com` and `passfwd.com`; add another service that writes reverse aliases the same way, or empty the list to turn this off.

Like the allowlist, this is a filter for costs, not a security boundary.

## Web research

Alert mails and Adzuna deliver only a short text, and some portals send postings that only loosely match. For each such posting, the AI searches the web for the original, preferably on the employer's careers page or its applicant tracking system. It uses the web search of the Claude API, which runs at Anthropic and not on your server.

- **Job portals are never searched or read.** The research request contains a blocklist of job portal domains (Indeed, StepStone, LinkedIn, XING, the Bundesagentur's job search and others; see `ResearchOptions` in the code). The search service does not return results from these sites, and the AI cannot open pages there. To use your own list instead, set `Research__BlockedDomains__0`, `Research__BlockedDomains__1`, … for app and worker in `docker-compose.yml`.
- **Found** (*Details gefunden*): the page shows the same job at the same company. The full text replaces the short text, missing remote work and salary details are added, and the page is added as a sighting "Web-Recherche".
- **Not found** (*Nur Quell-Infos*): no original was found, and the information from the mail looks plausible.
- **Contradictory** (*Angaben widersprüchlich*): the information does not fit together, or the page that was found contradicts it, for example another place.
- **Not researched yet** (*Recherche ausstehend*, grey and dashed): the research has not run yet, because of the daily limit or because AI is off. This is never shown as "nothing found".

The AI's note explains each result; it is shown in the inbox and on the posting page. *Jetzt recherchieren* researches one posting right away and counts against today's limit. Postings from the Bundesagentur and postings you captured yourself already have their full text and are not researched.

The scoring knows the data state: with only a short text, missing details are not counted against the posting, and contradictory information lowers the score.

## Limits and costs

Each kind of AI work has its own daily limit. The inbox panel *KI-Tageslimits* shows today's usage and how much is waiting, and lets you allow more or set the limit for the current day only. The next day the configured limit applies again. Failed calls count too, so a broken connection cannot cause endless calls.

| Setting in `.env` | Default | One unit is | Above the limit |
|---|---|---|---|
| `JOBTRAIL_MAIL_DAILY_LIMIT` | `20` | one alert mail read by the AI | the mail stays in the mailbox |
| `JOBTRAIL_RESEARCH_DAILY_LIMIT` | `20` | one posting researched | the posting stays *Recherche ausstehend* |
| `JOBTRAIL_RESEARCH_MAX_SEARCHES` | `5` | most web searches per posting | — |
| `JOBTRAIL_SCORING_DAILY_LIMIT` | `50` | one posting scored | the posting stays unscored until the next day |

`0` turns a kind of work off. The schedules are `JOBTRAIL_MAIL_CRON`, `JOBTRAIL_RESEARCH_CRON` and `JOBTRAIL_SCORING_CRON`.

**Rough costs** with the default model `claude-haiku-5-5` ($0.10 per million input tokens, $0.50 per million output tokens at the time of writing):

- Reading an alert mail: well under 1 cent.
- Scoring a posting: a fraction of a cent.
- Researching a posting: about 1 cent per web search ($10 per 1,000 searches), plus the tokens of the search results and the full text. With at most 5 searches, that is up to about 6 cents per posting; usually fewer searches are needed.

With the default limits, research is by far the largest part: up to about $1.20 a day if all 20 researches use all their searches. The *KI-Protokoll* lists every call with its tokens and estimated cost, including the web searches, so you can see what you actually pay. Prices change; check Anthropic's price list.

## Privacy

- **What the AI sees:** only mails from allowlisted senders, cut to the first 40,000 characters, and the information of a posting when it is researched or scored. Mails from unknown senders are moved without anyone reading them. JobTrail never has access to your personal mailbox.
- **AI log:** every call is stored in the *KI-Protokoll* with what was sent and what came back, and deleted after `JOBTRAIL_AI_LOG_RETENTION_DAYS` (default 90 days). You can delete the log at any time.
- **Anthropic** processes the calls under its API terms. The web search runs at Anthropic too: the search queries (title, company, place of the posting) go to Anthropic and its search partner, and nothing about you does.
- **Job alerts contain your name** in the greeting, and sometimes your search settings. Use a mailbox address that does not need to contain your name, and do not subscribe JobTrail's address to anything but job alerts.
- The run records keep only counts and errors, no mail content; they are deleted after 90 days.

## Terms of use

- The mailbox contains mails that the portals sent to you. Reading your own mail is not scraping.
- The web research never visits job portals; it reads employers' public pages, one search at a time, only for postings you received.
- Some portals' terms forbid automated processing of their alert mails or their links. Check the terms of the portals whose alerts you subscribe or forward.
