# Shukatsu (JobTrail)

Shukatsu (就活, Japanese for "job hunting") is a self-hosted tool for finding job postings and tracking job applications. It runs as a small Docker Compose setup on a home server or NAS. Your data stays with you: no hosted backend, your own AI API key, your criteria as configuration.

> **Status:** version 0.9.3, for a test in daily use. What is in it: [CHANGELOG.md](CHANGELOG.md). What comes next: [roadmap](docs/plan.md#roadmap).

## About this project and AI

Most of the code in this repository was written by an AI coding agent (Claude Code). I did this deliberately and want to be open about it. I was curious how far an AI gets on a real, complete application when nobody watches over every step, and this tool is small enough to try it.

I wrote the plan and the architecture ([docs/plan.md](docs/plan.md)) and a set of working rules for the agent ([CLAUDE.md](CLAUDE.md)). They cover things like tests with every change, CI checks, and how to handle security and personal data. Whenever a question affects the behaviour, the data model or the architecture, the agent has to ask me rather than guess. My answers are kept in [docs/decisions.md](docs/decisions.md).

Day to day, the agent works through the issues by itself. It opens pull requests and merges them once CI passes. I look at the result afterwards and open new issues where something needs to change. So the code, the tests and most of the documentation come from the agent, while the direction and the decisions come from me.

## Features

- Track applications, companies, contacts and history (replaces the spreadsheet)
- Capture postings from any page with AI, by URL, text or the browser extension
- Fetch postings from the Bundesagentur für Arbeit and Adzuna, filter them and score them with AI against your search profile, in one inbox ([how it works](docs/job-sources.md))
- Read job alert mails from a mailbox of its own, look up the original postings on employers' websites and mark how complete each posting is ([how it works](docs/alert-mails.md))
- Estimate the salary of a posting and draft cover letters from your CV, both on click ([how it works](docs/ai-extras.md))
- Let your own AI program (e.g. Claude Code) read and, if you allow it, update your data through an MCP server, with permissions per function and token ([setup](docs/mcp.md))
- Draft replies to messages about an application and record message and reply in its history in one step ([how it works](docs/ai-extras.md#replies))
- Keep your CV, references and certificates, make the cover letter a PDF in your own layout, and put the documents of each application into a folder of its own, also as one PDF or ZIP ([how it works](docs/documents.md))
- Runs on low-end hardware (target: NAS with 2 GB RAM, x86-64)

See [docs/plan.md](docs/plan.md) for the roadmap and architecture.

## Screenshots

All data in the screenshots is invented sample data.

| Overview (light) | Overview (dark) |
| --- | --- |
| ![Overview with open items, inbox and calendar](docs/screenshots/dashboard-light.png) | ![Overview in dark mode](docs/screenshots/dashboard-dark.png) |
| **Inbox** | **Applications** |
| ![Inbox with scores, place and remote chips](docs/screenshots/inbox-light.png) | ![Applications list in dark mode](docs/screenshots/applications-dark.png) |
| **Application detail** | **Phone** |
| ![Application detail in two columns](docs/screenshots/application-detail-light.png) | ![Overview on a phone](docs/screenshots/mobile-dashboard-dark.png) ![Inbox on a phone](docs/screenshots/mobile-inbox-light.png) |

## A note on job portals

JobTrail does not scrape job portals. The worker only uses the interfaces the job sources offer for this, at a low rate, for your own search ([details](docs/job-sources.md#terms-of-use-and-scraping)). The [browser extension](extension/README.md) reads only the page you are looking at, and only when you click it. Some portals' terms of use forbid extensions that read their content; check the terms of the portals you use.

## Development

Requirements: .NET 10 SDK, Node.js (LTS), Docker (optional, for the compose setup), [gitleaks](https://github.com/gitleaks/gitleaks).

### Secret scanning

A pre-commit hook runs [gitleaks](https://github.com/gitleaks/gitleaks) on staged changes and blocks commits that contain secrets. Install the gitleaks binary (for example `winget install gitleaks`, `brew install gitleaks` or a release from GitHub), then enable the hook once per clone:

```sh
git config core.hooksPath .githooks
```

### Getting started

```sh
git config core.hooksPath .githooks
dotnet tool restore
dotnet build && dotnet test

# terminal 1: API on http://localhost:5118 (database in ./data)
dotnet run --project src/JobTrail.Api

# terminal 2: web app on http://localhost:4200
cd web && npm ci && npm start
```

On first start the web app asks you to create the user (setup page). To try the AI features locally, set the API key only in your environment, e.g. `Ai__Claude__ApiKey=<key>` before `dotnet run` (never in `appsettings*.json`). The worker is optional for development: `dotnet run --project src/JobTrail.Worker`.

The OpenAPI document `openapi/jobtrail.json` is the API contract. It is regenerated by `dotnet build`; after a change run `npm run generate:api` in `web/` and commit both.

## Running on a NAS

Requirements: Docker with Compose, x86-64, about 650 MB RAM for both containers.

**[Installation guide](docs/installation.md)**: step by step, no Docker experience needed, with update, backup and common problems. On a Synology NAS: **[Synology guide](docs/install-synology.md)**, all in the web interface, without SSH.

In short, for those who know Docker: take `docker-compose.yml` and `env.example` (as `.env`) from the [latest release](https://github.com/Sandmaann/JobTrail/releases/latest), set user/group IDs and folders, create the folders, run `docker compose up -d`, open `http://<nas>:8080` and create the user. A setup wizard does the rest.

The app is meant for your home network. Do not expose it to the internet; use a VPN (for example Tailscale) for remote access.

## Security

JobTrail is built for one person on a home network:

- There is one account, created right after the first start.
- It is reachable only from the home network or through a VPN.
- Secrets live only in `.env` on your server.
- Data goes out only to the services you configure: Anthropic, the job sources and your alert mailbox. An AI program you connect to the MCP server sends what it reads to its own provider.

What was checked and what the results are: [docs/security.md](docs/security.md).

## License

[GNU Affero General Public License v3.0](LICENSE)

Place data: [GeoNames](https://www.geonames.org), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) (see [job sources](docs/job-sources.md#places-and-distances)).
