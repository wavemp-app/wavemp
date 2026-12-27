using System.Collections.Frozen;
using WaveMP.Data.Texts;

namespace WaveMP.Core.Radio.Genres;

/// <summary>
/// Which genres are close and which are far: a compact, curated map of genre families for the radio. A family is a
/// group of genres that sound related, e.g. the heavy family of metal and hard rock; a genre can belong to several
/// families (Alternative Metal to the heavy and the alternative family). Two genres are close if they share a family,
/// and far if both are known and share none. The families follow the subgenre relations of the genre list of
/// MusicBrainz (CC0) where it has them; broad tags such as "Alternative", "Rock", "Pop" or "Electronic" are placed by
/// hand. Genres are compared by their normalized names (see <see cref="NameKeys"/>). A genre that is not listed is
/// placed by the words of its name (e.g. "Deutschrock" with rock, "Symphonic Black Metal" with heavy); a genre that
/// none of them names is unknown. Nothing is looked up online.
/// </summary>
public static class GenreFamilies
{
    private static readonly (string Family, string[] Genres)[] _families =
    [
        ("heavy",
        [
            "Metal", "Heavy Metal", "Hard Rock", "Industrial Metal", "Alternative Metal", "Nu Metal", "Thrash Metal",
            "Death Metal", "Melodic Death Metal", "Black Metal", "Power Metal", "Doom Metal", "Sludge Metal",
            "Stoner Metal", "Stoner Rock", "Speed Metal", "Groove Metal", "Glam Metal", "Gothic Metal",
            "Symphonic Metal", "Progressive Metal", "Folk Metal", "Viking Metal", "Pagan Metal", "Metalcore",
            "Deathcore", "Djent", "Post-Metal", "Neue Deutsche Härte", "Neue Deutsche Haerte", "NDH", "Rap Metal",
            "Funk Metal", "Grindcore", "Mathcore", "NWOBHM", "New Wave of British Heavy Metal", "Industrial",
            "Industrial Rock", "Christian Metal", "Trap Metal", "Hair Metal", "Crossover Thrash",
        ]),
        ("rock",
        [
            "Rock", "Hard Rock", "Classic Rock", "Alternative Rock", "Indie Rock", "Punk Rock", "Pop Rock", "Soft Rock",
            "Progressive Rock", "Psychedelic Rock", "Blues Rock", "Grunge", "Post-Grunge", "Garage Rock", "Stoner Rock",
            "Southern Rock", "Rock and Roll", "Rock 'n' Roll", "Rock & Roll", "Rockabilly", "Glam Rock", "Art Rock",
            "Krautrock", "Deutschrock", "Folk Rock", "Country Rock", "Heartland Rock", "Arena Rock", "AOR",
            "Post-Rock", "Space Rock", "Surf Rock", "Instrumental Rock", "Symphonic Rock", "Gothic Rock",
            "Industrial Rock", "Funk Rock", "Jazz Rock", "Latin Rock", "Christian Rock", "Celtic Rock", "Math Rock",
            "Noise Rock", "Pub Rock", "Power Pop", "Britpop", "Rock Ballad", "Mod", "Beat", "Rhythm and Blues",
        ]),
        ("alternative",
        [
            "Alternative", "Alternative Rock", "Alternative Metal", "Alternative Pop", "Alternative Dance", "Indie",
            "Indie Rock", "Indie Pop", "Indietronica", "Post-Punk", "Post-Punk Revival", "New Wave", "Shoegaze",
            "Dream Pop", "Grunge", "Post-Grunge", "Emo", "Britpop", "Noise Pop", "Jangle Pop", "Dance-Punk",
            "Garage Rock Revival", "Madchester", "College Rock", "Darkwave", "Cold Wave", "Gothic Rock", "Lo-Fi",
            "Art Rock", "Neue Deutsche Welle", "Alternative R&B", "Alternative Hip Hop", "Alternative Country",
            "Indie Folk",
        ]),
        ("punk",
        [
            "Punk", "Punk Rock", "Pop Punk", "Hardcore", "Hardcore Punk", "Post-Hardcore", "Skate Punk", "Ska Punk",
            "Street Punk", "Oi", "Anarcho-Punk", "Crust Punk", "Emo", "Melodic Hardcore", "Garage Punk", "Horror Punk",
            "Celtic Punk", "Folk Punk", "Deutschpunk", "Metalcore", "Post-Punk", "Proto-Punk", "Riot Grrrl",
            "Cowpunk", "Dance-Punk",
        ]),
        ("pop",
        [
            "Pop", "Dance Pop", "Electropop", "Synth-Pop", "Synthpop", "Pop Rock", "Teen Pop", "K-Pop", "J-Pop",
            "C-Pop", "Indie Pop", "Alternative Pop", "Art Pop", "Europop", "Power Pop", "Bubblegum Pop", "Bubblegum",
            "Adult Contemporary", "Soft Rock", "Baroque Pop", "Chamber Pop", "Sophisti-Pop", "Latin Pop", "Deutschpop",
            "Dream Pop", "Hyperpop", "Bedroom Pop", "Pop Rap", "Pop Soul", "City Pop", "Country Pop", "Folk Pop",
            "Pop Punk", "Teen", "Boy Band", "Girl Group", "Schlager Pop", "Neue Deutsche Welle", "Contemporary R&B",
            "Disco",
        ]),
        ("electronic",
        [
            "Electronic", "Electronica", "EDM", "Electronic Dance Music", "Dance", "House", "Deep House", "Tech House",
            "Progressive House", "Electro House", "Future House", "Tropical House", "Acid House", "French House",
            "Techno", "Minimal Techno", "Detroit Techno", "Trance", "Progressive Trance", "Psytrance",
            "Psychedelic Trance", "Goa Trance", "Uplifting Trance", "Vocal Trance", "Dubstep", "Brostep",
            "Drum and Bass", "Drum & Bass", "Drum'n'Bass", "DnB", "Jungle", "Liquid Funk", "Breakbeat", "Big Beat",
            "Ambient", "IDM", "Electro", "Synthwave", "Retrowave", "Outrun", "Vaporwave", "Chillwave", "Downtempo",
            "Trip Hop", "Chillout", "Chill Out", "Lounge", "Lo-Fi", "Hardstyle", "Hardcore Techno", "Gabber",
            "Eurodance", "Euro House", "Italo Disco", "Future Bass", "Garage", "UK Garage", "2-Step", "Glitch",
            "Electroclash", "EBM", "Electronic Body Music", "Industrial", "Darkwave", "Synth-Pop", "Synthpop",
            "Electropop", "Nu-Disco", "Moombahton", "Witch House", "Indietronica", "Club", "Big Room", "Electro Swing",
            "Nightcore", "Bass Music", "Trap", "Disco", "Hi-NRG",
        ]),
        ("hiphop",
        [
            "Hip Hop", "Hip-Hop", "Rap", "Trap", "Gangsta Rap", "Conscious Hip Hop", "Boom Bap", "Drill", "UK Drill",
            "Grime", "Cloud Rap", "Emo Rap", "Pop Rap", "Rap Rock", "Rap Metal", "Deutschrap", "German Hip Hop",
            "Southern Hip Hop", "East Coast Hip Hop", "West Coast Hip Hop", "G-Funk", "Hardcore Hip Hop", "Horrorcore",
            "Crunk", "Mumble Rap", "Alternative Hip Hop", "Jazz Rap", "Lofi Hip Hop", "Lo-Fi Hip Hop",
            "Abstract Hip Hop", "Instrumental Hip Hop", "Trip Hop", "Contemporary R&B", "French Hip Hop", "Afrotrap",
            "Phonk", "Trap Metal", "Urban", "Hyphy", "Bounce",
        ]),
        ("rnb",
        [
            "R&B", "RnB", "Rhythm and Blues", "Contemporary R&B", "Soul", "Neo Soul", "Neo-Soul", "Funk", "Motown",
            "Disco", "Gospel", "Quiet Storm", "New Jack Swing", "Northern Soul", "Southern Soul", "Psychedelic Soul",
            "Blue-Eyed Soul", "Philly Soul", "Boogie", "P-Funk", "Doo-Wop", "Pop Soul", "Soul Jazz", "Funk Rock",
            "Alternative R&B", "Jazz Funk", "Urban", "Soul Blues",
        ]),
        ("jazz",
        [
            "Jazz", "Smooth Jazz", "Bebop", "Hard Bop", "Cool Jazz", "Swing", "Big Band", "Jazz Fusion", "Fusion",
            "Jazz Funk", "Acid Jazz", "Free Jazz", "Modal Jazz", "Latin Jazz", "Vocal Jazz", "Nu Jazz", "Soul Jazz",
            "Gypsy Jazz", "Dixieland", "Ragtime", "Contemporary Jazz", "Post-Bop", "Jazz Rock", "Bossa Nova", "Lounge",
            "Electro Swing", "Jazz Rap", "Crooner", "Standards",
        ]),
        ("blues",
        [
            "Blues", "Blues Rock", "Delta Blues", "Chicago Blues", "Electric Blues", "Country Blues", "Texas Blues",
            "Rhythm and Blues", "Soul Blues", "Boogie-Woogie", "Jump Blues", "Acoustic Blues", "Modern Blues",
        ]),
        ("country",
        [
            "Country", "Country Pop", "Country Rock", "Alternative Country", "Alt-Country", "Americana", "Bluegrass",
            "Honky Tonk", "Outlaw Country", "Western Swing", "Nashville Sound", "Bro-Country", "Red Dirt", "Cowpunk",
            "Contemporary Country", "Country Folk", "Western", "Traditional Country", "Southern Rock",
        ]),
        ("folk",
        [
            "Folk", "Folk Rock", "Contemporary Folk", "Indie Folk", "Singer-Songwriter", "Singer/Songwriter",
            "Americana", "Celtic", "Irish Folk", "Folk Pop", "Neofolk", "Freak Folk", "Traditional Folk", "Anti-Folk",
            "Chanson", "Liedermacher", "Bluegrass", "Acoustic", "Country Folk", "Folk Punk", "Celtic Rock",
            "Celtic Punk", "Medieval", "Mittelalter",
        ]),
        ("classical",
        [
            "Classical", "Klassik", "Baroque", "Opera", "Orchestral", "Romantic", "Classical Period",
            "Chamber Music", "Contemporary Classical", "Modern Classical", "Neoclassical", "Minimalism", "Choral",
            "Symphony", "Piano", "Early Music", "Renaissance", "Medieval", "Impressionism", "Avant-Garde",
            "Film Score", "Score",
        ]),
        ("soundtrack",
        [
            "Soundtrack", "Film Score", "Score", "Film Music", "Filmmusik", "Video Game Music", "Game Music", "VGM",
            "Musical", "Musicals", "Show Tunes", "Original Score", "Original Soundtrack", "OST", "Anime", "Orchestral",
            "Trailer Music", "Epic Music", "Cinematic", "Stage & Screen", "Soundtracks",
        ]),
        ("reggae",
        [
            "Reggae", "Roots Reggae", "Dub", "Dancehall", "Ska", "Rocksteady", "Lovers Rock", "Ragga", "Reggae Fusion",
            "Ska Punk", "2 Tone", "Two Tone", "Reggaeton",
        ]),
        ("latin",
        [
            "Latin", "Latin Pop", "Reggaeton", "Salsa", "Bachata", "Merengue", "Cumbia", "Bossa Nova", "Samba", "Tango",
            "Latin Rock", "Latin Jazz", "Urbano Latino", "Latin Urban", "Latin Trap", "Mambo", "Flamenco",
            "Son Cubano", "Mariachi", "Ranchera", "Banda", "Norteño", "Dembow", "Tropical", "Latino", "MPB",
        ]),
        ("schlager",
        [
            "Schlager", "Volksmusik", "Volkstümliche Musik", "Volkstümlich", "Deutscher Schlager", "Discofox",
            "Partyschlager", "Ballermann", "Deutschpop", "Liedermacher", "Chanson", "Neue Deutsche Welle", "Oldies",
            "Schlager Pop", "Après-Ski", "Stimmungsmusik", "Volksmusik & Schlager",
        ]),
        ("easylistening",
        [
            "Easy Listening", "Lounge", "Exotica", "Beautiful Music", "Muzak", "Elevator Music", "Space Age Pop",
            "Adult Contemporary", "Smooth Jazz", "Chillout", "Chill Out", "New Age", "Crooner", "Standards",
        ]),
        ("ambient",
        [
            "Ambient", "Dark Ambient", "New Age", "Drone", "Meditation", "Relaxation", "Space Music", "Chillout",
            "Chill Out", "Downtempo", "Sleep", "Nature Sounds", "Healing", "Spa",
        ]),
        ("world",
        [
            "World", "World Music", "Weltmusik", "Afrobeat", "Afrobeats", "Afropop", "Highlife", "Celtic", "Klezmer",
            "Fado", "Bhangra", "Bollywood", "Arabic", "Turkish", "Balkan", "Polka", "Kizomba", "Zouk", "Soca",
            "Calypso", "J-Pop", "K-Pop", "Indian", "African", "Flamenco", "Tango",
        ]),
        ("religious",
        [
            "Christian", "Gospel", "Contemporary Christian", "CCM", "Worship", "Praise & Worship", "Christian Rock",
            "Christian Metal", "Hymns", "Spiritual", "Religious",
        ]),
        ("children",
        [
            "Children's Music", "Childrens Music", "Children", "Kids", "Kinderlieder", "Kindermusik", "Lullaby",
            "Lullabies", "Nursery Rhymes",
        ]),
        ("spoken",
        [
            "Comedy", "Spoken Word", "Audiobook", "Hörbuch", "Hörspiel", "Podcast", "Speech", "Cabaret", "Kabarett",
            "Poetry",
        ]),
        ("holiday",
        [
            "Christmas", "Christmas Music", "Holiday", "Weihnachten", "Weihnachtslieder", "Xmas",
        ]),
    ];

    /// <summary>
    /// Words that place a genre that is not listed, as normalized names: a genre whose name ends with a word, or
    /// contains one of the longer words (at least four letters), belongs to its families, e.g. "Deutschrock" to rock.
    /// </summary>
    private static readonly (string Word, string[] Families)[] _words =
    [
        ("metal", ["heavy"]),
        ("rock", ["rock"]),
        ("punk", ["punk"]),
        ("grunge", ["rock", "alternative"]),
        ("indie", ["alternative"]),
        ("pop", ["pop"]),
        ("hiphop", ["hiphop"]),
        ("rap", ["hiphop"]),
        ("trap", ["hiphop", "electronic"]),
        ("drill", ["hiphop"]),
        ("house", ["electronic"]),
        ("techno", ["electronic"]),
        ("trance", ["electronic"]),
        ("step", ["electronic"]),
        ("wave", ["electronic"]),
        ("electro", ["electronic"]),
        ("edm", ["electronic"]),
        ("dance", ["electronic"]),
        ("jazz", ["jazz"]),
        ("swing", ["jazz"]),
        ("blues", ["blues"]),
        ("soul", ["rnb"]),
        ("funk", ["rnb"]),
        ("disco", ["rnb", "electronic"]),
        ("folk", ["folk"]),
        ("country", ["country"]),
        ("reggae", ["reggae"]),
        ("ambient", ["ambient"]),
        ("classical", ["classical"]),
        ("klassik", ["classical"]),
        ("opera", ["classical"]),
        ("schlager", ["schlager"]),
        ("volksmusik", ["schlager"]),
        ("soundtrack", ["soundtrack"]),
        ("gospel", ["religious", "rnb"]),
        ("christian", ["religious"]),
        ("latin", ["latin"]),
    ];

    private static readonly FrozenDictionary<string, FrozenSet<string>> _byGenre = BuildGenres();

    /// <summary>
    /// The families of a genre by its normalized name; empty for an unknown genre.
    /// </summary>
    public static IReadOnlySet<string> Of(string? genreKey)
    {
        if (string.IsNullOrEmpty(genreKey))
        {
            return FrozenSet<string>.Empty;
        }

        if (_byGenre.TryGetValue(genreKey, out FrozenSet<string>? families))
        {
            return families;
        }

        HashSet<string> found = new(StringComparer.Ordinal);
        foreach ((string word, string[] wordFamilies) in _words)
        {
            if (genreKey.EndsWith(word, StringComparison.Ordinal)
                || (word.Length >= 4 && genreKey.Contains(word, StringComparison.Ordinal)))
            {
                found.UnionWith(wordFamilies);
            }
        }

        return found;
    }

    /// <summary>
    /// Whether WaveMP knows the genre, i.e. it belongs to at least one family.
    /// </summary>
    public static bool IsKnown(string? genreKey)
    {
        return Of(genreKey).Count > 0;
    }

    /// <summary>
    /// How far two genres are apart, both by their normalized names.
    /// </summary>
    public static GenreDistance Between(string? first, string? second)
    {
        if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second))
        {
            return GenreDistance.Unknown;
        }

        if (string.Equals(first, second, StringComparison.Ordinal))
        {
            return GenreDistance.Same;
        }

        IReadOnlySet<string> firstFamilies = Of(first);
        IReadOnlySet<string> secondFamilies = Of(second);
        if (firstFamilies.Count == 0 || secondFamilies.Count == 0)
        {
            return GenreDistance.Unknown;
        }

        return firstFamilies.Overlaps(secondFamilies) ? GenreDistance.Close : GenreDistance.Far;
    }

    private static FrozenDictionary<string, FrozenSet<string>> BuildGenres()
    {
        Dictionary<string, HashSet<string>> genres = new(StringComparer.Ordinal);
        foreach ((string family, string[] names) in _families)
        {
            foreach (string name in names)
            {
                string key = NameKeys.Of(name) ?? throw new InvalidOperationException($"Genre without key: {name}");
                if (!genres.TryGetValue(key, out HashSet<string>? families))
                {
                    families = new HashSet<string>(StringComparer.Ordinal);
                    genres[key] = families;
                }

                families.Add(family);
            }
        }

        return genres.ToFrozenDictionary(
            entry => entry.Key,
            entry => entry.Value.ToFrozenSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
    }
}
