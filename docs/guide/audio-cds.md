# Ripping audio CDs

WaveMP turns an audio CD into songs of the library. A program on the computer with the CD drive only reads the disc:
the table of contents, the CD-Text and one WAV file per track. It sends them to WaveMP, and the server does the rest:
it looks the disc up on MusicBrainz, encodes every track to FLAC, writes the tags, fetches the front cover and hands
the files to the [import](import.md).

The native desktop apps of WaveMP are going to read CDs this way. Until they are there, any program can send a disc
through the API described [below](#through-the-api).

WaveMP only takes audio CDs as a drive reads them. It contains nothing that reads or bypasses a copy protection, and
the program that reads the disc must not do so either.

## Who may rip CDs

Ripping a CD is an import, so the same people may do it: admins, and the profiles an admin allowed to import files
(**Administration > Profiles**, **May import files**, see [Who may import](import.md#who-may-import)). An API key needs
the permission **Upload** (see [API keys](api-keys.md)). Admins see the CDs of all profiles, other profiles their own.

## What happens to a CD

1. **Sending the disc.** The program sends the table of contents and, if the disc has one, its CD-Text. WaveMP works
   out the MusicBrainz disc ID from the table of contents and waits for the tracks.
2. **Sending the tracks.** The program sends one WAV file per track, in any order. WaveMP takes only CD audio (PCM, two
   channels of 16 bits at 44.1 kHz) whose length matches its track within 10 seconds. A track can be sent again; the
   new file replaces the old one. Once every track is there, the CD waits for its turn.
3. **Looking up the disc.** If **Search album info online** is switched on under **Administration > Library**, WaveMP
   asks MusicBrainz for releases with this disc ID; if MusicBrainz does not know the ID, for releases with a very
   similar table of contents. Of the releases with the same number of tracks, a release that lists this exact disc
   comes first, then an official release, then the order MusicBrainz gives. If no release fits, the lookup is switched
   off or MusicBrainz cannot be reached, the CD-Text names the album and the songs; without CD-Text the songs are named
   by their number (**Track 01**).
4. **Encoding.** Every track is encoded to FLAC (lossless) with ffmpeg and gets its tags. The WAV file is deleted.
5. **Importing.** Every FLAC file goes through the [import](import.md#what-happens-to-a-file) like an uploaded file: it
   is checked, filed into the media folder with the layout template, added to the library and listed in the review
   inbox. The list of imports marks these songs with **From an audio CD**.
6. **The cover.** Once the imports have ended, the front cover of the release from the
   [Cover Art Archive](https://coverartarchive.org) becomes the picture of the album (`cover.jpg` in its folder), but
   only if the album has no picture yet; an existing picture is never replaced (see [Covers](covers.md)). The cover is
   not written into the files.

The steps are stored as they happen. If WaveMP restarts while it works on a CD, it goes on where it stopped.

## The tags

With a release of MusicBrainz, each file gets the title and the artist of its track, the album, the album artist, the
track number and the number of tracks, the disc number and the number of discs (only for releases with more than one
disc), the date of the release, the compilation flag (for releases of *Various Artists*) and the MusicBrainz IDs of the
recording, the track, the release and the artists, as other taggers write them. A song of several artists also gets
each of their names on their own. With the CD-Text, each file gets the title and the performer of its track (or of the
album), the album and the album artist. Every file gets its track number, the number of tracks and the disc ID.

## How long CDs are kept

A CD that gets no track for 24 hours fails, and its files are deleted. Finished and failed CDs stay in the list for 30
days. Removing a CD from the list deletes the files it still waits on; songs it already imported stay in the library.
A CD cannot be removed while the server encodes it or while its songs are imported.

The WAV files wait in the folder `cd-rips` of the data folder (`/data/cd-rips`), so they survive a restart. A whole CD
takes up to about 900 MB there until it is encoded.

| Setting | Meaning | Default |
|---|---|---|
| `CdRips__UploadTimeout` | How long a CD waits for its next track before it fails | `1.00:00:00` |
| `CdRips__Retention` | How long finished and failed CDs stay in the list | `30.00:00:00` |
| `CdRips__TrackLengthTolerance` | How much the length of a WAV file may differ from its track | `00:00:10` |
| `CdRips__EncodingTimeout` | Longest time the encoding of one track may take | `00:30:00` |

## Status

| Status | Meaning |
|---|---|
| `Uploading` | WaveMP waits for the tracks. |
| `Queued` | Every track is there; the CD waits for its turn. |
| `Processing` | WaveMP looks the disc up (`LookingUp`) or encodes the tracks (`Encoding`). |
| `Importing` | The FLAC files are in the import; WaveMP waits until it has ended. |
| `Completed` | The songs are imported, the cover is set if there was one. |
| `Failed` | The CD failed: no track for too long (`UploadExpired`), a WAV file vanished (`TrackMissing`), ffmpeg could not encode a track (`EncodingFailed`) or something unexpected went wrong (`Unexpected`). |

## Through the API

Every endpoint needs the permission to import files; others answer `403`. All offsets are in sectors (1/75 second)
and include the 150 sectors of the lead-in, as libdiscid reports them.

- `POST /api/v1/cd-rips` starts a CD with its table of contents: `firstTrack` (usually 1), `trackOffsets` (the start of
  each audio track, in order) and `leadOutOffset` (the end of the last audio track). A data track of an enhanced CD is
  left out, and `leadOutOffset` is then the end of the audio session. `cdText` optionally carries `albumTitle`,
  `albumPerformer` and `tracks` with `number`, `title` and `performer`. The answer (`201` with `Location`) has the disc
  ID and every track with its length.

  ```json
  {
    "firstTrack": 1,
    "trackOffsets": [150, 23590, 41862],
    "leadOutOffset": 60230,
    "cdText": { "albumTitle": "Album", "albumPerformer": "Band", "tracks": [{ "number": 1, "title": "First" }] }
  }
  ```

- `PUT /api/v1/cd-rips/{id}/tracks/{number}/audio` sends the WAV file of a track as `audio/wav`, whole, up to 1 GiB.
  Tracks can be sent at the same time. Once the last track is there, the CD is `Queued`.
- `GET /api/v1/cd-rips` lists the CDs, the newest first (paged with `offset` and `limit`; admins see all and can pass
  `mine=true`), `GET /api/v1/cd-rips/{id}` returns one with its lookup, its cover and its tracks, each with the import
  it became (`importId`, see `GET /api/v1/imports/{id}`), and `DELETE /api/v1/cd-rips/{id}` removes one.

A table of contents that does not fit answers `400` with the field and its code. Other problems are reported with the
codes `cdrip.not_found`, `cdrip.track_not_found`, `cdrip.not_uploading` (every track is already there or the CD has
ended), `cdrip.track_too_large` (the file is longer than its track allows), `cdrip.not_wave`, `cdrip.not_cd_audio`,
`cdrip.length_mismatch` and `cdrip.in_progress` (the CD cannot be removed right now).
