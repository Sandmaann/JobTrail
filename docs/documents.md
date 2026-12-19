# Documents and application packages

JobTrail keeps your CV, references and certificates, writes the cover letter as a PDF in your own layout, and puts the documents for each application into a folder of its own. The folder holds copies, so later you can still see exactly what you sent.

- [The documents folder](#the-documents-folder)
- [Open the folder from your computer](#open-the-folder-from-your-computer)
- [Cover letter layout](#cover-letter-layout)
- [Master documents and packages](#master-documents-and-packages)

## The documents folder

All documents are normal files in one folder:

```text
Stammdokumente/        your master documents, every version
Anschreiben-Layout/    template, fonts and signature for the cover letter PDF
Bewerbungen/
  <company>/
    <position>_<date>/ one package
```

JobTrail never overwrites a file; if a name is taken, the new one gets a number. You can open and copy the files whenever you like. Do not rename or move them outside the app, because JobTrail would no longer find them.

### Choose the folder

Set `JOBTRAIL_DOCUMENTS_DIR` in `.env` to a folder on the NAS. A shared folder is best, because you can then open the packages from your computer. Without the setting, the folder is `documents` inside the data folder.

You need the path of the folder **on the NAS itself**, not the one you see on your computer:

| NAS | Typical path | Where to look it up |
| --- | --- | --- |
| Synology | `/volume1/JobTrail-Dokumente` | File Station: right-click the folder → Properties → Location |
| QNAP | `/share/JobTrail-Dokumente` | Shared folders are below `/share` |
| Other Linux | `/srv/JobTrail-Dokumente` | `pwd` inside the folder |

```sh
JOBTRAIL_DOCUMENTS_DIR=/volume1/JobTrail-Dokumente
```

Then run `docker compose up -d`.

The folder contains personal documents: share it only with your own NAS user, not with guests or the whole household.

### Let the container write to it

The container runs as the user `JOBTRAIL_UID` and group `JOBTRAIL_GID` from `.env`, and this user must be allowed to write to the folder.

1. If you set `JOBTRAIL_DOCUMENTS_DIR`, create the folder **before** you start JobTrail. If it does not exist, Docker creates it for the user root, and JobTrail cannot write to it.
2. Find the IDs of your own NAS user: log in to the NAS with SSH and run `id <user name>`. The output starts with something like `uid=1026(erika) gid=100(users)`.
3. Put both numbers into `.env` as `JOBTRAIL_UID` and `JOBTRAIL_GID`. The files then belong to your user, so you can also open and delete them over the network. The same user must own the data folder.
4. If the folder belongs to someone else, change that on the NAS: `sudo chown -R 1026:100 /volume1/JobTrail-Dokumente` (with your own numbers and path).

If uploads fail, look under *Einstellungen → System → Server-Protokoll*. "Permission denied" or "Access to the path … is denied" means that the container user may not write to the folder.

### Move the folder later

Stop JobTrail (`docker compose down`), move the whole content including the subfolders to the new place, change `JOBTRAIL_DOCUMENTS_DIR` and start again. The database stores only paths inside the folder, so nothing else has to change.

The nightly backup covers only the database, not the documents. Include the documents folder in the backup of your NAS ([backup.md](backup.md)).

## Open the folder from your computer

A browser cannot open a folder on your computer. Instead, JobTrail copies the path, and you paste it into the Explorer or Finder.

Under *Einstellungen → Dokumente und Anschreiben → Dokumentenordner*, enter the path under which **your computer** reaches the documents folder:

| Computer | Example |
| --- | --- |
| Windows | `\\NAS\JobTrail-Dokumente` |
| macOS | `smb://nas/JobTrail-Dokumente` |
| Linux | `smb://nas/JobTrail-Dokumente` or the folder where the share is mounted |

On an application, *Netzwerkpfad kopieren* then copies the full path of the package folder. Paste it into the address bar of the Explorer, or on macOS into *Finder → Go → Connect to Server*.

## Cover letter layout

JobTrail writes the cover letter onto the first page of a PDF that you provide, for example the stationery you already use. Set it up once under *Einstellungen → Dokumente und Anschreiben → Anschreiben-Layout*.

### Files

| File | Needed | Notes |
| --- | --- | --- |
| Vorlage | yes | Your whole page as one PDF: header, lines, contact details. Export it from any program. |
| Schriftdatei für Titel, Text, Betreff | yes | The fonts JobTrail writes with, as TTF files; not further templates. For one font everywhere, upload the same file three times. |
| Unterschrift | no | A PNG with a white or transparent background. |

- **Placeholder title:** if the template contains a sample title, enter exactly this text as *Platzhaltertitel*. JobTrail removes it and writes the real title. If that does not work, export the template without a title and leave the field empty.
- **Signature:** crop the image tightly. Its height is set for the whole image, so an empty margin makes the signature smaller.
- **Fonts:** they are embedded in the PDF. Check that the license of the font allows this. Fonts in which all characters have the same width (monospaced) cannot be used at the moment.

### Positions

Positions are in millimetres, sizes in points. *Titel von oben* and *Datum von oben* are measured from the top edge of the page to the line the text stands on. Subject, text, signature and your name follow below the date.

*Speichern und Beispiel ansehen* opens a PDF with a sample letter. Change the numbers until it fits. The letter has to fit on one page; if it does not, JobTrail says by about how many lines it is too long.

### Convert OTF fonts to TTF

Many OTF fonts cannot be embedded. JobTrail tells you when you upload one. Convert it once with the free program [FontForge](https://fontforge.org):

1. Open the OTF file in FontForge.
2. *File → Generate Fonts*, choose *TrueType* as format, and generate.
3. Upload the TTF file.

Or on the command line:

```sh
fontforge -lang=ff -c 'Open($1); Generate($2)' MyFont.otf MyFont.ttf
```

Check first that the license of the font allows converting it.

## Master documents and packages

1. Upload your documents under *Dokumente* (PDF, DOCX, PNG or JPG, at most 20 MB each). Mark the ones you nearly always send as default. A new version does not replace the old one; packages use the current version.
2. On an application, write and **save** the cover letter (see [ai-extras.md](ai-extras.md#cover-letters)).
3. Under *Unterlagen*, choose *Paket erstellen*. The default documents and the cover letter are already selected. *Vorschau* shows the letter before you create anything.
   - Title and subject of the letter are filled in from company and posting if you leave them empty.
   - *Zusätzlich alles in einer PDF* also makes one file for portals with a single upload field: the cover letter first, then the PDFs in the order of the list. Word files and images are left out, and JobTrail names them.
4. View or download the files, take all as a ZIP, or add a file of your own.
5. *Als gesendet markieren* notes the date and, if you like, adds an entry to the history. It does not change the status of the application.

Deleting a master document or an application does not delete the package folders; remove them yourself if you no longer need them.
