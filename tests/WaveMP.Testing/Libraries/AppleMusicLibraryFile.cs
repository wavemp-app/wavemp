using System.Globalization;
using System.Security;
using System.Text;

namespace WaveMP.Testing.Libraries;

/// <summary>
/// Writes a synthetic library file of the Apple music app or of iTunes (<c>Library.xml</c>, File, Library, Export
/// Library) with the keys and layout of a real export: the property list with the version keys, the dictionary
/// "Tracks" with one dictionary per song and the array "Playlists" with the library itself ("Master"), a playlist of
/// the app ("Distinguished Kind") and the playlists of the tests.
/// </summary>
public sealed class AppleMusicLibraryFile
{
    private readonly List<string> _tracks = [];
    private readonly List<int> _trackIds = [];
    private readonly List<string> _playlists = [];

    /// <summary>
    /// Adds a song.
    /// </summary>
    /// <param name="id">Its "Track ID".</param>
    /// <param name="name">Its title.</param>
    /// <param name="artist">Its artist.</param>
    /// <param name="album">Its album.</param>
    /// <param name="milliseconds">Its "Total Time".</param>
    /// <param name="location">The <c>file://</c> address of its file; without one, an address under the media
    /// folder of a Mac.</param>
    /// <param name="rating">Its "Rating" from 0 to 100 (20 per star).</param>
    /// <param name="ratingComputed">Whether the app computed the rating from the album ("Rating Computed").</param>
    /// <param name="playCount">Its "Play Count".</param>
    /// <param name="lastPlayed">Its "Play Date UTC".</param>
    /// <param name="added">Its "Date Added".</param>
    /// <param name="kindKey">A key such as "Podcast" that marks it as no music.</param>
    public AppleMusicLibraryFile AddTrack(
        int id,
        string name,
        string? artist = null,
        string? album = null,
        int? milliseconds = null,
        string? location = null,
        int? rating = null,
        bool ratingComputed = false,
        int? playCount = null,
        DateTimeOffset? lastPlayed = null,
        DateTimeOffset? added = null,
        string? kindKey = null)
    {
        StringBuilder track = new();
        track.Append(CultureInfo.InvariantCulture, $"\t\t<key>{id}</key>\n\t\t<dict>\n");
        Integer(track, "Track ID", id);
        Text(track, "Name", name);
        if (artist is not null)
        {
            Text(track, "Artist", artist);
        }

        if (album is not null)
        {
            Text(track, "Album", album);
        }

        Text(track, "Kind", "MPEG audio file");
        Integer(track, "Size", 4_404_019);
        if (milliseconds is { } time)
        {
            Integer(track, "Total Time", time);
        }

        Date(track, "Date Modified", new DateTimeOffset(2018, 5, 1, 9, 30, 0, TimeSpan.Zero));
        if (added is { } dateAdded)
        {
            Date(track, "Date Added", dateAdded);
        }

        Integer(track, "Bit Rate", 256);
        Integer(track, "Sample Rate", 44100);
        if (playCount is { } plays)
        {
            Integer(track, "Play Count", plays);
        }

        if (lastPlayed is { } played)
        {
            // "Play Date" counts the seconds since 1904 in local time; "Play Date UTC" is what an import reads.
            Integer(track, "Play Date", (long)(played - new DateTimeOffset(1904, 1, 1, 0, 0, 0, TimeSpan.Zero))
                .TotalSeconds);
            Date(track, "Play Date UTC", played);
        }

        if (rating is { } stars)
        {
            Integer(track, "Rating", stars);
        }

        if (ratingComputed)
        {
            track.Append("\t\t\t<key>Rating Computed</key><true/>\n");
        }

        if (kindKey is not null)
        {
            track.Append(CultureInfo.InvariantCulture, $"\t\t\t<key>{kindKey}</key><true/>\n");
        }

        Text(track, "Persistent ID", id.ToString("X16", CultureInfo.InvariantCulture));
        Text(track, "Track Type", "File");
        Text(
            track,
            "Location",
            location ?? "file:///Users/someone/Music/iTunes/iTunes%20Media/Music/"
                + Uri.EscapeDataString(artist ?? "Unknown Artist") + "/"
                + Uri.EscapeDataString(album ?? "Unknown Album") + "/"
                + Uri.EscapeDataString(name) + ".m4a");
        Integer(track, "File Folder Count", 5);
        Integer(track, "Library Folder Count", 1);
        track.Append("\t\t</dict>\n");
        _tracks.Add(track.ToString());
        _trackIds.Add(id);
        return this;
    }

    /// <summary>
    /// Adds a playlist of the user with the songs of the ids in their order.
    /// </summary>
    public AppleMusicLibraryFile AddPlaylist(string name, params int[] trackIds)
    {
        return AddPlaylist(name, null, trackIds);
    }

    /// <summary>
    /// Adds a playlist; <paramref name="extraKeys"/> are written as they are (e.g.
    /// <c>&lt;key&gt;Folder&lt;/key&gt;&lt;true/&gt;</c>).
    /// </summary>
    public AppleMusicLibraryFile AddPlaylist(string name, string? extraKeys, params int[] trackIds)
    {
        StringBuilder playlist = new();
        playlist.Append("\t\t<dict>\n");
        Text(playlist, "Name", name);
        Text(playlist, "Description", string.Empty);
        Integer(playlist, "Playlist ID", 10_000 + _playlists.Count);
        string persistentId = (0xABC000 + _playlists.Count).ToString("X16", CultureInfo.InvariantCulture);
        Text(playlist, "Playlist Persistent ID", persistentId);
        playlist.Append("\t\t\t<key>All Items</key><true/>\n");
        if (extraKeys is not null)
        {
            playlist.Append("\t\t\t").Append(extraKeys).Append('\n');
        }

        playlist.Append("\t\t\t<key>Playlist Items</key>\n\t\t\t<array>\n");
        foreach (int id in trackIds)
        {
            playlist.Append(
                CultureInfo.InvariantCulture,
                $"\t\t\t\t<dict>\n\t\t\t\t\t<key>Track ID</key><integer>{id}</integer>\n\t\t\t\t</dict>\n");
        }

        playlist.Append("\t\t\t</array>\n\t\t</dict>\n");
        _playlists.Add(playlist.ToString());
        return this;
    }

    /// <summary>
    /// The file as UTF-8 text.
    /// </summary>
    public string ToXml()
    {
        StringBuilder file = new();
        file.Append("""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple Computer//DTD PLIST 1.0//EN" "PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
            	<key>Major Version</key><integer>1</integer>
            	<key>Minor Version</key><integer>1</integer>
            	<key>Application Version</key><string>12.13.2.3</string>
            	<key>Date</key><date>2026-12-01T10:00:00Z</date>
            	<key>Features</key><integer>5</integer>
            	<key>Show Content Ratings</key><true/>
            	<key>Music Folder</key><string>file:///Users/someone/Music/iTunes/iTunes%20Media/</string>
            	<key>Library Persistent ID</key><string>0123456789ABCDEF</string>
            	<key>Tracks</key>
            	<dict>

            """);
        foreach (string track in _tracks)
        {
            file.Append(track);
        }

        file.Append("\t</dict>\n\t<key>Playlists</key>\n\t<array>\n");
        file.Append("\t\t<dict>\n\t\t\t<key>Name</key><string>Library</string>\n");
        file.Append("\t\t\t<key>Master</key><true/>\n\t\t\t<key>Visible</key><false/>\n");
        file.Append("\t\t\t<key>Playlist Items</key>\n\t\t\t<array>\n");
        foreach (int id in _trackIds)
        {
            file.Append(
                CultureInfo.InvariantCulture,
                $"\t\t\t\t<dict><key>Track ID</key><integer>{id}</integer></dict>\n");
        }

        file.Append("\t\t\t</array>\n\t\t</dict>\n");
        file.Append("\t\t<dict>\n\t\t\t<key>Name</key><string>Music</string>\n");
        file.Append("\t\t\t<key>Distinguished Kind</key><integer>4</integer>\n");
        file.Append("\t\t\t<key>Music</key><true/>\n\t\t\t<key>All Items</key><true/>\n\t\t</dict>\n");
        foreach (string playlist in _playlists)
        {
            file.Append(playlist);
        }

        file.Append("\t</array>\n</dict>\n</plist>\n");
        return file.ToString();
    }

    /// <summary>
    /// The file as UTF-8 bytes, as the app writes it.
    /// </summary>
    public byte[] ToBytes()
    {
        return Encoding.UTF8.GetBytes(ToXml());
    }

    private static void Text(StringBuilder builder, string key, string value)
    {
        string escaped = SecurityElement.Escape(value);
        builder.Append(CultureInfo.InvariantCulture, $"\t\t\t<key>{key}</key><string>{escaped}</string>\n");
    }

    private static void Integer(StringBuilder builder, string key, long value)
    {
        builder.Append(CultureInfo.InvariantCulture, $"\t\t\t<key>{key}</key><integer>{value}</integer>\n");
    }

    private static void Date(StringBuilder builder, string key, DateTimeOffset value)
    {
        string text = value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        builder.Append(CultureInfo.InvariantCulture, $"\t\t\t<key>{key}</key><date>{text}</date>\n");
    }
}
