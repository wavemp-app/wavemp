# Importing playlists from media servers

Moving to WaveMP from another self-hosted media server? WaveMP can take over the playlists of your **Plex**,
**Jellyfin** or **Emby** server and of **Navidrome** or another server with the Subsonic API. It reads the songs of each
playlist (title, artists, album, length and the path of the file), finds them in your library and creates the
playlists for your profile, the same way as the [import of a playlist file](playlist-import.md). Songs the library does
not have stay in the playlist as **wanted songs** and are filled in when a scan finds their file. On request WaveMP also
takes over the ratings and play counts of the songs.

WaveMP only reads from the media server. It changes nothing there and plays nothing from it.

## Connecting a server

Open **Settings > Media servers** and choose **Connect** at the kind of your server. Every profile connects its own
servers in its own settings, at most one of each kind, and nobody else sees or uses that connection. Personal
[API keys](api-keys.md) cannot connect or change a server; with the right permissions they can only list and read the
playlists of a server the profile connected.

| Server | What it needs |
|---|---|
| Plex | The address of your Plex Media Server (usually with the port `32400`) and a Plex token of your account. The support article of Plex [Finding an authentication token](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/) shows where to find it. |
| Jellyfin | The address of the server (usually with the port `8096`), an API key (create one in the dashboard of Jellyfin under **API Keys**) and the name of the user whose playlists you import. |
| Emby | The address of the server, an API key (in the settings of the server under **Advanced > API Keys**) and the name of the user whose playlists you import. |
| Navidrome (Subsonic) | The address of the server (Navidrome usually uses the port `4533`), your user name and your password. This works for every server with the Subsonic or OpenSubsonic API. |

The address is the one at which the **WaveMP server** reaches the media server, for example
`http://192.168.1.10:32400` in your home network or `https://music.example.com` behind a reverse proxy. Without
`http://` or `https://` WaveMP uses `http://`. When both run with docker compose on the same machine, the name of the
container of the media server also works, as long as it is not the name of the database or of WaveMP itself.

### Addresses WaveMP does not connect to

The WaveMP server sends the requests to the media server itself, so it only connects to addresses where a media server
can be: your home network (`10.x.x.x`, `172.16.x.x` to `172.31.x.x`, `192.168.x.x`, `100.64.x.x` to `100.127.x.x` of
carriers and VPNs, and local IPv6 addresses starting with `fc` or `fd`), other containers in its Docker network and the
internet. To keep the server and its data safe, it refuses:

- the server itself: `localhost` and the loopback addresses (`127.x.x.x`, `::1`), also when they are written in
  another form, for example `2130706433`, `0x7f.1` or `[::ffff:127.0.0.1]`;
- link-local addresses (`169.254.x.x`, `fe80::`), where cloud servers offer their metadata and access keys;
- addresses that name no single machine: `0.0.0.0`, `::`, multicast, broadcast and reserved addresses;
- the database of WaveMP (the addresses of `DB_HOST`) and the addresses of the WaveMP server or container itself.

WaveMP checks this for every request (connecting, testing, listing, reading playlists and importing), with the
addresses the name of the server has at that moment, and then connects to exactly those addresses. A name that
resolves to a refused address does not get through, also not later. An address such as `localhost` or `127.0.0.1` is
refused as an invalid address right away; every other refused address answers like a server that cannot be reached.
WaveMP uses no proxy for media servers and follows no redirects.

If WaveMP runs with the network of the host (`network_mode: host`), the addresses of the host are its own addresses,
so a media server on the same machine cannot be reached by them. Run WaveMP in its own Docker network (as the
docker compose file does) or reach the media server by another address.

WaveMP signs in at the server right away and shows the name of the server and of the user. It keeps the address and
the credentials encrypted and never shows them again; to change them, choose **Change connection**. For a Subsonic
server WaveMP does not keep your password, only a key derived from it with a random salt. Servers that only accept the
password itself, for example with LDAP accounts, cannot be connected; use a local user of the server.

**Test connection** checks the connection. When the server no longer accepts it, for example after the token, the key
or the password changed, the settings show **Connection lost**; choose **Change connection** and enter the new data.
**Disconnect** removes the connection and its stored data; playlists you imported stay. To withdraw the access on the
server as well, delete the API key in Jellyfin or Emby, or sign out the device in Plex.

Every profile can connect or test media servers up to 10 times a minute, so the WaveMP server does not knock on
addresses in your network over and over. After that, wait until the minute is over.

## Importing

1. Open **Playlists** and choose **From Plex**, **From Jellyfin**, **From Emby** or **From Navidrome (Subsonic)**. The
   buttons show as soon as the server is connected.
2. WaveMP lists the playlists of songs of the server. **Load more playlists** shows the next ones. Playlists of videos
   are left out.
3. Tick the playlists to import and choose **Compare with library**. WaveMP reads their songs.
4. WaveMP shows every playlist with the number of songs the library has, the songs it does not have and possible
   matches. Change the names if you like and choose **Import**.

Nothing is stored before **Import**.

WaveMP finds a song first by the path of its file on the media server: the end of the path, the folders and the name
of the file, has to agree with a file of your library, so it does not matter where the media server mounts the music.
If no file agrees, WaveMP compares title, artist, album and length. Videos and other entries that are no songs are left
out of the playlist.

## Ratings and play counts

Below the playlists the preview shows what the server counts for their songs in your library:

- **Also take over ratings** gives the songs you have not rated in WaveMP yet the rating of the server. Your own
  ratings are never replaced. Plex rates in half stars; WaveMP rounds them to whole stars. Jellyfin and Emby share no
  ratings, only play counts.
- **Also take over play counts** adds the plays the server counted. They count in your statistics at the time of the
  last play on the server and are never scrobbled. Another import only adds the plays the server counted since; plays
  are never taken away.

Both are off until you tick them, and they cover only the songs of the playlists you import. After the import WaveMP
says how many ratings and plays it took over.

## Importing again

A playlist you imported before shows **Imported as** with the name it has in WaveMP. Import it again to bring it up to
date: songs added on the server are added, songs removed there are removed, and the order of the server is taken
over. The playlist keeps its name in WaveMP, its cover and the dates songs were added. The import shows it as
**Updated**.

Each playlist of a server belongs to exactly one playlist in WaveMP. When you delete that playlist in WaveMP, the next
import creates it again.

## Problems

| Message | What to do |
|---|---|
| The server did not accept the credentials | Check the token, the API key or the password. A Plex token ends when you sign out the device it belongs to. |
| The server has no user of this name | Enter the name of the user as the server shows it (Jellyfin, Emby, Subsonic). |
| The server does not allow this user to sign in with a token | The Subsonic server only accepts the password itself, for example for LDAP accounts. Use a local user of the server. |
| There is no server of this kind at this address | Check the address and the port, and that the WaveMP server can reach the media server, for example from its container. Redirects are not followed; enter the final address, for example with `https://`. The address must not be one WaveMP refuses (see [Addresses WaveMP does not connect to](#addresses-wavemp-does-not-connect-to)). |
| The server no longer accepts the connection | The token, the key or the password changed, or another server answers at the address. Choose **Change connection**. |
| Too many attempts in a short time | You connected or tested media servers more than 10 times within a minute. Wait a minute and try again. |
| These playlists have more songs than an import takes | One import takes up to 100,000 songs, and WaveMP reads at most 100,000 entries of one playlist. Import fewer playlists at a time. |
