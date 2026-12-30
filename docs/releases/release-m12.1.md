# WaveMP M12.1: Polish

This polish release of WaveMP finds genres for songs that have none, keeps the radio of an artist close to its sound and opens any song on the music and video service of your choice. "My music" leaves out the songs you gave a thumbs down. Video and the visualization now go full screen on every device, the iPhone included, and the installed app on iPhone and iPad plays on from song to song and handles headphones going out reliably.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M12, keeps your library and everything attached to it: favorites, ratings, plays, playlists, pictures, lyrics and the settings of every profile.
- **Nothing to do.** The database is updated at the first start. New settings start with their defaults. The lookup of missing genres is off until an admin switches it on, so WaveMP asks no service for genres by itself.
- **Placeholder genres.** Songs tagged with a placeholder genre such as "Music", "Other" or "Unknown" no longer count as having a genre (see [Placeholder genres](#placeholder-genres)). Their files keep their tags.
- **Themes.** The theme API stays at version 18. Uploaded themes keep working unchanged.

## Genres

### Looking up missing genres

WaveMP can find a real genre for songs that have none, see [Looking up missing genres](../guide/genre-lookup.md):

- **Switch it on.** As admin, open **Administration > Library** and switch on **Look up missing genres** in the online search. The lookup then runs every day, and at once from **Look up missing genres** in the review inbox.
- **Where the genre comes from.** WaveMP first finds the song on MusicBrainz, by its MusicBrainz ID, by artist, title and length, or by its sound with an AcoustID key. It then takes the genres of the recording, its album or its artist from MusicBrainz, otherwise the tags of the song or artist on Last.fm, and with a Discogs token the style or genre of Discogs. Only real genres count, never tags like "seen live".
- **You decide.** Every suggestion shows in the review inbox under **Genre suggestions** with its source. **Apply genre** writes it into the audio file, **Dismiss** drops it, and **Apply genre suggestions** takes the suggestions of all selected songs at once. With **Apply genre suggestions automatically** on, WaveMP writes them by itself.
- **Keys.** AcoustID and Discogs keys are entered on the page of the services; Last.fm uses the connection you already have. See [API keys](../guide/api-keys.md).

### Placeholder genres

Many tag tools write a genre such as "Music" or "Unknown" when they know none. WaveMP now treats these as no genre, see [Genres](../guide/genres.md): they are no genre of their own in lists, filters and the radios of the home page, and the review inbox lists such songs with the missing tag **Genre**. Admins edit the list under **Administration > Library > Placeholder genres**; a change applies to the whole library at once, without a scan.

## Radio

- **The radio of an artist, an album or a song stays close.** It now plays mostly the artist itself and songs of the same or a close genre. Songs of far genres never come, also not as discoveries, and songs without a known genre only when nothing close is left. "Your radio" and the radios of a genre or mood keep their mix. See [Radio](../guide/radio.md).
- **Why this song.** Now Playing, the queue and the waiting songs show why the radio chose a song, for example the same artist or a close genre.

## My music

- **Without your thumbs down.** "My music" leaves out every song you gave a thumbs down, in all its lists, counts, genres, moods, years, its search and **Shuffle all**. Playlists and the radio are unchanged. See [My music](../guide/my-music.md).
- **Albums and artists of your music.** An album or artist opened from "My music" shows only your songs of it, with a note and a link to the whole album or artist. Their rows in "My music" count only your songs.

## Search on services

**Search on** in the menu of a song or an album opens its search page on YouTube, YouTube Music, Apple Music, Amazon Music, Spotify, Deezer, TIDAL, Qobuz, Bandcamp, MusicBrainz or Discogs in a new tab, see [Search on services](../guide/search-on-services.md). Admins find it for wanted songs as well. Under **Administration > Library > Search on services**, admins show, hide and order the services and add services of their own with a search address.

## Full screen on every device

Video and the visualization go full screen everywhere, see [Seeking in the video](../guide/video-seek.md#full-screen) and [Playback](../guide/playback.md):

- **The same controls.** A full screen button on the video and on the visualization, **Full screen** in the song menu of Now Playing and of the full-screen player on phones, and the keys F and Escape.
- **Also on iPhone and iPad.** Where the browser has no full screen for the element, WaveMP shows the video or the visualization over the whole screen itself. A tap shows the controls for a few seconds, and the close button leaves it. For a video the video player of the system stays available. Turning the device adapts the picture.
- **Smoother visualization.** The quality levels of the Milkdrop visualization now also limit how many pixels it draws, so it stays smooth on large, sharp screens.

## The installed app on iPhone and iPad

- **Plays on by itself.** When a song ends, the next one now starts by itself instead of pausing, also with songs the server converts, with crossfade and with shuffle. If the system still refuses, the app says so and waits for play. See [Playback](../guide/playback.md).
- **Headphones out.** Taking out AirPods or other headphones pauses the player everywhere, also on the lock screen, and the speaker stays silent. Playing again brings the sound back at the same position. If the system interrupted the sound and it cannot come back by itself, the app says so and waits for play.

## Fixes

- **Petal.** The player bar, the tab bar, menus, notices and the drawer on phones are now so dense that page text below them no longer shows through, also on the iPad. While nothing plays, "Nothing playing" shows in full in Petal and Backstage.
- **Group overview.** Pressing Escape twice quickly no longer leaves the group overview of a list in a half-closed state.

## Themes

### Theme API

The theme API stays at version 18; all changes are additions, see [THEMING.md](../../THEMING.md):

- **Genre suggestions.** The part `genre-proposal` with its sources and buttons in the review inbox, and the parts of the lookup settings and of the new services.
- **My music.** The part `scope-note` on the pages of albums and artists opened from "My music".
- **Search on services.** The entry `search-on` with its submenu, the menu of a wanted song and the parts of the settings.
- **Full screen.** The states `data-fullscreen` and `data-controls` of `video-stage` and `visualization`, the part `fullscreen-controls` with `btn-fullscreen-close` and `btn-system-fullscreen`, `btn-player-fullscreen` in `transport` and the variables `--wmp-fullscreen-*`.
- **Playback.** The states `blocked` and `interrupted` of `transport` and `compact-player` with their notices.
- **Radio.** The part `radio-reason`.

All shipped themes are updated.

## For developers

- **Genre suggestions.** `GET /api/v1/track-reviews?genreProposals=true` lists songs with a suggestion (`genreProposal`), `POST /api/v1/genre-proposals/applications` applies them and returns the updated review items, and `DELETE /api/v1/tracks/{id}/genre-proposal` dismisses one. The job `genre-lookup` runs the lookup. New service keys `AcoustId` and `Discogs`, new settings `genreLookupEnabled` and `applyGenresAutomatically`.
- **Search links.** `GET /api/v1/tracks/{id}/search-links`, `/albums/{id}/search-links` and `/wanted-tracks/{id}/search-links`, and `GET`/`PATCH /api/v1/settings/search-services`. An own search address that breaks a rule names the rule as its own validation code.
- **My music.** The optional query parameter `myMusic` on the album and artist endpoints.
- **Radio.** Every radio song carries a `RadioReason`; the library settings hold the placeholder genres.

All changes add to `/api/v1`, and all new endpoints and values are described in the OpenAPI document.

## Known limitations

- On the iPad the installed app has no full screen of the browser for the video and the visualization, so WaveMP uses its own full screen there.
- At the quality High, the Milkdrop visualization can still draw slowly in full screen on very large, sharp screens; the quality Auto steps down by itself.
