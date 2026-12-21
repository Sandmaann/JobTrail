# Decisions

Short log of decisions: date, question, decision, reason. One entry per decision.

## 2026-12-10 – License
- **Question:** The repository already contained an AGPL-3.0 license, while the step 1 brief said MIT.
- **Decision:** Keep AGPL-3.0.
- **Reason:** Owner's choice. Third-party libraries still have to use permissive licenses (MIT, Apache-2.0, BSD).

## 2026-12-10 – Creating the first user
- **Question:** How is the single user created on first start?
- **Decision:** A setup page (`/setup`) that is only active while no user exists; afterwards the setup endpoint returns 409. No registration.
- **Reason:** Convenient on a NAS, and no password ends up in `.env`. The open window before setup is acceptable because the app is not exposed to the internet.

## 2026-12-10 – Authentication of the web app
- **Question:** Cookie or bearer token authentication for the Angular app?
- **Decision:** ASP.NET Core Identity with an HttpOnly, SameSite=Strict cookie and our own endpoints (`/api/auth/login|logout|me`), not `MapIdentityApi`. Lockout enabled; DataProtection keys stored in the data volume. API tokens for the extension come in step 4 as a separate scheme.
- **Reason:** Simplest and safest option for a same-origin SPA; no tokens in browser storage, no refresh logic.

## 2026-12-10 – TypeScript client generation
- **Question:** Which generator for the TypeScript clients from the OpenAPI document?
- **Decision:** openapi-typescript plus openapi-fetch (MIT). The OpenAPI document is generated at build time and committed; CI checks that document and client are up to date.
- **Reason:** Small and framework-agnostic, so the browser extension can reuse it.

## 2026-12-10 – Database migrations with two processes
- **Question:** Which process applies EF Core migrations when app and worker share one SQLite file?
- **Decision:** Only the app migrates on startup. The worker waits until no migrations are pending. SQLite runs in WAL mode with a busy timeout.
- **Reason:** Avoids two processes migrating concurrently.

## 2026-12-10 – Worker health endpoint
- **Question:** How does the worker expose health?
- **Decision:** The worker is a minimal web host with only `/health` on internal port 8081 (not published). Unhealthy if the scheduler heartbeat is stale.
- **Reason:** A health endpoint for the worker was requested; cost is about 10–15 MB RAM.

## 2026-12-10 – Container base image
- **Question:** Which base image for app and worker?
- **Decision:** `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` for both, running as non-root.
- **Reason:** Small, and busybox `wget` is enough for compose healthchecks. Chiseled images are smaller but have no shell or wget.

## 2026-12-10 – Scheduler
- **Question:** How are worker jobs scheduled?
- **Decision:** Cron expressions per job from configuration, parsed with Cronos (MIT); `TimeProvider` for testability.
- **Reason:** Later jobs need "daily at 03:00"-style schedules (e.g. nightly backup); Cronos is small and well known.

## 2026-12-10 – gitleaks pre-commit hook
- **Question:** How is gitleaks installed as a pre-commit hook?
- **Decision:** A plain script in `.githooks/pre-commit`, enabled with `git config core.hooksPath .githooks`. gitleaks also runs in CI as a binary.
- **Reason:** No Python (pre-commit framework) or Husky needed; the gitleaks GitHub Action needs a license for some account types, the binary does not.

## 2026-12-10 – Image names and tags
- **Question:** How are images named and tagged in GHCR?
- **Decision:** `ghcr.io/sandmaann/jobtrail-app` and `ghcr.io/sandmaann/jobtrail-worker`. Pushes to `main` produce `edge` and `sha-…`; tags `v*` produce semver tags and `latest`. amd64 only.
- **Reason:** `latest` stays stable for users; `edge` follows main.

## 2026-12-10 – Memory defaults
- **Question:** Which memory limits in docker-compose?
- **Decision:** App 384 MB, worker 256 MB, overridable via `.env`. Workstation GC (`DOTNET_gcServer=0`) and `DOTNET_GCConserveMemory`.
- **Reason:** Target is a NAS with 2 GB RAM shared with other services.

## 2026-12-10 – Test projects
- **Question:** How are the tests structured?
- **Decision:** `tests/JobTrail.Domain.Tests`, `tests/JobTrail.Application.Tests`, `tests/JobTrail.Api.Tests` (integration tests with `WebApplicationFactory` and a temporary SQLite file). An architecture test checks project references via reflection, without an extra package.
- **Reason:** Enough structure for a single-user tool without extra dependencies.

## 2026-12-10 – Angular setup
- **Question:** Which Angular setup?
- **Decision:** Latest stable Angular, the CLI's default test runner, angular-eslint and Prettier. All UI strings in `web/src/app/i18n/de.ts`.
- **Reason:** Defaults keep maintenance low; one string file allows i18n later.

## 2026-12-10 – Spreadsheet import format
- **Question:** In which format is the existing tracker imported?
- **Decision:** Two CSV files exported from the spreadsheet ("Bewerbungen" and "Verlauf"), columns matched by header.
- **Reason:** No spreadsheet library needed; the owner can export both sheets as CSV.

## 2026-12-10 – Archive and delete
- **Question:** Are companies, applications and other records deleted or archived?
- **Decision:** Archiving is the normal case: archived records leave the current views but stay for history and statistics. Deleting is only for wrong entries, is permanent and needs a confirmation.
- **Reason:** Keeps the data for statistics while the daily views stay short.

## 2026-12-10 – Job postings in step 2
- **Question:** Does step 2 include job postings, or does an application only carry title and link?
- **Decision:** A minimal posting (title, location, remote, salary, description) with one sighting (source, URL, date) is part of step 2. Score, inbox status and further sources follow with the worker.
- **Reason:** The posting text is kept (postings disappear online) and later steps build on it without converting data.

## 2026-12-10 – Fields from the existing tracker
- **Question:** How are tracker fields that the plan did not cover modelled?
- **Decision:** Interest (1–5) on the application; own feedback on the history entry; recruiters as contacts of a company of kind "agency" linked to the application; the application holds the current next step, a new history entry with a next step updates it and keeps its own as a record; documents sent as free text until document packages exist; last contact is derived from the history.
- **Reason:** Covers everything the tracker records today with the smallest model.

## 2026-12-10 – Import matching and status mapping
- **Question:** How are history rows and status values of the tracker mapped during import?
- **Decision:** History rows are matched to applications by normalized company name; when a company has several applications, the user chooses in the preview. Status: Interesse → preparing, Beworben → applied, Gespräch → interview, Angebot → offer, Absage → rejected; unknown values are mapped by the user in the preview. Rows already imported (same company, title and application date) are skipped.
- **Reason:** The tracker links history only by company name; a preview avoids wrong assignments.

## 2026-12-10 – Data access in application services
- **Question:** How do application services in `JobTrail.Application` access the database without referencing Infrastructure?
- **Decision:** `JobTrail.Application` references the EF Core core package and defines `IJobTrailDbContext` (entity sets and `SaveChangesAsync`); the EF Core context in Infrastructure implements it. Services query with LINQ. No database provider in `Application`; the architecture test checks this.
- **Reason:** Simplest option that keeps the layer rule; repositories per aggregate would add code without a concrete need in a single-user tool.

## 2026-12-10 – Major version updates from Dependabot
- **Question:** How to handle Dependabot PRs for .NET 11 and TypeScript 7 (#33, #34, #37, #38), which fail or mix major versions?
- **Decision:** Stay on .NET 10 (LTS). Dependabot ignores major updates for `Microsoft.*`, `dotnet-ef`, the `mcr.microsoft.com/dotnet/*` images and `typescript`; minor, patch and security updates stay automatic. Major upgrades are planned as their own issue (e.g. the next LTS).
- **Reason:** Fits the plan (LTS, low maintenance) and avoids a steady stream of failing PRs. TypeScript majors depend on Angular support.

## 2026-12-10 – AI provider and structure
- **Question:** Which AI provider is used first, and how are further providers added?
- **Decision:** Claude (official `Anthropic` NuGet package) is the first provider. `JobTrail.Application` defines the provider-neutral `IAiProvider` (structured JSON answer for instructions, input and schema) and `IAiClient`; providers live in `JobTrail.Infrastructure/Ai`. Adding a provider means a new implementation plus one registration entry, nothing else. Default model is a small, cheap one (`claude-haiku-5-5`), configurable. Without an API key AI features are off.
- **Reason:** Claude is wanted now; the interface keeps the rest of the app independent of the provider.

## 2026-12-10 – Loading a posting from a link
- **Question:** Does the server fetch a posting page from a link, given the rule against scraping job portals?
- **Decision:** One fetch per user click, no following links, no retries. If it fails, the UI asks for the pasted text. Expected to work mostly on company career pages; the big portals usually block it, and the browser extension (step 4) covers them.
- **Reason:** Convenient where it works and within the rule; a single user-triggered fetch is not crawling.

## 2026-12-10 – What capture saves
- **Question:** Does capture always create an application?
- **Decision:** Capture saves a posting alone or a posting with an application (choice in the UI). Saved postings without application get their own list. A posting that is already known gets only a new sighting.
- **Reason:** Postings can be kept without cluttering the applications list; prepares the inbox of step 5.

## 2026-12-10 – AI log and activity log
- **Question:** What is logged about AI calls and other actions, and for how long?
- **Decision:** Every AI call is stored in full (instructions, input, response, model, duration, tokens, estimated cost, result, purpose and related record), never the API key. Entries are deleted after a configurable period (default 90 days); deleting all is possible. An activity log records data changes made in the app (what, which record, when) with its own page and filters, at the end of step 3. Technical server logs in the UI may follow later (#69).
- **Reason:** Makes AI behaviour traceable and keeps sensitive texts only for a limited time.

## 2026-12-11 – Browser extension popup flow
- **Question:** How much does the user review in the extension popup before saving?
- **Decision:** The popup shows the AI preview (`/api/capture/preview`) with editable main fields, then saves as posting alone or with application; afterwards a link opens the record in JobTrail.
- **Reason:** Matches the plan and reuses the existing capture endpoints; AI mistakes are caught before saving.

## 2026-12-11 – API token scopes and protection
- **Question:** What may a personal API token do, given that the MCP server (step 7) needs more than capture?
- **Decision:** Each token gets a scope on creation: `capture` (capture endpoints only, for the extension) or `full` (whole API, for MCP and scripts). No token may manage tokens or account settings; that needs the session cookie. Token values have the prefix `jt_` and 256 random bits, only the SHA-256 hash is stored, the value is shown once. Expiry defaults to one year in the UI, "never" is allowed; tokens can be revoked at any time and stay listed. Failed token attempts are rate-limited; creating and revoking are recorded in the activity log.
- **Reason:** A full token is available for MCP while a token stolen from the browser can only capture; more scopes (e.g. read-only) can be added without schema changes.

## 2026-12-11 – Browser support and extension tooling
- **Question:** Which browsers does the extension support first, and how is it built?
- **Decision:** Firefox is the main target; Chrome is built from the same code with its own manifest. Build with esbuild, tests with Vitest (both MIT).
- **Reason:** The owner uses Firefox; the MV3 differences are small enough for one code base.

## 2026-12-14 – Where the search profile lives
- **Question:** Are the search criteria for the worker configuration (`.env`) or data edited in the app?
- **Decision:** One search profile in the database, edited in the settings (search terms, location and radius, required and excluded words, free-text profile for the AI).
- **Reason:** The profile is refined often; changes take effect without a container restart.

## 2026-12-14 – Matching companies of fetched postings
- **Question:** How are companies of fetched postings matched, and what happens to uncertain matches?
- **Decision:** Only exact matches on the normalized name; otherwise a new company. Duplicates are fixed by hand: merge two companies with a field-by-field comparison (the merged name is kept as an alias for later matches), and move a posting to another existing company.
- **Reason:** Simple and predictable; suggestion handling for fuzzy matches can follow if duplicates become a nuisance.

## 2026-12-14 – Limiting AI scoring costs
- **Question:** How are the costs of scoring every new posting kept in check?
- **Decision:** A daily limit of scoring calls (default 50, configurable). Postings above the limit wait unscored; in the inbox I can score N more now or raise the limit for the current day only.
- **Reason:** Predictable costs without losing postings; manual override for busy days.

## 2026-12-14 – Inbox status of postings
- **Question:** Do worker suggestions get their own table, or do they share the posting model with captured postings?
- **Decision:** One status field on `JobPosting`: `New`, `Interesting`, `Dismissed`. Worker postings start as `New`; postings entered by hand, captured or imported are `Interesting`, and existing postings are migrated to `Interesting`. The saved postings list shows interesting postings without application. Capturing a posting marks it interesting again.
- **Reason:** One model and one place for sightings; matches the plan and the step 2 decision.

## 2026-12-14 – Job sources of step 5
- **Question:** Which job sources does step 5 include?
- **Decision:** Bundesagentur für Arbeit job search and Adzuna, each switchable on and off.
- **Reason:** Both have APIs; once the provider interface exists, each provider is little work.

## 2026-12-14 – Where AI scoring runs
- **Question:** Scoring new postings needs the AI key. Does it run in the worker (which then gets the key too), or in the app, triggered by the worker or as a background service?
- **Decision:** The worker gets the AI key and scores in a job `ScorePostings` (every 10 minutes). The manual override in the inbox ("score N more", "raise today's limit") is stored by the app in the database and picked up by the job on its next run.
- **Reason:** The worker is meant for background work; no internal endpoint between worker and app, and the app stays free of background load. The key is a runtime secret for both containers from the same `.env`.

## 2026-12-14 – Mailbox for job alert mails
- **Question:** Which mailbox does JobTrail read job alert mails from?
- **Decision:** A dedicated mailbox only for JobTrail. Alerts are subscribed there directly; alerts that stay on the personal address are forwarded by sender filter. JobTrail never gets the credentials of a personal mailbox. IMAP through MailKit (MIT).
- **Reason:** IMAP credentials give access to the whole mailbox; a dedicated mailbox keeps personal mail away from JobTrail and the AI.

## 2026-12-14 – Content of postings from alert mails
- **Question:** Alert mails contain only title, company, place, link and a few lines. Where does the full posting come from, without scraping job portals?
- **Decision:** The AI looks for the original posting on the web (Claude API web search, job portal domains blocked), checks that it is the same job and takes the full text. If nothing is found, the mail information stays and is checked for plausibility. Each posting shows its data state: research pending, details found, only source information, contradictory. "Research pending" is visibly different from "nothing found". Research also applies to Adzuna postings (shortened descriptions), not to the Bundesagentur (full text).
- **Reason:** Better scores without portal scraping; the data state shows at a glance whether a promising posting lacks information.

## 2026-12-14 – Handling of alert mails
- **Question:** Which mails go to the AI, and what happens to them afterwards?
- **Decision:** Only mails whose sender (or original sender of a forwarded mail) is on an editable allowlist go to the AI. Processed mails are moved to `JobTrail/Verarbeitet`, others to `JobTrail/Nicht erkannt`; JobTrail deletes nothing, the mail client can.
- **Reason:** Privacy and cost; moving keeps everything traceable.

## 2026-12-14 – Limits for mail extraction and research
- **Question:** How are the AI costs of mail extraction and web research kept in check?
- **Decision:** Each has its own daily limit (like scoring), manually overridable for the current day. Postings above the research limit are scored with the information they have and stay marked "research pending"; research can be started per posting.
- **Reason:** One mail call yields many postings and a research call costs more than a scoring call, so separate limits are clearer than one shared budget.

## 2026-12-14 – HTTPS behind a reverse proxy
- **Question:** Should JobTrail support running behind a reverse proxy that terminates HTTPS (forwarded headers, `Secure` cookie, HSTS)?
- **Decision:** Not now. The supported setup stays: home network or VPN (e.g. Tailscale). Support for a trusted proxy follows in step 10 (#141).
- **Reason:** With a VPN the traffic is already encrypted; the setting matters once others run JobTrail under their own domain.

## 2026-12-14 – Server log in the UI
- **Question:** How can warnings and errors of app and worker be seen without `docker logs`?
- **Decision:** Both processes write their warnings and errors (with message template and values) into a table in the SQLite database, through their own logger provider on `ILogger`. A page "Server-Protokoll" shows them with filters. Entries are kept 14 days, at most 5,000. No Serilog, no extra container.
- **Reason:** The code already logs structured messages through `ILogger`. A table survives restarts, collects both processes in one place and fits the AI log and activity history; it needs no new package and little memory.

## 2026-12-15 – Salary estimate
- **Question:** When does the AI estimate the salary of a posting?
- **Decision:** Only on click ("Gehalt schätzen" on the posting), no automatic estimate and no own daily limit. The model searches the web (job portals blocked, as in the research) and returns a yearly gross range in euros, a short reasoning and the pages used; the result is stored on the posting next to the advertised salary.
- **Reason:** A call with web search costs more than scoring, and most postings are dismissed anyway. An automatic estimate for interesting postings can be added later without rework.

## 2026-12-15 – Source of CV and guidance for cover letters
- **Question:** Master documents (CV upload) come in step 9. Where does the cover letter take the CV and the template from in step 7?
- **Decision:** Text fields in the settings: CV as text, guidance (salutation, length, tone, what to mention or avoid) and an optional sample letter. The draft is stored on the application, editable and copyable.
- **Reason:** Small and needs no PDF library; a template file can follow with the master documents in step 9.

## 2026-12-15 – MCP server
- **Question:** How is the MCP server connected, and what may a client do?
- **Decision:** HTTP endpoint `/mcp` in the Api (Streamable HTTP) with the official C# SDK `ModelContextProtocol` (Apache-2.0/MIT), authenticated with a personal API token. It offers reading and writing functions; every function, reading ones too, is switched on or off per token. New and existing tokens have none switched on.
- **Reason:** The user keeps full control over what each client can see and change; writing is what makes the server worth having (e.g. a history entry after writing a cover letter). Cloud connectors cannot reach a JobTrail behind a VPN; local clients and Claude Code can.

## 2026-12-16 – Entry point of reply drafting
- **Question:** Is a reply drafted from an application, or does the AI find the application from the pasted message?
- **Decision:** From the application only ("Antwort entwerfen" on the application page); the application is fixed, the AI does not match messages to applications.
- **Reason:** Certain assignment and little work. A separate page with AI matching can be added later.

## 2026-12-16 – Reply drafts are not stored
- **Question:** Is a reply draft stored, like the cover letter?
- **Decision:** No. The draft lives only in the page; completing it writes the reply text into the outgoing history entry.
- **Reason:** Replies are usually written in one go; storing drafts would need a new table or field without a clear gain.

## 2026-12-16 – When a reply is completed
- **Question:** When are the history entries for the incoming message and the reply created?
- **Decision:** The completion dialog (two checkboxes, both on; AI suggestions prefilled and editable) opens automatically after "Kopieren" or "Per Mail öffnen", and can also be opened by hand. Nothing is written without confirming the dialog.
- **Reason:** Copying or opening the mail is the moment the reply is (almost) sent; asking right then keeps the history complete without writing entries for replies that are never sent.

## 2026-12-16 – Limits and MCP for reply drafting
- **Question:** Does reply drafting get a daily limit or an MCP function?
- **Decision:** Neither. A draft runs only on click; an own AI client can already write history entries through the existing MCP functions.
- **Reason:** Keeps it simple; a combined MCP function can be added later if needed.

## 2026-12-16 – Where documents are stored
- **Question:** Where do master documents and application folders live?
- **Decision:** One documents folder chosen by the user (e.g. a shared folder on the NAS, mounted into the Api container), with the subfolders `Stammdokumente/` and `Bewerbungen/`. Without configuration it is `documents` inside the data directory. The database stays in the data directory.
- **Reason:** The user opens the application folders from the desktop over the network as before; one mount is simpler than two, and keeping the database apart keeps backups small.

## 2026-12-16 – Cover letter PDF
- **Question:** In which format does the cover letter go into a document package?
- **Decision:** As a PDF rendered by the app on the user's own template PDF (layout kept as background), with own fonts, signature, a check that the text fits on one page and metadata without traces of tools or AI. Library: PDFsharp (MIT). No faked creator/producer values.
- **Reason:** Matches the PDFs the user makes today; the same library also merges PDFs for a combined application file.

## 2026-12-16 – Combined application PDF
- **Question:** Should a package be able to merge its PDFs into one file?
- **Decision:** Yes, optional per package (cover letter first, then the selected PDFs).
- **Reason:** Needed for portals with a single upload field; PDFsharp is there anyway.

## 2026-12-16 – AI suggestions for documents
- **Question:** Should the AI suggest extra documents for a package from the posting?
- **Decision:** No. The user picks the documents; the app copies them into the application's folder, which is the record of what was sent.
- **Reason:** The user knows best what to attach; a copy per application gives a reliable file history.

## 2026-12-17 – PDF library: PdfPig instead of PDFsharp
- **Question:** PDFsharp is AGPL from version 6.5 on. Which library makes the cover letter PDF and the combined PDF?
- **Decision:** PdfPig 0.1.16 (Apache-2.0) for now, behind the interface `IPdfTemplateEngine`, so that it can be replaced. Replaces PDFsharp in the decisions of 2026-12-16. Alternative: PDFsharp pinned to 6.2.4, the last stable MIT version.
- **Reason:** Permissive license, actively maintained, leaves no tool name in the file. The layout logic does not know the library, so a change only touches one class.

## 2026-12-17 – Template of the cover letter PDF
- **Question:** Does the app need an InDesign file or a template without a title?
- **Decision:** No, the existing template PDF is used. A placeholder title named in the settings is taken out of the page before the real title is written.
- **Reason:** Same workflow as today. Tested with the real template (not in the repository).

## 2026-12-17 – Nightly backup
- **Question:** What does the nightly backup contain, where does it go and how long is it kept?
- **Decision:** Only the database, in a folder set in `.env` (default: `backups` inside the data folder), for 14 days (configurable).
- **Reason:** A running database cannot simply be copied, but documents are normal files that the NAS backup covers. A folder of its own can lie on another disk.

## 2026-12-17 – Setup wizard
- **Question:** A step-by-step wizard after the first login, or a checklist on the start page?
- **Decision:** Step by step, every step can be skipped, can be opened again later. Keys and mailbox access stay in `.env`; the wizard only shows whether they are set.
- **Reason:** Guides new users best and reuses the existing forms.

## 2026-12-17 – First release
- **Question:** Which version is the first real test made with, and when does the browser extension go to the stores?
- **Decision:** 0.9.0, then 1.0.0 after the test. The extension goes to the stores after the test. Career pages as a source and interview preparation also come later.
- **Reason:** The number shows that it is nearly complete but untested in daily use.

## 2026-12-18 – More interview stages
- **Question:** Are application statuses fixed or user-defined, and which interview stages are there?
- **Decision:** Fixed statuses. "Gespräch" becomes "Erstgespräch" (value `Interview` stays); new `TechnicalInterview` ("Fachinterview") and `FurtherInterview` ("Weiteres Gespräch", any later round). Interview stages go forward and may be skipped; every stage can go straight to offer, rejection or withdrawal.
- **Reason:** Covers the usual interview rounds with little work; user-defined statuses would be overkill for a single user.

## 2026-12-18 – Mailbox address in the settings
- **Question:** Where does the web app get the address of the JobTrail mailbox to show it for copying?
- **Decision:** The worker reports it with the status of its mailbox run: `JOBTRAIL_MAIL_IMAP_USER`, or the optional `JOBTRAIL_MAIL_ADDRESS`. Settings in `.env` are not editable from the app.
- **Reason:** One place to maintain the address; secrets and the container setup stay out of reach of the web app.

## 2026-12-18 – Place list for distances
- **Question:** How are postings without a distance from their source (alert mails) checked against the radius, and where do state and distance in the inbox come from?
- **Decision:** A place list for Germany from GeoNames (`cities500`, CC BY 4.0) is shipped with the app; JobTrail computes the straight-line distance to the nearest place of a posting. Postings that mention remote work are not filtered by place. Licenses that only require attribution are fine; GeoNames is credited in README, docs and the search profile settings.
- **Reason:** Exact and free of extra AI calls or external services; works for existing postings too.

## 2026-12-18 – Scoring and the radius
- **Question:** A posting far outside the radius and not fully remote got 72 points. Is that fixed in the free-text AI profile or in JobTrail?
- **Decision:** In JobTrail: the scoring prompt gets the computed distance and a rule: outside the radius and not fully remote means at most 39 points, with the distance named in the gaps. Hybrid or some home office days are not fully remote.
- **Reason:** Place and radius are already set in the search profile; the user should not have to repeat them for the AI.

## 2026-12-18 – UI overhaul
- **Question:** How should the web UI be reworked for usability, clarity and mobile use, and what is the start page?
- **Decision:** A new dashboard becomes the start page (open items, calendar with due next steps and appointments, new inbox hits); the applications list moves to `/applications`. Side navigation on desktop, bottom bar on mobile. Dark mode now, following the system with a manual switch. Accent colour: a pastel, slightly metallic blue. Material Symbols icons (Apache-2.0), served locally. Work split into issues #211–#220.
- **Reason:** The old toolbar and full-width forms were cluttered on desktop and unusable on phones; a dashboard shows what needs doing at a glance.

## 2026-12-19 – Archive and dismiss for postings
- **Question:** A posting opened from the inbox only offered "Archivieren", while the inbox offers "Aussortieren". Both hide the posting, but in different places. Which action belongs on the posting page?
- **Decision:** The posting page shows the actions that fit the posting: a posting still in the inbox (status New or Dismissed) gets "Interessant" and "Aussortieren" / "Zurück in die Inbox" like the inbox; saved postings (status Interesting, which includes postings with an application) and archived postings keep "Archivieren" / "Wiederherstellen". No change to the data model.
- **Reason:** Removes the confusion without a data migration; merging both concepts would change the schema.

## 2026-12-19 – Updates
- **Question:** Other Docker apps update themselves or through a button. Should JobTrail do that too?
- **Decision:** No self-update. The app asks GitHub at most once a day for the newest release and shows a hint with release notes and the update steps (dashboard; version line under *Einstellungen → System*); the hint can be hidden until the next version. The check can be switched off with `JOBTRAIL_UPDATE_CHECK=false`. The update itself stays outside the app (Container Manager or `docker compose`). No "back up now" button for now.
- **Reason:** A self-update needs access to Docker, which means control of the whole NAS; that contradicts the container hardening. Actual Budget and Plex in Docker work the same way: hint in the app, update from outside.

## 2026-12-21 – Alert mails through alias services, reading unrecognized mails again
- **Question:** XING alerts reached the mailbox through a Proton Pass alias, whose rewritten sender (`…@passmail.net`) failed the allowlist. How are such mails recognized, and how can mails that were already rejected be read again?
- **Decision:** Reverse aliases on configurable alias domains (default: the Proton Pass domains) count by the original sender they name. A button on the settings page asks the worker to read the mails in `JobTrail/Nicht erkannt` again; the request is stored in the database and a worker job checks for it every minute.
- **Reason:** Adding `passmail.net` to the allowlist would send every mail to any alias to the AI. The mailbox password stays with the worker only, so the web app cannot open the mailbox itself; a minute's delay is acceptable, the regular 30-minute run would feel too slow.
