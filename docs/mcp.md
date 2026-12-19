# MCP server

JobTrail has an MCP server (Model Context Protocol). With it, an AI program of your own, for example Claude Code or Claude Desktop, can read your postings, companies and applications and, if you allow it, change them: write a history entry after a call, sort the inbox, or save a posting it found for you.

## What it offers

Each function is switched on or off per API token. A new token has none switched on.

| Function | Tool name | What it does |
|---|---|---|
| **Reading** | | |
| Stellen suchen | `search_postings` | Postings by words in title, company, place and text; status, archived, paging |
| Stelle lesen | `get_posting` | One posting with text, score, salary estimate and where it was found |
| Inbox lesen | `list_inbox` | New postings that are not sorted yet, best score first |
| Firmen suchen | `search_companies` | Companies by name |
| Firma lesen | `get_company` | One company with contacts, postings and applications |
| Bewerbungen auflisten | `list_applications` | Applications with status, dates and next step |
| Bewerbung mit Verlauf lesen | `get_application` | One application with its posting and full history |
| Suchprofil lesen | `get_search_profile` | Search terms, place, filter words and the profile text |
| **Changing** | | |
| Verlaufseintrag anlegen | `add_history_entry` | Adds a mail, call, interview … to an application's history, with next step |
| Status einer Bewerbung ändern | `change_application_status` | Follows the same status rules as the app |
| Stelle als interessant markieren oder verwerfen | `change_posting_status` | New, Interesting or Dismissed |
| Stelle erfassen | `capture_posting` | Saves a posting as interesting, like capturing it in the app |

Lists return at most 50 entries per call (with the total, for paging). Texts longer than 8,000 characters are cut. Changes go through the same rules as in the app and appear in the activity history.

`capture_posting` takes the fields of the posting (company, title, place, text, link) from the AI program. JobTrail neither opens the link nor calls its own AI for it.

## Create a token

1. *Einstellungen → Zugang und Tokens → API-Tokens*: enter a name (e.g. "Claude Code"), choose the validity.
2. Under *MCP-Funktionen*, tick what the program may do. *Alles lesen* ticks all reading functions; tick changing functions only where you want them.
3. *Token erstellen* and copy the token right away; it is shown only once.

You can change the functions of a token later with *MCP-Rechte* in the token list. Revoke a token you no longer use.

The scope of the token (*Erfassung* or *Voller Zugriff*) does not matter for MCP; only the ticked functions do. *Erfassung* is enough and keeps the rest of the API closed to this token.

## Connect a program

The server is at `http://<nas>:<port>/mcp` (Streamable HTTP), e.g. `http://nas.local:8080/mcp`. Every request needs the header `Authorization: Bearer <token>`. The session cookie of the web app does not work there.

### Claude Code

```sh
claude mcp add --transport http jobtrail http://nas.local:8080/mcp --header "Authorization: Bearer jt_…"
```

`claude mcp list` shows whether the connection works. In a session, ask for example "Welche Stellen in meiner Inbox passen am besten?".

### Claude Desktop and other desktop programs

Desktop programs that only start local MCP servers can reach JobTrail through a local bridge such as [`mcp-remote`](https://www.npmjs.com/package/mcp-remote) (needs Node.js). Example for `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "jobtrail": {
      "command": "npx",
      "args": ["mcp-remote", "http://nas.local:8080/mcp", "--allow-http", "--header", "Authorization:${JOBTRAIL_AUTH}"],
      "env": { "JOBTRAIL_AUTH": "Bearer jt_…" }
    }
  }
}
```

`--allow-http` is needed because JobTrail runs without HTTPS in the home network. The token stays on your computer in this file; keep the file private.

### Cloud connectors do not work

Connectors that you add on claude.ai or in other web apps are called from the provider's servers, not from your computer. They cannot reach a JobTrail at home or behind a VPN. Use a program on your computer (above) instead. JobTrail is not meant to be reachable from the internet.

## Privacy

What a program reads through MCP goes to the AI provider of that program, under its terms, just like text you paste into a chat. Allow only the functions you need. Postings, companies and applications may contain names and contact details of people; `get_company` returns the contacts of a company.

Each call is logged on the server with tool and token name, without content. The token list shows when a token was last used.
