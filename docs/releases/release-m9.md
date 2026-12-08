# WaveMP M9: Library and playback

The ninth milestone of WaveMP is about a library that knows who is who and a player that treats songs and their videos as one. Songs and albums can have several artists, each a main or a featured artist, and names that differ only in spelling, accents or punctuation now mean the same artist, album or genre. The search forgives typos and symbols and finds artists by their aliases, lyrics are found far more often and can be searched and uploaded by hand, and the cover rules are set once for the whole library. WaveMP now finds where the song really starts and ends in an audio file and a music video, so switching between them lands on the same moment of the song at the same loudness, on the computer as well as on a casting device. Videos play more smoothly, fill the full-screen player on phones, and three new themes, Backstage, Petal and Encore, join a Classic 9x with a new pixel font.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M8, keeps your library and everything attached to it: favorites, ratings, plays, playlists, cover rules and the corrected start of videos.
- **Names that belong together are joined.** The first start after the update joins artists, albums and genres whose names differ only in letter case, accents, spaces or punctuation, before the library is shown (see [Names that belong together](#names-that-belong-together)). The entry found first keeps its name and gets the songs of the others, and their favorites, cover rules, online covers, pictures and the lists in the player go with them. The database export WaveMP makes before every update keeps the state before (see [Backup & Restore](https://github.com/wavemp-app/wavemp/blob/v1.0.174/README.md#backup--restore)).
- **The first scan reads your files once more.** It reads all audio files again to find their MusicBrainz ids and the separate values of several artists. Until then, every song keeps the one artist it had.
- **The library is analyzed once.** After the first full scan, the new job **Analyze songs** looks at every audio file and video of the library in the background, newest songs first, to find where the song lies in it (see [Music and music videos together](#music-and-music-videos-together)). With a large library this takes a while; it runs at a low priority and waits while someone plays a transcoded song or video. Until a song is analyzed, it plays its files as before.
- **The start of a video moves.** The offset of a video set under **Video sync** on the page of a song becomes the start of the song in the video, in the new section **Song start and end** of the metadata editor.
- **Cover rules.** The covers of songs are now set once for the whole library (see [Covers](#covers)). The setting starts at its default, **Own first**; if you had changed the order for the whole library before, choose it again under **Administration > Library**. Rules set for single albums and songs are kept as their exceptions.
- **Lyrics are looked up again.** While **Download lyrics from LRCLIB** is switched on, songs that LRCLIB had no lyrics for are looked up again at once with the better lookup, instead of after 30 days.

## Library

### Several artists per song

A song now has an ordered list of artists, each a main or a featured artist, and an album an ordered list of album artists.

- **From your tags.** WaveMP reads the artists from the multi-value tags of your files: the fields `ARTISTS` and `ALBUMARTISTS` as MusicBrainz Picard writes them, several values of the artist fields in FLAC, Ogg and MP4, and the separate values of ID3v2.4. A single text is split only at `feat.`, `ft.`, `featuring` and `;`, never at commas, `&`, `and`, `x` or `/`, so `Simon & Garfunkel`, `Earth, Wind & Fire` and `AC/DC` stay one artist.
- **Everywhere.** Every artist of a song is a link of its own. A song shows and counts for all its artists: on their pages, in the filters, smart playlists, statistics, recaps and autoplay. An album is formed by its album artists, or else by the main artists of its songs, so featured artists no longer split an album.
- **A token input in the editor.** **Edit metadata** takes the artists and album artists as chips that suggest the artists of your library while you type. Reorder them by dragging or with the keyboard, and mark each artist as a main or a featured artist. WaveMP writes them into the audio file as separate values where the format has them, and as one readable text such as `A; B feat. C` in the artist field.
- **Safe splitting.** The library check marks songs whose artist name may stand for several artists, such as `A, B` or `A & B`, with **May have several artists** and a suggested split. **Split** writes the suggested artists into the file, **Keep as one artist** keeps the name as it is; WaveMP never splits a name on its own.

### Names that belong together

Artists, albums and genres are now recognized by their normalized names: lower case, without accents, spaces and punctuation. `K.Flay` and `K Flay`, `AC/DC` and `AC-DC`, or `Beyoncé` and `Beyonce` are one artist, and `Hip-Hop` and `hip hop` one genre. Names in every script work the same way, and a name of only symbols such as `!!!` stays apart from others. WaveMP always shows a name from your tags, never the normalized one.

- **MusicBrainz ids first.** Songs that carry a MusicBrainz release id stay in one album even if one of them spells the album name differently, and a song whose artist tag names exactly one MusicBrainz artist id stays with that artist under a new name.
- **Smart playlists keep their rules.** A rule with **is** or **is not** of an artist, album or genre is linked to that entry when you save it, so it keeps working after the entry is renamed or joined with another one. A rule whose name matches no single entry of the library compares the text, and the smart playlist and its editor mark it as **Not in the library**.

### Tolerant search

The search now finds artists, albums and songs however they are typed.

- **Typos and symbols.** Small typos are fine, and symbols that stand for letters work both ways: `!` as i, `$` as s, `@` as a, `0` as o, `3` as e, and `&` or `+` as "and". "pink" finds P!nk, "kesha" finds Ke$ha, "rihana" finds Rihanna and "simon and garfunkel" finds Simon & Garfunkel.
- **Better order.** Exact matches and names that start with your text come first, then the other names that contain it, then aliases, then similar names. The same search filters the lists of the library.
- **Aliases.** Admins manage the other names of an artist with **Aliases** on its page: add a name, remove one, or choose **Take from MusicBrainz** to take the sort name and the aliases of the MusicBrainz artist. Taking over an online picture of an artist takes its aliases as well. The results always show the real name of the artist, and an alias from MusicBrainz that you removed is not taken again.

### Covers

- **One rule for the library.** **Administration > Library** sets what songs show, **Own first** (the default), **Album first** or **Own only**, and what albums without a cover of their own show, **Artist picture** (the default) or **No cover**. Covers come from one level up only: a song never shows the picture of an artist, an album never shows the cover of another album, and the collage of an artist without a picture does not count as its picture.
- **Exceptions in the editors.** Single albums and songs get their exceptions in their editors instead of on their pages: the new **Edit album** on the page of an album, and the section **Cover** in **Edit metadata** of a song, with a preview of the chosen rule, also for songs whose file cannot be written.
- **Online covers per album.** A cover from the online search for album info is now kept for its album in `/data/online-covers`, never as a shared `cover.jpg` in the folder, so two albums in one folder no longer get each other's cover. A cover an earlier version saved in a shared folder stays where it is; search the album again to give it a cover of its own.

### Lyrics

- **Found more often.** If LRCLIB knows no song of the exact length, WaveMP now searches by title and artist, then with the title cleaned of additions such as "(Remastered 2011)", "(Live)" or "feat. ..." and with the main artist only, and at last with the free-text search of LRCLIB. A song without an artist tag takes artist and title from a file name such as `Artist - Title.mp3` for the lookup.
- **Another version.** If LRCLIB only has another version of the song with another length, WaveMP keeps its plain lyrics without times, and the song page and **Now Playing** say that they are not synced to this version.
- **Search lyrics.** Admins choose **Search lyrics** in the lyrics of a song to search LRCLIB with a title and an artist they can change, see the results with album, length and whether they are synced, and save the right ones with **Use lyrics**.
- **Upload lyrics.** **Upload lyrics** takes your own lyrics, pasted or read from a `.lrc` or `.txt` file; lines with times follow the music. With **Also publish to LRCLIB** they are shared with everyone through LRCLIB as well, which can take a few minutes.

## Player

### Music and music videos together

A music video often has an intro before the song and an outro after it. WaveMP now finds where the song lies in every audio file and video and plays them as one song.

- **Song start and end.** After each scan, the job **Analyze songs** compares a video with the audio file of the same song, which also finds parts the video cuts or adds. A file on its own is compared with its synchronized lyrics, otherwise the pauses in the sound mark intro and outro. The analysis also measures the loudness of both files and runs in the background at a low priority.
- **A seamless switch.** **Video** on **Now Playing** plays the sound of the music video, **Cover**, **Visualization** and **Lyrics** play the audio file. Switching the view switches the sound with a short crossfade at the same moment of the song, without a gap or a jump, and both play equally loud. An intro or outro of the video goes to the start or end of the song.
- **Lyrics in time.** Synchronized lyrics follow the song also while the sound of a video with an intro plays; during intro and outro no line is highlighted.
- **Videos without an audio file.** A song that only has a music video skips its intro and outro outside **Video**, as long as the analysis is sure of them. **Settings > Skip intro and outro of music videos without an audio file** turns this off.
- **Check and correct.** Admins see the result in the new section **Song start and end** of the metadata editor: a bar per file shows the parts that belong to the song, how they were found and how sure the analysis is. **Song starts at** and **Song ends at** correct it, **Play the start** and **Play the end** let you listen first, and **Use the analysis** removes your correction. Corrections stay in the database, never in your files. Unsure results and videos that do not match their song appear in the review inbox as **Song start unsure** and **Video does not match the song**, and such a song plays its files as they are. **Analyze again** and **Analyze all songs again** under **Administration > Jobs** analyze one song or the whole library again.

### Casting

Switching between **Video** and the other views while casting now loads the video or the sound on the device at the same moment of the song, after a short pause, and the sound of the video plays as loud as the audio file. Songs that only have a video skip their intro and outro outside **Video** on the device as well. If the device cannot play the other source, it plays on with the current one instead of skipping the song.

### Smoother videos

- **No more stutter.** The video of **Now Playing** follows the music calmly and no longer jumps back and forth while the sound plays smoothly, also on a slow network.
- **Copied instead of transcoded.** If only the container or the sound of a video is the problem, for example H.264 in an MKV file, WaveMP now copies the picture unchanged into an MP4 file and converts the sound if needed, instead of transcoding the video. That takes a few seconds once, needs almost no processor power and plays as smoothly as a file the browser supports.
- **Slow transcodes.** **Administration > Transcoding** shows the speed of every running transcode and warns while one runs slower than real time, with tips for what helps.
- **Video diagnostics.** If a video still stutters, turn on **Settings > Developer > Show video diagnostics** on that device: the video shows how far it is from the music, its speed, seeks, buffer and dropped pictures, with a log of every stutter that **Copy log** puts on the clipboard for a bug report.

### Videos on phones and tablets

- **The whole width.** In the full-screen player on phones and tablets, the video now fills the width of the player, whole and undistorted, and the ambient light fills the room above and below it. Cover and visualization keep their square.
- **Sideways.** A phone held sideways shows the full-screen player in two columns, the picture and the title on the left and the controls on the right, so videos show in landscape too.
- **The full screen of iPhone and iPad.** Play, pause and the timeline in the full screen of the system now control the whole player without stutter, the video stays muted while the player plays its sound, and after the full screen the player shows the real state. After a call or another app took the audio over, play and the next song work at once, without reloading the page, and the next tap brings the effects back.

## Themes

WaveMP now ships with eleven themes.

### Backstage

A dark streaming room: near-black panels, one bright green for every action and state, large bold headings, round play buttons and a slim player bar with a thin progress line. The color of the cover that plays washes into the top of the page, and the home page opens with the genres of your library as chips. Its font is Figtree (SIL Open Font License 1.1).

### Petal

A bright, calm music app in a light and a dark variant: large artwork with soft shadows, a sidebar of frosted glass, one red-pink for everything that plays or is chosen, and a small floating player. On phones the player expands to a full-screen player over a blurred copy of the artwork, and **Now Playing** lies on the same blurred artwork. Its font is Inter (SIL Open Font License 1.1).

### Encore

A dark room for songs and their videos: one flat near-black surface, large thumbnails, a red progress line across the player bar, a pill that switches the stage between song and video, and the genres of your library as chips at the top of the home page. Its font is Roboto (SIL Open Font License 1.1).

| Backstage | Petal |
|---|---|
| ![Home in the theme Backstage, with the genres as chips below the title](https://raw.githubusercontent.com/wavemp-app/wavemp/v1.0.174/assets/screenshots/themes/backstage-dark-home.png) | ![Home in the light variant of the theme Petal](https://raw.githubusercontent.com/wavemp-app/wavemp/v1.0.174/assets/screenshots/themes/petal-light-home.png) |

| Encore | Petal (dark) |
|---|---|
| ![Now Playing in the theme Encore](https://raw.githubusercontent.com/wavemp-app/wavemp/v1.0.174/assets/screenshots/themes/encore-dark-now-playing.png) | ![Now Playing in the dark variant of the theme Petal, on the blurred artwork](https://raw.githubusercontent.com/wavemp-app/wavemp/v1.0.174/assets/screenshots/themes/petal-dark-now-playing.png) |

### Classic 9x

Classic 9x now uses the pixel font W95FA (SIL Open Font License 1.1) at its native size, so every letter is sharp. Since the font has a single weight, headings, current entries and chosen options stand out the classic way, with navy headings, bevels, selections and bullets.

![Home in the theme Classic 9x with the font W95FA](https://raw.githubusercontent.com/wavemp-app/wavemp/v1.0.174/assets/screenshots/themes/classic-9x-light-home.png)

### Scrollbars

Every shipped theme now draws scrollbars of its own when you use a mouse or a touchpad, from the checkered track and pixel arrows of Classic 9x to the slim glass capsules of Clear Glass. Touch screens keep the scrollbars of the system.

### Theme API

The theme API goes from version 8 to version 10: version 9 moves the cover rules into the editors of albums and songs, and version 10 replaces the video sync of a song with the section **Song start and end**. It also gains parts for several artists and the token input, aliases, the lyrics search and upload, the video diagnostics, the artist below the title in phone song lists, room for the resume notice, genre chips and a blurred backdrop of the artwork, rules for scrollbars, and a minimum text size of form fields on touch screens. All shipped themes are styled for the new parts. Uploaded themes written for version 5 to 9 are still accepted; [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.174/THEMING.md) describes what changed in each version.

## Fixes

- **Disabled looks disabled.** Disabled buttons and menu entries, their icons included, now look disabled in every theme.
- **No zoom into text fields.** Safari on iPhone and iPad no longer zooms into the page when you tap a text field: on touch screens every field shows its text at least 16 pixels high, in every theme, while zooming the page yourself still works.
- **Artists in phone song lists.** Song lists on phones now name the artist below the title wherever it is not the artist of the album, for example in compilations, playlists and the plain list.
- **The resume notice.** The notice that offers to continue listening no longer covers the last entries of a page on phones; the page makes room for it.
- **Sorting playlists.** Dragging playlist entries waits while a change is being saved, and changes made quickly one after another are saved in order, so the list no longer jumps back.

## Subsonic apps

- **Several artists.** Songs and albums name all their artists, as one text such as `A, B feat. C` and, for apps that understand it, as a list with their ids (`artists`, `albumArtists`, `displayArtist` and `displayAlbumArtist` of OpenSubsonic).
- **Tolerant search.** `search3` uses the new search, with typos, symbols and aliases.

## For developers

- **Several artists.** Tracks and albums name all their `artists` in order, each with its `role` (`Main` or `Featured`); `artist` stays the first one. The metadata of a track names `artists`, `albumArtists` and `hasArtistValues`, and `PATCH` of the metadata takes `artists` and `albumArtists`. The library check knows the type `PossibleMultipleArtists` with its `suggestedArtists`.
- **Ids for everything.** Genres have an `id`. Rules of smart playlists name the artist, album or genre they refer to as `referenceId`.
- **Search and aliases.** `q` and `GET /api/v1/search` are tolerant of typos, symbols and aliases, and `sort=Relevance` ranks exact and prefix matches first, then other matches of the name, then aliases, then similar names. `/api/v1/artists/{id}/aliases` lists, reads, adds and removes the aliases of an artist; `POST .../aliases/musicbrainz-imports` takes them from MusicBrainz.
- **Covers.** `coverPriority` in the library settings has the values `TrackFirst` (the default), `AlbumFirst` and `TrackOnly`, and the new `albumCoverFallback` is `ArtistPicture` (the default) or `None`. `GET` and `PUT /api/v1/albums/{id}/cover-fallback` read and set the exception of an album, and the cover rules of albums and tracks take `TrackOnly` as well.
- **Lyrics.** Lyrics name `fromOtherVersion`, and the `source` `Upload`. `GET /api/v1/tracks/{id}/lyrics/online-matches` searches LRCLIB, `PUT .../lyrics/online-match` saves a match, and `PUT /api/v1/tracks/{id}/lyrics` uploads own lyrics and publishes them with `publish: true`.
- **Song segments.** `GET /api/v1/tracks/{id}/playback` takes `sound=Video` for the sound of the music video and names the `sound`, its `songSegment` and `loudnessMatchDb`; the video playback names its `songSegment`, `loudnessLufs` and `loudnessMatchDb`. `GET /api/v1/tracks/{id}/song-segments` reads the segments of a track, `PUT` and `DELETE .../song-segments/{Audio|Video}` correct them, and `POST /api/v1/tracks/{id}/song-analyses` and `POST /api/v1/song-analyses` analyze one track or all files again, as the job `song-analysis`. Reviews name a `songSegmentNotice` (`LowConfidence` or `Mismatch`), and the video settings of a profile take `skipIntroAndOutro`. The video offset (`offsetMilliseconds`, `/api/v1/tracks/{id}/video/offset`) still works for older clients.
- **Remux.** The video playback can answer with the method `Remux`, whose `streamUrl` (`/api/v1/tracks/{id}/video/remux`) delivers the picture copied into an MP4 file. Transcode jobs name their `speed` and `slowerThanRealTime`.
- **New error codes:** `artist.alias_not_found`, `artist.alias_exists`, `artist.musicbrainz_artist_missing`, `lyrics.file_not_writable` and `lyrics.match_not_found`.
- **New settings:** `Analysis__MaxDuration`, `Analysis__ReadTimeout`, `Analysis__MaxTranscodeWait`, `Transcoding__RemuxTimeout`, `Transcoding__MaxParallelRemuxes` and `Lyrics__PublishChallengeTimeout`; the [README](https://github.com/wavemp-app/wavemp/blob/v1.0.174/README.md#settings) describes them.

All new endpoints and codes are described in the OpenAPI document.

## Upgrade notes

- **The first start joins names.** Artists, albums and genres whose normalized names are equal are joined once, before the library is shown, see [Upgrading](#upgrading).
- **The first scan and the analysis take longer.** The first scan reads all audio files once more, and the song analysis then goes through the whole library once in the background.
- **Cover order.** The cover order of the whole library starts at **Own first**; set it again under **Administration > Library** if you had changed it.
- **Uploaded themes.** Themes written for an earlier theme API version still load, but themes that styled the cover rules on the pages of albums and songs or the video sync of a song have to style the parts in the editors instead; check them and upload a new version.

## Known limitations

- The song analysis looks at the first 20 minutes of a file; longer files, such as concerts, are analyzed up to there.
- While casting, switching between **Video** and the other views has a short pause, because a device plays one stream at a time, and a video that is quieter than its audio file plays at the volume of the device.
- Only artists have aliases; albums and songs are found by their names and the aliases of their artists. **Take from MusicBrainz** needs **Find artist pictures online** switched on and an artist linked to MusicBrainz.
- Searching and publishing lyrics needs **Download lyrics from LRCLIB** switched on; uploading does not.
- Backstage and Encore come in a dark variant only.
- Classic 9x shows characters outside Latin-1 (the Western European languages) in the system font, and its digits are not all of the same width, so running times can shift slightly.
