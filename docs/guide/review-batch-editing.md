# Editing several songs at once

New songs often arrive as a whole album with the same gaps in their tags: no album artist, no year, no track numbers.
Instead of opening every song in the review inbox, admins select the songs and change their tags in one go.

## Selecting songs

Open the review inbox (**Administration > Review**, or the review button at the top of every page). Songs that are
already reviewed cannot be selected.

- **Click** a song (outside its title and checkbox) to select it alone.
- **Ctrl+click** (Cmd+click on a Mac) adds a song to the selection or takes it out again.
- **Shift+click** selects all songs from the last one you chose to this one.
- The **checkbox** of a song adds or removes it, the checkbox above the list selects all loaded unreviewed songs or
  none.
- **On a phone or tablet**, tap **Select songs** above the list. Every tap on a song then selects or deselects it
  instead of opening it; tap **Select songs** again to leave the selection mode.

WaveMP remembers the order in which you select the songs. Songs selected with Shift or **Select all** follow the
order of the list.

## Opening the editor

Choose **Edit selected** above the list, or open the menu of one of the selected songs (right click, long press or
**More options**) and choose **Edit together**. The menu of a selected song acts on all selected songs, so **Play
next**, **Add to playlist** and the other entries work for the whole selection as well.

On a wide screen the editor opens next to the list, so you can keep changing the selection while it is open; on a
phone it opens below the list and scrolls into view. It lists the selected songs in the order of your selection;
songs that only have a music video, and songs whose audio file cannot be written, are marked there.

## Changing the tags

The editor has the same fields as the editor of a single song, except the title:

- **Artists** and **Album artists**, added as chips that suggest the artists of your library, with main and featured
  artists.
- **Album**, **Year**, **Disc number**, **Genre** and **Mood**.
- **Number in selection order** instead of a track number: the songs get the track numbers 1, 2, 3 and so on in the
  order you selected them.
- **Cover for all songs**: a picture from your device that becomes the cover of every selected song.

A field shows its value when all selected songs share it. When the songs have different values, the field is empty
and says **Different values**; it stays as it is in each song unless you type something into it. Only the fields you
change are written. A field you empty removes its value from all selected songs.

## Before saving

Below the fields, WaveMP shows what saving would change: how many songs change, and for each field in how many songs.
A song that already has the new value is not written again.

- **Save** writes the changes and keeps the selection, so you can go on with the same songs.
- **Save and next** writes the changes, marks the selected songs as reviewed and closes the editor, so you can go on
  with the next songs of the inbox.
- **Discard changes** sets the fields back, **Close** closes the editor without saving.

Songs written by the editor are marked **Edited** in the list until it loads again.

## What is written

- Tags are written only into audio files, never into videos. Songs that only have a music video, or whose audio file
  is read-only, keep their tags; the editor says how many songs it skipped.
- WaveMP keeps a copy of the previous tags of every song it writes, as it does for the editor of a single song.
- The cover is saved for every selected song as its own cover next to its files (`Song.jpg`), also for songs whose
  tags cannot be written; if the folder is read-only, WaveMP keeps the cover in its own data folder instead.
  A song whose album has a picture keeps showing the picture of its album (see [Covers and pictures](covers.md)).
- At most 500 songs can be edited at once.
