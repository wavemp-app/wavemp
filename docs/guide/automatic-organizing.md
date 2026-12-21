# Automatic organizing

**Administration > Organize** moves the files of your songs into the folders and names of the layout template, always
after a preview. With **Organize automatically**, songs you change in WaveMP follow the layout template on their own:
when you correct the tags of a song, its files move to the place the template gives them a few seconds later, without
a preview. Every such move is logged and can be undone.

Automatic organizing is off by default. While it is off, nothing changes: files only move on the organize page after a
preview.

## Switching it on

1. As admin, open **Administration > Library** and go to **File layout**.
2. Tick **Organize automatically** and choose **Save**.

The same setting switches it off again. Like everything on the organize page, automatic organizing needs a media folder
that WaveMP can write to.

## What moves a song

Only changes you make in WaveMP move a song, and only while the setting is on:

- **Metadata editor.** Saving the tags of a song, also of several songs at once (see
  [Editing several songs at once](review-batch-editing.md)).
- **Covers.** Uploading, replacing or restoring the cover of a song or an album, also from the picture search (see the
  [covers guide](covers.md)). A cover of an album moves all songs of the album.
- **Own albums.** Moving an own album on the organize page. Its songs are in place already; WaveMP only checks them.
- **Online search.** Applying the album info found online to a song or an album.
- **New songs.** Songs found by a scan move only once you confirm their tags in the review inbox: **Save and mark as
  reviewed**, **Mark as reviewed** or **Mark selected as reviewed**. A scan on its own never moves anything.

A new layout template moves nothing on its own. To move the whole library to a new template, use **Reorganize the
library** on the organize page.

## How a move works

- **A short delay.** A song waits a few seconds after its last change. If you change it again in this time, for example
  its title and then its cover, the delay starts again, so all changes end in one move.
- **All files together.** The audio file, the video, the cover and the lyrics of the song move together and keep one
  name, with the same rules as a move on the organize page: no file is ever replaced, and every step is written down
  before it happens. When all songs of a folder have moved, the other files of the folder (such as `cover.jpg`) follow
  them, and the empty folder is removed.
- **Never while in use.** A song that is playing on any device, being streamed or transcoded waits until it is free.
- **Waits for other work.** While another organize operation, the preview of the library or a scan runs, the songs
  wait, and move afterwards.
- **Survives restarts.** The waiting songs are stored in the database. After a restart of WaveMP they move as usual.

## Conflicts

WaveMP never resolves a conflict on its own. If a song cannot move, for example because another file already has its
new name, it stays where it is and leaves the queue. The library check under **Administration > Check** lists it as
**Could not be moved** (filter **Not moved**) with the reason and a link **Organize files** to the organize page, where
you can preview and move it yourself. Once the song has moved, or is found in its place the next time it changes, the
entry disappears.

## The queue

The section **Automatic organizing** on **Administration > Organize** lists the songs waiting to move, the next first,
with their current folder, the change that queued them and why they wait:

| Shown as | Meaning |
|---|---|
| **Waiting for more changes** | The short delay after the last change is not over yet |
| **Moves next** | Nothing keeps the song from moving |
| **Playing**, **Being streamed**, **Being transcoded** | The song is in use and moves once it is free |
| **Another task is running** | An organize operation, a preview of the library or a scan runs |
| **Media folder cannot be written**, **Media folder unavailable** | The media folder is read-only, missing or switched off |
| **Layout template cannot be used** | The saved template is invalid; fix it under **File layout** |
| **Switched off** | Automatic organizing is off |

**Clear queue** removes all waiting songs from the queue; their files stay where they are. A song moves again
automatically only after its next change.

Switching the setting off stops new moves. Songs already in the queue stay there, shown as **Switched off**, until you
switch it on again (then they move) or clear the queue.

## The log and undo

Every automatic move appears in the log on **Administration > Organize** as **Automatic**, with the songs it moved.
**Show changes** lists the old and new paths, and **Undo** shows the preview that moves the files back, like for every
other run. An undo does not queue the songs again.

## In the API

- `GET /api/v1/settings/organizing` and `PATCH /api/v1/settings/organizing` read and switch the setting
  (`automaticOrganizing`).
- `GET /api/v1/organize/queued-songs` lists the queue (paged with `offset` and `limit`), each song with its `trigger`
  (`MetadataEdit`, `Cover`, `OwnAlbum`, `OnlineMetadata`, `Review`) and `wait` (`Delay`, `Ready`, `Playing`,
  `Streaming`, `Transcoding`, `Busy`, `MediaReadOnly`, `MediaUnavailable`, `TemplateInvalid`, `Disabled`).
- `DELETE /api/v1/organize/queued-songs` clears the queue.
- Automatic moves are organize operations of the kind `Automatic`; conflicts are library issues of the type
  `OrganizeConflict` with the code in `organizeConflict` and the fix `OpenOrganize`.

## Settings

| Variable | Meaning | Default |
|---|---|---|
| `Organizing__AutomaticDelay` | How long a song waits after its last change before it moves | `00:00:05` |
| `Organizing__AutomaticRetryInterval` | How often songs that wait (in use, a busy library, a read-only media folder) are tried again | `00:00:10` |
| `Streaming__StreamUsageWindow` | How long a song counts as streamed after its last request ended | `00:00:30` |
