# Lyrics

WaveMP shows the lyrics of a song on the page of the song and on **Now Playing**. Synchronized lyrics follow the
music line by line or word by word; plain lyrics are shown as they are.

## Where lyrics come from

WaveMP takes the lyrics of a song from the first of these sources that has some:

1. A `.lrc` file with the name of the song next to it (`Song.lrc` for `Song.mp3`): synchronized lyrics with a time
   per line (`[01:23.45] Line`), enhanced LRC with a time per word, or plain text.
2. Lyrics that WaveMP stored itself because the folder of the song cannot be written (see below).
3. The synchronized or plain lyrics in the tags of the audio file.

## Downloading, searching and uploading lyrics

Admins can get lyrics from [LRCLIB](https://lrclib.net), a free online lyrics database. Switch on **Download lyrics
from LRCLIB** under **Administration > Library** (off by default). After each scan WaveMP then looks up the lyrics of
new songs without lyrics. In the lyrics of a song admins also find:

- **Download lyrics** looks the song up on LRCLIB at once.
- **Search lyrics** searches LRCLIB with a title and an artist you can change; **Use lyrics** saves the lyrics you
  choose.
- **Upload lyrics** takes your own lyrics, pasted or read from a `.lrc` or `.txt` file. With **Also publish to
  LRCLIB** they are shared through LRCLIB as well.

WaveMP saves lyrics as `Song.lrc` next to the song. If the folder of the song cannot be written (for example a media
folder mounted read-only), it stores them in its database instead.

The automatic download never replaces lyrics a song already has. Chosen and uploaded lyrics replace the lyrics of the
song, also a `.lrc` file, and **Download lyrics** replaces lyrics that WaveMP stored itself.

## Replaced lyrics

Before lyrics are replaced, WaveMP keeps a copy of them in `/data/lyrics/replaced` (one folder per replacement, named
after its time), reads the copy back and compares it byte by byte. This applies to:

- a `.lrc` file that chosen, uploaded or restored lyrics replace, and
- lyrics WaveMP stored in its database because the folder of the song cannot be written, when they are replaced by
  chosen, uploaded or restored lyrics or by **Download lyrics**, also when the download finds no lyrics.

If the copy cannot be made, for example because the data folder is full or cannot be written, nothing is replaced and
WaveMP says so. The replaced `.lrc` file itself is not deleted either: it goes into the trash of its media folder (see
[Trash](trash.md)).

**Replaced lyrics**, below the buttons in the lyrics of a song (admins only), lists these copies, the newest first:
the time of the replacement, the file name, or **stored by WaveMP** for lyrics of the database, the size, whether
they are synchronized and their first lines. The copy with the lyrics the song has now is marked **In use now**.

**Restore** puts a copy back exactly as it was: as the `.lrc` file of the song, or in the database while its folder
still cannot be written. A restore is itself a replacement: the current lyrics are copied the same way first and
appear in the list, so a restore can be undone.

WaveMP never deletes these copies on its own. They stay until you remove them with **Copies of replaced lyrics** in
[Clean up unused files](library-cleanup.md) or delete them from `/data/lyrics/replaced` yourself.

The copies belong to the place of the song. When **Administration > Organize** moves or renames the song, they go
along to its new folder and name, and an undo of that run takes them back. The same happens when you move or rename
the files of the song yourself and the next scan finds the song at its new place. Either way **Replaced lyrics** keeps
listing them, and **Restore** puts them back as the lyrics of the song at its new place.
