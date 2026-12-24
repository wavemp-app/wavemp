# Importing a library file

Moving from the Music app or iTunes? Their library file (`Library.xml`) holds your playlists, ratings, play counts and
the dates you added your songs. WaveMP reads this file, finds the songs in its own library and takes over what you
choose. Your audio and video files are never changed, and nothing is copied: the songs themselves come into WaveMP
through the [media folder](../../README.md) or the [import](import.md) as usual.

Every profile imports its own library file. Playlists, ratings and plays go to the profile that imports the file.

## Exporting the file

- **Music app (macOS):** choose **File > Library > Export Library...** and save the file as `Library.xml`.
- **iTunes (Windows or older macOS):** choose **File > Library > Export Library...** and save the file as
  `Library.xml`. iTunes may also keep an up-to-date `iTunes Music Library.xml` in its folder, if
  **Share iTunes Library XML with other applications** is switched on in its advanced preferences; that file works as
  well.

Import your songs into WaveMP first, so that it can find them.

## Importing in the web app

Open **Settings** and choose **Import a library file** under **Import a library**.

1. Drop the file onto the area, or press **Choose file**. Files of up to 64 MB are read.
2. WaveMP reads the file and shows what it found, before anything is stored:
   - **Songs**: the songs of the file, how many of them are in the library and how many are not. Podcasts, films, TV
     shows and lectures of the file are left out.
   - **Take over**: what you can take over, with the numbers of the file. Switch off what you do not want.
   - **Playlists**: every playlist of the file with its number of songs, how many of them are in the library and how
     many become wanted songs.
   - **Not in the library**: the songs of the file that WaveMP did not find, sorted by artist and title (the first 200,
     and how many more there are).
3. Press **Import**. WaveMP stores the chosen parts and shows what it took over. The name of an imported playlist
   opens it.

**Other file** starts again with another file.

## How songs are found

For each song of the file, WaveMP looks for the song in its library:

1. by the path of the file, when its end agrees with a file of the media folder: its path within the media folder, or
   at least its folder and file name, regardless of case, so the location of the music folder on the old computer does
   not matter (a file name alone counts only if exactly one file of the library has it);
2. otherwise by title, artist and length, where case, accents and punctuation do not count (*K.Flay* and *KFlay*
   agree) and the length may differ by up to three seconds. The album does not count, as the Music app and WaveMP often
   name albums differently (for example with or without *Deluxe Edition*).

When the file holds the same song more than once, the copies count as one song: the best rating, the plays of all
copies, the latest play and the earliest date added.

## What is taken over

| Part | What happens |
|---|---|
| **Playlists** | Every playlist of the file becomes a playlist of your profile, with its songs in their order. A song that is not in the library becomes a **wanted song**: it keeps its place in the playlist, greyed out, and is added as soon as a scan finds its file, as with an imported playlist file. Smart playlists come over as normal playlists with the songs they hold in the file. Folders of playlists, hidden playlists and the built-in lists of the Music app (such as *Music* or *Purchased*) are not taken over. A playlist with a name you already have is left out (**Already there**), so you can import the same file again. A playlist with more songs than a playlist can hold, or beyond 500 playlists or 100,000 songs in one import, is left out (**Too large**). |
| **Ratings** | The star ratings of the songs (one to five stars). Songs you already rated in WaveMP keep your rating. Ratings that the Music app only worked out from the rating of the album are not taken over. |
| **Play counts** | The play count of each song becomes as many plays in your history and your statistics, all at the time of the last play in the file. Importing the file again replaces the plays of the earlier import instead of adding them once more. Imported plays are never sent to a scrobbling service. |
| **Dates added** | Only for admins, as a song has one date added for every profile: songs get the date added of the file when it is earlier than the one WaveMP has. This changes the order of **Recently Added** for every profile. A later date is never taken over. |

Loved songs and favorites of the Music app are not taken over; mark them with the heart in WaveMP.

## Importing again

The import can be repeated, for example after more songs were added to the library: playlists you already have stay
as they are, ratings you set stay as they are, plays of the earlier import are replaced and dates added only ever move
earlier. Songs that are now in the library get their ratings and plays, and new playlists are added.

## Messages

| Message | Meaning |
|---|---|
| This file is not a library file of the Music app or of iTunes | The file is no exported library. Choose `Library.xml`, not a playlist file; playlist files are imported with **Import playlists** on the **Playlists** page. |
| This library file has no songs | The file has no music. |
| The file is too large or has too many songs or plays | The file is larger than 64 MB, or has more than 200,000 songs or 2,000,000 plays. |

## Through the API

The web app uses the same two endpoints that other tools can use, each with the bytes of the file as request body
(`application/octet-stream`):

- `POST /api/v1/me/library-import-previews` reads the file and returns what an import would take over, without
  storing anything.
- `POST /api/v1/me/library-imports` imports it. The query parameters `playlists`, `ratings`, `plays` and `datesAdded`
  (all `true` by default) choose the parts.

Both return the numbers of the file, the songs that were not found and every playlist with its state (`New`,
`Imported`, `Exists`, `TooLarge` or `Skipped`, for a new playlist when playlists were not chosen). Errors are
`libraryimport.unrecognized` and `libraryimport.empty` (`422`) and `libraryimport.too_large` (`413`). Plays in the
history (`GET /api/v1/me/history`) carry `imported: true` when they come from a library file.

The limits can be changed with `Playlists__MaxImportFileBytes` (size of the file, 64 MB),
`Playlists__MaxLibraryImportSongs` (200,000), `Playlists__MaxLibraryImportPlays` (2,000,000),
`Playlists__MaxImportPlaylists` (500), `Playlists__MaxImportSongs` (100,000) and
`Playlists__MaxListedUnmatchedSongs` (200).
