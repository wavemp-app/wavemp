# Merging and splitting songs

Sometimes one song shows up twice in the library: an old audio file and a music video added later under another file
name, or the same song in two qualities. As admin you can merge such songs into one. The opposite also happens: files
of different songs share a name and end up as one song. Then you split them. WaveMP never merges or splits anything
before you confirm it, and it never deletes a file: files a merge does not keep go into the [trash](trash.md).

## Finding possible duplicates

- **Review inbox:** in **Administration > Review** the filter **Possible duplicates** lists the unreviewed songs that
  have a possible duplicate.
- **Page of a song of the inbox:** the section **Possible duplicates** below the files lists the other songs of the
  same media folder with the same artist and the same title and about the same length (by default within 5 seconds,
  see `LibraryCheck__DuplicateDurationTolerance` in the README). Spelling does not matter: case, accents and
  punctuation are ignored, so "Blood in the Cut" and "Blood In The Cut!" match. Each suggestion says whether it is an
  **audio and video** merge (one song has only an audio file, the other only a video) or **duplicates** of the same
  kind.

The library check (**Administration > Check**) lists the same pairs as possible duplicates.

## Merging songs

Choose **Merge** next to a suggestion. Before anything happens, WaveMP shows:

- which song stays and which song is merged into it,
- every file of both songs and what happens to it: it **stays**, it is **renamed** to the name of the song that stays,
  or it goes **into the trash**,
- how many plays, ratings, playlist entries and favorites of all profiles move to the song that stays.

Choose **Merge songs** to go ahead, or **Cancel** to change nothing.

### An audio file and a video

The song of the video stays: it keeps its folder and its file name. The audio file is renamed to the name of the video
with its own extension and moved next to it, together with its cover picture and lyrics file. For example
`Band/Album/01 Song.mp3` and `Band/Videos/Song (Official Video).mkv` become `Band/Videos/Song (Official Video).mp3` and
`Band/Videos/Song (Official Video).mkv`. Afterwards the song plays the audio file and switches to the video on Now
Playing like every song with both files. A folder the merge leaves empty is removed.

### Duplicates of the same kind

When both songs have audio files (or both have videos), WaveMP proposes the best file: for videos the highest
resolution first, then the highest bitrate, the full length, the most complete tags and the larger file. The song of
the kept file stays. The other audio files or videos go into the trash with the reason **Merged**. If the songs have
several audio files or videos, you can choose the file to keep yourself; the proposed one is marked.

A cover picture or lyrics file of the other song moves along unless the song that stays already has one with the same
extension; then the other one goes into the trash as well.

### What moves to the song that stays

The song that stays keeps its id, so links and playlists keep working. Everything that pointed to the other song now
points to it: plays and skips, ratings, favorites and thumbs down, playlist entries, queues and radio, lyrics found
online, online covers, own albums and imports. Where a profile rated, favored or disliked both songs, the value of the
song that stays wins. The earlier date added of both songs is kept.

All files go together: if one of them cannot be moved (for example because the media folder is mounted read-only), or
another file already has the name a file would get, nothing is changed and the dialog tells you why. Songs of
different media folders cannot be merged.

## Splitting a song

**Split** is on the page of a song (for admins, next to **Edit metadata**) and in the section **Files** of a song of
the review inbox. It lists all files of the song: audio files, videos, pictures and lyrics. Check the files that
become a new song. WaveMP proposes a new name for them, for example `Song (Video)` for a video, `Song (Audio)` for an
audio file or `Song (2)`; you can type another one. The chosen files are renamed in the folder of the song, never
copied, so the next scan does not join them again.

- Plays, ratings, favorites, playlist entries and lyrics stay with the original song.
- The new song starts empty, reads its title, artist and album from its own files and appears in the review inbox.
- Both songs need an audio file or a video; the dialog says so if your choice would leave one of them without.

A merge can be undone with a split, as far as the files allow: split the files of the merged song off again and give
them a name of your choice. Files that went into the trash can be restored from there.

## Not the same song

Some suggestions are no duplicates, for example a live version of the same length. **Not the same song** dismisses
such a suggestion for good: the two songs are never suggested again, and the library check no longer lists them.
After a split, WaveMP remembers the two songs the same way.

The page of a song of the inbox lists these songs in the section **Not the same song**, with the reason (**Split** or
**Dismissed**) and the date. **Undo** takes the mark back, so the songs can be suggested again.

## Through the API

Merging and splitting are part of the API for admins (permission `MergeSongs` of the session):

- `GET /api/v1/tracks/{id}/duplicates` lists the possible duplicates of a song, each with `mergeKind`
  (`AudioAndVideo` or `SameKind`). `GET /api/v1/track-reviews?possibleDuplicates=true` lists the unreviewed songs that
  have one.
- `POST /api/v1/track-merges/preview` shows what a merge does, `POST /api/v1/track-merges` merges. The body names the
  songs (`trackIds`, 2 to 10) and optionally the files to keep (`audioFileId`, `videoFileId`).
- `POST /api/v1/tracks/{id}/splits/preview` lists the files of a song and what a split does,
  `POST /api/v1/tracks/{id}/splits` splits (`fileIds`, optional `baseName`) and answers `201` with the new song.
- `GET /api/v1/tracks/{id}/distinctions` lists the songs marked as not the same song,
  `PUT /api/v1/tracks/{id}/distinctions/{otherId}` marks two songs and `DELETE` on the same path takes the mark back.

Problems are reported with the codes `track.not_found`, `track.file_not_found`, `track.sources_differ`,
`track.source_unavailable`, `track.name_taken`, `track.not_movable`, `track.split_needs_media` and
`track.distinction_not_found`.
