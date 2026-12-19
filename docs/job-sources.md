# Job sources and scoring

The worker fetches job postings for you, filters them, scores them with AI against your search profile and puts them into the **Inbox**. This page explains how that works and what you can configure.

## How fetching works

1. **Search profile.** In *Einstellungen → Suchprofil* you set search terms, place and radius, required and excluded words, and a free-text profile (what you can and what you are looking for). Without search terms nothing is fetched.
2. **Fetch** (job `FetchPostings`, default 07:00, 12:00 and 17:00). Each active source is searched once per search term. Results that were seen before are skipped. For the Bundesagentur, the full description of each new posting is loaded.
3. **Company.** The company is matched by its normalized name or by an alias left by an earlier merge; otherwise a new company is created. Duplicates can be fixed by hand: merge two companies on the company page, or move a posting to another company on the posting page.
4. **Same posting from another source.** If the company already has a posting with the same title (ignoring "(m/w/d)" and similar notes) in the same place, the result becomes a new *sighting* of that posting and keeps its status.
5. **Filters without AI.** Excluded words, required words (one is enough) and the radius are checked against title and description. A word matches at the beginning of a word ("Praktikum" also matches "Praktikumsstelle", not "Pflichtpraktikum"); a word starting with a sign such as ".NET" also matches inside words ("ASP.NET"). Mail addresses and links are ignored, so ".NET" does not match "info@firma.net". Postings that fail are stored as dismissed with the reason, so they are not fetched again. In the inbox, *Aussortierte anzeigen* shows them; *Zurück in die Inbox* undoes a filter decision.
6. **AI scoring** (job `ScorePostings`, every 10 minutes). Unscored new postings get a score from 0 to 100, a short reasoning and the gaps, newest first, within the daily limit (see below). A posting outside the radius that is not fully remote gets at most 39 points; hybrid work or some home office days do not count as fully remote. The AI gets the computed distance when the place is known (see [places and distances](#places-and-distances)) and judges the place names itself otherwise.
7. **Inbox.** New postings, best score first. Mark them *Interessant* (they move to *Gemerkte Stellen*), *Aussortieren*, or create an application right away.

*Einstellungen → Quellen und Mail → Jobquellen* and the inbox show the last run of each source: when it ran, how many postings it found, how many were new, how many were filtered out, or the error.

## Sources

### Bundesagentur für Arbeit

On by default, no account needed. The worker uses the public interface of the Bundesagentur's job search, the same one its website and app use; the community project [bundesAPI/jobsuche-api](https://github.com/bundesAPI/jobsuche-api) documents it. It searches job offers (no apprenticeships) published in the last 14 days, up to 100 per search term, with a one-second pause between requests.

### Adzuna

Off until you add a key:

1. Register at [developer.adzuna.com](https://developer.adzuna.com/) (free, no payment details).
2. Copy the *Application ID* and *Application Key* from your account.
3. Set `JOBTRAIL_SOURCES_ADZUNA_APP_ID` and `JOBTRAIL_SOURCES_ADZUNA_APP_KEY` in `.env` and restart the worker (`docker compose up -d`).

Adzuna delivers only the start of each description; the link leads to the full posting. New Adzuna postings are therefore looked up on the employer's website first ([web research](alert-mails.md#web-research)); until then, and if nothing is found, the score is based on less text and a required word may be missed.

### Switching sources on and off

| Setting in `.env` | Default | Meaning |
|---|---|---|
| `JOBTRAIL_SOURCES_BUNDESAGENTUR_ENABLED` | `true` | Bundesagentur on or off |
| `JOBTRAIL_SOURCES_BUNDESAGENTUR_MAX_RESULTS` | `100` | Most postings per search term and run |
| `JOBTRAIL_SOURCES_ADZUNA_ENABLED` | `true` | Adzuna on or off (also off without ID and key) |
| `JOBTRAIL_SOURCES_ADZUNA_APP_ID`, `…_APP_KEY` | empty | Adzuna credentials (secret) |
| `JOBTRAIL_SOURCES_ADZUNA_MAX_RESULTS` | `100` | Most postings per search term and run |

## Schedules

The schedules are cron expressions (minute, hour, day of month, month, day of week) in the time zone `TZ`:

| Setting in `.env` | Default | Job |
|---|---|---|
| `JOBTRAIL_FETCH_CRON` | `0 7,12,17 * * *` | Fetch from all sources |
| `JOBTRAIL_SCORING_CRON` | `*/10 * * * *` | Score new postings; also picks up a limit you raised in the inbox |

Fetching more often than a few times a day brings little: postings rarely appear by the hour, and the sources should not be asked more than needed.

## Scoring limit and costs

Each scoring is one AI call with your search profile and one posting. To keep costs predictable, the worker makes at most `JOBTRAIL_SCORING_DAILY_LIMIT` calls per day (default 50; `0` turns scoring off). Postings above the limit wait unscored until the next day. Failed calls count too, so a broken connection cannot cause endless calls.

In the inbox you can, for the current day only:

- **Jetzt weitere bewerten:** allow N more calls on top of what is left, or
- **Limit für heute:** set today's limit.

The worker picks the change up within 10 minutes. The next day the configured limit applies again.

Costs depend on the model (`JOBTRAIL_AI_CLAUDE_MODEL`) and its prices. The *KI-Protokoll* lists every call with its tokens and estimated cost, so you can see what scoring costs you per day. Without an AI key, postings land in the inbox unscored and nothing fails.

Postings from job alert mails go through the same steps; see [docs/alert-mails.md](alert-mails.md).

## Terms of use and scraping

JobTrail does not scrape job portals. The worker only uses the interfaces the sources offer for this purpose, only for your own job search, at a low rate, and it does not publish the postings anywhere. Adzuna's free API is meant for personal job search; publishing its listings would need attribution and other uses need Adzuna's agreement (see their terms). Check the terms of a source yourself before you raise the limits or schedules. The browser extension reads only the page you are looking at, and only when you click it.

## Places and distances

Sources such as job alert mails give a place but no distance. JobTrail then looks the places up in a list of about 12,000 places in Germany from [GeoNames](https://www.geonames.org) (CC BY 4.0) and measures the straight-line distance from the place in the search profile to the nearest place of the posting.

- **Radius filter:** a posting farther away than the radius is dismissed with *Aussortiert: … km entfernt*. Postings that mention remote work, home office or mobile work anywhere are not filtered by place; the scoring decides.
- **Inbox:** next to the place it shows the state (e.g. NRW), the distance and the remote share, e.g. *Lüdenscheid (NRW, 35 km) · Remote: Hybrid*.
- **Unknown places** (spelling the list does not know, "Bundesweit", places abroad) never filter anything and show no state or distance.
- Names are matched ignoring case; for names shared by several places the largest wins ("Mülheim" is Mülheim an der Ruhr). "Garching bei München" falls back to "Garching", "Bonn, Augsburg + 7 weitere" counts as Bonn and Augsburg.
- The list is `src/JobTrail.Infrastructure/Places/places-de.tsv`; `scripts/update-places.sh` rebuilds it from GeoNames.
