# WaveMP M11: Cleanup

The eleventh milestone of WaveMP tidies up behind the scenes and makes everyday use smoother. Long lists of a large library now show and grow without stalling the page, on desktops and on phones. Lyrics an admin typed in by hand are no longer lost when they are replaced, and the kept copies of replaced pictures and lyrics stay with their song when it moves to another folder. The server log no longer fills with errors for pages that were simply closed, the server and its packages carry the latest security fixes, and the web app now shows the counts, comparisons and states the server works out, so every app shows the same.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M10, keeps your library and everything attached to it: favorites, ratings, plays, playlists, pictures, lyrics and the copies of replaced pictures and lyrics.
- **Nothing to do.** The database is updated at the first start. Copies of replaced lyrics kept so far are lyrics files, as before (see [Lyrics](#lyrics)).

## Faster long lists

The songs of a large library, and every other long list, now appear and grow without freezing the page:

- **The first page shows at once.** The first rows of a list show at once and the rest follow a few at a time over the next frames, so the page keeps reacting to scrolling, taps and keys while a long list loads. The group jump, Home and End and a focused row draw the rows they need right away.
- **More rows without a stall.** Loading the next page of a list by scrolling draws only the new rows, instead of every row of the list again.
- **Less work for the browser.** The app styles and measures its parts in a way browsers handle far faster, which helps phones most. On our test machine no frame of the song list of a library with 6000 songs takes 200 ms or more any more, on a desktop and on a phone screen, where single frames used to take up to almost two seconds.

## Lyrics

- **Lyrics stored by WaveMP are kept as well.** When the folder of a song cannot be written, WaveMP stores chosen and uploaded lyrics in its database. Before such lyrics are replaced, by choosing, uploading or restoring other lyrics or by **Download lyrics**, WaveMP now keeps a copy of them in `/data/lyrics/replaced`, just like a replaced `.lrc` file. If the copy cannot be made, nothing is replaced and WaveMP says so.
- **Replaced lyrics.** The list **Replaced lyrics** in the lyrics of a song shows these copies as **stored by WaveMP**, next to replaced lyrics files, and **Restore** puts them back: as the `.lrc` file of the song, or in the database while its folder still cannot be written.
- **A guide.** The new page [Lyrics](https://github.com/wavemp-app/wavemp/blob/v1.0.226/docs/guide/lyrics.md) describes where lyrics come from and how they are downloaded, replaced and restored.

## Replaced pictures and lyrics follow their song

The copies of replaced pictures and lyrics belong to the place of their song or album. They now go along when it moves:

- **Organize.** When **Administration > Organize** moves or renames a song or an album, the copies of its replaced pictures and lyrics move to the new folder and name, and an undo of the run takes them back.
- **Moved by hand.** When you move or rename the files of a song or a whole album folder yourself and the next scan finds them at their new place, the copies follow them as well.

Either way **Replaced pictures** and **Replaced lyrics** keep listing them, and **Restore** puts them back at the new place.

## One answer for every app

The web app no longer works out values of its own, but shows what the server works out, so the web app, the coming apps and your own tools always agree:

- **Wanted songs.** The differences between a wanted song and a possible match, and who wants a song in which playlists, come from the server, with the same rules it uses to find the songs.
- **Playlist import.** The preview counts the songs, the songs in the library, the wanted songs and the possible matches of each playlist on the server.
- **Library check.** The fixes offered for a problem come from the server.
- **Backups.** The number and the total size of the database exports count all exports, not only the ones the page loaded.
- **Song start and end.** The state of each file of a song comes from the server.
- **Recap and statistics.** **Last month**, **Last 3 months**, **Last year**, **This year** and **All time** are counted by the server in your time zone.

## Fixes

- **A calmer server log.** Requests and device connections that a page ends early, for example when it is closed or moves on, are no longer logged as errors, so the errors that need attention are easy to find. A request whose content breaks off is no longer answered as a server error.

## Security

- **ASP.NET Core 10.0.16.** The server and the image run on .NET 10.0.16, which fixes a denial of service in ASP.NET Core and a high-severity issue in a cryptography library.
- **Web app packages.** The translation library of the web app and several build tools were updated to versions with the known security issues fixed.

## Themes

### Theme API

The theme API stays at version 16; [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.226/THEMING.md) describes the additions:

- **Classes of the parts.** Every element with a `data-part` also carries the class `wmp-part-<name>`. The base styles and the shipped themes are rewritten to these classes when WaveMP is built, which makes long lists much faster to style. Themes keep writing attribute selectors; uploaded themes are not rewritten and keep working, but may use the classes where speed matters.
- **`:has()` in the last compound.** A new rule: put `:has()` only in the last compound of a selector, the element the rule styles. A `:has()` followed by another compound makes the browser style the whole page again whenever a list grows. The base styles and the shipped themes follow it without a change of their look.
- **Collapsed sidebar.** `app` carries the state `sidebar-collapsed` while the sidebar is collapsed to its icons, so a theme can change other areas with it.
- **Replaced lyrics.** `lyrics-version` has the attribute `data-origin` (`File` or `Database`).

## For developers

- **New values.** `GET /api/v1/backups/summary` returns the `count` and `totalSizeBytes` of all exports. `GET /api/v1/me/stats` takes a `period` (`LastMonth`, `LastThreeMonths`, `LastYear`, `CurrentYear`, `AllTime` or `Custom`) and the server counts its days; a recap share of such a period needs no `to` any more. Possible matches of wanted songs carry a `comparison` per field (`Same`, `Different` or `Unknown`) and wanted songs their `profiles`; the playlist import preview carries the counts of each playlist; problems of the library check name their `fixes`; song segments name their `state`; replaced lyrics name their `origin`. All changes add to `/api/v1`.
- **Bad request bodies.** A request body that cannot be read is answered with its status code as Problem Details instead of `500`.
- **The API client of the web app.** The web app calls the API with [openapi-fetch](https://openapi-ts.dev/openapi-fetch/) and types that [openapi-typescript](https://openapi-ts.dev/) generates from the OpenAPI document; answers stay the plain JSON of the API. The [README](https://github.com/wavemp-app/wavemp/blob/v1.0.226/README.md#api-client) describes it.
- **Dependency updates.** Dependabot checks the npm and NuGet packages, the GitHub Actions and the base images every week ([README](https://github.com/wavemp-app/wavemp/blob/v1.0.226/README.md#dependency-updates)).

All new endpoints and values are described in the OpenAPI document.

## Upgrade notes

- **Uploaded themes.** They keep working unchanged. Themes that use `:has()` before another compound of a selector should follow the new rule of [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.226/THEMING.md#rules) to keep long lists fast.

## Known limitations

- Copies of replaced pictures and lyrics whose song or album was moved before this release stay at its old place: they are still in `/data/library-images/replaced` and `/data/lyrics/replaced`, but are not listed.
- Copies of replaced pictures and lyrics stay until you delete them from `/data` yourself.
