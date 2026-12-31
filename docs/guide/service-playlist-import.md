# Importing playlists from streaming services

WaveMP can take over the playlists of your Spotify, Apple Music and YouTube Music accounts. It reads only the list of
songs of each playlist (title, artists, album, length and, on Spotify, the ISRC), finds the songs in your library and
creates the playlists for your profile, the same way as the [import of a playlist file](playlist-import.md). Songs
the library does not have stay in the playlist as **wanted songs** and are filled in when a scan finds their file. No
music is downloaded, stored or cached.

## Setting it up

| Service | What it needs |
|---|---|
| Spotify | Your Spotify account connected under **Settings > Streaming services > Spotify** (see [Streaming services](../../README.md#streaming-services)). Spotify Premium is not needed for the import. |
| Apple Music | The MusicKit key of the server under **Services and keys** (an admin enters it once) and an Apple Music subscription. You sign in with your Apple ID when you import. |
| YouTube Music | The OAuth client of Google of the server under **Services and keys** (an admin sets it up once, see [YouTube Music](#youtube-music)) and your Google account connected under **Settings > Streaming services > YouTube Music**. YouTube Premium is not needed. |
| Amazon Music | Amazon Music has no open interface for other apps. Export the playlists as a CSV file and import the file (see below). |

The buttons **From Spotify**, **From Apple Music** and **From YouTube Music** show on the **Playlists** page as soon as
the service is set up for your profile. Playlists of a Plex, Jellyfin, Emby or Navidrome server are imported the same
way, see [Importing playlists from media servers](media-server-playlist-import.md).

## Importing

1. Open **Playlists** and choose **From Spotify**, **From Apple Music** or **From YouTube Music**. For Apple Music, sign
   in with your Apple ID if WaveMP asks for it.
2. WaveMP lists the playlists of your account. On Spotify, **Liked Songs** comes first, on YouTube Music **Liked
   music**. **Load more playlists** shows the next ones of a large account.
3. Tick the playlists to import and choose **Compare with library**. WaveMP reads their songs.
4. WaveMP shows every playlist with the number of songs the library has, the songs it does not have and possible
   matches. Change the names if you like and choose **Import**. **Back to the playlists** returns to the list.

Nothing is stored before **Import**.

WaveMP reads the songs of one comparison at a time per profile, from any of the three services: a large playlist
takes many requests to the service, and on Apple Music all profiles share the requests of the server. Start the next
comparison when the current one is done.

Spotify shares the songs only of your own playlists and of the playlists you collaborate on. Playlists of other
accounts, including those Spotify makes for you, are shown greyed out and cannot be picked. Podcast episodes in a
playlist are left out.

YouTube Music lists your own playlists. **Liked music** holds the songs you liked that YouTube files as music; other
liked videos are left out. Videos that were deleted or made private are skipped.

## Importing again

A playlist you imported before shows **Imported as** with the name it has in WaveMP. Import it again to bring it up to
date: songs added at the service are added, songs removed there are removed, and the order of the service is taken
over. The preview proposes the name the playlist has in WaveMP now; the playlist keeps its cover, and songs that stay
keep the date they were added.
The import shows it as **Updated**.

Each playlist of a service belongs to exactly one playlist in WaveMP. When you delete that playlist in WaveMP, the
next import creates it again.

## YouTube Music

YouTube Music has no interface of its own for other apps; WaveMP reads your playlists through the official YouTube Data
API v3 of Google with read-only access. Google needs an OAuth client of your own Google Cloud project for it. One
client serves all profiles of the server, because the free quota of the YouTube Data API belongs to the project.

### Setting up the server (admin)

Open **Services and keys** (on **Administration > Library**) and the entry **YouTube Music**. Its guide shows the same
steps with links to the pages of Google:

1. Sign in to the [Google Cloud console](https://console.cloud.google.com/projectcreate) and create a project. It costs
   nothing.
2. Enable the [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com) for the
   project.
3. In the [Google Auth Platform](https://console.cloud.google.com/auth/branding), set up the branding (app name, support
   and contact email) and choose **External** as audience.
4. Under [Audience](https://console.cloud.google.com/auth/audience), add the Google accounts of your profiles as test
   users, or publish the app (see below).
5. Under [Clients](https://console.cloud.google.com/auth/clients), create an OAuth client of the type
   **Web application** and add the address the guide shows (`https://<your server>/settings/streaming/youtube`) under
   **Authorized redirect URIs**.
6. Copy the **Client ID** and the **Client secret** into the fields of the entry, choose **Save** and then **Test**.

Google accepts redirect addresses only with HTTPS and a domain name, or on `localhost` (also `127.0.0.1`). An address
with an IP address of your network, such as `http://192.168.1.10:8080`, is not accepted; open WaveMP through a domain
with HTTPS (for example through your reverse proxy) to connect.

**Testing or published.** While the app of your project is in testing, only the test users can connect (at most 100),
and Google ends their connection after 7 days; the settings then show **Connection lost** and you connect again. To
keep the connections, publish the app under **Audience**. For your own use the read-only access needs no verification
by Google; Google may show a warning that it has not verified the app, which you can confirm.

**Quota.** The project has a free quota of 10,000 units a day for all profiles together. Reading a page of 50 playlists
or songs costs about one unit, so even large imports stay far below it. When the quota is used up, the import says that
the service asked for a break; it works again the next day.

### Connecting your Google account

1. Open **Settings > Streaming services** and choose **Connect Google account** under **YouTube Music**.
2. Sign in at Google and allow WaveMP to see your YouTube account. WaveMP asks only for read access.
3. Google sends you back to WaveMP, which opens **Playlists**. The settings show the name of your channel.

Google always sends you back to `/settings/streaming/youtube` at the address you opened WaveMP with; that is why the
OAuth client needs exactly this redirect URI. A sign-in works only once and only within 15 minutes, and WaveMP protects
it with PKCE, so a code Google sent for one sign-in cannot be used for another. WaveMP remembers the sign-ins it
started only until the server restarts: if it restarted while you were at Google, or the sign-in took longer, the
settings say that the answer of Google was used already or is too old. Choose **Connect Google account** again.

Connecting again replaces the earlier connection. If you connect another channel than before, or the OAuth client of
the server changed in the meantime, WaveMP also withdraws the access of the earlier connection at Google. For the same
Google account it does not, as that would end the new connection too.

**Test connection** checks the connection. **Disconnect** removes it from WaveMP and also withdraws the access at
Google; the apps with access are listed under [your Google account](https://myaccount.google.com/connections). When an
admin deletes a profile, WaveMP withdraws the access of its Google account at Google the same way. If Google cannot be
reached then, the profile is deleted anyway; remove WaveMP under your Google account in that case.

### How songs are recognized

YouTube knows videos, not songs, so WaveMP takes artist and title from the video:

- Songs that YouTube Music provides from a label (description "Provided to YouTube by ...") carry title, artists and
  album in their description, which WaveMP takes over.
- On channels named "Artist - Topic", the channel names the artist.
- Titles like "Artist - Title" are split at the dash.
- Otherwise the channel is taken as artist (without a trailing "VEVO").

Additions of the video such as "(Official Video)", "[Lyrics]" or "(HD)" are removed; "(Live)", "(Remastered)" or "feat."
stay. Check the preview before you import, and correct a song that was recognized wrongly in WaveMP afterwards.

WaveMP never downloads or plays anything of YouTube.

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
| Set up the service in the settings first | Connect your Spotify or Google account, or ask an admin to enter the MusicKit key for Apple Music or the OAuth client of Google for YouTube Music. |
| Sign in to the service to import its playlists | Sign in again: on Spotify with **Connect Spotify** in the settings, on Apple Music with your Apple ID, on YouTube Music with **Connect again** in the settings. |
| The service does not share the songs of one of these playlists | The playlist belongs to another account. Pick your own playlists or those you collaborate on. |
| The service no longer has one of these playlists | The playlist was deleted at the service. Open the list again. |
| These playlists have more songs than an import takes | One import takes up to 100,000 songs. Import fewer playlists at a time. |
| These playlists have no songs | Add songs at the service first. |
| Another preview of your playlists is still being prepared | A comparison of your profile is still running, perhaps in another tab or on another device. Wait until it is done, then try again. |
| The service asked for a short break | On YouTube Music the daily quota of the Google Cloud project may be used up. Try again the next day. |
| Google did not accept the connection | Check the OAuth client and its redirect URI under **Services and keys**, and whether your Google account is a test user of the app. |
