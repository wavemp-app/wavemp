# WaveMP M11.1: Polish

This polish release of WaveMP smooths the edges of everyday use. Every song now has the same context menu wherever it shows up, each device can keep a theme of its own, the review inbox edits many songs at once, and the radio moves on as soon as you give a song a thumbs down. Videos jump back and forth with a double tap, remotes see the songs autoplay has waiting, and the installed app on iPhone and iPad keeps its status bar in the colors of what it shows.

## Upgrading

- **What an update keeps.** Updating from an earlier release, for example the release of M11, keeps your library and everything attached to it: favorites, ratings, plays, playlists, pictures, lyrics and the settings of every profile.
- **Nothing to do.** The database is updated at the first start. New settings start with their defaults: the radio skips a song after a thumbs down, and a double tap on a video jumps 10 seconds.
- **Uploaded themes.** The theme API is now at version 17. Uploaded themes written for an earlier version keep working; see [Upgrade notes](#upgrade-notes).

## One context menu for every song

A song now has the same menu wherever it is shown, see [The song menu](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/context-menu.md):

- **Everywhere.** In all lists of songs, on album, artist, genre and mood pages, in playlists and smart playlists, in search, on the tiles of the home page, in favorites and recently played, in recaps and statistics, in the queue, in autoplay and the radio, on Now Playing, in the transport bar and in the mini player, also in its floating window. In the lists of the administration (library check, review inbox, wanted songs, file selection, own albums) as well.
- **Always the same order.** **Play** comes first, then Play next, Add to queue, Add to playlist, Go to album, Go to artist (one entry per artist when a song has several), Go to song, Watch video, favorite, thumbs down, Rate and Start radio. Admins also find Edit metadata, Show files and Add to own album.
- **Entries of the place.** At the end, in a group of their own, come the entries that only make sense where you are: moving and removing songs in the queue and in playlists, removing a song from autoplay, the radio or an own album, the views and full screen on Now Playing, and for admins **Set start and end in the video**.
- **Many ways to open it.** Right click, a long press, the menu key or Shift+F10, and the **...** button. On the desktop the button shows while its row is hovered, focused or selected.

## A theme for this device only

The theme of a profile follows it to every device. Now a device can keep a theme of its own, see [Themes](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/themes.md#a-theme-for-this-device-only):

- **Theme for: All devices / This device.** In **Settings**, choose whether a theme applies to every device of the profile or only to the one you are using.
- **Devices with their own theme.** The settings list the devices that keep a theme of their own. **Use the theme of the profile** brings a device back to the theme of the profile, also from another device, and it changes at once.
- **From the first moment.** A device with a theme of its own shows it right from the start, without a flash of the theme of the profile.

## Edit several songs at once

The review inbox now edits a whole selection in one go, see [Editing several songs at once](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/review-batch-editing.md):

- **Select songs.** Click selects a song, Ctrl or Cmd and click adds or removes one, Shift and click selects a range. On a phone, **Select songs** makes every tap select or deselect.
- **Edit together.** **Edit selected** (or **Edit together** in the context menu of a selected song) opens an editor with the fields of the single editor except the title. Values the songs share are shown, fields that differ show **Different values**, and only the fields you change are written.
- **Number in selection order.** The songs can be numbered 1, 2, 3 ... in the order you clicked them, and one cover can be set for all of them.
- **See before you save.** The editor shows what will change in how many songs before you save. **Save** keeps the selection, **Save and next** also marks the songs as reviewed and closes the editor. As always, only audio files are written; songs that cannot be written are skipped and named.

## Radio

- **Skip after a thumbs down.** When you give the song that is playing in a radio a thumbs down, the radio moves on to the next song at once. A song the radio has waiting leaves the radio as well. This works in every place you can give a thumbs down and from a remote. Albums, playlists and your own queue never skip. Turn it off in **Settings > Playback**. See [Radio](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/radio.md).

## Video

- **Jump with a double tap.** A double click or double tap on the left half of a video jumps back, on the right half forward. More taps on the same half add up (20, 30 seconds ...), and a notice shows how far. It works on Now Playing, in its full screen and in the player on phones. Choose 5, 10 or 15 seconds in **Settings > Playback**. See [Seeking in the video](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/video-seek.md).
- **Keys.** While the video has the focus, the arrow keys jump 5 seconds and J and L 10 seconds.
- **Full screen.** A double click no longer opens full screen; the full-screen button does, and Escape leaves it.

## Remote control

- **Autoplay on a remote.** When the active device continues with autoplay after the queue, a remote now lists the songs autoplay has waiting on Now Playing, names the device that picks them and offers **Turn off autoplay**. Playing or removing one of them acts on the active device. See [Devices and remote control](https://github.com/wavemp-app/wavemp/blob/v1.0.239/docs/guide/remote-control.md).
- **A radio that cannot start.** When a radio started from a remote cannot start on the active device, the remote now says why, just like the device itself.

## The installed app on iPhone and iPad

- **Full-screen player.** On the iPhone the status bar takes the color of the top of the full-screen player while it is open, and goes back to the color of the header when it closes, in every shipped theme.
- **Profile selection.** The status bar and the top of the profile selection read as one surface, without an edge, also on the outer screen of a foldable iPhone.
- **Theme changes on the iPad.** iPadOS keeps the status bar of an installed web app in the color it started with. After you change the theme or its light or dark variant, the installed app on the iPad now restarts once by itself, so the status bar follows. It waits while music plays, keeps your queue at the same position and stays on the settings page.

## Fixes

- **One scroll area in dialogs.** Dialogs stay inside the screen, clear of the status bar and the home indicator, and scroll in one place only. The preview of **Administration > Organize**, **Add to playlist**, **Add to own album** and the song picker of own albums scroll only their list, while the summary, the options and the buttons stay in view.
- **Remote commands during autoplay.** Choosing a song in the queue of another device no longer fails while autoplay changes the songs it has waiting.

## Themes

### Theme API

The theme API is now at version 17; [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.239/THEMING.md) describes every change:

- **The song menu.** The entries of the song menu have a new order and groups; the menus of queue entries and of Now Playing are now the menu of their song. New: `data-target` and `data-place` on `context-menu`, `data-group` on `menu-item`, the area `menu` of `compact-player-panel`, and `btn-item-menu` in more places.
- **Theme per device.** New parts `device-themes`, `device-themes-title`, `device-theme-list`, `device-theme-item` and `device-theme-info`, the field `theme-scope` and the icon slot `reset-device-theme`.
- **Editing several songs.** New parts of the review inbox, from `review-workspace` to `review-batch-actions`, and the icon slots `review-select` and `review-save`.
- **Seeking in videos.** The new part `video-seek` with its states, three variables and the icon slots `video-seek-backward` and `video-seek-forward`.
- **Status bar.** The new variable `--wmp-player-theme-color` sets the color of the top of the full-screen player, which the status bar takes on phones. The profile selection blends into the status bar by itself; themes set its background only through `--wmp-profile-select-background`.
- **Dialogs.** `dialog` carries `data-scroll` (`body` or `list`), which tells whether the whole body or only its list scrolls.
- **Hints.** The settings show the hint `theme-restart` while the iPad waits to restart after a theme change.

All shipped themes are updated.

## For developers

- **Permissions in the session.** The session names the `permissions` of the profile (`EditMetadata`, `ManageFiles`, `ManageOwnAlbums`), so a client knows which actions to offer.
- **Theme per device.** `GET` and `PUT /api/v1/me/devices/{deviceId}/theme` read and set the theme of a device for the profile or for the device alone; devices carry their `ownTheme`, and `GET /api/v1/me/devices` filters by it.
- **Editing several songs.** `POST /api/v1/track-metadata/batch/preview` shows which values a selection shares and what a change would do, `POST /api/v1/track-metadata/batch` writes it in one request (admins, up to 500 songs).
- **New settings.** `radio.skipDisliked` and `video.seekSeconds` (5, 10 or 15) in `/api/v1/me/settings`.
- **Live state of devices.** The live state names the waiting songs of autoplay and a `radioStartFailure` (`Empty` or `Error`); the device that plays receives `TrackDisliked` when its profile gives a song a thumbs down. `asyncapi.yaml` describes both.

All changes add to `/api/v1`, and all new endpoints and values are described in the OpenAPI document.

## Upgrade notes

- **Uploaded themes.** They keep working: themes written for version 5 to 16 are still accepted. Themes that styled the entries of the queue or Now Playing menu by their ids, or that set `grid-template-areas` of `compact-player-panel`, should follow the new song menu and add an area `menu`, see [THEMING.md](https://github.com/wavemp-app/wavemp/blob/v1.0.239/THEMING.md).

## Known limitations

- On the iPad the installed app restarts once after a theme change to update the status bar; iPadOS offers no other way.
- The context menu of a large selection in the review inbox loads every selected song first, so with hundreds of songs it opens after a short delay.
