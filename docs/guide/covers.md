# Covers and pictures

Every artist, album and song in WaveMP has at most one picture. The rules are simple and the same everywhere: in the
web app, in the apps and for every other player that reads your media folder.

## What is shown

- **An artist** shows its picture file. Without one it shows the placeholder of artists. The covers of its albums are
  never shown in its place.
- **An album** shows its picture file. Without one it shows the placeholder of covers. It never shows the picture of
  its artist or of another album.
- **A song** shows the picture of its album. If the album has no picture, the song shows its own cover: its picture
  file, otherwise the cover embedded in its audio or video file. Without both, the song shows the placeholder.

Pictures of artists are never used for songs or albums. There are no further fallbacks, no guesses from the internet
and no settings for these rules.

## The picture files

The names are fixed:

| Picture | File | Where |
|---|---|---|
| Artist | `artist.jpg` | The folder of the artist, for example `Artist/` in `Artist/Album/01 - Song.mp3` |
| Album | `cover.jpg` | The folder of the album; for disc folders such as `CD1` also the folder above |
| Album in a shared folder | `<Album>.album.jpg` | A folder that holds several albums, so two albums never get each other's picture; it comes before `cover.jpg` |
| Song | `Song.jpg` | Next to the song, with the base name of its files |

Any picture format of the library works (for example `cover.png`). The folder of an artist is a folder named like the
artist above its songs or albums; names match when their letters and digits are the same, whatever the case. Pictures
with other names, such as `folder.jpg` or `front.jpg`, are no pictures of the library.

```
Artist/
  artist.jpg           <- picture of the artist
  Album/
    cover.jpg          <- picture of the album, shown by all its songs
    01 - Song.flac
    01 - Song.jpg      <- own cover of the song, shown only while the album has no picture
```

Embedded covers are only read: WaveMP never writes pictures into your audio or video files.

## Changing a picture

Admins change the picture of a song in its editor (**Edit metadata**, section **Picture**) and on its page in the
**review inbox**, the picture of an album in its editor (**Edit album**) and the picture of an artist with **Change
picture** on its page.

The section **Picture** of a song shows what the song shows now (the picture of its album, its own cover or the
placeholder) and where its own cover comes from (its picture file, the data folder of WaveMP or the cover embedded in
its file). While the picture of its album hides it, its own cover is shown beside it.

A new picture comes from:

- **A file or an address.** Choose a picture, drop one onto the field, paste one or type its address and press
  **Load**. WaveMP accepts JPEG, PNG and WebP pictures of up to 10 MB. Addresses on the internet work. Addresses in
  your local network (for example `192.168.1.20` or a NAS at home) only work if the admin of the server sets the
  environment variable `ImageDownloads__AllowLocalNetwork=true`; without it, no profile can reach the devices of
  your network or the database container through WaveMP. WaveMP never loads a picture from the server it runs on
  (`localhost`, `127.0.0.1`) or from link-local addresses such as `169.254.169.254`, also not after a redirect,
  through a proxy or through an IPv6 address that stands for one of them (for example `64:ff9b::7f00:1`).
  An address whose name is refused or unknown is answered after 5 seconds, all of them alike, so nobody can tell
  from the answer which names exist in your network (`ImageDownloads__NameResolutionTime` changes the wait).
- **The picture search.** **Search pictures online** looks the album or song up on MusicBrainz and lists the releases
  it may be on, the best first, each with the preview of its front cover from the Cover Art Archive, its title, artist,
  year, country and format. Choose one; a release without a cover cannot be chosen. The search needs **Search album
  info online** under **Administration > Library**; while it is off, WaveMP sends nothing to these services.
- **The embedded cover.** For a song with an embedded cover, **Save embedded cover as picture file** keeps that cover
  as its picture file `Song.jpg`.

Nothing changes until you save: **Set picture**, the save button of the editor, or **Save** or **Save and mark as
reviewed** in the review inbox (see [Reviewing a song](review-songs.md)). WaveMP then writes the picture anew as
JPEG under its fixed name next to the media files. The picture it replaces goes to the [trash](trash.md) first and is
also kept as a checked copy, which **Replaced pictures** lists and **Restore** puts back. If the folder cannot be
written, WaveMP keeps the picture in its data folder instead and says so; it shows the same.

A picture for a song is written even while its album has a picture. The song then keeps showing the picture of its
album, and its own picture shows as soon as the album has none.

## After the update

The first start after the update to these rules gives every album and artist its one picture file, once:

- **Albums** without a `cover` or `<Album>.album` picture get the picture the earlier version showed (for example
  `folder.jpg`) as `cover.jpg`; without one, the cover embedded in one of their songs (the first disc and track first).
  An album that only showed the picture of its artist gets no picture.
- **Artists** without `artist.jpg` get the picture the earlier version showed: a picture with another name in their
  folder (for example `folder.jpg` or `photo.jpg`), or the picture an admin took over from the online lookup. A picture an admin uploaded
  is already the picture of the artist and stays as it is.

WaveMP only adds files under a free name and never replaces one. The earlier files stay where they are; the
[clean-up of unused files](library-cleanup.md) lists them as unused pictures. The cover rules of the library settings, of single albums
and songs, and covers chosen per song under **Administration > Files** are gone.
