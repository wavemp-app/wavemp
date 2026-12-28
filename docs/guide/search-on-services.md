# Search on services

**Search on** opens the search page of a music or video service for a song or an album in a new browser tab, for
example to buy a song the library does not have yet or to watch its video. WaveMP fills in artist and title; you only
pick the service.

## Where you find it

- In the menu of every song (see [The song menu](context-menu.md)), after **Watch video**.
- In the menu of an album, after **Go to artist**. An album is searched by its album artist and title; a compilation
  by its title alone.
- For admins, in the menu of a wanted song: a song of an imported playlist the library has no file of
  (**Administration**, **Review**, **Wanted songs**). Right click the song, press and hold it or tap **More options**.
  Its possible matches keep the menu of their song in the library.

Point at **Search on** (or open it with the right arrow key) and choose a service. The search page opens in a new
tab; WaveMP itself stays where it was. With several songs chosen at once the entry is greyed out, because the search
needs one song.

The services available by default are YouTube, YouTube Music, Apple Music, Amazon Music, Spotify, Deezer, TIDAL,
Qobuz, Bandcamp, MusicBrainz and Discogs. WaveMP only opens their public search pages, so no account or key is needed
in WaveMP; whether you need to sign in on the page is up to the service. For an album, MusicBrainz searches release
groups and Discogs masters, for a song recordings and everything.

## Choosing the services

Admins choose the services of the menu under **Administration**, **Library**, **Search on services**. The settings
apply to every profile.

- **Show or hide** a service with the checkbox before its name.
- **Change the order** with the arrow buttons; the menu lists the services in this order.
- **Add own service** adds a service of your own: give it a name and the address of its search page, with `{query}`
  where the search terms go, for example `https://shop.example/search?q={query}`. The address must start with
  `http://` or `https://`, `{query}` must come after the name of the server (in the path or after `?` or `#`),
  and the address must not contain spaces, line breaks or other invisible characters. Up to 20 own services are
  possible; remove one with its trash button.

Choose **Save services** to apply the changes. If an address or a name is not accepted, the field says why and nothing
is saved.

When every service is hidden, the menus leave **Search on** out.

## Good to know

- WaveMP puts artist and title into the address as they are, with spaces, accents, quotes and characters such as `&`
  or `#` encoded for the address. Where the search terms are part of the path of the address (for example on Spotify
  or Deezer), a slash such as in "AC/DC" becomes a space, so the service finds the song all the same.
- The Qobuz search opens the US store; with another store, add it as an own service, for example
  `https://www.qobuz.com/gb-en/search?q={query}`, and hide the default one.
- The same search pages are available to other apps and tools through the API (`GetTrackSearchLinks`,
  `GetAlbumSearchLinks` and, for admins, `GetWantedTrackSearchLinks`).
