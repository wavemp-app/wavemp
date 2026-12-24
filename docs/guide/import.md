# Importing files

New audio and video files reach the library through the import: upload them in the web app or through the API, and
WaveMP checks each file, files it into a media folder with the layout template of the organizer and lists the new song
in the review inbox. Files dropped into the [import folder](import-folder.md) take the same way by themselves, and so
do the tracks of [ripped audio CDs](audio-cds.md).

## Who may import

Admins may always import files. Every other profile may import once an admin allows it: open
**Administration > Profiles**, edit the profile and switch on **May import files**. The list of profiles marks these
profiles with **Imports files**. The profile sees the change the next time it opens WaveMP.

## Importing in the web app

Open the menu of your profile (the picture at the top right) and choose **Import files**.

- Drop audio and video files onto the area at the top, or press **Choose files**. Several files can be chosen at
  once; they are uploaded one after the other, and a note says how many are waiting.
- A file the server does not take at all (for example a text file, an empty file or one that is too large) is named
  below the area with the reason; close the note with its button.
- **Imports** lists every import, the newest first, with its status, its size and when it started. While a file is
  uploaded, a bar shows how much has arrived; while the server works on it, the step it is at. The list follows the
  server live: there is no need to reload the page.
- An imported file shows its path in the media folder and **Open song**. A rejected or failed file says why.
- The cross at the end of an import cancels an upload that is still running, or takes a finished import off the list;
  the imported file stays in the library. An import cannot be removed while the server works on it.
- Admins choose between the imports of **All profiles** and only their own (**Mine**). Other profiles see only their own
  imports.

If the connection drops during an upload, the web app goes on from the bytes the server already has. It gives up after
three failed attempts in a row; the import then waits on the server until it is given up, see
[How long imports are kept](#how-long-imports-are-kept).

## What happens to a file

Each file goes through these steps, one file at a time:

1. **Checking the file.** The file must be complete, have an audio or video extension of **Administration > Library**
   and contain sound or a picture WaveMP can read. WaveMP decodes the start of the file for this, so a file whose
   name and header look right but whose sound or picture cannot be decoded counts as damaged. Damaged files, files
   that are not media and files with copy protection (DRM, for example songs bought in old online stores) are
   rejected (see [Copy-protected and damaged files](protected-files.md)).
2. **Reading the tags.** Title, artist, album, track number and the other tags are read like during a scan. A file
   without a title tag keeps the name it was uploaded with.
3. **Looking for duplicates.** A song of the library with the same artist and title and about the same length is
   noted as a possible duplicate. The file is imported anyway; the list shows **Possible duplicate**.
4. **Moving into the library.** The file is placed with the layout template of **Administration > Organize**, in the
   default media folder (or, if that one is switched off, the first active media folder by name). If a file already
   exists at that place, the import is rejected and nothing is replaced. A music video of a song that is already in
   the library joins it when its tags place it next to the song.
5. **Adding to the library.** The new file is scanned at once; the song appears in the library and in the review inbox
   (see **Review new songs** in the README).
6. **Looking up metadata.** If the online search for album info is switched on, WaveMP searches MusicBrainz for the
   song and notes how well the best result fits. Nothing is changed by this; the result shows in the list.

The media folder must be writable for WaveMP (see **Media folder access** in the README).

## Status and reasons

| Status | Meaning |
|---|---|
| **Uploading** | The file is still being uploaded. |
| **Waiting** | The file is complete and waits for the server. |
| **In progress** | The server works on the file; the list names the step. |
| **Imported** | The file is in the library. |
| **Rejected** | The file cannot be imported; the list names the reason. |
| **Failed** | Something went wrong on the server; the file stays where it was. |

Reasons for a rejected or failed import (the code in the API in brackets): not an audio or video file
(`unsupported_format`), damaged or unreadable (`unreadable`), copy-protected (`protected`), a file already at its place
(`already_exists`), too large (`too_large`), not uploaded completely (`incomplete`), the upload was not finished in time
(`upload_expired`), no active media folder (`no_media_source`), a read-only media folder (`media_source_not_writable`),
a path that would be too long or invalid (`invalid_target`), the file is gone (`file_missing`), a song that is already in
the library, which the [import folder](import-folder.md#duplicates) can skip (`duplicate`), and an unexpected error
(`unexpected`).

## How long imports are kept

Uploaded files wait in `/data/imports` until they are in the library; this folder is never scanned. An upload that is
not finished within 24 hours is rejected with `upload_expired` and its file deleted. Finished imports stay in the list
for 30 days.

| Setting | Meaning | Default |
|---|---|---|
| `Imports__MaxFileBytes` | Largest file in bytes that can be imported | `53687091200` (50 GiB) |
| `Imports__UploadTimeout` | How long an upload may take before it is given up | `1.00:00:00` |
| `Imports__Retention` | How long finished imports stay in the list | `30.00:00:00` |

## Behind a reverse proxy

The web app sends files in parts of 8 MiB, other clients send parts of up to 64 MiB. A reverse proxy has to let such
requests through; nginx allows only 1 MB by default, so add for example `client_max_body_size 64m;` to the `location`
of WaveMP.

## Through the API

All of this is part of the API, for the web app as for other tools (for example n8n). Every endpoint needs the
permission to import files; others answer `403`.

- `POST /api/v1/imports` takes one or more files as `multipart/form-data` (field `files`, up to 100 files and 1 GiB per
  request) and answers with one import per file.
- For large files, or to go on after an interruption: `POST /api/v1/imports/uploads` with `fileName` and `sizeBytes`
  starts an upload (`201` with `Location`), then `PATCH /api/v1/imports/{id}/content?offset=<bytes>` sends the parts in
  order as `application/octet-stream`, each up to 64 MiB. `GET /api/v1/imports/{id}` tells how many bytes arrived
  (`receivedBytes`); a part sent again from there replaces what the server has. The import starts when the last byte
  arrived.
- `GET /api/v1/imports` lists the imports (paged with `offset` and `limit`, filtered with `status`; admins see all and
  can pass `mine=true`), `GET /api/v1/imports/{id}` returns one, and `DELETE /api/v1/imports/{id}` cancels an upload or
  removes a finished import.
- The device hub sends `ImportChanged` with the import to the devices of the profile that imports, whenever the status
  or the step changes; for files of the import folder, which belong to no profile, to the devices of all admins.

Problems are reported with the codes `import.not_found`, `import.unsupported_format`, `import.too_large`,
`import.offset_mismatch` (the part does not start at the received bytes), `import.not_uploading` (the upload is already
complete or ended) and `import.in_progress` (the import cannot be removed while the server works on it).
