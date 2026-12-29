# Looking up missing genres

WaveMP can look up the genre of songs that have none (an empty genre tag or a [placeholder genre](genres.md) such as
"Music") at online music databases. The genres it finds wait as suggestions in the review inbox until you apply or
dismiss them, or are written into the files at once if you want that.

## Switching it on

The lookup is off by default; while it is off, WaveMP sends no request for it to any service.

1. As admin, open **Administration > Library** and go to **Online search for album info**.
2. Switch on **Look up missing genres online** and choose **Save**.

WaveMP starts a lookup right away and then once a day. It goes through the songs without genre one after the other,
the songs it never looked up first. A song for which no service knows a genre is looked up again after 30 days.
**Administration > Jobs** shows the job **Look up missing genres** with its last run and starts it on demand; the
button **Look up missing genres** in the review inbox does the same. While the lookup is off, the review inbox shows
a note with the link **Switch it on in the online search** in place of that button.

### Applying genres automatically

With **Apply found genres automatically** (in the same place, off by default) a genre found online is written into
the audio file at once instead of waiting in the review inbox. A song whose audio file cannot be written keeps the
suggestion for you. Videos are never changed.

## Where the genres come from

WaveMP asks the services in this order and stops at the first genre it finds:

1. **Identify the song at MusicBrainz.** By the MusicBrainz ID in the tags of the audio file; otherwise by a search
   with artist and title, but only if the best match is certain (same title, same artist and about the same length);
   otherwise, with an AcoustID key (see below), by the sound of the audio file.
2. **MusicBrainz:** the genres of the song, then of its album, then of its artist.
3. **Last.fm** (with the API account under **Services and keys**): the most used tags of the song, then of the
   artist. Only tags that are genres of MusicBrainz count, so tags such as "seen live" or "favorites" are ignored.
4. **Discogs** (only with a Discogs token): the style, otherwise the genre of the release.

If no service knows a genre, the genre stays unknown. Placeholder genres are never suggested. If your library already
has the genre under another spelling (for example `Hip-Hop` for `hip hop`), the suggestion uses your spelling.

WaveMP uses only the official interfaces of these services, keeps to their limits (for MusicBrainz one request per
second, through the same queue as the online search for album info), sends the same User-Agent with its version and
the address of this project (no personal data) and keeps the answers for 30 days, so it does not ask again for the
same album or artist. Only the artist, title, album and length of a song, its MusicBrainz ID and, with an AcoustID
key, the fingerprint of its sound are sent.

## Optional keys

Both keys are entered by an admin under **Services and keys** (on **Administration > Library**, at
`/admin/services`), each with a short guide and a **Test** button. Without them, the steps that need them are
skipped.

- **AcoustID:** recognizes a song by its sound when its tags are not enough to find it at MusicBrainz. Register an
  application at [acoustid.org](https://acoustid.org/new-application) and enter its API key. The fingerprint is made
  on the server with `fpcalc` of Chromaprint, which the Docker image contains; without it, this step is skipped.
- **Discogs:** used when neither MusicBrainz nor Last.fm knows a genre. Create a personal access token in the
  [developer settings of Discogs](https://www.discogs.com/settings/developers) and enter it.

Last.fm uses the API account you may already have set up for scrobbling; no second key is needed.

## Applying the suggestions

Open the review inbox (**Administration > Review**) and choose the filter **Genre suggestions** to see only the songs
with a suggestion. Each song shows the suggested genre and where it comes from, for example "From MusicBrainz
(album)" or "From Last.fm (artist tags)".

- **Apply genre** writes the genre into the audio file of the song.
- **Dismiss** drops the suggestion; WaveMP does not look the song up again. The genre stays unknown.
- To apply many at once, select the songs (with their checkboxes, **Select all** or, on phones, **Select songs**)
  and choose **Apply genre suggestions**. It writes the suggestions of the selected songs that have one.

Applying works like the [editor of several songs](review-batch-editing.md): only the audio file is written, never a
video, the previous tags are saved first, and a song without audio file or with a file that cannot be written is
skipped and named in the message. A song that got a genre in the meantime keeps it. The songs written show their
new tags right away: the missing tag **Genre** is gone, and the badge **Genre applied** names the genre.
