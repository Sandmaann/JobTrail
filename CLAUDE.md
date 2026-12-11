# CLAUDE.md – JobTrail

Self-hosted job search and application tracker (display name "Shukatsu"). Roadmap and architecture: `docs/plan.md`. Read it before planning any work.

## Language

- Talk to me in German.
- Code, identifiers, comments, commit messages, issues, PRs and docs in English.
- UI text in German first; keep strings in one place so i18n can be added later.

## Stack

- .NET 10, ASP.NET Core, EF Core with SQLite
- Angular (standalone components, signals, Angular Material, strict TypeScript)
- Browser extension: TypeScript, Manifest V3
- xUnit for backend tests; Angular's default test setup for the frontend
- Docker Compose for deployment, images on GitHub Container Registry

## Commands

Run from the repository root unless noted.

- Build: `dotnet build`
- Test: `dotnet test` (xunit.v3 on Microsoft Testing Platform; one project: `dotnet test --project tests/JobTrail.Api.Tests`)
- Format check / fix: `dotnet format --verify-no-changes` / `dotnet format`
- Locked restore (as CI): `dotnet restore --locked-mode`
- Run Api (http://localhost:5118, data in `./data`): `dotnet run --project src/JobTrail.Api`
- Run Worker (health on http://localhost:8081/health): `dotnet run --project src/JobTrail.Worker`
- Add migration: `dotnet tool restore`, then `dotnet ef migrations add <Name> -p src/JobTrail.Infrastructure -s src/JobTrail.Infrastructure -o Persistence/Migrations`
- OpenAPI document: written to `openapi/jobtrail.json` by `dotnet build`; commit it
- Web (in `web/`): `npm ci`, `npm start` (dev server, proxies `/api` and `/health` to the Api), `npm test`, `npm run lint`, `npm run format:check` / `npm run format`, `npm run build` (output to `src/JobTrail.Api/wwwroot`)
- Extension (in `extension/`): `npm ci`, `npm run build` (Firefox and Chrome into `dist/<browser>`), `npm run watch`, `npm test`, `npm run lint`, `npm run format:check` / `npm run format`, `npm run generate:api` after the OpenAPI document changed
- Generate API client (in `web/`, after the OpenAPI document changed): `npm run generate:api`
- Secret scan hook (once per clone): `git config core.hooksPath .githooks`
- Docker (in `deploy/`): local build and run `docker compose -f docker-compose.yml -f docker-compose.build.yml up --build`; NAS `docker compose up -d` with `.env` from `.env.example`

## Working mode: autonomous

This project runs in the background. Work independently and keep going; I check in from time to time.

- I approve the plan for each roadmap step (issues with acceptance criteria). After that, work through the issues on your own, in a sensible order, without waiting for me between issues.
- Keep the GitHub Project up to date (status of each issue), so I can see progress without asking.

## Questions and decisions

**Rule: for important and semi-important unclear points, ask me instead of making assumptions.** Only decide on your own when the point is minor.

- **Important / semi-important – ask:** anything that affects behaviour visible to me, the domain model or database schema, the API contract, architecture or project structure, security or privacy, dependencies on external services, scope of an issue, or anything that would take more than a little work to change later. If the plan or issue is ambiguous on such a point, it counts as unclear.
- **Minor – decide yourself:** naming of internals, file layout within the agreed structure, implementation details hidden behind an interface, test structure, formatting. Note these briefly in the PR, no need to log them.
- **In doubt, treat it as semi-important and ask.**

How to ask – always in this format, in German:

1. **Problem:** what is unclear and why it matters, in two or three sentences.
2. **Options:** two or three options, each with a short explanation of why it would be a sensible choice and what it costs.
3. **Recommendation:** which option you suggest and why.

Where to ask:
- If I am in the session: ask directly.
- If I am not: post the question as a comment on the issue, add the label `needs-decision`, and continue with another issue that is not affected. Do not build on an assumption in the meantime.

Once I have answered, record the decision in `docs/decisions.md` (date, question, decision, reason; one entry per decision).

`docs/decisions.md` is a short decision log: date, question, decision, reason, one entry per decision.

## Workflow

- Work is driven by GitHub issues. One branch per issue: `feat/<issue>-<short-name>`, `fix/…`, `chore/…`.
- For larger issues, write a short plan into the issue as a comment before coding; no need to wait for my OK.
- Small steps. Each step builds and all tests pass before the next one.
- Tests come with every change (write them first where it makes sense). A fix gets a test that fails without the fix.
- Before every commit: build, all tests, lint and format check.
- Conventional Commits (`feat:`, `fix:`, `chore:`, `docs:`, `test:`, `refactor:`), reference the issue (`#12`).
- Never push to `main`. Open a PR per issue with a summary, test notes and the minor decisions you made.
- When CI is green and the acceptance criteria are met, squash-merge the PR yourself. I review afterwards and open follow-up issues if needed.
- Exception: PRs that touch the "Ask before" list below stay open until I merge them.
- Use `gh` for issues, PRs, labels and the GitHub Project "JobTrail".

## Architecture rules

- Dependencies point inward: `Domain` ← `Application` ← `Infrastructure`. `Api` and `Worker` are composition roots.
- `Domain` has no dependencies on other projects or frameworks.
- Application logic in plain application services with interfaces. No MediatR, no extra abstractions without a concrete need.
- EF Core configurations and migrations live in `Infrastructure`.
- The OpenAPI document is the API contract. The generated TypeScript clients are never edited by hand.
- Keep it simple: this is a single-user tool. Prefer the straightforward solution and say so when something would be overkill.

## Code conventions

- C#: nullable enabled, warnings as errors, file-scoped namespaces, `CancellationToken` on async APIs, `Async` suffix.
- Configuration via the options pattern with validation on startup.
- Logging with `ILogger` and structured messages; never log secrets or personal data.
- Angular: standalone components, signals for state, typed reactive forms, no `any`.

## Privacy and security

- No real personal data in the repo: no real names, companies, emails, CVs or job applications. Use invented sample data.
- No secrets in the repo. Configuration examples go into `.env.example`. gitleaks runs as pre-commit hook.
- Secrets at runtime only via environment variables.
- No automated scraping of job portals. The browser extension reads only the active tab on user click.

## Dependencies

- Only permissive licenses (MIT, Apache-2.0, BSD). No commercial or "community license" libraries (e.g. no Syncfusion, no MediatR 13+).
- Small, well-known, maintained helper packages with a permissive license are fine without asking (e.g. a test helper). List them with their license in the PR.
- Ask for anything that shapes the architecture or is large, little-known or of unclear license (e.g. a UI component library, an ORM add-on, a PDF library).

## Runtime constraints

- Target: NAS with 2 GB RAM, x86-64. Keep memory low: workstation GC, memory limits in compose, no extra containers without need.
- Images are built in CI, never on the NAS.

## Ask before (blocking, PR stays open for me)

- Database schema changes that need a data migration once step 2 is in daily use
- Changes to CI, release or Docker setup that are not part of the current issue
- Changing the approved scope of a roadmap step
- Deleting or rewriting history (force push, deleting branches other than merged feature branches)
- Anything that touches files outside the repo or real personal data
