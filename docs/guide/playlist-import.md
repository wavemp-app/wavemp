# Importing playlists

Playlists from another player or a streaming service can come into WaveMP as files. WaveMP reads the file, finds its
songs in your library and creates the playlists for the profile that imports them. Songs the library does not have
stay in the playlist as **wanted songs** and are filled in when a scan finds their file.

To take over a whole library of the Music app or of iTunes with ratings and plays, use the
[import of a library file](library-import.md) instead.

Playlists of a connected Spotify or Apple Music account can be imported without a file and updated later; see
[Importing playlists from streaming services](service-playlist-import.md).

## Files WaveMP reads

| Kind | Formats |
|---|---|
| Playlists | M3U and M3U8, WPL and ZPL, ASX, PLS, B4S, XSPF and JSPF |
| Tables | CSV (comma, semicolon, tab or pipe as separator, with or without a line of column names), TSV and JSON |
| Libraries | The library XML file of the Music app or of iTunes, with all its playlists |

Files of up to 64 MB are read. A playlist file goes straight to the preview. A table first shows its columns, so you
can say which column holds what.

## Importing in the web app

1. Open **Playlists** and choose **Import playlists**.
2. Drop the file onto the area, or press **Choose file**.
3. For a table, WaveMP shows the **Columns** of the file and a **Preview** of the first songs (on a phone one above
   the other):
   - Below each column, choose the field it holds: **Title**, **Artists**, **Album**, **Album artist**, **Duration**,
     **Track number**, **Year**, **ISRC**, **Path**, **Position** or **Playlist**. Columns set to **Ignore** are not
     imported. Only **Title** is required; each field can be chosen for one column only, except **Artists**.
   - WaveMP proposes the fields from the column names. When it recognizes the export of a known tool, it chooses its
     **Preset**, which sets all columns at once. You can choose another preset or **No preset**, and change every
     column afterwards.
   - **Separator** and **The first line holds the column names** change how a CSV file is read, if WaveMP guessed
     wrong.
   - The preview changes with every choice and shows how many songs and playlists the whole file has.
   - Press **Compare with library** when the preview looks right.
4. WaveMP shows every playlist of the file with the number of songs the library has, the songs it does not have and
   possible matches. Pick the playlists, change their names and choose **Import**. **Back to the columns** returns to
   the columns of a table.

**Other file** starts again with another file. Nothing is stored before **Import**.

### Columns of a table

- **Artists:** several artists in one cell, separated by commas, semicolons, `&` or `/`, are found one by one. Several
  columns can hold artists.
- **Duration:** seconds, milliseconds (a column whose name ends in "ms"), `3:25`, `157s` or `PT3M25S`.
- **Playlist:** a column with the name of the playlist of each row splits the file into several playlists. Without it,
  the file becomes one playlist named after the file.
- **Position:** the place of the song in its playlist; without it, the order of the rows counts.
- **Path:** the path of the file of the song, as in a playlist file.
- **Track number**, **Year** and **ISRC** are shown in the preview.

In a JSON file, WaveMP looks for the list of songs itself. Its columns are the paths of the values, such as
`track.artist.name`; a value of the enclosing object (for example the name of a playlist that holds a list of songs)
starts with `../`.

### Presets

A preset sets the fields of all columns of a known export in one step. WaveMP ships these presets:

| Preset | Exports of | Columns |
|---|---|---|
| **Exportify (Spotify)** | Spotify playlists exported with Exportify, in English or German | *Track Name*, *Artist Name(s)*, *Album Name*, *Album Artist Name(s)*, *Album Release Date*, *Track Number*, *Track Duration (ms)*, *ISRC* |
| **Soundiiz** | Playlists and liked songs of any service exported with Soundiiz, for example Deezer or Amazon Music | *title*, *artist*, *album*, *isrc*, *duration* |
| **TuneMyMusic** | Playlists of any service exported to a file with TuneMyMusic, for example Deezer or Amazon Music | *Track name*, *Artist name*, *Album*, *Playlist name*, *ISRC* |

**Your own presets:** once the columns of a file are set, enter a **Name of the preset** and press **Save as preset**.
WaveMP proposes the preset for the next file with the same columns. Your presets belong to your profile; choose one and
press **Delete preset** to remove it.

## Exporting playlists from Deezer and Amazon Music

Deezer and Amazon Music do not export playlists as files themselves. Two services do it for you; both need you to
sign in to the streaming service there.

**With Soundiiz** (exporting to a file needs a paid plan of Soundiiz):

1. Sign in at Soundiiz and connect Deezer or Amazon Music.
2. Open the playlist, or select several, and choose **Export as file**.
3. Choose **CSV (EXCEL)** and press **Download file**.
4. Import the CSV file in WaveMP; the preset **Soundiiz** is chosen for it.

**With TuneMyMusic:**

1. Open TuneMyMusic, choose Deezer or Amazon Music as the source and sign in.
2. Select the playlists to export.
3. Choose **Export to file** as the destination and download the CSV file.
4. Import the CSV file in WaveMP; the preset **TuneMyMusic** is chosen for it. Its column *Playlist name* splits the
   file into one playlist per playlist of the service.

**Spotify:** with a connected Spotify account, use **From Spotify** instead (see
[Importing playlists from streaming services](service-playlist-import.md)). Without one, sign in at Exportify, press
**Export** next to a playlist (or **Export All**) and import the CSV file; the preset **Exportify (Spotify)** is chosen
for it.

## How songs are found

A song is found by the path of its file when the file names one, otherwise by title and artist, where case, accents and
punctuation do not count (*K.Flay* and *KFlay* agree). Album and length decide between several versions. A song the
library does not have becomes a wanted song: it keeps its place in the playlist, greyed out, is never played and fills
in as soon as a scan finds its file.

## Problems

| Message | What to do |
|---|---|
| This file is not a playlist or table WaveMP can read | Choose one of the files listed above. |
| This file has no songs | The file is empty, or its table has only a line of column names. |
| Choose the column with the titles of the songs | Set **Title** below the column with the names of the songs. |
| Several columns hold the same field | Choose each field for one column only (except **Artists**). |
| This preset does not fit the columns of the file | The file lacks a column of the preset. Choose another preset or set the columns yourself. |
| The file is no longer on the server | WaveMP keeps a file for an hour after its last use. Choose it again. |
| You cannot save more presets | Each profile keeps up to 50 presets. Delete one first. |
