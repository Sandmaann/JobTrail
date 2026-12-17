# JobTrail – Project Plan

JobTrail (display name **Shukatsu**, 就活 – Japanese for "job hunting") is a self-hosted tool for finding job postings and managing applications. It runs as a small Docker setup on a home server or NAS. Personal data stays with the user: no hosted backend, the user's own AI API key, criteria as configuration.

This document is the roadmap. Details for each step are planned when the step starts.

## Goals

- Replace the spreadsheet used to track applications
- Collect relevant job postings from several sources and rank them against the user's own criteria
- Keep the right documents with the right application
- Simple to run on low-end hardware (target: NAS with 2 GB RAM, x86-64)
- Clean, readable code base that others can use and extend

## Non-goals

- No automated scraping of job portals (StepStone, LinkedIn, Indeed, XING …)
- No multi-tenant SaaS; one installation per user
- No microservice infrastructure (message queues, service mesh)

## Architecture

| Area | Decision |
|---|---|
| Backend | ASP.NET Core (.NET 10), modular monolith |
| Processes | Two: **app** (REST API, login, serves the Angular build) and **worker** (scheduled fetching, matching, scoring) |
| Frontend | Angular (standalone components, signals, Angular Material) |
| Database | SQLite via EF Core; raw source data as JSON column |
| Browser extension | TypeScript, Manifest V3, Chrome and Firefox |
| AI | Behind an interface; user brings their own API key; later an MCP server |
| Distribution | Docker Compose, images on GitHub Container Registry |

Layers (Clean Architecture, kept light): `Domain` ← `Application` ← `Infrastructure`; `Api` and `Worker` are composition roots. Application logic lives in plain application services; no MediatR.

API contract via OpenAPI; TypeScript clients for the web app and the extension are generated from it.

Only libraries with permissive licenses (MIT, Apache-2.0, BSD).

## Repository layout

```
/src
  JobTrail.Domain          Entities, status, rules
  JobTrail.Application     Use cases, interfaces (providers, AI, storage, file store)
  JobTrail.Infrastructure  EF Core/SQLite, source providers, AI, IMAP, file store, PDF
  JobTrail.Api             REST API, auth, API tokens, serves the frontend
  JobTrail.Worker          Background service
/web                       Angular app
/extension                 Browser extension
/tests                     xUnit tests
/deploy                    docker-compose.yml, .env.example
/docs                      Architecture, setup, writing a provider
```

## Domain model

- **Company**: name, normalized name, locations, size, website, notes, own rating
  - **Contact** (n)
  - **JobPosting** (n): title, description, location, salary, remote, score and reasoning, status (new / interesting / dismissed)
    - **Sighting** (n): source, URL, fetched at, raw data (JSON) – the same posting found on several sources is one posting with several sightings
  - **Application** (n): optional link to a posting (none = unsolicited application), status, salary expectation, documents folder
    - **HistoryEntry** (n): date, type (mail, call, interview, rejection …), direction (incoming / outgoing / internal), contact (optional), content, next step with due date, optional reference to another entry (e.g. reply to an incoming message)
    - **DocumentPackage** (n): created at, included documents with version or checksum, folder path, sent flag
- **MasterDocument**: name, kind (CV, cover letter template, reference, certificate, profile …), file, version, selected by default
- **ApiToken**: name, hash, created, last used, revoked

Application status: preparing → applied → interview(s) → offer / rejected / withdrawn.

## Views

- **Inbox**: new suggestions with score, reasoning, link; mark interesting or dismiss
- **Applications**: what, where, when; due next steps
- **Company**: everything about one company
- **Capture**: URL plus pasted text or free text; AI fills the record
- **Reply** (from an application): paste an incoming message, get a draft reply, record message and reply in the history
- **Documents package**: assemble documents for an application and browse the folder
- **Master documents**: upload, new version, default selection
- **Settings**: criteria, sources, paths, AI key, API tokens
- **Import** from spreadsheet (applications and history)

## Job sources (one provider each)

Common interface: fetch, map to the internal schema, keep raw data.

- Bundesagentur für Arbeit job search (API)
- Adzuna (API)
- Job alert emails from the big portals (IMAP)
- Company career pages via applicant tracking system feeds (Personio, Softgarden, Join …)
- Browser extension (the posting the user is looking at, one click)
- Manual (URL and text)

Emails, extension and manual input share one AI extraction step instead of per-portal parsers.

## Worker pipeline

1. Fetch from all active providers
2. Match company (normalized name or an alias from a merge; duplicates are merged by hand)
3. Match posting (same URL, or same company with similar title and location → new sighting)
4. Hard filters without AI (radius, required keywords, exclusions, already seen)
5. AI scoring for the rest (0–100, reasoning, gaps), within a daily limit
6. Results go to the inbox

## Browser extension

- Click on the extension icon (or context menu / shortcut) while viewing a posting
- Reads `JobPosting` structured data (schema.org JSON-LD) if present, otherwise the visible main text; always URL and page title
- Popup shows a preview and "already known" if JobTrail has the posting or company
- Sends to JobTrail with a personal API token; JobTrail runs extraction, matching and scoring
- Reads only the active tab and only on click (`activeTab`); no automated crawling
- Note: some portals' terms of use forbid extensions that read their content; the README will point this out

## AI features

- Extraction from text
- Scoring against the user's criteria
- Salary estimate for a posting (model with web search)
- Cover letter from profile, CV and template
- Reply drafting: paste incoming message, optional instructions, edit draft, copy or open via `mailto:`. After copying or opening the mail, a completion dialog with two options, both on by default: create history entry for the incoming message, create history entry for the reply (linked). AI suggests type, date, contact, next step and status change for confirmation
- Later: interview preparation
- Later: MCP server, so the user's own AI client can work with JobTrail data

## Document packages

- Select master documents by checkbox (defaults preselected)
- Cover letter: rendered as PDF on the user's template, or skipped
- Files are **copied** to `Bewerbungen/<Company>/<Position>_<Date>/` so the exact sent version is kept; names are sanitized
- Optional: merge into one PDF; optional history entries "documents created" and "documents sent"
- Folder view in the app (list, PDF preview, download, download all as ZIP) and a "copy network path" button for opening the folder from the desktop (browsers cannot open local folders)
- Setup and use: [documents.md](documents.md)

## Running on a NAS

- Two containers (app, worker), memory limits per container, workstation GC (`DOTNET_gcServer=0`)
- No separate database container
- Bind mounts: data (SQLite) and one documents folder (ideally an SMB share)
- Nightly consistent SQLite backup by the worker ([backup.md](backup.md))
- Configuration and secrets via environment variables / `.env` (never committed)
- Single-user login (ASP.NET Core Identity) plus personal API tokens
- Not exposed to the internet; remote access via VPN (e.g. Tailscale)
- Images built in CI (amd64; arm64 if cheap)

## Roadmap

1. **Foundation**: solution and project structure, Angular skeleton, linting/formatting, CI, Dockerfiles and compose, image publishing, login, health endpoint
2. **Application tracking**: domain model, company and application views, history, spreadsheet import → usable daily from here
3. **Capture with AI**: URL and text in, structured record out
4. **Browser extension**: API tokens, capture endpoint, extension
5. **Worker** with Bundesagentur and Adzuna, matching, scoring, inbox
6. **Alert emails** via IMAP
7. **AI extras**: salary estimate, cover letter, MCP server
8. **Reply drafting** with automatic history entries
9. **Document packages**
10. **For others**: setup wizard, documentation, extension in the stores
