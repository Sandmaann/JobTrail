# Changelog

What changed in each version, and what you have to do when updating. How to update: [installation guide](docs/installation.md#update).

## Unreleased

- Distances for postings without one (e.g. from alert mails) from a GeoNames place list, so the radius filter applies to them; the inbox shows state, distance and remote share next to the place
- Scoring: postings outside the radius that are not fully remote get at most 39 points; alert mails also deliver the remote share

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
