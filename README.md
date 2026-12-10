# Shukatsu (JobTrail)

Shukatsu (就活, Japanese for "job hunting") is a self-hosted tool for finding job postings and tracking job applications. It runs as a small Docker Compose setup on a home server or NAS. Your data stays with you: no hosted backend, your own AI API key, your criteria as configuration.

> **Status:** early development (roadmap step 1, foundation). Not usable yet.

## Features (planned)

- Track applications, companies, contacts and history (replaces the spreadsheet)
- Collect job postings from several sources and rank them against your own criteria
- Keep the right documents with the right application
- Runs on low-end hardware (target: NAS with 2 GB RAM, x86-64)

See [docs/plan.md](docs/plan.md) for the roadmap and architecture.

## A note on job portals

JobTrail does not scrape job portals. The browser extension (planned) reads only the page you are looking at, and only when you click it. Some portals' terms of use forbid extensions that read their content; check the terms of the portals you use.

## Development

Requirements: .NET 10 SDK, Node.js (LTS), Docker (optional, for the compose setup), [gitleaks](https://github.com/gitleaks/gitleaks).

### Secret scanning

A pre-commit hook runs [gitleaks](https://github.com/gitleaks/gitleaks) on staged changes and blocks commits that contain secrets. Install the gitleaks binary (for example `winget install gitleaks`, `brew install gitleaks` or a release from GitHub), then enable the hook once per clone:

```sh
git config core.hooksPath .githooks
```

Details follow as the foundation is built.

## License

[GNU Affero General Public License v3.0](LICENSE)
