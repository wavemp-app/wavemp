# Importing playlists from streaming services

WaveMP can take over the playlists of your Spotify and Apple Music accounts. It reads only the list of songs of each
playlist (title, artists, album, length and, on Spotify, the ISRC), finds the songs in your library and creates the
playlists for your profile, the same way as the [import of a playlist file](playlist-import.md). Songs the library does
not have stay in the playlist as **wanted songs** and are filled in when a scan finds their file. No music is
downloaded, stored or cached.

## Setting it up

| Service | What it needs |
|---|---|
| Spotify | Your Spotify account connected under **Settings > Streaming services > Spotify** (see [Streaming services](../../README.md#streaming-services)). Spotify Premium is not needed for the import. |
| Apple Music | The MusicKit key of the server under **Services and keys** (an admin enters it once) and an Apple Music subscription. You sign in with your Apple ID when you import. |
| Amazon Music | Amazon Music has no open interface for other apps. Export the playlists as a CSV file and import the file (see below). |

The buttons **From Spotify** and **From Apple Music** show on the **Playlists** page as soon as the service is set up
for your profile.

## Importing

1. Open **Playlists** and choose **From Spotify** or **From Apple Music**. For Apple Music, sign in with your Apple ID
   if WaveMP asks for it.
2. WaveMP lists the playlists of your account. On Spotify, **Liked Songs** comes first. **Load more playlists** shows
   the next ones of a large account.
3. Tick the playlists to import and choose **Compare with library**. WaveMP reads their songs.
4. WaveMP shows every playlist with the number of songs the library has, the songs it does not have and possible
   matches. Change the names if you like and choose **Import**. **Back to the playlists** returns to the list.

Nothing is stored before **Import**.

Spotify shares the songs only of your own playlists and of the playlists you collaborate on. Playlists of other
accounts, including those Spotify makes for you, are shown greyed out and cannot be picked. Podcast episodes in a
playlist are left out.

## Importing again

A playlist you imported before shows **Imported as** with the name it has in WaveMP. Import it again to bring it up to
date: songs added at the service are added, songs removed there are removed, and the order of the service is taken
over. The preview proposes the name the playlist has in WaveMP now; the playlist keeps its cover, and songs that stay
keep the date they were added.
The import shows it as **Updated**.

Each playlist of a service belongs to exactly one playlist in WaveMP. When you delete that playlist in WaveMP, the
next import creates it again.

## Amazon Music

Amazon Music does not let other apps read your playlists. Export them with an export tool instead and import the file:

1. Export the playlist with [Soundiiz](https://soundiiz.com) (**Export as file**, **CSV (EXCEL)**) or with
   [TuneMyMusic](https://www.tunemymusic.com) (**Export to file**). Both need you to sign in to Amazon Music there.
2. On the **Playlists** page choose **Import playlists** and pick the CSV file. WaveMP recognizes the export and
   chooses the preset **Soundiiz** or **TuneMyMusic** for it.
3. Check the columns and choose **Compare with library**, then **Import**.

The steps for each tool are in [Importing playlists](playlist-import.md#exporting-playlists-from-deezer-and-amazon-music).
A playlist imported from a file is not updated by a later import; it creates a new playlist.

## Problems

| Message | What to do |
|---|---|
| Set up the service in the settings first | Connect your Spotify account, or ask an admin to enter the MusicKit key for Apple Music. |
| Sign in to the service to import its playlists | Sign in again: on Spotify with **Connect Spotify** in the settings, on Apple Music with your Apple ID. |
| The service does not share the songs of one of these playlists | The playlist belongs to another account. Pick your own playlists or those you collaborate on. |
| The service no longer has one of these playlists | The playlist was deleted at the service. Open the list again. |
| These playlists have more songs than an import takes | One import takes up to 100,000 songs. Import fewer playlists at a time. |
| These playlists have no songs | Add songs at the service first. |
