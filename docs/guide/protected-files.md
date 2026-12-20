# Copy-protected and damaged files

Some audio and video files cannot be played by any player except the one of the store that sold them: they carry copy
protection (DRM). This is common for songs bought in early online music stores (often with the extension `.m4p`) and
for rented or bought videos (`.m4v`). WaveMP recognizes these files, shows them to you, and never plays them. It does
not try to remove or get around the protection in any way.

WaveMP also checks that something in every audio and video file can be decoded at all. A file whose name and header look
right but whose sound or picture is missing or damaged is marked as unreadable.

## How WaveMP finds them

- **During a scan.** Every audio and video file the scan reads (a new file, a changed file, or a file read by an older
  version of WaveMP) is checked for the marker of a protection. If the file has none, WaveMP decodes its first frames;
  a file of which nothing can be decoded is unreadable. Files the scan has already read and that have not changed are
  not checked again, so later scans stay as fast as before.
- **During an import.** Uploaded files and files in the [import folder](import-folder.md) are checked the same way. A
  copy-protected file is rejected as copy-protected (`protected`), a damaged one as damaged or unreadable
  (`unreadable`); see the [import guide](import.md).

The extension `m4p` is one of the audio extensions by default, so the scan sees such files. If you saved your own list
of audio extensions under **Administration > Library** before this version, add `m4p` to it to have them listed.

After the update to this version, the next scan reads every audio and video file of the library once again, so that
protected and damaged files already in the library are found. This scan takes longer than usual.

## What happens to them

- A **copy-protected file on its own** does not become a song. It does not show up in the library, in searches, in the
  radio or in apps that connect through the Subsonic API, and nothing ever plays it. A song that consisted of such a
  file before the update leaves the library at the next scan.
- A **copy-protected file next to a playable file** with the same name (for example `Song.m4p` and `Song.mp3`) stays
  with that song. The song always plays the other file; the protected one cannot be chosen under
  **Administration > Files** and is shown there with the note **Copy-protected, cannot be played**.
- A **file of which nothing can be decoded** is marked as unreadable. It stays in the library as before, with the
  note **Cannot be read** on its files page.

The files themselves are never changed, moved or deleted by this check.

## Where you see them

- **Review inbox.** As admin, open **Administration > Review**. While there are copy-protected files, the section
  **Protected files** above the list of songs shows each of them as **Protected, not playable**, with its name, its
  folder, its media folder, the artist and title of its tags, when the scan found it and its size. A file that belongs
  to a song has a link to the files of that song. Replace such a file with a copy without protection and scan again: the
  new file becomes the song.
- **Scan results.** The result of a scan under **Administration > Library** lists each copy-protected file with
  **Copy-protected, cannot be played** and each file of which nothing can be decoded with **Cannot be read**.
- **Library check.** The library check lists both as **Unreadable file** (filter **Unreadable**), with the same notes.

## In the API

Admins list the copy-protected files with `GET /api/v1/protected-files` (paged with `offset` and `limit`). Scan results
and files of songs carry the code `file.protected` for a copy-protected file and `file.unreadable` for a file that
cannot be read or decoded.
