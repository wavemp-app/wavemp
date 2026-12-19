# Deleting songs and files

As admin you can delete a whole song, or single files of a song, for example a bad audio file when a better one lies
next to it. WaveMP never deletes the files directly: they go into the [trash](trash.md) of their media folder, where
you can restore them until their days are up.

## Where you delete

- **Song menu:** open the menu of a song anywhere in the app (right click, long press or **More options**) and choose
  **Delete song**. The entry is there for admins only and works on one song at a time; with several songs selected it
  is greyed out.
- **Review inbox:** on the page of a song of the inbox (**Administration > Review**, then a song), the section
  **Files** below the editor lists every file of the song with a delete button, and **Delete song** next to **Skip**
  deletes the whole song. After a song is deleted, the next unreviewed song opens.
- **Files of a song:** **Show files** in the song menu opens the files of the song. **Delete song** at the top deletes
  the whole song, and the section **All files** at the end lists every file of the song with a delete button.

## What you see before anything is deleted

WaveMP always asks first and shows what the server will do:

- every file that goes into the trash, with its kind (audio, video, picture or lyrics) and its size,
- the number of files and their total size,
- when only some files go, how many files the song keeps,
- when the whole song goes, how many plays, ratings, playlist entries and favorites of all profiles go with it.

Choose **Delete song** or **Delete files** to go ahead, or **Cancel** to change nothing.

## What stays and what goes

- **Single files:** the files go into the trash and the song stays in the library with its other files. It keeps its
  plays, ratings, playlist entries and favorites. If you delete the file the song played, it plays the best of the
  files left.
- **The last audio and video file:** a song needs an audio or a video file. If the files you delete would leave the
  song without both, the whole song is deleted instead, with all its files, including its cover picture and lyrics
  file. The dialog says so before you confirm.
- **The whole song:** all its files go into the trash and the song leaves the library. Its plays, ratings, playlist
  entries and favorites go with it, for every profile. An album or artist without any other song leaves the library as
  well.

Files that WaveMP shares between songs, such as the cover of an album (`cover.jpg` in its folder), are not files of a
single song and stay where they are.

All files go together: if one of them cannot be moved into the trash (for example because the media folder is mounted
read-only), nothing is deleted and the dialog tells you why. Nothing can be deleted while the media folder of the song
is not available, for example while its drive is not mounted.

## Getting files back

In the trash (**Administration > Library**, section **Trash**, **Open trash**) the deleted files are listed with the
reason **Deleted**. **Restore** puts a file back at its old place, and the next scan (or the file watcher, if it is
on) adds it to the library again. A song that was deleted as a whole comes back as a new song of the review inbox:
its plays, ratings, playlist entries and favorites do not come back.

## Through the API

Deleting is part of the API for admins (permission `DeleteSongs` of the session):

- `GET /api/v1/tracks/{id}/deletion-preview` shows what deleting the whole song removes, and
  `DELETE /api/v1/tracks/{id}` deletes it.
- `POST /api/v1/tracks/{id}/file-deletions/preview` and `POST /api/v1/tracks/{id}/file-deletions` do the same for
  files of the song, given as `fileIds` (the ids of `GET /api/v1/tracks/{id}/files`, at most 100).

All four answer with the files, their total size, whether the song leaves the library (`deletesSong`), the number of
files it keeps and the number of plays, ratings, playlist entries and favorites that go with it. Problems are reported
with the codes `track.not_found`, `track.file_not_found`, `track.source_unavailable` and `track.not_deletable`.
