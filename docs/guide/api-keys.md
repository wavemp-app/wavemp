# API keys

Personal API keys let external tools, scripts and automations, for example n8n or Home Assistant, use the WaveMP API
as one of your profiles without the profile selection. Every profile creates, names and revokes its own keys, and
each key allows only what you give it.

## Creating a key

1. Open **Settings > API keys** with the profile the tool should act as.
2. Choose **Create API key**, enter a name that says where the key is used (for example `n8n`) and choose its
   permissions.
3. Choose **Create key**. WaveMP shows the key once, right there; copy it with **Copy key** and enter it in the tool
   right away. **Hide key** removes it from the page once the tool has it; leaving the page removes it as well.
   WaveMP keeps only a fingerprint of the key and cannot show it again. If you lose it, revoke it and create a new
   one.

The list shows every key of the profile with its name, the first characters of the key (to recognize it), its
permissions, when it was created and when a tool last used it (updated at most once a minute). A profile can have up
to 50 keys.

## Permissions

| Permission | What the key may do |
|---|---|
| **Read the library** | Read songs, albums, artists, playlists, covers, statistics and the other data of the profile, and stream songs and videos. Not the playlists of connected Spotify, Apple Music and YouTube accounts for an import. |
| **Control playback** | Devices and remote control, the playback state, played songs, skips, the radio and autoplay. |
| **Change the own collection** | Playlists and smart playlists, favorites, thumbs down, ratings, imports of playlists (including listing the playlists of connected Spotify, Apple Music and YouTube accounts) and the settings of the profile. |
| **Upload files** | Add files to the import folder. Offered only to profiles that may import files. |
| **Administration** | What the profile may do as admin, for example scans, editing songs and the settings of the server, except managing profiles (see below). Offered only to admins. |

A key never allows more than its profile: if an admin takes the admin role or the import of files away from the
profile, its keys lose those permissions at once. Live connections of the profile are closed then and connect again
with the new rights. A request the key has no permission for is answered with `403` (code `auth.forbidden`).

Some things always need the profile itself in the web app or a native app and never accept a key, whatever its
permissions, so a key can never give itself more than it was given:

- managing API keys, the PIN of the profile, the sign-in of the profile (sessions) and the access of Subsonic apps;
- managing profiles: creating, changing and deleting them and resetting their PINs (listing them works with
  **Administration**);
- connecting, replacing and disconnecting the accounts of other services: scrobbling, the own keys of services,
  Spotify, YouTube Music and media servers, and the token the web app needs for Apple Music;
- letting the server load a picture from an address.

An endpoint that does not name a permission for keys in the OpenAPI document never accepts them.

## Using a key

Send the key in the header `X-API-Key` with every request to the API, for example:

```bash
curl -H "X-API-Key: wmp_..." http://nas.local:8080/api/v1/tracks
```

The API is described in the OpenAPI document at `/openapi/v1.json` of your server. Every endpoint that accepts keys
names the permission it needs in its security requirement `ApiKey`. Streams, covers and the other media endpoints
accept the header as well. For live updates of the devices, a tool with **Control playback** fetches a ticket with
`POST /api/v1/me/device-hub-tickets` and connects to the hub with it, like the web app.

A key that is wrong or revoked is answered with `401`. After 20 wrong keys from the same address within a minute,
WaveMP refuses every request with the header `X-API-Key` from that address with `429` (code
`apikey.too_many_failures`) until the minute is over; the header `Retry-After` says how many seconds are left.
Keys that worked from anywhere within the last day still get through, so tools that share the address, for example
behind the same router, keep working while someone there sends wrong keys. Any other key from that address, also a
valid one that was not used for a day or since WaveMP was started, has to wait for the end of the minute. Requests
of the web app and the apps are not affected. Each limited address and, once a minute, the number of wrong keys
appear as warnings in the log of the container, so you notice when someone tries to guess keys.

Behind a reverse proxy, every request comes from the address of the proxy. Name the proxy in the setting
`ReverseProxy__TrustedProxies` (see [Reverse proxy](../../README.md#reverse-proxy)), so WaveMP takes the address of
each client from the header `X-Forwarded-For` of the proxy and the limit applies to that client only. Without it,
all tools behind the proxy share one limit, so wrong keys from anyone lock out every tool whose key was not used
within the last day for the minute; the log then warns once that a request with `X-Forwarded-For` came from an
address that is not trusted, and names that address.

Anyone who has a key can use it, so keep it secret, and use HTTPS when a tool reaches WaveMP over the internet.

## Revoking a key

Choose the delete button of a key under **Settings > API keys** and confirm with **Revoke key**. The key stops working
at once, also for live connections that were opened with it. Changing the PIN of a profile keeps its keys; deleting a
profile deletes its keys.

## For admins

**Administration > Profiles** lists the API keys of all profiles with the name of their profile. Revoke a key there to
lock out a tool, for example when a device was lost. Admins see the same information as the profile (never the key
itself) and cannot create keys for other profiles.

## Keys of external services

The personal API keys of this page let tools use WaveMP. The keys WaveMP itself uses for external services, for
example the API account of Last.fm or the keys of AcoustID and Discogs for the
[lookup of missing genres](genre-lookup.md), are something else: an admin enters them under **Services and keys** (on
**Administration > Library**, at `/admin/services`).
