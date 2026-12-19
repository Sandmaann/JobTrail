# Installation on a Synology NAS

This guide sets up JobTrail on a Synology NAS entirely in the web interface of the NAS (DSM), without SSH or a terminal. Plan about 30 minutes. The general [installation guide](installation.md) explains the same steps with commands; look there for what this guide does not repeat, such as the optional keys.

The names of menus and buttons are given in English and, in brackets, in German, as DSM shows them depending on its language.

1. [What you need](#1-what-you-need)
2. [Create the folders](#2-create-the-folders)
3. [Find your user numbers and set the folder owner](#3-find-your-user-numbers-and-set-the-folder-owner)
4. [Get the two files](#4-get-the-two-files)
5. [Fill in `.env`](#5-fill-in-env)
6. [Start JobTrail as a project](#6-start-jobtrail-as-a-project)
7. [First login](#7-first-login)

Later: [Update](#update) · [Change a setting](#change-a-setting) · [Go back to the previous version](#go-back-to-the-previous-version) · [Logs](#logs) · [Access from outside](#access-from-outside)

## 1. What you need

- **A Synology NAS with an Intel or AMD processor** (x86-64) and **DSM 7.2 or newer**. Models with an ARM processor (many "j" and some "play" models) do not work. *Control Panel (Systemsteuerung) → Info Center* shows the processor.
- **About 650 MB of free memory.** *Resource Monitor (Ressourcen-Monitor)* shows how much is in use.
- From the *Package Center (Paket-Zentrum)*: **Container Manager** and **Text Editor**. Text Editor opens text files from the File Station.

## 2. Create the folders

1. *File Station*: in the shared folder `docker` (Container Manager creates it), create a folder `jobtrail`, and in it a folder `data`.
2. *Control Panel (Systemsteuerung) → Shared Folder (Freigegebener Ordner) → Create (Erstellen)*: a shared folder for your documents, for example `JobTrail-Dokumente`. Give read and write access only to your own user. This is where JobTrail keeps your CV, cover letters and application packages; you can open them from your computer ([details](documents.md)).

> Create all folders **before** the first start. If one is missing, Docker creates it for the administrator, and JobTrail cannot write to it.

## 3. Find your user numbers and set the folder owner

The containers run with the numbers (IDs) of your NAS user, so that the files they write belong to you. DSM does not show these numbers anywhere, so a one-off task finds them and makes your user the owner of the folders:

1. *Control Panel (Systemsteuerung) → Task Scheduler (Aufgabenplanung) → Create (Erstellen) → Scheduled Task (Geplante Aufgabe) → User-defined script (Benutzerdefiniertes Skript)*.
2. *General (Allgemein)*: name `JobTrail einrichten`, user **root**. Remove the tick at *Enabled (Aktiviert)*, so that it never runs by itself.
3. *Task Settings (Aufgabeneinstellungen) → Run command (Befehl ausführen)*: paste the following and replace `erika` with your user name and the paths with yours:

   ```sh
   id erika > /volume1/docker/jobtrail/ids.txt
   chown -R erika:users /volume1/docker/jobtrail /volume1/JobTrail-Dokumente
   ```

4. Save, select the task and click *Run (Ausführen)*.
5. In the File Station, open `docker/jobtrail/ids.txt`. It contains something like `uid=1026(erika) gid=100(users) …`. Note both numbers, here `1026` and `100`.
6. Delete the task and `ids.txt`.

`chown -R` changes the owner of everything inside, so name only the folders that you created for JobTrail.

## 4. Get the two files

1. On your computer, open the [latest release](https://github.com/Sandmaann/JobTrail/releases/latest) and download `docker-compose.yml` and `env.example`.
2. Upload both in the File Station into `docker/jobtrail`.
3. Rename `env.example` to `.env` (with the dot at the start and nothing after it).

`.env` will contain your settings and, if you enter them, your keys. Never share this file.

## 5. Fill in `.env`

Open `.env` with the Text Editor (right-click → *Open with Text Editor*). Set these lines, with your own numbers and path:

```sh
JOBTRAIL_UID=1026
JOBTRAIL_GID=100
JOBTRAIL_DOCUMENTS_DIR=/volume1/JobTrail-Dokumente
```

Everything else can stay as it is. What else is worth a look, such as the AI key, the mailbox for job alerts or Adzuna: [installation guide, step 4](installation.md#4-fill-in-env). Save the file.

## 6. Start JobTrail as a project

1. *Container Manager → Project (Projekt) → Create (Erstellen)*.
2. Project name: `jobtrail`. Path: `docker/jobtrail`. Source: *Use existing docker-compose.yml (Vorhandene docker-compose.yml verwenden)*.
3. Skip the web portal settings and click *Done (Fertig)*.

The NAS now downloads JobTrail (up to 200 MB) and starts it. After about a minute, *Container Manager → Container* shows `jobtrail-app-1` and `jobtrail-worker-1` as running. If one of them stops again and again, see [Logs](#logs).

JobTrail now starts by itself whenever the NAS starts.

## 7. First login

Open `http://<address of the NAS>:8080` on your computer and create your account **right away**. The rest is the same as in the [installation guide, step 6](installation.md#6-first-login-and-setup); the browser extension is in [step 7](installation.md#7-browser-extension).

## Update

JobTrail shows in the app when a new version is out. Read the release notes first: they say if you have to change something.

1. *Container Manager → Project (Projekt)*: select `jobtrail` → *Stop (Stoppen)*.
2. Copy the folder `docker/jobtrail/data` in the File Station, for example as `data-before-update`. The database is adapted to the new version when JobTrail starts, and only this copy lets you go back.
3. If the release notes say so: download the new `docker-compose.yml` from the release and replace the old one in the File Station.
4. *Action (Aktion) → Clean (Bereinigen)*. This removes the containers, not your data.
5. *Container Manager → Image*: delete `ghcr.io/sandmaann/jobtrail-app` and `ghcr.io/sandmaann/jobtrail-worker`. Otherwise the NAS keeps using the old version it has already downloaded.
6. *Project (Projekt)* → `jobtrail` → *Action (Aktion) → Build (Erstellen)*.

The running version is at the bottom of *Einstellungen → System* in JobTrail. Delete the copy of `data` once the new version works. It contains personal data, like the original.

## Change a setting

After a change in `.env`: *Project (Projekt)* → `jobtrail` → *Stop (Stoppen)*, then *Action (Aktion) → Build (Erstellen)*. A restart is not enough: only *Build* reads `.env` again.

## Go back to the previous version

1. Stop the project and replace `data` with your copy from before the update.
2. In `.env`, set the previous version, for example `JOBTRAIL_TAG=0.9.1`.
3. Delete the images as in the update, then *Build (Erstellen)*.

Set `JOBTRAIL_TAG=latest` again for the next update.

## Logs

*Container Manager → Container* → select `jobtrail-app-1` or `jobtrail-worker-1` → *Details* → *Log (Protokoll)*. Once you can log in, warnings and errors are also under *Einstellungen → System → Server-Protokoll*. More causes and solutions: [common problems](installation.md#common-problems).

## Access from outside

Do not open a port for JobTrail in your router. To use JobTrail on your phone or on the road:

1. Install *Tailscale* from the *Package Center (Paket-Zentrum)* and sign in.
2. Install the Tailscale app on your phone and sign in with the same account.
3. Open `http://<name of the NAS in Tailscale>:8080` on the phone.

Only your own devices reach JobTrail this way. More in [security](security.md).
