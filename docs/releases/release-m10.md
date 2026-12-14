# WaveMP M10: Discovery and services

The tenth milestone of WaveMP is about finding music you love again and connecting the services around it. An endless radio of your own opens the home page and steers itself by your skips, favorites and stars, songs can get the thumbs down so nothing random ever plays them, and moods from your tags become chips and pages of their own. Playlists from other players and services come in as files, and the songs your library does not have yet wait as wanted songs until they arrive. Admins enter the keys of external services on one page with a guide and a test for each, and every profile can remote-control its own Spotify account and play its Apple Music playlists. Pictures of the library are now stored next to your media files, come from a file, a drop, a paste or an address, and every picture or lyrics file an admin replaces is kept and can be restored. The app installed on the Home Screen of an iPhone or iPad now looks like any other app, with a status bar in the color of the header and a tab bar down to the bottom edge.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M9, keeps your library and everything attached to it: favorites, ratings, plays, playlists, cover rules and the corrections of song start and end.
- **Covers move next to your files.** At every start, WaveMP moves the covers that earlier versions kept under `/data`, such as the covers of the online search for album info, next to the media files of their album or song, and an uploaded artist picture into the folder of its artist if the artist has a folder of its own and no picture there (see [Pictures of the library](#pictures-of-the-library)). It never replaces a file in your media folder: if the name is taken, it takes the next free name or leaves the cover where it is. It copies the picture unchanged, reads it back and compares it, and removes the copy under `/data` only after the library shows the new file. A media folder that cannot be written keeps its covers under `/data`.
- **The first scan reads your files once more.** It reads all audio files again to find their moods (see [Moods](#moods)). Nothing is written into your files.
- **Letter groups are computed once.** The first start gives every song, album, artist, genre and mood the key it is sorted and grouped by, before the library is shown.
- **The fanart.tv key moves.** A fanart.tv key you entered under **Administration > Library** moves to the new page **Services and keys** at the first start and is stored encrypted from then on (see [Services and keys](#services-and-keys)). Exports of the database made before the update still contain it in plain text.
- **One star no longer means "never".** Autoplay used to leave out songs with one star. Now they only come less often, and the new thumbs down is what keeps a song out of autoplay and every other random choice (see [Thumbs down and Shuffle all](#thumbs-down-and-shuffle-all)).
- **Pictures of profiles.** Only admins change the pictures of profiles now, under **Administration > Profiles**; the settings of other profiles say so.
- **The app on the Home Screen.** iOS keeps the settings of an installed app from the moment it was added. Remove WaveMP from the Home Screen of your iPhone or iPad and add it again from Safari (**Share > Add to Home Screen**) to get the new status bar (see [The app on the Home Screen](#the-app-on-the-home-screen)).

## Discovery

### Radio

**Your radio** opens the home page: endless music chosen from what you listen to, started and stopped with one button and an animated signal while it plays.

- **What it plays.** Songs of your artists, genres, moods and decades, songs you heard in the same sessions or keep in the same playlists, your favorites and songs with four or five stars, recent plays weighing more than old ones. About a fifth of its songs are similar songs you played rarely or never, so it stays fresh.
- **What it avoids.** Songs you often skip, songs with one or two stars and songs you played in the last 24 hours come less often, songs with the thumbs down never, and every song plays only once in a radio.
- **It learns while it plays.** Skipping a song before it counts as played makes songs of that artist come less often; marking a song of the radio as favorite brings similar songs more often.
- **More radios.** Below it, chips start the radio of a genre, a mood or an artist you listen to most, and **Start radio** in the context menu of a song, an album or an artist starts a radio from it. A song radio plays the song first; an album radio plays songs like the album, but not the album itself.
- **Now Playing.** A radio replaces the queue and turns repeat off. **Now Playing** lists its next songs below the queue, where you play or remove one, and **Stop radio** ends it.
- **On your other devices.** A radio started on a remote plays as a real radio on the device it controls and keeps choosing songs there, also after either of them is reloaded or the music moves to another device. The remote lists the waiting songs, plays or removes them on the device that plays, names that device, and shows **Picking songs…** while the first songs are chosen.

### Thumbs down and Shuffle all

- **Thumbs down.** Next to the heart of a song, in the transport bar, the full-screen player, song and playlist lists, on the page of a song and in its context menu (**Give a thumbs down**), the thumbs down marks a song you do not want to hear by chance. Heart and thumbs down exclude each other, so one takes the other back. The thumbs down is private: it belongs to your profile only, does not count as your music, and no statistic or recap shows it.
- **Never by chance, always on purpose.** **Shuffle all**, autoplay, the radio and the random songs of Subsonic apps never choose a song with the thumbs down, while its album, its artist, a playlist or the song itself still play it, also shuffled.
- **Shuffle all.** **Shuffle all** above **Library > Songs** plays your whole library at random, following **My music** and the media folder you chose. Songs with more stars come more often: compared with a song without stars or with three, one star comes a quarter as often, two stars half as often, four stars one and a half times and five stars twice as often, and a favorite one and a half times as often again.
- **Smart playlists.** The new field **Thumbs down** finds the songs you gave it.

### Moods

WaveMP now reads the mood of a song from its tags: `MOOD` in FLAC, Ogg and Opus files, `TMOO` (or a `MOOD` text field) in MP3 files, the `MOOD` field of MP4 files and the mood fields of WMA and APE files, and the mood tag of videos.

- **Mood pages.** Every mood has a page of its own with its songs, sortable and also as a plain list. In the themes that show the genres of your library as chips on the home page, Backstage and Encore, its largest moods follow as chips that open these pages.
- **On the page of a song.** The mood of a song links to its page.
- **In the editor.** **Edit metadata** has a field **Mood**. WaveMP writes it into audio files only, never into videos, and keeps the previous mood with the other previous tags.

## Library

### Pictures of the library

- **From anywhere.** The covers of albums and songs (the new section **New cover** of their editors), the pictures of artists and profiles, the covers of playlists and own albums all take a picture in four ways: a file, a picture or address dragged from another tab or the file manager, a picture or address pasted with Ctrl+V (Cmd+V), or an address typed in with **Load**. WaveMP loads an address itself, once, and never shows pictures from other sites.
- **Clean pictures.** Every new picture is decoded and written anew as JPEG without the metadata of the original, such as the camera or the location.
- **Next to your files.** So every other player finds them too, the cover of a song is stored as `Song.jpg` next to the song, the cover of an album as `cover.jpg` in its folder, or as `<Album>.album.jpg` if the folder holds several albums, and the picture of an artist as `artist.jpg` in its folder if it has one of its own. Covers from the online search for album info are stored the same way. If a folder cannot be written, the picture stays under `/data` and the editor says so.

### Nothing is lost when you replace a file

- **Replaced pictures.** Only you replace a picture in your media folder, and only by choosing a new one yourself. Before that, WaveMP copies the old picture to `/data/library-images/replaced`, reads the copy back and compares it; if that fails, nothing is replaced. **Replaced pictures**, in the editors of albums and songs and in **Change picture** of an artist, lists these copies with a preview, the time, the file name and the size; **Restore** puts one back exactly as it was, and a restore can be undone the same way.
- **Replaced lyrics.** A `.lrc` file you replace by choosing lyrics from LRCLIB or uploading your own is kept the same way in `/data/lyrics/replaced`. **Replaced lyrics**, in the lyrics of the page of a song, lists the copies with the first lines and whether they are synced, and **Restore** writes one back byte for byte.
- **Automatic processes never replace.** Scans, the download of lyrics, the song analysis, the organizing of files and the moves at the start only ever create new files under a free name.

Keep both folders in your backup (see [Backup & Restore](https://github.com/wavemp-app/wavemp/blob/v1.0.211/README.md#backup--restore)).

### Import playlists and wanted songs

- **Import playlists.** **Import playlists** on the **Playlists** page reads an M3U or M3U8 playlist, the CSV file of an export tool (several playlists in one file, too) or the library XML a music app exports, chosen or dropped. Before anything is stored, a preview shows every playlist with the songs the library has, the songs it does not have and possible matches; pick the playlists, change their names and choose **Import**. Songs are found by the path of their file, otherwise by title and artist, with album and length deciding between several versions.
- **Wanted songs.** A song the library does not have keeps its place in the playlist, greyed out with the mark **Not in the library yet**. It never plays and does not count for favorites, plays or statistics. As soon as a scan finds its file, or you correct the tags of a song so that it matches, it becomes a normal song of the playlist at the same place.
- **For admins.** **Wanted songs**, at the top of **Administration > Review**, lists the wanted songs of all profiles: who wants each song, in which playlists and since when. Songs of the library that come close, such as another version or a small typo, stand beside it as possible matches with the differences marked: **This is the song**, **Not this song** or **Edit metadata**. **Will not be added** marks a song you do not plan to get. WaveMP never links a possible match on its own.

### Letter groups

The letters of long lists, their group headings, the quick-jump overview and the letter bar now come from the same order for every list. A name that starts with an emoji, a symbol or punctuation belongs to the letter of its first letter or digit, so it no longer opens a second group in the middle of the list; only names without any letter or digit go to **#**, which comes last. The letter bar shows only the letters that exist, and genres got letter groups and quick jump as well.

### Artist pictures online

- **Previews that show.** The pictures found online for an artist now show their previews in the list, and the crop view gets its picture far more reliably, because the server loads each picture only once.
- **Clear messages.** When a service limits the requests, WaveMP pauses its requests to that service for as long as it asks, says so and tells you when to try again ("Try again in 2 minutes."). A service without a picture for the artist says so instead of "not reachable". The same applies to the online search for album info and its covers.

## Services

### Services and keys

The new page **Services and keys** (on **Administration > Library**) holds the keys of external services: fanart.tv, the Last.fm API account and the MusicKit key for Apple Music. Each service shows what it enables and what happens without it, a numbered guide with links to the official pages, its state and when it was last tested. **Test** checks a key with the service. Keys are stored encrypted with the keys in `/data/keys` and are never shown again; an empty field keeps the stored value.

### Scrobbling

Each scrobbling account in **Settings** now explains what it does, has a step-by-step guide for Last.fm and ListenBrainz and a **Test** button that checks the connection of your profile.

### Spotify and Apple Music

WaveMP can now reach your accounts at Spotify and Apple Music. They stay apart from your own music: **Streaming services** in the sidebar opens a page per service that says the music plays at the service, and WaveMP never downloads or keeps it.

- **Spotify.** Each profile sets up its own Spotify app under **Settings > Streaming services > Spotify**, with a guide, and connects its Spotify account. The page of Spotify shows what plays on your account with its artwork, plays, pauses, skips, seeks and sets the volume, chooses the Spotify Connect device, and lists your playlists, liked songs and saved albums. The server talks to Spotify for you, so the secret and the tokens of your account never reach the browser.
- **Apple Music.** Once an admin entered a MusicKit key under **Services and keys**, every profile with an Apple Music subscription signs in on the page of Apple Music and plays the playlists of its library in the browser.
- **One source at a time.** While a service plays, the transport bar shows it with its artwork instead of your own player; playing your own music pauses the service and the other way round, and **Back to my music** brings your own player back.

## Player

- **Casting a video without sound.** In the video view, a music video without a sound track now casts the audio file of the song instead of a silent video, at the same moment of the song.
- **Visualizations on phones.** When a phone starts the audio processing late, the music now moves over to it as soon as it starts, so the visualization runs without a tap.
- **Pause stays pause.** A transcoded song or video paused right after it started no longer starts again by itself a moment later.
- **Pause from a remote.** A pause sent from another device right after a device started playing is no longer lost, and the remotes show the right state.
- **Choosing in the queue.** Choosing a song of the queue in the last moments of the song before no longer skips past the song you chose.

## The app on the Home Screen

The app installed on the Home Screen of an iPhone or iPad now looks like any other app, in every theme, light and dark:

- **Status bar.** The status bar is a calm, solid area in the color of the header, without blur, band or visible edge, and it follows a theme you choose in the app. The app remembers the color of the last theme, so the status bar has it from the start.
- **Down to the edges.** The tab bar reaches the bottom edge of the screen with its icons just above the home indicator, and on a phone held sideways the bars reach the side edges while their content stays clear of the camera.

Remove the app from the Home Screen and add it again to get these changes (see [Upgrading](#upgrading)).

## Themes

- **Narrow desktops.** Heart, thumbs down and stars of the current song no longer run under the mode buttons in narrow windows, in every theme; in Petal the mode switch is no longer cut off.
- **Admin navigation on phones.** In Meadow and Daylight, the line under the current page of the administration now sits under the right entry when the navigation wraps onto several rows.
- **Status bar and header.** Every shipped theme gives the installed app a header that starts in exactly the color of the status bar, while browser tabs keep their look.
- **New parts styled.** All shipped themes style the thumbs down like the heart, the radio, the moods, the new picture dialogs, the replaced pictures and lyrics, the playlist import and the wanted songs, the services and the streaming pages.

### Theme API

The theme API goes from version 10 to version 16: version 11 moves the fanart.tv key to the services page, version 12 adds pictures from files, drops, pastes and addresses, version 13 gives the actions of the current song an area of their own in the transport bar, version 14 takes the letter groups from the server, and versions 15 and 16 let the app own the safe areas of the screen and the strip behind the status bar. It also gains parts for the radio, the thumbs down, moods, replaced pictures and lyrics, the playlist import and wanted songs, the services and their guides, and the streaming services, and a theme may give the installed app a plain header with `@media (display-mode: standalone)`. Uploaded themes written for version 5 to 15 are still accepted; [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.211/THEMING.md) describes what changed in each version and the new rules for the status bar and the header.

## Fixes

- **Jobs that never ran.** **Administration > Jobs** and **Backups** no longer show a job that never ran as **Queued**.
- **Empty values.** Places that showed a value that does not exist now show nothing: the fields of a video in **Song start and end** of a song without a video, "0 added / 0 updated / 0 removed" in the history of a scan without statistics, an empty path in the library check, and an empty release line in the online search for album info.
- **Uploads with their type.** Covers of playlists and own albums and the videos of recaps are now uploaded with their real file type, so a proxy that checks it no longer refuses them.

## Subsonic apps

- **Random songs.** `getRandomSongs` follows the profile like **Shuffle all**: songs with more stars and favorites come more often, songs with the thumbs down never.
- **Similar songs.** `getSimilarSongs` (for a song, an album or an artist) and `getSimilarSongs2` are now answered by the radio.

## For developers

- **Thumbs down and random songs.** `PUT` and `DELETE /api/v1/me/dislikes/tracks/{id}` set and remove the thumbs down, tracks name `isDisliked`, and `GET /api/v1/me/random-tracks` draws weighted random songs with `limit`, `myMusic` and `sourceId`. Smart playlists know the field `Disliked`.
- **Radio.** `POST /api/v1/me/radio/next` chooses the next songs of a station (`Personal`, `Genre`, `Mood`, `Artist`, `Album` or `Track`) from the songs played, skipped and removed so far, `GET /api/v1/me/radio/stations` lists the stations to offer, and `POST /api/v1/me/skips` records a skip. The playback state of a profile and the live state of its devices carry the `radio`, the device hub has the commands `StartRadio`, `StopRadio`, `PlayWaitingEntry` and `RemoveWaitingEntry`, and the queue of a device names its `waiting` songs.
- **Moods.** `GET /api/v1/moods` and `/api/v1/moods/groups` list the moods; tracks and their metadata name `mood`, and `ListTracks` and `ListTrackGroups` take a `mood` filter.
- **Groups.** Every entry of a sorted list carries its `group`, and `GET /api/v1/genres/groups` joins the group endpoints.
- **Pictures.** `PUT /api/v1/albums/{id}/cover` and `PUT /api/v1/tracks/{id}/cover` set a cover and name the `storage` (`MediaFolder` or `DataFolder`), and `POST /api/v1/image-downloads` loads a picture from an address. `GET .../cover/versions` of albums and tracks and `GET /api/v1/artists/{id}/picture/versions` list replaced pictures, `GET /api/v1/picture-versions/{id}/picture` delivers one, and `POST .../versions/{versionId}/restorations` restores it. `PUT /api/v1/me/avatar` is for admins only.
- **Lyrics.** `GET /api/v1/tracks/{id}/lyrics/versions` lists replaced lyrics files and `POST .../lyrics/versions/{versionId}/restorations` restores one.
- **Playlist import.** `POST /api/v1/me/playlist-import-previews` and `POST /api/v1/me/playlist-imports` import playlists; `/api/v1/wanted-tracks` lists, reads and declines wanted songs, `PUT .../{id}/track` confirms a match and `DELETE .../{id}/possible-matches/{trackId}` rejects one. Playlist entries name an optional `wantedTrack`.
- **Services.** `/api/v1/service-keys` (admins) and `/api/v1/me/service-keys` (the keys of a profile) list, set, remove and test keys without ever returning a value; `POST /api/v1/me/scrobbling/{service}/tests` tests a scrobbling connection.
- **Streaming services.** `GET /api/v1/me/streaming-services` lists the services, `/api/v1/me/spotify/...` connects Spotify and proxies its player, devices, commands, playlists, liked songs and albums, and `GET /api/v1/me/apple-music/developer-token` hands out a developer token for MusicKit.
- **Rate limits.** Answers with `lookup.rate_limited`, `artist.picture_lookup_rate_limited`, `lyrics.rate_limited` and `streaming.rate_limited` are `503` and carry `Retry-After` in seconds when the wait is known. Candidates of the online lookup of artist pictures carry a signed `previewUrl`.
- **New error codes:** `key.not_set`, `key.set_by_environment`, `image.not_loaded`, `picture.backup_failed`, `picture.version_not_found`, `picture.version_damaged`, `lyrics.backup_failed`, `lyrics.version_not_found`, `lyrics.version_damaged`, `artist.picture_lookup_rate_limited`, `artist.picture_lookup_no_picture`, `lookup.rate_limited`, `radio.seed_not_found`, `playlist.import_unrecognized`, `playlist.import_empty`, `playlist.import_too_large`, `wanted.not_found`, `wanted.match_not_found` and the `streaming.*` codes.
- **New settings:** `Analysis__LowPriority`, `OnlineMetadata__RateLimitWait`, `OnlineMetadata__MaxRateLimitWait` and `Streaming__PreviewSignedUrlLifetime`; the [README](https://github.com/wavemp-app/wavemp/blob/v1.0.211/README.md#settings) describes them.
- **Building from source.** The development compose file publishes the app on `127.0.0.1` only.

All new endpoints and codes are described in the OpenAPI document.

## Upgrade notes

- **Covers move at the start.** Covers kept under `/data` move next to your media files where the folder can be written, without ever replacing a file, see [Upgrading](#upgrading).
- **The first scan takes longer.** It reads all audio files once more for their moods.
- **One star.** Songs with one star now play in autoplay, only less often; give them the thumbs down to keep them out.
- **Back up the new folders.** `/data/library-images/replaced`, `/data/lyrics/replaced` and `/data/keys` belong in your backup; without `/data/keys` the keys of the services and the connections to Spotify have to be entered again.
- **Home Screen app.** Remove WaveMP from the Home Screen of your iPhone or iPad and add it again.
- **Uploaded themes.** Themes written for an earlier theme API version still load, but themes that styled the fanart.tv key field, the grid areas of the transport bar, the disabled letters of the letter bar or the strip behind the status bar should be checked and uploaded in a new version.

## Known limitations

- Spotify allows the remote control only with Spotify Premium; a Spotify app in development mode can be used by at most 5 Spotify accounts, and Spotify accepts only HTTPS addresses (or `127.0.0.1`) for the connection, so open WaveMP at such an address before you connect.
- Apple Music needs a MusicKit key of a paid membership in the Apple Developer Program, which WaveMP does not ship, and lists only the playlists of your Apple Music library.
- On the iPad, the status bar of the installed app keeps the color it had at launch after you choose another theme in the app, until the app is opened again.
- Subsonic apps have no counterpart of the thumbs down; their random songs and similar songs still never choose such a song.
- Copies of replaced pictures and lyrics stay until you delete them from `/data` yourself.
