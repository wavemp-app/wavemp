# Reviewing a song

Every new song starts in the review inbox. Admins open a song there to check its tags, its picture and its files, and
can do everything for it on that one page: correct the tags by hand, look them up online, choose a picture, delete
files, merge duplicates and mark the song as reviewed.

## Opening a song

Open the review inbox (**Administration > Review**, or the review button at the top of every page) and choose a
song. Its page shows the metadata editor, the picture of the song, its files and the buttons of the review. **Previous
song** and **Next song** move through the list without changing anything; **Back** returns to the list at the same
place. To change several songs at once, see [Editing several songs at once](review-batch-editing.md).

## Saving

The buttons below the page:

- **Save and mark as reviewed** (the highlighted button) writes your changes, marks the song as reviewed and opens
  the next unreviewed song of the list. If you changed nothing, it only marks the song.
- **Save** writes your changes exactly the same way, but stays on the song and leaves it unreviewed. WaveMP says
  whether something was saved or nothing had changed. Use it to save step by step, for example before you look up
  the song online.
- **Mark as reviewed** marks the song without saving anything and opens the next one.
- **Skip** leaves the song unreviewed and opens the next one.

Both save buttons write the changed fields of the editor and a picture you chose below it (see
[Covers and pictures](covers.md)). Tags are written only into audio files, after WaveMP has kept a copy of the
previous tags; a song that only has a music video, or whose audio file cannot be written, cannot be saved here.

## Songs without a genre

A song whose genre tag is empty or a placeholder such as "Music", "Other" or "Unknown" has no genre in the library:
the review lists it with the missing tag **Genre**, and the filter **Missing tags** finds it. The editor still shows
the tag as it is in the file. Type the right genre, or look it up online (below): a genre the match suggests is chosen
like any missing value. Which genres count as placeholders is set under **Administration > Library** (see
[Genres](genres.md)). WaveMP can also look up missing genres online by itself and suggest them here, see
[Looking up missing genres](genre-lookup.md).

## Looking up the song online

The button **Search online** in the metadata section opens the same search as the page of a song: WaveMP searches
MusicBrainz and shows the matches with how well they agree, the best one selected. The search is off by default;
switch it on under **Administration > Library**, section **Online search for album info**.

New songs often have wrong or missing tags, so the search shows what it searched by: **Title**, **Artist** and
**Album**. Change them and choose **Search** to search again, for example with the real title of a song that is
only named after its file:

- An empty **Artist** or **Album** searches without it.
- An empty **Title** searches by the title of the song.
- Your search terms are only used for the search; the song keeps its tags until you apply a match.

Choose a match to compare it with the song field by field. The fields the song is missing are chosen at first; tick
the others you want to take over. The front cover of the release comes from the Cover Art Archive and is chosen when
the song has no picture yet. **Apply** writes the chosen fields into the audio file and saves the cover as the
picture of the song. The editor and the picture section show the new values right away; the song stays unreviewed
until you choose **Save and mark as reviewed** or **Mark as reviewed**.

If you have typed changes into the editor that are not saved yet, the search says so: **Apply** replaces them with
the values it writes. Save them first with **Save** if you want to keep them.

Nothing is sent to MusicBrainz or the Cover Art Archive while the online search is switched off.
