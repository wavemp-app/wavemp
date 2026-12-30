# WaveMP M12: Library and import

The twelfth milestone of WaveMP is about getting music into the library and keeping the library in order. New files come in by upload, by a watched import folder or from a ripped audio CD, and every file passes the same checks. Files WaveMP removes or replaces go into a trash first, admins can delete and merge songs, and a clean-up finds files nobody uses. Your playlists can move in from files, from Spotify, Apple Music and YouTube Music and from Plex, Jellyfin, Emby and Navidrome, and a library file of the Music app or iTunes brings its playlists, ratings and plays. Personal API keys let your own tools use WaveMP, and every artist, album and song now has one picture by simple rules.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M11, keeps your library and everything attached to it: favorites, ratings, plays, playlists, pictures and lyrics.
- **Nothing to do.** The database is updated at the first start. Automatic organizing is off, the import folder only works once you mount it, and nobody but admins may import files until an admin allows it.
- **One longer scan.** The first scan after the update reads every audio and video file once more to find copy-protected and damaged files (see [Copy-protected and damaged files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/protected-files.md)).
- **Pictures.** The first start gives every album and artist its one picture file (see [One picture for everything](#one-picture-for-everything)).

## Trash for media files

WaveMP never deletes a file of your media folders directly any more, see [Trash](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/trash.md):

- **Every removal goes through the trash.** Replaced pictures and lyrics files, deleted songs, files a merge does not keep and files removed by the clean-up move into a hidden trash folder of their media folder. The scan and the organizer ignore it.
- **The trash page.** **Administration > Library > Open trash** lists the files with the reason (replaced, deleted, merged, cleaned up), the time of the move, the time they are deleted for good and their size. **Restore** puts a file back, **Delete for good** and **Empty trash** ask first.
- **How long files stay.** From 1 to 365 days, 30 by default. The job **Trash clean-up** deletes files whose days are up.

## Importing files

New audio and video files come in through one import, see [Importing files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/import.md):

- **Upload in the web app.** Choose **Import files** in the menu of your profile, drop files or choose them, and follow every import live with its status. An interrupted upload goes on where it stopped.
- **Checked and filed.** Each file is checked (it must be complete and contain sound or a picture WaveMP can decode), its tags are read, it is placed in the media folder with the layout template, and the new song shows up in the review inbox. A possible duplicate is marked.
- **Who may import.** Admins always. Other profiles once an admin switches on **May import files** for them.

### The import folder

The folder `/import` is watched, see [Import folder](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/import-folder.md). Drop files into it, for example through a share of your NAS, and WaveMP takes them by itself once they are complete. Folders are fine. Files that cannot be imported move to `_failed` next to a text file that names the reason. **Duplicates** can be imported for review or skipped. The templates for TrueNAS, Unraid and ZimaOS or CasaOS have a field for the folder, and the guide has a step-by-step example with an SMB share on TrueNAS.

### Ripped audio CDs

A program on the computer with the CD drive can send a disc to WaveMP, see [Ripping audio CDs](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/audio-cds.md). The server looks the disc up on MusicBrainz, encodes the tracks to FLAC, writes the tags, fetches the cover and imports the songs. The native apps are going to read discs this way; until then any program can use the API.

### Copy-protected and damaged files

WaveMP recognizes files with copy protection (DRM), for example old store purchases, and files of which nothing can be decoded, see [Copy-protected and damaged files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/protected-files.md). It never plays or changes them and does not try to get around the protection. Admins see them in the section **Protected files** of the review inbox and in the results of scans and of the library check. A file of which nothing can be decoded no longer becomes a song when it is imported.

## Keeping the library in order

### Deleting songs and files

As admin, delete a whole song or single files of it, see [Deleting songs and files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/delete-songs.md). The song menu has **Delete song**, the review inbox and the files of a song list every file with a delete button. WaveMP shows first what goes into the trash and what the song loses (plays, ratings, playlist entries and favorites of all profiles) and only then deletes. If a file cannot be moved, nothing is deleted.

### Merging and splitting songs

Possible duplicates are listed in the review inbox and on the page of a song, see [Merging and splitting songs](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/merge-songs.md). A music video and an audio file with different names become one song, and duplicates of the same kind keep the best file while the others go into the trash. The preview shows what happens to every file and what moves to the song that stays; plays, ratings, favorites and playlist entries are kept. The opposite also works: files that were joined by mistake can be split into songs.

### Cleaning up unused files

**Clean up unused files** in **Administration > Library** finds unused pictures, lyrics files without a song, copies of replaced pictures and lyrics, online covers without an album, empty folders, leftovers of aborted operations, the cache and unknown files, see [Cleaning up unused files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/library-cleanup.md). You see everything it found, select what to remove, and WaveMP checks again right before it removes anything. Files in the media folders go into the trash.

### Automatic organizing

With **Organize automatically** in the **File layout** settings, songs follow the layout template on their own after you change them, see [Automatic organizing](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/automatic-organizing.md). Saving tags, changing covers, applying online album info and confirming new songs in the review inbox move the files a few seconds later, all together under one name. Every move is logged and can be undone, nothing moves while a song is playing, and the setting is off by default.

### The review inbox

Reviewing a song has become a page of its own, see [Reviewing a song](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/review-songs.md):

- **Save.** **Save** writes your changes and stays on the song; **Save and mark as reviewed** goes on to the next one.
- **Look up online.** **Search online** shows what it searched by (title, artist and album). Change the terms to search again and choose which fields to take over; the cover of the release is taken if the song has none.
- **Files and duplicates.** The page lists the files of the song with delete buttons and the possible duplicates with **Merge**.

## One picture for everything

Every artist, album and song has at most one picture, by fixed rules, see [Covers and pictures](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/covers.md):

- **Fixed file names.** `artist.jpg` for an artist, `cover.jpg` for an album (or `<Album>.album.jpg` in a folder with several albums) and `Song.jpg` next to a song.
- **What is shown.** An album shows its picture, a song the picture of its album and otherwise its own cover, and an artist its picture. Without one, a placeholder shows. Artist pictures are never used for songs or albums. There are no other fallbacks and no settings for them.
- **After the update.** Albums and artists get their picture file from the picture the earlier version showed, without replacing any file. The old files stay and the clean-up lists them as unused pictures.

## Your tools: API keys

Personal API keys let tools such as n8n or Home Assistant use WaveMP as one of your profiles, see [API keys](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/api-keys.md). Create them in **Settings > API keys**, choose what each key may do (read the library, control playback, change the own collection, upload files, administration) and copy the key once. The list shows when a tool last used a key, and you can revoke it at any time. A key never allows more than its profile, and managing keys, profiles and connected accounts always needs the profile itself.

## Moving your playlists in

### Playlist files and tables

**Import playlists** on the **Playlists** page reads M3U, WPL, ZPL, ASX, PLS, B4S, XSPF and JSPF files and tables as CSV, TSV or JSON, see [Importing playlists](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/playlist-import.md). For a table you say which column holds what, and the preview changes with every choice. Presets set all columns at once for the exports of Exportify, Soundiiz and TuneMyMusic, and you can save your own. The guide explains how to export playlists from Deezer and Amazon Music. Songs the library does not have stay in the playlist as wanted songs.

### Library file of the Music app or iTunes

**Settings > Import a library file** reads a `Library.xml` and takes over playlists, star ratings, play counts and, for admins, dates added, see [Importing a library file](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/library-import.md). You see what the file holds before anything is stored, and you can import again later.

### Spotify, Apple Music and YouTube Music

**From Spotify**, **From Apple Music** and **From YouTube Music** import the playlists of your account, see [Importing playlists from streaming services](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/service-playlist-import.md). Importing a playlist again brings it up to date with the service. No music is downloaded.

### Plex, Jellyfin, Emby and Navidrome

Connect a server under **Settings > Media servers** and import its playlists, see [Importing playlists from media servers](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/media-server-playlist-import.md). Songs are found by the path of their file and then by title, artist, album and length. If you like, the ratings and play counts of the server are taken over for the songs of the imported playlists. WaveMP only reads from the server.

## Fixes

- **Songs without readable sound.** A file of which nothing can be decoded no longer becomes a song through the scan or the import; random bytes with an audio extension are refused.
- **Media sources.** The media sources no longer show the paths of the server to every profile.
- **Real-time connections.** When an admin changes the role of a profile or whether it may import files, its open connections close and connect again with the new rights.

## Security

- **Picture downloads.** A picture loaded from an address never reaches the server itself, link-local addresses or, by default, your local network, also not after a redirect or through a proxy, and the answer for a refused or unknown name no longer tells which names exist in your network. Admins can allow the local network with `ImageDownloads__AllowLocalNetwork=true`.
- **Media servers.** Connections to media servers never reach the server itself, its database or link-local addresses.
- **Sign-ins at Spotify and Google.** Every sign-in attempt works once, and the return address is no longer taken from the request.

## For developers

- **Import.** Files are uploaded with the new import endpoints, and the list of imports follows the server live; `asyncapi.yaml` describes the events. The import folder and the settings of the trash have their own endpoints.
- **Trash.** `GET /api/v1/trash/files`, `GET /api/v1/trash/summary`, restoring, deleting for good and emptying, and `GET` and `PATCH /api/v1/settings/trash`.
- **Deleting and merging.** `GET /api/v1/tracks/{id}/deletion-preview` and `DELETE /api/v1/tracks/{id}`, plus previews for merging and splitting; the permission `DeleteSongs` is part of the session.
- **API keys.** Keys carry permissions; endpoints list the permissions they accept in the OpenAPI document, and an endpoint without one never accepts a key.
- **Audio CDs.** `POST /api/v1/cd-rips` starts a disc and `PUT /api/v1/cd-rips/{id}/tracks/{number}/audio` sends a track.
- **Library file.** `POST /api/v1/me/library-import-previews` and `POST /api/v1/me/library-imports`.
- **Protected files.** `GET /api/v1/protected-files`; files and scan results carry `file.protected` and `file.unreadable`.

All changes add to `/api/v1`, and all new endpoints and values are described in the OpenAPI document.

## Upgrade notes

- **Mounting the import folder.** To use the import folder, mount a writable folder as `/import` (see [Import folder](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/import-folder.md)); the templates under `deploy/` have a field for it.
- **Own picture settings.** The cover rules of the library settings, of single albums and songs and the covers chosen per song under **Administration > Files** are gone, see [Covers and pictures](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/covers.md#after-the-update).
- **Own audio extensions.** If you saved your own list of audio extensions before, add `m4p` to see copy-protected files (see [Copy-protected and damaged files](https://github.com/wavemp-app/wavemp/blob/v1.0.268/docs/guide/protected-files.md)).
- **Local network pictures.** Loading a picture from an address in your home network needs `ImageDownloads__AllowLocalNetwork=true`.

## Known limitations

- Amazon Music and Deezer have no open interface for playlists; their playlists come in through an exported file.
- Spotify shares the songs only of your own playlists and of the playlists you collaborate on.
- A whole audio CD takes up to about 900 MB in `/data/cd-rips` until it is encoded.
- Files in the trash stay until their days are up, and only while their media folder is available can they be restored or deleted.
