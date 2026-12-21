# Changelog

What changed in each version, and what you have to do when updating. How to update: [installation guide](docs/installation.md#update).

## 0.9.4 (2026-12-21)

Alert mails through alias services are recognized, and mails that were not recognized can be read again.

### New

- Alert mails through an alias service such as Proton Pass (`jobs_at_mail_example_com_abcde@passmail.net`) count by the original sender. The alias domains are a new list under *Einstellungen → Alert-Mails*, starting with the Proton Pass domains
- *Nicht erkannte Mails neu verarbeiten* (Einstellungen → Alert-Mails): the worker reads the mails in `JobTrail/Nicht erkannt` again within a minute, with the current senders and alias domains, see [docs/alert-mails.md](docs/alert-mails.md#reading-not-recognized-mails-again)

### Updating from 0.9.3

Nothing to change in `.env` or `docker-compose.yml`. The database gets two new columns on start; your allowed senders stay as they are, and the default alias domains are added. On Synology, delete the old `jobtrail` images before *Erstellen*, see [the guide](docs/install-synology.md#update).

## 0.9.3 (2026-12-19)

Wishes from daily use, an update hint in the app, and supply chain checks.

### New

- The app shows when a new version is out (dashboard and settings), with release notes and update steps; `JOBTRAIL_UPDATE_CHECK=false` turns the check off
- AI log: totals of calls, duration, tokens and cost for the selection, overall and per purpose
- New page *Open-Source-Lizenzen* (Einstellungen → System): all packages with version and license
- New guide for Synology NAS without SSH: [docs/install-synology.md](docs/install-synology.md)

### Changes

- The back arrow returns to the page you came from, e.g. the inbox with its filters
- Posting texts are shown with headings, lists and bold text (Markdown)
- A posting opened from the inbox offers "Interessant" and "Aussortieren" instead of "Archivieren"

### Security

- The images contain Alpine's security updates (busybox had several fixed vulnerabilities rated high in the .NET base image)
- Supply chain: dependencies checked for known vulnerabilities and licenses, images scanned weekly, base images pinned, npm install scripts blocked, published images with SBOM and a signed build provenance (check with `gh attestation verify`, see [docs/security.md](docs/security.md))

### Updating from 0.9.2

Nothing to change in `.env`. The new `docker-compose.yml` from the release only adds `JOBTRAIL_UPDATE_CHECK` (default: on); the old one works as well. On Synology, delete the old `jobtrail` images before *Erstellen*, see [the guide](docs/install-synology.md#update).

## 0.9.2 (2026-12-19)

### Fixes

- The worker did not start with the `docker-compose.yml` of 0.9.1 when `JOBTRAIL_MAIL_ADDRESS` was not in `.env`. An empty address now counts as not set.

### Updating from 0.9.1

Nothing to change. If you added `JOBTRAIL_MAIL_ADDRESS` to `.env` to get the worker running, it can stay.

## 0.9.1 (2026-12-19)

New user interface and the wishes and fixes from the first test in daily use.

### Updating from 0.9.0

- Download the new `docker-compose.yml` as described in the [installation guide](https://github.com/Sandmaann/JobTrail/blob/v0.9.1/docs/installation.md#update).
- Optional: `JOBTRAIL_MAIL_ADDRESS` in `.env`, the address of the JobTrail mailbox, shown in the settings for copying. Only needed when the IMAP user name is not the address.

### New user interface

- Dashboard with calendar and open items as the start page; the applications list moved to "Bewerbungen"
- Side navigation in groups, a bottom bar on the phone, dark mode, new colours and icons
- Applications list with search, sorting, status chips and cards on the phone
- Compact inbox cards with a filter bar and an AI status line
- Application detail in two columns with a read mode; compact forms with steps and the actions always in view
- Settings split into areas, each with its own address

### Changes

- More interview stages in the application status: Erstgespräch, Fachinterview, Weiteres Gespräch
- Distances for postings without one (e.g. from alert mails) from a GeoNames place list, so the radius filter applies to them; the inbox shows state, distance and remote share next to the place
- Scoring: postings outside the radius that are not fully remote get at most 39 points; alert mails also deliver the remote share
- Clearer labels for the cover letter layout files

### Fixes

- Word filters no longer match inside mail addresses and links
- Alert mails are read from the HTML part when only it has the links
- The JobTrail mail folders are subscribed, so mail programs show them

## 0.9.0 (2026-12-17)

First release, for a test in daily use. Version 1.0.0 follows when the test went well.

### What JobTrail can do

- Track applications, companies and contacts with their history; import from CSV
- Capture postings from a link, text or the browser extension, with AI
- Fetch postings from the Bundesagentur für Arbeit, Adzuna and job alert mails into one inbox, scored against your search profile
- Estimate salaries, draft cover letters and replies
- Keep documents, create the cover letter as a PDF in your own layout, and put together a package for each application
- Give your own AI program access through an MCP server, with permissions per function
- Back up the database every night
- Set everything up step by step after the first login; optional HTTPS behind a reverse proxy

### Good to know

- The user interface is in German.
- The browser extension is not in the stores yet. Firefox removes it at every restart, so it has to be loaded again.
- The nightly backup covers the database only, not your documents.
- Only for devices with an Intel or AMD processor (x86-64).

### Install

[Installation guide](https://github.com/Sandmaann/JobTrail/blob/v0.9.0/docs/installation.md)
