# Backup and restore

## What is backed up

Every night at 3:15 the worker copies the database: applications, companies, history, postings, settings. JobTrail keeps running meanwhile. Each copy is checked and then stored as one file, for example `jobtrail_2026-12-17_031500.db`. Backups older than 14 days are deleted, but only after a new one succeeded. Other files in the folder are never touched.

| Setting in `.env` | Meaning | Default |
| --- | --- | --- |
| `JOBTRAIL_BACKUP_DIR` | Folder on the NAS | `backups` inside the data folder |
| `JOBTRAIL_BACKUP_RETENTION_DAYS` | Days each backup is kept | 14 |
| `JOBTRAIL_BACKUP_CRON` | When it runs (minute hour day month weekday) | `15 3 * * *` |

Choose a folder on another disk if you can: if the disk with the data folder breaks, backups on the same disk are lost too. Create the folder before you start JobTrail, and make sure that the user `JOBTRAIL_UID` may write to it ([how](documents.md#let-the-container-write-to-it)).

If the NAS is off at that time, there is no backup for that night. Choose a time at which it is on.

If a backup fails, the error is under *Einstellungen → System → Server-Protokoll*, and the old backups stay.

## What you have to back up yourself

The nightly backup does **not** contain:

- **The documents folder** with your CV, references, cover letter layout and all application packages. These are normal files; add the folder to the backup of your NAS (for example Hyper Backup on Synology).
- **`.env`** with your settings and keys. Keep a copy in a safe place, because it contains secrets.

The backups contain personal data. Share the folder only with your own NAS user.

## Restore a backup

Run these commands in the folder with `docker-compose.yml`. They use the default data folder `./data`; use your own path if you changed it.

1. Stop JobTrail:

   ```sh
   docker compose down
   ```

2. Put the current database aside. The two other files belong to it and must not stay next to a restored database. They may be missing; that is fine.

   ```sh
   mkdir old-database
   mv data/jobtrail.db data/jobtrail.db-wal data/jobtrail.db-shm old-database/
   ```

3. Copy the backup you want back:

   ```sh
   cp data/backups/jobtrail_2026-12-17_031500.db data/jobtrail.db
   ```

   If you work as root (`sudo`), give the file to the container user again: `chown 1026:100 data/jobtrail.db` with the numbers from your `.env`.

4. Start JobTrail:

   ```sh
   docker compose up -d
   ```

Everything is back to the state of that night. Documents and packages that were added later are still in their folders, but JobTrail no longer knows them. Delete `old-database` once everything works.

You can restore a backup with the same or a newer version of JobTrail, not with an older one.
