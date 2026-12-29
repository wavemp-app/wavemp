# Genres

WaveMP takes the genre of a song from its tags. Genres with the same normalized name are one genre: `Hip-Hop` and
`hip hop` are the same, whatever the letter case, accents, spaces and punctuation.

## Placeholder genres

Many tag tools write a genre even when they know none, for example "Music", "Other" or "Unknown". WaveMP treats such
placeholder genres as no genre:

- The library lists no genre for these songs: they are not a genre of their own in the genre list, the filters, the
  details of a song or the radios of the home page.
- The review lists them with the missing tag **Genre** (see [Reviewing a song](review-songs.md#songs-without-a-genre)),
  so you can give them their real genre by hand or with the online search.
- The radio of an artist, an album or a song plays them only when no song of a close genre is left (see
  [Radio](radio.md#songs-of-unknown-genre)).
- The files keep their tags; WaveMP changes nothing in them.

### Changing the list

As admin, open **Administration > Library** and edit **Placeholder genres**. Separate the entries with commas; the
list compares normalized names, so `Music`, `MUSIC` and `M.U.S.I.C.` are the same entry. By default it holds Music,
Other, Unknown, Misc, Default and None. Choose **Save**: the change applies to the whole library at once, without a
scan. Songs with a new placeholder lose their genre; songs whose genre is no placeholder any more get the genre of
their tags back. An empty list treats every genre of the tags as a real genre. A genre name may be up to 128
characters long, and the list may hold up to 50 entries.

A smart playlist with a rule on a genre that becomes a placeholder keeps the rule, but finds no songs for it while
the genre is on the list.

## Looking up missing genres

Songs without a genre, also those with a placeholder genre, can get a genre from MusicBrainz, Last.fm or Discogs:
switch on **Look up missing genres online** under **Administration > Library** and apply the suggestions in the
review inbox. See [Looking up missing genres](genre-lookup.md).
