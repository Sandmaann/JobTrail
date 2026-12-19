# Installation guide

This guide sets up JobTrail on a NAS or home server, step by step. You do not need to know Docker. Plan about 30 minutes.

**Synology NAS:** the [Synology guide](install-synology.md) does everything in the web interface of the NAS, without SSH, and makes updates a few clicks.

1. [What you need](#1-what-you-need)
2. [Create the folders](#2-create-the-folders)
3. [Get the two files](#3-get-the-two-files)
4. [Fill in `.env`](#4-fill-in-env)
5. [Start JobTrail](#5-start-jobtrail)
6. [First login and setup](#6-first-login-and-setup)
7. [Browser extension](#7-browser-extension)

Later: [Update](#update) · [Backup and restore](#backup-and-restore) · [Access from outside](#access-from-outside) · [Common problems](#common-problems) · [Remove JobTrail](#remove-jobtrail)

## 1. What you need

- **A NAS or a Linux computer that is always on**, with an Intel or AMD processor (x86-64) and about 650 MB of free memory. Devices with an ARM processor, such as a Raspberry Pi, do not work.
- **Docker with Compose.** Docker runs programs in closed-off containers. On a NAS you install it from the app store of the NAS: *Container Manager* on Synology, *Container Station* on QNAP. On Linux, follow the [Docker instructions](https://docs.docker.com/engine/install/).
- **Access by SSH**, a text window in which you type commands on the NAS. Switch it on in the settings of the NAS (Synology: *Control Panel → Terminal & SNMP*). On your computer, open a terminal (Windows: *Terminal* or *PowerShell*) and connect with your NAS user and the address of the NAS:

  ```sh
  ssh erika@192.168.1.20
  ```

  You can switch SSH off again when you are done.

Optional, can be added at any time:

| What | For | Cost |
| --- | --- | --- |
| API key from [Anthropic](https://console.anthropic.com) | All AI features: reading postings, scoring, drafts | Per use; limits per day are preset |
| A mailbox only for JobTrail | Postings from job alert mails ([details](alert-mails.md)) | Depends on the provider |
| Key from [Adzuna](https://developer.adzuna.com) | A second job source ([details](job-sources.md)) | Free for personal use |

Without any of them you can track applications, manage documents and fetch postings from the Bundesagentur für Arbeit.

## 2. Create the folders

JobTrail needs a folder for itself. In it are the two files from step 3 and the folder `data` with the database. The example uses `/volume1/docker/jobtrail`, which is typical for Synology; on other systems choose your own path, for example `/srv/jobtrail`.

```sh
mkdir -p /volume1/docker/jobtrail/data
cd /volume1/docker/jobtrail
```

If you get "Permission denied", put `sudo` in front of `mkdir` and enter your password.

Your documents are best kept in a shared folder, so that you can open them from your computer. Create it in the settings of the NAS, for example `JobTrail-Dokumente`, and give access only to your own user. Its path on a Synology NAS is then `/volume1/JobTrail-Dokumente` ([other systems](documents.md#choose-the-folder)).

> Create all folders **before** the first start. If one is missing, Docker creates it for the administrator, and JobTrail cannot write to it.

Now find out the numbers of your NAS user:

```sh
id
```

The output starts with something like `uid=1026(erika) gid=100(users)`. Note both numbers. Then make sure that the folders belong to this user:

```sh
sudo chown -R 1026:100 /volume1/docker/jobtrail /volume1/JobTrail-Dokumente
```

Use your own numbers and paths. `chown -R` changes the owner of everything inside, so name only folders that you created for JobTrail.

## 3. Get the two files

In the JobTrail folder (`cd /volume1/docker/jobtrail`):

```sh
curl -fLO https://github.com/Sandmaann/JobTrail/releases/latest/download/docker-compose.yml
curl -fL -o .env https://github.com/Sandmaann/JobTrail/releases/latest/download/env.example
chmod 600 .env
```

- `docker-compose.yml` describes the two containers. You do not have to change it.
- `.env` contains your settings and, if you enter them, your keys. The last command makes it readable only for you. Never share this file.

The name `.env` starts with a dot, so many programs hide it. `ls -a` shows it.

## 4. Fill in `.env`

Open the file with a text editor, for example `nano .env` (save with Ctrl+O and Enter, close with Ctrl+X). If `nano` is missing, use `vi` or the text editor of the NAS.

Set these lines, with your own values:

```sh
JOBTRAIL_UID=1026
JOBTRAIL_GID=100
JOBTRAIL_DOCUMENTS_DIR=/volume1/JobTrail-Dokumente
```

Everything else can stay as it is. Worth a look:

| Setting | When to change it |
| --- | --- |
| `JOBTRAIL_PORT` | Another program already uses port 8080 |
| `JOBTRAIL_BACKUP_DIR` | You have a second disk for the nightly backups |
| `JOBTRAIL_BACKUP_CRON` | The NAS is off at 3:15 at night |
| `JOBTRAIL_AI_CLAUDE_API_KEY` | You want the AI features |
| `JOBTRAIL_MAIL_IMAP_HOST`, `_USER`, `_PASSWORD` | You have a mailbox for job alerts |
| `JOBTRAIL_SOURCES_ADZUNA_APP_ID`, `_APP_KEY` | You have a key from Adzuna |

If a password contains `$`, `#` or spaces, put it in single quotes: `JOBTRAIL_MAIL_IMAP_PASSWORD='pa$$ word'`.

## 5. Start JobTrail

```sh
sudo docker compose up -d
```

The first start downloads up to 200 MB and takes a few minutes. Then check:

```sh
sudo docker compose ps
```

After about a minute, `app` and `worker` should both show `healthy`. If not, see [Common problems](#common-problems).

JobTrail now starts by itself whenever the NAS starts.

## 6. First login and setup

1. On your computer, open `http://192.168.1.20:8080`, with the address of your NAS and your port.
2. Create your account **right away**. Until it exists, anyone in your network could create it. There is only this one account. Keep the password in a password manager: it cannot be reset in the app.
3. The setup then leads you through search profile, CV, documents, cover letter layout, network path and browser extension. You can skip every step and open the setup again later under *Einstellungen → System → Einrichtung öffnen*.

The first page of the setup shows whether AI, mailbox and Adzuna are set up. If you change `.env` later, run `sudo docker compose up -d` again so that the change takes effect.

JobTrail fetches postings at 7, 12 and 17 o'clock. They appear in the *Inbox*.

Already have a list of applications? Under *Import* you can take it over from a CSV file.

## 7. Browser extension

The extension takes over the posting you are looking at with one click. Install it as described in its [README](../extension/README.md#install). The setup shows the address and creates the token you need.

## Update

New versions and what changed are listed under [Releases](https://github.com/Sandmaann/JobTrail/releases). Read the notes first: they say if you have to change something. On a Synology NAS set up as a project in Container Manager, follow [Update in the Synology guide](install-synology.md#update). Otherwise, in the JobTrail folder:

```sh
curl -fLO https://github.com/Sandmaann/JobTrail/releases/latest/download/docker-compose.yml
sudo docker compose pull
sudo docker compose up -d
```

Your `.env` and your data stay as they are. The database is adapted to the new version when JobTrail starts. This cannot be undone, so you cannot simply go back to an older version; you would need a backup from before the update. To be safe, make a copy before the update:

```sh
sudo docker compose stop
sudo cp -a data "data-before-update"
```

Delete the copy once the new version works. It contains personal data, like the original.

To stay on a certain version, set for example `JOBTRAIL_TAG=0.9.0` in `.env`.

## Backup and restore

JobTrail saves the database every night. Your documents and `.env` are **not** included: add both to the backup of your NAS. How that works and how to restore a backup: [backup.md](backup.md).

## Access from outside

Do not open a port for JobTrail in your router. It is made for the home network. For access on the road use a VPN, for example [Tailscale](https://tailscale.com), which many NAS systems offer as an app. For HTTPS in your home network see [HTTPS behind a reverse proxy](security.md#https-behind-a-reverse-proxy).

## Common problems

These two commands show what is wrong in most cases:

```sh
sudo docker compose ps
sudo docker compose logs --tail 50 app
```

For the second container use `worker` instead of `app`. Once you can log in, warnings and errors are also under *Einstellungen → System → Server-Protokoll*.

| Problem | Cause and solution |
| --- | --- |
| `docker: command not found` or `permission denied … docker.sock` | Docker is not installed, or `sudo` is missing in front of the command. |
| `unable to open database file`, `Permission denied`, `Access to the path … is denied` | The container user may not write to a folder. Check `JOBTRAIL_UID` and `JOBTRAIL_GID`, then repeat the `chown` command from [step 2](#2-create-the-folders). |
| `port is already allocated` or `address already in use` | Another program uses the port. Choose another `JOBTRAIL_PORT`, for example 8090, and start again. |
| `exec format error` or `no matching manifest` | The device does not have an Intel or AMD processor. JobTrail does not run on it. |
| The page does not open, but `ps` shows `healthy` | Check address and port. It is `http://`, not `https://`. The firewall of the NAS may block the port. |
| `worker` does not start | It waits until `app` is healthy. Look at the log of `app`. |
| A container restarts again and again | Look at its log. With too little memory, close other programs on the NAS. |
| The inbox stays empty | Enter search terms in the search profile and wait for the next fetch (7, 12, 17 o'clock). |
| Postings have no score | The AI key is missing, the daily limit is reached, or the AI refuses the key. See *KI-Protokoll*. |
| A change in `.env` has no effect | Run `sudo docker compose up -d` again. A `restart` is not enough. |
| Login is blocked after wrong passwords | Wait 15 minutes. |

Not solved? Open an [issue](https://github.com/Sandmaann/JobTrail/issues). Remove names, addresses and keys from logs before you post them: issues are public.

## Remove JobTrail

```sh
sudo docker compose down --rmi all
```

This removes the containers and the downloaded programs, not your data. To delete the data too, delete the JobTrail folder and the documents folder yourself.
