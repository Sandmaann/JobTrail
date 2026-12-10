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
