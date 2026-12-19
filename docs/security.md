# Security

This page describes JobTrail's security model and the results of the security review (#78, December 2026). Each topic says what was checked and what the result was. Real problems have their own issue.

## Security model

- **One user.** JobTrail is a personal tool. There is exactly one account, created on first start. There are no roles and no sharing.
- **Home network only.** The app is meant to run on a home server or NAS and to be reached from the home network or through a VPN (for example Tailscale). Do not expose it to the internet: it has no protection against attacks at internet scale, such as distributed password guessing.
- **Your own keys.** The AI key, the mailbox password and the Adzuna key belong to you and stay in `.env` on your server.
- **Data stays with you.** Data leaves the server only for the services you configure: Anthropic for the AI features (including web search), the job sources, and your mailbox. In addition, the app asks GitHub once a day for the newest release (`api.github.com`, fixed address, only the running version in the User-Agent, no personal data); `JOBTRAIL_UPDATE_CHECK=false` turns this off. Nothing is installed automatically: no container has access to Docker.
- **MCP only with a token and per function.** The MCP server at `/mcp` accepts only personal API tokens, never the session cookie. Each token may use only the MCP functions ticked for it, reading ones included; a new token has none. What a connected AI program reads goes to that program's provider ([details](mcp.md)).

## Review results

| Area | Result |
|---|---|
| Login and session | ok |
| API tokens | ok |
| Browser extension | ok |
| CSRF and CORS | ok |
| Link fetch (SSRF) | ok (NAT64/6to4 gap fixed in #135) |
| CSV import | ok |
| AI input and output | ok, residual risk described |
| Alert mails and web research | ok, residual risk described |
| Secrets and logs | ok |
| HTTP headers | ok (added in #134) |
| HTTPS behind a reverse proxy | ok, optional (added in #141) |
| Docker | ok (hardened in #136) |
| Dependencies | ok, no known vulnerabilities |

### Login and session

- **Password:** at least 12 characters, no composition rules (NIST SP 800-63B). Stored by ASP.NET Core Identity as a salted PBKDF2 hash.
- **Lockout:** 15 minutes after 5 failed logins. As a side effect, someone on the network can lock you out for 15 minutes by guessing; this is acceptable in a home network.
- **First start:** until the account exists, anyone who can reach the app can create it. The setup endpoint accepts only one account, and parallel requests are serialized. Create the account right after the first start.
- **Session cookie** `jobtrail.auth`: `HttpOnly`, `SameSite=Strict`, encrypted with Data Protection keys in the data folder. It lasts 14 days and is renewed on use with "remember me"; otherwise it lasts until the browser closes. Logout deletes the cookie. Over plain HTTP the cookie is not marked `Secure`. That is intended on a home network; with HTTPS it is, see [HTTPS behind a reverse proxy](#https-behind-a-reverse-proxy).
- **Authorization:** every endpoint needs a signed-in user unless it opts out (health, setup, login, logout, the static app shell). Unknown `/api` paths are 404, not the app.

### API tokens

- **Value:** `jt_` followed by 32 random bytes. The `jt_` prefix makes leaked tokens easy to recognize. The value is shown once; only its SHA-256 hash is stored, which is enough for a random value of this length.
- **Scopes:**
  - *Erfassung* can only capture postings.
  - *Voller Zugriff* can use the whole API except token management and the account. These always need the session cookie, so a token cannot create more tokens.
- **Expiry and revocation:** tokens have an optional expiry date and can be revoked; both take effect on the next request. The last use is recorded.
- **Failed attempts:** after 10 failed attempts in 5 minutes, a client address is blocked for the rest of the window (429). Rejected tokens are logged without their value.

### Browser extension

- **Permissions:** `activeTab`, `scripting` and `storage`. The host permission for your own server is requested at runtime for that one origin; there is no access to other sites.
- **Reading pages:** only the active tab, and only on click. The script that reads the page has no imports and returns only the text and structured posting data.
- **Token storage:** in the extension's local storage, never in sync storage. The options page warns when the token would travel unencrypted to a server outside the local network.
- **Messages:** none between scripts; the popup talks only to your server.

### CSRF and CORS

- **CSRF:** the session cookie is `SameSite=Strict`, so browsers do not send it with requests started by other sites. All changing endpoints take JSON, which a cross-site form cannot send without a CORS preflight.
- **CORS:** none is configured, so browsers allow only same-origin requests. The extension does not need CORS: it has a host permission and sends a bearer token, not the cookie.

### Link fetch (SSRF)

When you capture a posting by link, the server loads that page. It only loads http and https links. It only connects to public addresses, and checks this on every connection, including after redirects. It does not use a proxy. It follows at most 5 redirects, waits at most 15 seconds and reads at most 3 MB. Only HTML is accepted, without cookies and without retries.

IPv6 addresses that embed an IPv4 address (NAT64 `64:ff9b::/96`, 6to4 `2002::/16`, IPv4-compatible `::/96`) are judged by the IPv4 address inside. The local-use NAT64 prefix `64:ff9b:1::/48` and the documentation range `2001:db8::/32` are refused. (Fixed in #135; before, a link could reach the home network through a NAT64 gateway.)

### CSV import

The import reads the uploaded text in memory and shows a preview before anything is saved. Values are stored as text and shown escaped, so there are no formulas and no HTML. The request size is limited by the server's default of 30 MB.

### AI input and output (prompt injection)

Posting texts, web pages and alert mails come from others and can contain instructions aimed at the AI ("ignore your task and …"). The design limits what such text can do:

- **Fixed output format:** the AI returns only JSON in a fixed schema. Its values are stored as text and shown escaped by Angular. Links must be http or https, and Angular sanitizes them again.
- **No tools that act:** extraction and scoring have no tools. Only the research has web search and web fetch, limited to 5 uses and blocked for job portals.
- **No personal data in the research:** the research prompt contains only the posting, not your profile. A manipulated page can therefore steer the research, but it cannot make the AI send your data anywhere.
- **Residual risk:** a manipulated posting can get a better score or a wrong summary than it deserves. The score is a hint, not a decision.

### Alert mails and web research

- **Mailbox:** a mailbox of its own, never your personal one. Only the worker gets the IMAP password, and only TLS or STARTTLS connections are allowed. JobTrail never deletes mails.
- **Sender allowlist:** the allowlist decides what goes to the AI. It is a filter, not a security boundary: forwarded headers can be faked. Keep the mailbox address to yourself. The worst a faked mail can do is put postings into the inbox and use AI calls within the daily limit.
- **Costs:** every kind of AI work has a daily limit, and failed calls count, so a loop or an attacker cannot cause unlimited costs.
- See [alert-mails.md](alert-mails.md#privacy) for what the AI sees.

### Secrets and logs

- **Where secrets live:** only in environment variables from `.env`, never in the repository. gitleaks runs as a pre-commit hook and in CI.
- **Who gets which secret:** the app gets the AI key. The worker gets the AI key, the IMAP password and the Adzuna key.
- **Logs:** structured messages without secrets, tokens, passwords, mail content or personal data (checked: no log message has such fields).
- **Server log:** app and worker store their warnings and errors in the database, shown under *Einstellungen → System → Server-Protokoll*. Each entry has the message, its template, the values of its placeholders and, if there was one, the exception with its stack trace. The same rule applies as for the console: no secrets and no personal data in log messages. Entries are deleted after 14 days (`JOBTRAIL_SERVER_LOG_RETENTION_DAYS`), at most 5,000 are kept (`JOBTRAIL_SERVER_LOG_MAX_ENTRIES`), and you can empty the log at any time. Entity Framework's own messages are not stored, so a failing save cannot log about itself in a loop.
- **AI log:** it stores what was sent to the AI and what came back. That includes posting texts, alert mail texts and your search profile. Entries are deleted after 90 days (`JOBTRAIL_AI_LOG_RETENTION_DAYS`), and you can delete the log at any time. The activity history keeps entries for 365 days.

### HTTP headers

Every response carries:

- `Content-Security-Policy`: everything only from the app's own origin. Scripts come only from files; the production build turns off critical CSS inlining, so `index.html` has no inline script. Inline styles are allowed, because Angular and Angular Material add them at runtime. `frame-ancestors 'none'`, `object-src 'none'`, `base-uri 'self'` and `form-action 'self'` are set too.
- `X-Frame-Options: DENY`, for older browsers: no page may show the app in a frame (clickjacking).
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: no-referrer`: links to postings do not tell the employer's site where you came from.

(Added in #134; before, none of these headers were sent.)

### HTTPS behind a reverse proxy

The app itself speaks plain HTTP. In a home network or within a VPN such as Tailscale, which encrypts the traffic, you need nothing else. If you put a reverse proxy with HTTPS in front, tell JobTrail its address in `.env`:

```sh
JOBTRAIL_TRUSTED_PROXY=172.18.0.0/16
```

Several addresses or networks are separated by commas. JobTrail then reads `X-Forwarded-For` and `X-Forwarded-Proto`, but only on requests from there. From anyone else the headers are ignored, so nobody can pretend to be another client. With HTTPS at the proxy:

- the session cookie is marked `Secure`
- HSTS is sent (180 days, only for this host name): after the first visit, the browser uses only HTTPS for it
- failed token attempts are counted per real client, not for the proxy as a whole

**Which address?** It is the address from which the proxy reaches the JobTrail container, not its public one:

- **Proxy as a container in the same Docker network:** the network, shown by `docker network inspect jobtrail_default` as `Subnet`.
- **Proxy on the NAS itself** (for example the one built into Synology DSM): usually the gateway of that network, also shown there.

Trust only what is needed. And close the direct way past the proxy: with the proxy on the NAS itself, `JOBTRAIL_PORT=127.0.0.1:8080` makes the port reachable only from the NAS.

Example for [Caddy](https://caddyserver.com), which gets the certificate by itself and sets both headers:

```text
jobtrail.example.org {
    reverse_proxy 127.0.0.1:8080
}
```

HTTPS alone does not make JobTrail fit for the open internet, see [Security model](#security-model). Keep it behind a VPN.

### Docker

- **Images:** built in CI; app and worker run as the non-root user `1654` (or `JOBTRAIL_UID`).
- **Origin and contents:** every published image carries an SBOM (list of all packages in it) and a build provenance, and GitHub signs an attestation that the image was built by the `Publish images` workflow of this repository from a certain commit. The SBOMs are also attached to each release. To check an image before you use it (with the [GitHub CLI](https://cli.github.com)):

  ```sh
  gh attestation verify oci://ghcr.io/sandmaann/jobtrail-app:0.9.3 --repo Sandmaann/JobTrail
  ```

  The same for `jobtrail-worker`. The check fails for an image that was not built there.
- **Network:** only the app port is published; the worker's health port stays inside its container.
- **Data and memory:** both containers share only the data folder and have memory limits. Only the app gets the documents folder and only the worker gets the backup folder, unless they lie inside the data folder (the default).
- **Hardening:** both containers have a read-only root file system; temporary files go to a 64 MB `tmpfs` in memory. They run without any Linux capabilities (`cap_drop: ALL`) and with `no-new-privileges`. Code that took over a container could not change the image or gain rights. (Added in #136.)

### Dependencies

- **Known vulnerabilities:** every CI run checks the shipped dependencies: `dotnet list package --vulnerable --include-transitive` for the projects in `src/`, and `npm audit --omit=dev --audit-level=high` for `web/` and `extension/`. A vulnerability rated high or critical fails the build.
- **Dependency review:** in pull requests, GitHub's dependency review checks every added or changed dependency: known vulnerabilities rated high or critical in runtime dependencies, and the license against the allowlist in `.github/dependency-review-config.yml`. Exceptions are listed there with their reason (only `lightningcss`, MPL-2.0, a build tool that is not shipped).
- **Ongoing:** Dependabot opens update PRs weekly for NuGet, both npm projects, the GitHub Actions and the Docker base images. CI restores NuGet packages in locked mode and npm packages with `npm ci`. GitHub Actions are pinned to full commit SHAs, so a moved tag cannot change what runs.
- **Install scripts:** npm runs install scripts of dependencies only when `allowScripts` in `package.json` allows them; `strict-allow-scripts` in `.npmrc` makes a new package with an install script fail the install until it is reviewed. Today no dependency may run one (esbuild, lmdb and the others work without). CI checks that its npm supports the policy.
- **Waiting period:** Dependabot proposes a new version only after it has been out for 5 days; hijacked package versions are usually found and removed within that time. Security updates are not delayed.
- **Base images:** pinned by digest in the Dockerfiles; Dependabot updates tag and digest together. The runtime stage runs `apk upgrade`, so the images get Alpine's security fixes even before Microsoft updates its base image.
- **Image scan:** Grype (Anchore) scans both images in every CI run and the published images every Monday. Vulnerabilities rated high or critical that have a fix fail the run. (Not trivy-action: its version tags were hijacked in March 2026.)
- **Licenses:** only permissive licenses (see `CLAUDE.md`); licenses that only require attribution are allowed. The page *Einstellungen → System → Open-Source-Lizenzen* lists every package of app, worker and web app with version and license; the list is generated during the image build (`scripts/third-party-licenses.cs`, `web/scripts/third-party-licenses.mjs`).

## Reporting a problem

This is a personal project. If you find a security problem, please open a GitHub security advisory in the repository instead of a public issue.
