# Import folder

The import folder is a folder that WaveMP watches for new music. Drop audio and video files into it, for example
through a share of your NAS, and WaveMP takes them into the library by itself: each file goes through the same
checks as an uploaded file (see [Importing files](import.md)), is moved into the media folder with the layout template
of the organizer and shows up in the review inbox. Files that cannot be imported are moved into the folder `_failed`
of the import folder, next to a text file that names the reason.

## Setting it up

The import folder is the second folder you mount into the container, next to the media folder: `/import`. Your NAS
provides the share itself; WaveMP only sees the folder.

```yaml
services:
  wavemp:
    volumes:
      - wavemp-data:/data
      - /path/to/your/media:/media
      - /path/to/your/import:/import
```

- WaveMP needs **read and write access** to the folder: it moves the files out of it, creates `_failed` and removes
  folders that are empty after a move. WaveMP runs as user `1654` by default, or as `PUID` and `PGID` (see **User and
  permissions** in the README).
- The media folder that takes the files must be writable as well (see **Media folder access** in the README).
- Use a folder of its own, never the media folder or a folder inside it.
- Another path inside the container is set with `IMPORT_PATH` (default `/import`).

The templates for TrueNAS, Unraid and ZimaOS or CasaOS have a field for the import folder (see `deploy/` and the
**Installation** section of the README).

## TrueNAS with an SMB share

An example for TrueNAS Community Edition: a dataset shared over SMB, so new music can be dropped into WaveMP from any
computer in your network.

1. **Create the dataset.** Under **Datasets**, select your pool, choose **Add Dataset**, name it `import` and set the
   **Dataset Preset** to **SMB**. This example uses `/mnt/tank/import`.
2. **Share it.** Under **Shares > Windows (SMB) Shares**, choose **Add**, select `/mnt/tank/import` as **Path** and
   name the share `import`. Start the SMB service if TrueNAS asks.
3. **Give WaveMP write access.** Under **Datasets**, select `import` and choose **Edit** in **Permissions**. Add an
   entry for the user `apps` (568, the user WaveMP runs as on TrueNAS) with the permission **Modify**, and keep the
   entries of the users who drop files into the share (also **Modify**). Save the ACL.
4. **Mount it into WaveMP.** Under **Apps**, edit WaveMP, open **Storage Configuration**, set **Import Storage** to
   **Host Path** and choose `/mnt/tank/import`. Save; the app restarts.
5. **Check it.** In WaveMP, open **Administration > Library** and choose **Open import folder** at the end. The state
   reads **Watching**. If it reads **Read-only**, the user `apps` cannot write the dataset yet (step 3).

Drop files from Windows into `\\truenas\import`, from macOS with **Go > Connect to Server** into
`smb://truenas/import` (with the name or address of your TrueNAS). Folders are fine: `Artist/Album/01 Song.flac` is
imported like a single file and the empty folders are removed afterwards. The hidden files macOS leaves on shares
(`._Song.flac`, `.DS_Store`) are ignored.

## When files are taken

- **New files are noticed at once** when the file system reports them, and in any case when WaveMP looks into the
  folder, by default every minute. Network folders that are mounted from another server (NFS or SMB mounted on the
  host) often do not report changes; there the regular look finds them.
- **A file is taken once it is complete:** its size and time must stay the same for 5 seconds
  (`Imports__FolderSettleTime`). A file that is still being copied waits, however long the copy takes.
- **Unfinished downloads are left alone:** names ending in `.part`, `.partial`, `.crdownload`, `.download`, `.tmp`,
  `.!qb` or `.!ut`, hidden files and folders (starting with a dot), `Thumbs.db`, `desktop.ini`, Office lock files
  (`~$...`) and the folders the scan ignores (for example `@eaDir` and `#recycle`).
- **One file at a time** goes through the import, together with the uploads. A file that changed after WaveMP took it
  is not imported; it fails with `incomplete` and stays in place, so it is taken again once it is complete.
- Files that still wait when WaveMP stops are imported after the next start.

## Files that are not imported

A file that is rejected or fails moves into `_failed`, at the same place below it as in the import folder:
`Artist/Album/Song.mp3` goes to `_failed/Artist/Album/Song.mp3`, and the text file `_failed/Artist/Album/Song.mp3.txt`
names the reason with its code (the codes are listed in [Importing files](import.md#status-and-reasons)), when it
happened and the import in the list. If the name is taken, the file gets a number: `Song (2).mp3`. Files that are not
audio or video, such as a `cover.jpg` or a `.nfo`, go there as well, so the import folder is empty once everything is
done.

To try a file again, fix the reason (for example make the media folder writable) and move it back from `_failed` into
the import folder; delete the text file. WaveMP never deletes files in `_failed`.

## Duplicates

A song that is already in the library with the same artist and title and about the same length is a duplicate. What
happens to it is set under **Duplicates** on the page of the import folder:

- **Import for review** (the default): the file is imported like any other, the list marks it as **Possible
  duplicate** and it waits in the review inbox, where you compare and remove one of them.
- **Skip**: the file is not imported but moved into `_failed` with the reason `duplicate`. A file of another kind is
  still imported, for example the music video of a song that only has an audio file.

The setting applies to the import folder only; uploads always import duplicates for review.

## The page of the import folder

**Administration > Library** links to the page at its end (**Open import folder**). It shows:

- **State**: **Watching**, **Off** (switched off below), **Not mounted** (no folder at `/import`) or **Read-only**
  (WaveMP cannot write the folder), each with a hint what to do.
- The folder in the container, whether new files are **reported at once** or only **found when polling**, how many
  files wait, how many lie in `_failed`, and when WaveMP last looked into the folder.
- **Check now** has WaveMP look into the folder at once instead of waiting for the next look.
- **Settings**: **Watch the import folder** (on by default; while it is off, files stay where they are), how often
  WaveMP looks into the folder (every 10 seconds to every hour, every minute by default), and **Duplicates**.

The files of the import folder are listed with the uploads under **Import files**, with the path they came from and,
for files that were not imported, where they went in `_failed`. They belong to no profile, so only admins see them.
An import of the folder cannot be removed from the list while it waits or runs.

## Through the API

All of this is part of the API; admins only.

- `GET /api/v1/imports/folder` returns the state of the import folder: `path`, `state` (`Disabled`, `Missing`,
  `NotWritable` or `Watching`), `fileEvents`, `waitingCount`, `failedCount` and `lastCheckedAt`.
- `POST /api/v1/imports/folder/checks` has WaveMP look into the folder now (`202`, with the address of its state as
  `Location`).
- `GET` and `PATCH /api/v1/settings/import-folder` read and change `enabled`, `pollingIntervalSeconds` (10 to 3600,
  else `400` with `out_of_range`) and `duplicateHandling` (`Review` or `Skip`).
- Imports of the folder have the `origin` `Folder`, no `userId`, their place in the import folder as `originPath` and,
  once they were moved into `_failed`, `failedPath`. The device hub sends their `ImportChanged` to the devices of all
  admins.
