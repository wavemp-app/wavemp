# Trash

WaveMP never deletes a file of your media folders directly. Whenever WaveMP itself removes or replaces a file there,
for example the old cover when you set a new one, the old `.lrc` file when you save other lyrics or the files of a song
you [delete](delete-songs.md), that a [merge](merge-songs.md) does not keep or that the
[clean-up of unused files](library-cleanup.md) removes, it moves the file into the trash first.
You can put it back or delete it for good until its time in the trash is up.

## Where the files go

Every media folder has its own trash: the hidden folder `.wavemp-trash` at its top. Each move gets a folder of its
own, named after the time of the move (UTC), and the file keeps its path from the media folder below it. A cover
`Band/Album/cover.png` replaced on 16 December 2026 at 10:15 UTC lies at

```
.wavemp-trash/20261216T101500Z-3f2a9c1b/Band/Album/cover.png
```

So a file never overwrites another one in the trash, even when the same file is replaced several times.

The scan, the file watcher and the organizer skip the trash folder (like every folder whose name starts with a dot):
nothing in it shows up in the library, and nothing is ever moved into it by organizing.

## The trash page

As admin, open **Administration > Library** and choose **Open trash** in the section **Trash** at the end of the page.

- **Status** shows how many files are in the trash, their total size and how many days files are kept.
- **Files in the trash** lists every file with its name, its folder, its media folder, why it went into the trash
  (**Replaced**, **Deleted**, **Merged**, **Cleaned up**, or **Unknown** for a file WaveMP found in the trash without
  a record), when it was moved, when it is deleted for good and its size. Sort the list by **Newest**, **Path** or
  **Size** (largest first).
- **Restore** puts a file back at its original path, creating its folders again if needed. WaveMP never replaces a
  file there: if another file has taken the path in the meantime, move or rename that one first. The next scan (or
  the file watcher, if it is on) adds the restored file to the library again.
- **Delete for good** removes one file after asking; the question names the file and its size.
- **Empty trash** deletes every file listed in the trash for good after asking; the question names the number of files
  and their total size.

A file can only be restored or deleted while its media folder is available, for example while its drive is mounted.

## How long files are kept

Under **Settings** on the trash page, choose how many days a file stays in the trash: from 1 to 365 days, 30 by
default. The job **Trash clean-up** (see **Administration > Jobs**) runs five minutes after the start of WaveMP and
then every six hours. It deletes the files whose days are up. A shorter time applies to the files already in the trash
from the next run on; start the job under **Administration > Jobs** to apply it at once.

The clean-up also keeps the list in step with the folders:

- A file it finds in a trash folder without a record (for example after a database backup was restored) is listed
  with the reason **Unknown**, counted from the time in the name of its move folder, or from the moment it was found.
- A listed file that is no longer in its trash folder is taken off the list.
- The trash of a media folder that is not available right now is left alone until the folder is back. The list of a
  media folder that was removed from WaveMP is dropped; its files stay on the disk.

## Through the API

Everything on the trash page is part of the API (admins only): `GET /api/v1/trash/files` lists the files (paged,
sorted by `TrashedAt`, `Path` or `Size`), `GET /api/v1/trash/summary` counts them,
`POST /api/v1/trash/files/{id}/restorations` restores one, `DELETE /api/v1/trash/files/{id}` deletes one for good and
`DELETE /api/v1/trash/files` empties the trash. `GET` and `PATCH /api/v1/settings/trash` read and change the days a
file is kept. Problems are reported with the codes `trash.file_not_found`, `trash.source_unavailable`,
`trash.file_missing`, `trash.target_exists` and `trash.not_writable`.
