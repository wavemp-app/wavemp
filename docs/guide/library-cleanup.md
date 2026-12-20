# Cleaning up unused files

Over time, files collect that no longer belong to the library: pictures no album or artist shows, lyrics files whose
song is gone, the copies WaveMP keeps when you replace a picture or lyrics, empty folders left after moving music,
and the cache. **Clean up unused files** finds them, shows you everything it found, and removes only what you select.

## Opening the clean-up

As admin, open **Administration > Library** and choose **Clean up unused files** in the section of the same name. The
dialog looks at the media folders, the data folder and the cache; this can take a moment in a large library. Nothing
is changed yet.

## The categories

The dialog lists every category with the number of files and their total size, and how they are removed:

| Category | What it holds | Removed by |
|---|---|---|
| **Unused pictures** | Covers and artist pictures in the media folders that no album, song or artist shows, for example a `folder.jpg` next to the `cover.jpg` of an album | Moving them into the trash |
| **Unused lyrics files** | `.lrc` files in the media folders that belong to no song | Moving them into the trash |
| **Copies of replaced pictures** | The copies in `/data/library-images/replaced` that WaveMP made before a picture was replaced (**Replaced pictures**) | Deleting them |
| **Copies of replaced lyrics** | The copies in `/data/lyrics/replaced` that WaveMP made before lyrics were replaced (**Replaced lyrics**) | Deleting them |
| **Online covers without an album** | Covers found online and kept in `/data/online-covers` whose album or song is no longer in the library | Deleting them |
| **Empty folders** | Folders in the media folders without any files, for example after **Organize** moved an album | Deleting them |
| **Leftovers of aborted operations** | Unfinished files of WaveMP (`.wavemp-….tmp` and similar) older than one hour, left behind when a write or a move was cut off, for example by a restart | Moving them into the trash (media folders) or deleting them (data folder) |
| **Cache** | Prepared pictures and transcoded files; WaveMP creates them again when needed | Clearing the cache |
| **Unknown files** | Files in the media folders that WaveMP does not use, such as PDF booklets, text files or playlists | Moving them into the trash |

Every category except **Unknown files** is selected at first. Unknown files may be things you want to keep, so select
them only after checking the list. A category without files cannot be selected.

Choose **Show files of …** to expand a category: it lists its files with their path, their media folder, the date of
their last change and their size, 50 at a time; **Show more** loads the next ones. Paths of the data folder start at
the data folder, for example `lyrics/replaced/20261207T101500-3f2a9c1b/Song.lrc`.

## Removing the files

Select the categories you want to remove and choose **Continue**. The dialog lists the selected categories once more
with their number of files and their size. Choose **Remove files** to remove them, or **Back** to change the
selection.

Right before removing, WaveMP looks at the folders again and only removes what is still unused at that moment: a
picture that has become the cover of an album in the meantime stays. Afterwards the dialog shows, per category, how
many files were removed and how many stayed, for example because a file cannot be written or a folder is no longer
empty.

- Files of the media folders never get deleted directly: they go into the [trash](trash.md) with the reason
  **Cleaned up**, where you can restore them until their time is up or you empty the trash.
- Files of the data folder (the copies of replaced pictures and lyrics, online covers and leftovers there) are
  deleted. Their entries in **Replaced pictures** and **Replaced lyrics** disappear with them.
- The cache is cleared, as with **Clear cache** under **Administration > Cache**.
- Empty folders are deleted, as they hold nothing to restore.

While a scan or an **Organize** run is busy with the media folders, the clean-up waits a few seconds and then asks you
to try again later.

## What is never touched

- The trash folders (`.wavemp-trash`) and the [import folder](import-folder.md), also when it lies inside a media
  folder.
- Hidden files and folders (names starting with a dot) and the folders of NAS systems such as `@eaDir` and `#recycle`,
  as well as `Thumbs.db` and `desktop.ini`.
- Media folders that are switched off or not available right now, and media folders inside other media folders are
  only looked at as their own media folder.
- Unfinished files of an **Organize** run that is still busy, so it can finish or roll back.
- Files with an extension of the library that the scan has not added yet, for example a song copied in a moment ago:
  they are not unknown files.
- Uploaded avatars, playlist covers, covers of own albums and artist pictures in the data folder: WaveMP removes those
  without an owner on every start.

## Through the API

The clean-up is part of the API (admins only): `GET /api/v1/library-cleanup` counts the files of every category,
`GET /api/v1/library-cleanup/files?category=…` lists the files of a category (paged with `offset` and `limit`) and
`POST /api/v1/library-cleanup/removals` with `{ "categories": [ … ] }` removes the selected categories and answers
what it removed. While a scan or an **Organize** run is busy, the removal answers `409` with the code `cleanup.busy`.
