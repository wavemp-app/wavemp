using System.Text.Json.Serialization;
using WaveMP.Service.Converters;

namespace WaveMP.Service.Dtos;

/// <summary>
/// Machine-readable code of a problem, part of every Problem Details response. Clients translate it.
/// </summary>
[JsonConverter(typeof(StrictStringEnumConverter<ProblemCodeDto>))]
public enum ProblemCodeDto
{
    /// <summary>
    /// The request is malformed or failed validation (400).
    /// </summary>
    [JsonStringEnumMemberName("request.invalid")]
    RequestInvalid,

    /// <summary>
    /// The requested resource or API route does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("request.not_found")]
    RequestNotFound,

    /// <summary>
    /// Any other client error without a more specific code (4xx).
    /// </summary>
    [JsonStringEnumMemberName("request.failed")]
    RequestFailed,

    /// <summary>
    /// An unexpected error occurred on the server (500 and any other 5xx without a more specific code).
    /// </summary>
    [JsonStringEnumMemberName("server.error")]
    ServerError,

    /// <summary>
    /// The service is temporarily unavailable (503).
    /// </summary>
    [JsonStringEnumMemberName("service.unavailable")]
    ServiceUnavailable,

    /// <summary>
    /// At least one health check failed, e.g. the database is unreachable (503).
    /// </summary>
    [JsonStringEnumMemberName("health.unhealthy")]
    HealthUnhealthy,

    /// <summary>
    /// No valid session token, or the session has ended or expired (401).
    /// </summary>
    [JsonStringEnumMemberName("auth.unauthorized")]
    AuthUnauthorized,

    /// <summary>
    /// The profile is not allowed to do this, e.g. an endpoint for admins only (403).
    /// </summary>
    [JsonStringEnumMemberName("auth.forbidden")]
    AuthForbidden,

    /// <summary>
    /// The profile to select does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("profile.not_found")]
    ProfileNotFound,

    /// <summary>
    /// The user does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("user.not_found")]
    UserNotFound,

    /// <summary>
    /// Another user already has this name; names are compared without regard to case (409).
    /// </summary>
    [JsonStringEnumMemberName("user.name_taken")]
    UserNameTaken,

    /// <summary>
    /// The built-in admin profile cannot be deleted and always keeps the admin role (409).
    /// </summary>
    [JsonStringEnumMemberName("user.built_in_admin")]
    UserBuiltInAdmin,

    /// <summary>
    /// The profile to select is protected by a PIN, but the request has none; the client asks for it (401).
    /// </summary>
    [JsonStringEnumMemberName("profile.pin_required")]
    ProfilePinRequired,

    /// <summary>
    /// The PIN of the profile to select is wrong (401). Wrong PINs are counted; too many lock the profile out.
    /// </summary>
    [JsonStringEnumMemberName("profile.pin_invalid")]
    ProfilePinInvalid,

    /// <summary>
    /// Too many wrong PINs: the profile is locked out for a while; try again after Retry-After seconds (429).
    /// </summary>
    [JsonStringEnumMemberName("profile.pin_locked")]
    ProfilePinLocked,

    /// <summary>
    /// The PIN of the built-in admin profile is set by the environment variable ADMIN_PIN and cannot be changed or
    /// removed through the API (409).
    /// </summary>
    [JsonStringEnumMemberName("pin.managed_by_environment")]
    PinManagedByEnvironment,

    /// <summary>
    /// A scan is already queued or running (409).
    /// </summary>
    [JsonStringEnumMemberName("scan.already_running")]
    ScanAlreadyRunning,

    /// <summary>
    /// No scan is queued or running (404).
    /// </summary>
    [JsonStringEnumMemberName("scan.not_running")]
    ScanNotRunning,

    /// <summary>
    /// The scan does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("scan.not_found")]
    ScanNotFound,

    /// <summary>
    /// The job does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("job.not_found")]
    JobNotFound,

    /// <summary>
    /// The job is already queued or running (409).
    /// </summary>
    [JsonStringEnumMemberName("job.already_running")]
    JobAlreadyRunning,

    /// <summary>
    /// The run does not exist or belongs to another job (404).
    /// </summary>
    [JsonStringEnumMemberName("job.run_not_found")]
    JobRunNotFound,

    /// <summary>
    /// There is no export of the database with this id (404).
    /// </summary>
    [JsonStringEnumMemberName("backup.not_found")]
    BackupNotFound,

    /// <summary>
    /// The artist does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("artist.not_found")]
    ArtistNotFound,

    /// <summary>
    /// The album does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("album.not_found")]
    AlbumNotFound,

    /// <summary>
    /// The track does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("track.not_found")]
    TrackNotFound,

    /// <summary>
    /// The track has no audio file: writing tags (409; tags are only written to audio files, never to videos) or
    /// playing its audio (404).
    /// </summary>
    [JsonStringEnumMemberName("track.no_audio")]
    TrackNoAudio,

    /// <summary>
    /// The audio file of the track cannot be written: a read-only file or media folder, missing permissions,
    /// unreadable tags or a format whose tags cannot be written (409).
    /// </summary>
    [JsonStringEnumMemberName("track.not_writable")]
    TrackNotWritable,

    /// <summary>
    /// A file to delete is no file of the track (404).
    /// </summary>
    [JsonStringEnumMemberName("track.file_not_found")]
    TrackFileNotFound,

    /// <summary>
    /// The media folder of the track is not available, e.g. a disk that is not mounted; nothing was deleted (409).
    /// </summary>
    [JsonStringEnumMemberName("track.source_unavailable")]
    TrackSourceUnavailable,

    /// <summary>
    /// A file of the track could not be moved into the trash, e.g. a media folder mounted read-only or missing
    /// permissions; nothing was deleted (409).
    /// </summary>
    [JsonStringEnumMemberName("track.not_deletable")]
    TrackNotDeletable,

    /// <summary>
    /// The songs of a merge lie in different media folders; WaveMP never moves files from one media folder into
    /// another (409).
    /// </summary>
    [JsonStringEnumMemberName("track.sources_differ")]
    TrackSourcesDiffer,

    /// <summary>
    /// A file of the media folder that is not part of the merge or split already has the name a file would get, or a
    /// song or file of the folder has the base name chosen for a split; nothing was changed (409).
    /// </summary>
    [JsonStringEnumMemberName("track.name_taken")]
    TrackNameTaken,

    /// <summary>
    /// A file of a merge or split could not be moved, renamed or put into the trash, e.g. a media folder mounted
    /// read-only or missing permissions; nothing was changed (409).
    /// </summary>
    [JsonStringEnumMemberName("track.not_movable")]
    TrackNotMovable,

    /// <summary>
    /// A split would leave one of the two songs without an audio file and without a video (409).
    /// </summary>
    [JsonStringEnumMemberName("track.split_needs_media")]
    TrackSplitNeedsMedia,

    /// <summary>
    /// The two songs are not marked as "not the same song" (404).
    /// </summary>
    [JsonStringEnumMemberName("track.distinction_not_found")]
    TrackDistinctionNotFound,

    /// <summary>
    /// The track or album exists, but has no cover that can be delivered (404).
    /// </summary>
    [JsonStringEnumMemberName("cover.not_found")]
    CoverNotFound,

    /// <summary>
    /// The client supports none of the formats the audio file of the track could be streamed in; it has to play the
    /// transcoded HLS stream that GetTrackPlayback offers instead (406).
    /// </summary>
    [JsonStringEnumMemberName("stream.transcoding_required")]
    StreamTranscodingRequired,

    /// <summary>
    /// The audio file or video of the track is gone since the last scan (404).
    /// </summary>
    [JsonStringEnumMemberName("stream.file_missing")]
    StreamFileMissing,

    /// <summary>
    /// The track has no video (404).
    /// </summary>
    [JsonStringEnumMemberName("track.no_video")]
    TrackNoVideo,

    /// <summary>
    /// Nothing can be transcoded: ffmpeg cannot be started or the cache cannot be written (503).
    /// </summary>
    [JsonStringEnumMemberName("transcode.unavailable")]
    TranscodeUnavailable,

    /// <summary>
    /// All transcode slots are in use; try again after Retry-After seconds (503).
    /// </summary>
    [JsonStringEnumMemberName("transcode.busy")]
    TranscodeBusy,

    /// <summary>
    /// The segment was not ready in time; try again after Retry-After seconds (503).
    /// </summary>
    [JsonStringEnumMemberName("transcode.timeout")]
    TranscodeTimeout,

    /// <summary>
    /// The file cannot be transcoded: ffmpeg failed or the duration of the file is unknown (500).
    /// </summary>
    [JsonStringEnumMemberName("transcode.failed")]
    TranscodeFailed,

    /// <summary>
    /// The HLS playlist belongs to an older version of the file or of the transcoding settings; the client loads the
    /// master playlist again (404).
    /// </summary>
    [JsonStringEnumMemberName("transcode.variant_outdated")]
    TranscodeVariantOutdated,

    /// <summary>
    /// The HLS variant has no such segment (404).
    /// </summary>
    [JsonStringEnumMemberName("transcode.segment_not_found")]
    TranscodeSegmentNotFound,

    /// <summary>
    /// No transcode with the id is running (404).
    /// </summary>
    [JsonStringEnumMemberName("transcode.job_not_found")]
    TranscodeJobNotFound,

    /// <summary>
    /// The entry of the play history does not exist or belongs to another profile (404).
    /// </summary>
    [JsonStringEnumMemberName("history.not_found")]
    HistoryNotFound,

    /// <summary>
    /// The profile has no saved playback state yet (404).
    /// </summary>
    [JsonStringEnumMemberName("playback.state_not_found")]
    PlaybackStateNotFound,

    /// <summary>
    /// Another device saved a playback state that changed later than the one sent; the saved state stays (409).
    /// Clients load it (GetMyPlaybackState) to continue from there.
    /// </summary>
    [JsonStringEnumMemberName("playback.state_outdated")]
    PlaybackStateOutdated,

    /// <summary>
    /// The playlist does not exist or belongs to another profile (404).
    /// </summary>
    [JsonStringEnumMemberName("playlist.not_found")]
    PlaylistNotFound,

    /// <summary>
    /// The entry does not exist in this playlist (404).
    /// </summary>
    [JsonStringEnumMemberName("playlist.entry_not_found")]
    PlaylistEntryNotFound,

    /// <summary>
    /// The playlist would have more entries than allowed (409).
    /// </summary>
    [JsonStringEnumMemberName("playlist.full")]
    PlaylistFull,

    /// <summary>
    /// The smart playlist does not exist or belongs to another profile (404).
    /// </summary>
    [JsonStringEnumMemberName("playlist.smart_not_found")]
    SmartPlaylistNotFound,

    /// <summary>
    /// The uploaded picture is not a JPEG, PNG or WebP (415).
    /// </summary>
    [JsonStringEnumMemberName("cover.unsupported_format")]
    CoverUnsupportedFormat,

    /// <summary>
    /// The uploaded picture is larger than allowed (413).
    /// </summary>
    [JsonStringEnumMemberName("cover.too_large")]
    CoverTooLarge,

    /// <summary>
    /// The uploaded picture is damaged and cannot be read (422).
    /// </summary>
    [JsonStringEnumMemberName("cover.unreadable")]
    CoverUnreadable,

    /// <summary>
    /// The own cover of the song is no picture embedded in its file, so there is nothing to keep (409).
    /// </summary>
    [JsonStringEnumMemberName("cover.no_embedded")]
    CoverNoEmbedded,

    /// <summary>
    /// A picture in the media folder that the new picture would replace could not be copied into the data folder and
    /// checked byte by byte, e.g. because the data folder is full or cannot be written; nothing was changed (503).
    /// </summary>
    [JsonStringEnumMemberName("picture.backup_failed")]
    PictureBackupFailed,

    /// <summary>
    /// The earlier picture does not exist for this album, song or artist, or its copy in the data folder is gone
    /// (404).
    /// </summary>
    [JsonStringEnumMemberName("picture.version_not_found")]
    PictureVersionNotFound,

    /// <summary>
    /// The copy of the earlier picture in the data folder differs from the picture that was replaced; it is not
    /// restored (422).
    /// </summary>
    [JsonStringEnumMemberName("picture.version_damaged")]
    PictureVersionDamaged,

    /// <summary>
    /// The picture of an address could not be loaded (422). The reason is never named, whatever it was: the address is
    /// invalid or no http or https address, the server cannot be reached, answers with an error or too slowly, sends
    /// more than allowed, redirects too often or sends no picture that can be read.
    /// </summary>
    [JsonStringEnumMemberName("image.not_loaded")]
    ImageNotLoaded,

    /// <summary>
    /// The profile has no avatar, or the built-in avatar does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("avatar.not_found")]
    AvatarNotFound,

    /// <summary>
    /// The uploaded avatar is not a JPEG, PNG or WebP picture (415).
    /// </summary>
    [JsonStringEnumMemberName("avatar.unsupported_format")]
    AvatarUnsupportedFormat,

    /// <summary>
    /// The uploaded avatar is larger than allowed (413).
    /// </summary>
    [JsonStringEnumMemberName("avatar.too_large")]
    AvatarTooLarge,

    /// <summary>
    /// The uploaded avatar is damaged and cannot be read (422).
    /// </summary>
    [JsonStringEnumMemberName("avatar.unreadable")]
    AvatarUnreadable,

    /// <summary>
    /// The artist has no picture (clients show their placeholder), or no stored
    /// picture of the requested kind (404).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_not_found")]
    ArtistPictureNotFound,

    /// <summary>
    /// The uploaded artist picture is larger than allowed (413).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_too_large")]
    ArtistPictureTooLarge,

    /// <summary>
    /// The uploaded artist picture is not a JPEG, PNG or WebP picture (415).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_unsupported_format")]
    ArtistPictureUnsupportedFormat,

    /// <summary>
    /// The uploaded artist picture is damaged and cannot be read (422).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_unreadable")]
    ArtistPictureUnreadable,

    /// <summary>
    /// The online lookup of artist pictures is switched off in its settings; no request was sent (409).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_lookup_disabled")]
    ArtistPictureLookupDisabled,

    /// <summary>
    /// MusicBrainz, Wikidata, Wikimedia Commons or fanart.tv cannot be reached (no connection, timeout), failed,
    /// refused the request or answered something that cannot be read (502).
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_lookup_unavailable")]
    ArtistPictureLookupUnavailable,

    /// <summary>
    /// MusicBrainz, Wikidata, Wikimedia Commons or fanart.tv limits the requests of WaveMP for a while (503); WaveMP
    /// sends it no request until the wait it named has passed. The client asks the admin to try again later.
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_lookup_rate_limited")]
    ArtistPictureLookupRateLimited,

    /// <summary>
    /// The service has no usable picture for the candidate (404): it no longer has the picture, or delivered no JPEG,
    /// PNG or WebP picture that can be decoded.
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_lookup_no_picture")]
    ArtistPictureLookupNoPicture,

    /// <summary>
    /// The candidate of the online lookup does not exist, expired or belongs to another artist (404); the client
    /// looks the pictures up again.
    /// </summary>
    [JsonStringEnumMemberName("artist.picture_candidate_not_found")]
    ArtistPictureCandidateNotFound,

    /// <summary>
    /// The artist has no alias with this id (404).
    /// </summary>
    [JsonStringEnumMemberName("artist.alias_not_found")]
    ArtistAliasNotFound,

    /// <summary>
    /// The artist has the alias already, or it is the name of the artist; names count as equal when their normalized
    /// forms are (409).
    /// </summary>
    [JsonStringEnumMemberName("artist.alias_exists")]
    ArtistAliasExists,

    /// <summary>
    /// The artist has no MusicBrainz artist (from the tags of its songs or chosen in the online lookup of pictures), so
    /// its aliases cannot be taken from MusicBrainz (409).
    /// </summary>
    [JsonStringEnumMemberName("artist.musicbrainz_artist_missing")]
    ArtistMusicBrainzArtistMissing,

    /// <summary>
    /// The track has no lyrics: no lyrics file, no downloaded lyrics and none in its tags (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.not_found")]
    LyricsNotFound,

    /// <summary>
    /// The download of lyrics is switched off in the library settings (409).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.download_disabled")]
    LyricsDownloadDisabled,

    /// <summary>
    /// The track already has a lyrics file, which a download never replaces (409).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.file_exists")]
    LyricsFileExists,

    /// <summary>
    /// The lyrics service has no lyrics for the track (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.download_not_found")]
    LyricsDownloadNotFound,

    /// <summary>
    /// The lyrics service lists the track as instrumental, without lyrics (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.instrumental")]
    LyricsInstrumental,

    /// <summary>
    /// The lyrics service cannot be reached, e.g. without an internet connection (503).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.service_unavailable")]
    LyricsServiceUnavailable,

    /// <summary>
    /// The lyrics service refuses requests for a while; try again later (503, with Retry-After if the service names a
    /// time).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.rate_limited")]
    LyricsRateLimited,

    /// <summary>
    /// The track has no stored result of the online lyrics lookup: it was never looked up, or its result was forgotten
    /// (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.lookup_not_found")]
    LyricsLookupNotFound,

    /// <summary>
    /// The online lyrics lookup of the track found lyrics or the track already had lyrics; only results without lyrics
    /// (not found or instrumental) can be forgotten (409).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.lookup_found_lyrics")]
    LyricsLookupFoundLyrics,

    /// <summary>
    /// The lyrics file of the track cannot be replaced by the chosen or uploaded lyrics, because its folder or the
    /// file is read-only (409).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.file_not_writable")]
    LyricsFileNotWritable,

    /// <summary>
    /// The lyrics file of the track or its lyrics in the database that new lyrics would replace could not be copied
    /// into the data folder and checked byte by byte, e.g. because the data folder is full or cannot be written, or the
    /// file changed meanwhile; nothing was changed (503).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.backup_failed")]
    LyricsBackupFailed,

    /// <summary>
    /// The earlier lyrics file does not exist for this track, or its copy in the data folder is gone (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.version_not_found")]
    LyricsVersionNotFound,

    /// <summary>
    /// The copy of the earlier lyrics file in the data folder differs from the file that was replaced; it is not
    /// restored (422).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.version_damaged")]
    LyricsVersionDamaged,

    /// <summary>
    /// The chosen track of the lyrics service no longer exists or has no lyrics (404).
    /// </summary>
    [JsonStringEnumMemberName("lyrics.match_not_found")]
    LyricsMatchNotFound,

    /// <summary>
    /// The scrobbling service cannot be connected because the server has no API account for it: Last.fm needs its API
    /// account in the settings of services (SaveServiceKey) or the environment variables LASTFM_API_KEY and
    /// LASTFM_SHARED_SECRET (409).
    /// </summary>
    [JsonStringEnumMemberName("scrobbling.not_configured")]
    ScrobblingNotConfigured,

    /// <summary>
    /// The scrobbling service did not accept the token: wrong, expired or not authorized by the user (422).
    /// </summary>
    [JsonStringEnumMemberName("scrobbling.token_invalid")]
    ScrobblingTokenInvalid,

    /// <summary>
    /// The scrobbling service cannot be reached, e.g. without an internet connection; try again later (503).
    /// </summary>
    [JsonStringEnumMemberName("scrobbling.service_unavailable")]
    ScrobblingServiceUnavailable,

    /// <summary>
    /// The profile has not connected this scrobbling service (404).
    /// </summary>
    [JsonStringEnumMemberName("scrobbling.not_connected")]
    ScrobblingNotConnected,

    /// <summary>
    /// No keys of this service are set, so there is nothing to remove (404) or to test (409).
    /// </summary>
    [JsonStringEnumMemberName("key.not_set")]
    KeyNotSet,

    /// <summary>
    /// The keys of this service come from environment variables of the server, which replace the settings; change
    /// or remove them there (409).
    /// </summary>
    [JsonStringEnumMemberName("key.set_by_environment")]
    KeySetByEnvironment,

    /// <summary>
    /// There is no uploaded theme with this id (404).
    /// </summary>
    [JsonStringEnumMemberName("theme.not_found")]
    ThemeNotFound,

    /// <summary>
    /// The theme has no file with this name (404).
    /// </summary>
    [JsonStringEnumMemberName("theme.file_not_found")]
    ThemeFileNotFound,

    /// <summary>
    /// The theme package was rejected; the member <c>errors</c> lists every reason (422).
    /// </summary>
    [JsonStringEnumMemberName("theme.invalid")]
    ThemeInvalid,

    /// <summary>
    /// The theme package is larger than allowed (413).
    /// </summary>
    [JsonStringEnumMemberName("theme.too_large")]
    ThemeTooLarge,

    /// <summary>
    /// The upload is no ZIP file (415).
    /// </summary>
    [JsonStringEnumMemberName("theme.unsupported_format")]
    ThemeUnsupportedFormat,

    /// <summary>
    /// A theme with the id of the manifest is already installed; replace it with PUT instead (409).
    /// </summary>
    [JsonStringEnumMemberName("theme.already_installed")]
    ThemeAlreadyInstalled,

    /// <summary>
    /// The media source does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("source.not_found")]
    SourceNotFound,

    /// <summary>
    /// Another media source already has this name; names are compared without regard to case (409).
    /// </summary>
    [JsonStringEnumMemberName("source.name_taken")]
    SourceNameTaken,

    /// <summary>
    /// The folder does not exist in the container (422).
    /// </summary>
    [JsonStringEnumMemberName("source.path_not_found")]
    SourcePathNotFound,

    /// <summary>
    /// The folder is the folder of another media source, lies in it or contains it (409).
    /// </summary>
    [JsonStringEnumMemberName("source.path_overlaps")]
    SourcePathOverlaps,

    /// <summary>
    /// The online search for album info is switched off in its settings (409).
    /// </summary>
    [JsonStringEnumMemberName("lookup.disabled")]
    LookupDisabled,

    /// <summary>
    /// MusicBrainz or the Cover Art Archive cannot be reached, e.g. without an internet connection, or failed (503).
    /// </summary>
    [JsonStringEnumMemberName("lookup.unavailable")]
    LookupUnavailable,

    /// <summary>
    /// MusicBrainz or the Cover Art Archive limits the requests of WaveMP for a while (503); WaveMP sends it no
    /// request until the wait it named has passed. The client asks the admin to try again later.
    /// </summary>
    [JsonStringEnumMemberName("lookup.rate_limited")]
    LookupRateLimited,

    /// <summary>
    /// The release has no cover in the Cover Art Archive (404).
    /// </summary>
    [JsonStringEnumMemberName("lookup.cover_not_found")]
    LookupCoverNotFound,

    /// <summary>
    /// The shared recap does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("recap.share_not_found")]
    RecapShareNotFound,

    /// <summary>
    /// The recorded video is larger than allowed (413).
    /// </summary>
    [JsonStringEnumMemberName("video.too_large")]
    VideoTooLarge,

    /// <summary>
    /// The content is no WebM, Matroska or MP4 video (415).
    /// </summary>
    [JsonStringEnumMemberName("video.unsupported_format")]
    VideoUnsupportedFormat,

    /// <summary>
    /// The video could not be converted, e.g. because it is damaged (422).
    /// </summary>
    [JsonStringEnumMemberName("video.unreadable")]
    VideoUnreadable,

    /// <summary>
    /// The own album does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("organize.own_album_not_found")]
    OwnAlbumNotFound,

    /// <summary>
    /// The own album has no songs, so there is nothing to apply (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.own_album_empty")]
    OwnAlbumEmpty,

    /// <summary>
    /// A song is already part of another own album; a song belongs to at most one (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.track_in_other_own_album")]
    OwnAlbumTrackInOtherAlbum,

    /// <summary>
    /// More songs than an own album may have (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.own_album_too_many_tracks")]
    OwnAlbumTooManyTracks,

    /// <summary>
    /// The organize operation does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("organize.operation_not_found")]
    OrganizeOperationNotFound,

    /// <summary>
    /// A media folder of the operation cannot be written, e.g. a read-only mount; files cannot be moved (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.media_read_only")]
    OrganizeMediaReadOnly,

    /// <summary>
    /// The saved layout template cannot be used (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.template_invalid")]
    OrganizeTemplateInvalid,

    /// <summary>
    /// Another organize operation is queued or running (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.busy")]
    OrganizeBusy,

    /// <summary>
    /// The operation cannot be undone: it is an undo itself, did not run or changed nothing (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.not_undoable")]
    OrganizeNotUndoable,

    /// <summary>
    /// The operation was undone already (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.already_undone")]
    OrganizeAlreadyUndone,

    /// <summary>
    /// The operation is no preview any more; only previews can be discarded (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.not_preview")]
    OrganizeNotPreview,

    /// <summary>
    /// The operation is no preview waiting for its confirmation, e.g. it is still being planned or ran already (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.not_previewed")]
    OrganizeNotPreviewed,

    /// <summary>
    /// The preview was not confirmed in time; make a new one (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.preview_expired")]
    OrganizePreviewExpired,

    /// <summary>
    /// The preview has conflicts; confirm it with skipConflicts to leave those songs out (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.conflicts")]
    OrganizeConflicts,

    /// <summary>
    /// The layout template, the own album or the undone operation changed since the preview; make a new one (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.preview_outdated")]
    OrganizePreviewOutdated,

    /// <summary>
    /// The operation is not planning, queued or running, so it cannot be stopped (409).
    /// </summary>
    [JsonStringEnumMemberName("organize.not_cancelable")]
    OrganizeNotCancelable,

    /// <summary>
    /// The current profile has no device with this id (404).
    /// </summary>
    [JsonStringEnumMemberName("device.not_found")]
    DeviceNotFound,

    /// <summary>
    /// The device is open right now and cannot be forgotten; close WaveMP there first (409).
    /// </summary>
    [JsonStringEnumMemberName("device.online")]
    DeviceOnline,

    /// <summary>
    /// The genre, mood, artist, album or song a radio starts from does not exist (404).
    /// </summary>
    [JsonStringEnumMemberName("radio.seed_not_found")]
    RadioSeedNotFound,

    /// <summary>
    /// The file is no playlist an import reads (a table: CSV, TSV or JSON; a playlist: M3U, M3U8, WPL, ZPL, ASX, PLS,
    /// B4S, XSPF, JSPF; or the XML export of the Apple music app), or it is damaged, or a table has no column the
    /// import recognizes as the title without a mapping (422).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_unrecognized")]
    PlaylistImportUnrecognized,

    /// <summary>
    /// The file has no playlist with a song (422).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_empty")]
    PlaylistImportEmpty,

    /// <summary>
    /// The file or the import is larger, or has more playlists or songs, than an import takes (413).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_too_large")]
    PlaylistImportTooLarge,

    /// <summary>
    /// The mapping of the columns of a table cannot be imported: no column fills the title, or several columns fill a
    /// field that takes one (422).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_mapping_invalid")]
    PlaylistImportMappingInvalid,

    /// <summary>
    /// The profile has no uploaded playlist file with this id: it expired, was removed, or the server restarted;
    /// upload the file again (404).
    /// </summary>
    [JsonStringEnumMemberName("playlist.upload_not_found")]
    PlaylistUploadNotFound,

    /// <summary>
    /// The uploaded playlist file is a playlist of a fixed format, which has no columns to map; preview it without a
    /// mapping (409).
    /// </summary>
    [JsonStringEnumMemberName("playlist.upload_not_a_table")]
    PlaylistUploadNotATable,

    /// <summary>
    /// There is no shipped preset and no personal preset of the profile with this id, or it is for another kind of
    /// table (404).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_preset_not_found")]
    PlaylistImportPresetNotFound,

    /// <summary>
    /// The profile already has 50 personal presets of the playlist import; delete one first (409).
    /// </summary>
    [JsonStringEnumMemberName("playlist.import_preset_limit_reached")]
    PlaylistImportPresetLimitReached,

    /// <summary>
    /// The file is no library file of the Apple music app or of iTunes (the XML export of the library), or it is
    /// damaged (422).
    /// </summary>
    [JsonStringEnumMemberName("libraryimport.unrecognized")]
    LibraryImportUnrecognized,

    /// <summary>
    /// The library file has no song (422).
    /// </summary>
    [JsonStringEnumMemberName("libraryimport.empty")]
    LibraryImportEmpty,

    /// <summary>
    /// The library file is larger, or has more songs or plays, than an import takes (413).
    /// </summary>
    [JsonStringEnumMemberName("libraryimport.too_large")]
    LibraryImportTooLarge,

    /// <summary>
    /// The wanted song does not exist (any more), e.g. because its file was found in the meantime (404).
    /// </summary>
    [JsonStringEnumMemberName("wanted.not_found")]
    WantedTrackNotFound,

    /// <summary>
    /// The track is no possible match of the wanted song (404).
    /// </summary>
    [JsonStringEnumMemberName("wanted.match_not_found")]
    WantedTrackMatchNotFound,

    /// <summary>
    /// The streaming service needs keys that are not set: Spotify the developer app of the profile (SaveMyServiceKey),
    /// Apple Music the MusicKit key of the server (SaveServiceKey) (409).
    /// </summary>
    [JsonStringEnumMemberName("streaming.not_configured")]
    StreamingNotConfigured,

    /// <summary>
    /// The profile has not connected its account of the streaming service (409; 404 when disconnecting).
    /// </summary>
    [JsonStringEnumMemberName("streaming.not_connected")]
    StreamingNotConnected,

    /// <summary>
    /// The streaming service no longer accepts the connection, e.g. the access was removed in the account or the
    /// developer app of the profile changed; connect again (409).
    /// </summary>
    [JsonStringEnumMemberName("streaming.authorization_failed")]
    StreamingAuthorizationFailed,

    /// <summary>
    /// The answer of an authorization is not one of this profile, was changed or expired; start the connection again
    /// (422).
    /// </summary>
    [JsonStringEnumMemberName("streaming.authorization_invalid")]
    StreamingAuthorizationInvalid,

    /// <summary>
    /// The streaming service did not accept the code of the authorization, e.g. because the redirect address in the
    /// developer app differs (422).
    /// </summary>
    [JsonStringEnumMemberName("streaming.authorization_rejected")]
    StreamingAuthorizationRejected,

    /// <summary>
    /// The account needs a subscription to be controlled (Spotify: Premium) (409).
    /// </summary>
    [JsonStringEnumMemberName("streaming.premium_required")]
    StreamingPremiumRequired,

    /// <summary>
    /// No device of the account is active; choose a device (command Transfer) or open the app of the service first
    /// (409).
    /// </summary>
    [JsonStringEnumMemberName("streaming.no_active_device")]
    StreamingNoActiveDevice,

    /// <summary>
    /// The playlist, album or device does not exist (any more) at the streaming service (404).
    /// </summary>
    [JsonStringEnumMemberName("streaming.item_not_found")]
    StreamingItemNotFound,

    /// <summary>
    /// The streaming service does not allow it for this account or item, e.g. the songs of a playlist of another user
    /// or a command the device does not support (409).
    /// </summary>
    [JsonStringEnumMemberName("streaming.restricted")]
    StreamingRestricted,

    /// <summary>
    /// The streaming service limits the requests for now; <c>Retry-After</c> says how long, if known (503).
    /// </summary>
    [JsonStringEnumMemberName("streaming.rate_limited")]
    StreamingRateLimited,

    /// <summary>
    /// The streaming service cannot be reached or gave no usable answer; try again later (503).
    /// </summary>
    [JsonStringEnumMemberName("streaming.service_unavailable")]
    StreamingServiceUnavailable,

    /// <summary>
    /// The media server did not accept the token, API key, user name or password (422).
    /// </summary>
    [JsonStringEnumMemberName("streaming.credentials_rejected")]
    StreamingCredentialsRejected,

    /// <summary>
    /// The Jellyfin or Emby server has no user of this name (422).
    /// </summary>
    [JsonStringEnumMemberName("streaming.user_not_found")]
    StreamingUserNotFound,

    /// <summary>
    /// The Subsonic server does not support the sign-in with a token, e.g. because its users sign in through LDAP
    /// (422).
    /// </summary>
    [JsonStringEnumMemberName("streaming.sign_in_unsupported")]
    StreamingSignInUnsupported,

    /// <summary>
    /// The media server cannot be reached at the address, or does not answer like a server of the chosen kind; check
    /// the address and that the server runs (503).
    /// </summary>
    [JsonStringEnumMemberName("streaming.server_unreachable")]
    StreamingServerUnreachable,

    /// <summary>
    /// There is no file in the trash with this id (404).
    /// </summary>
    [JsonStringEnumMemberName("trash.file_not_found")]
    TrashFileNotFound,

    /// <summary>
    /// The media source of the file in the trash no longer exists or its folder is not there, e.g. a disk that is not
    /// mounted (409).
    /// </summary>
    [JsonStringEnumMemberName("trash.source_unavailable")]
    TrashSourceUnavailable,

    /// <summary>
    /// The file is no longer in the trash folder; it can only be deleted from the list (409).
    /// </summary>
    [JsonStringEnumMemberName("trash.file_missing")]
    TrashFileMissing,

    /// <summary>
    /// Another file is at the original path of the file; nothing was changed (409).
    /// </summary>
    [JsonStringEnumMemberName("trash.target_exists")]
    TrashTargetExists,

    /// <summary>
    /// The media folder cannot be written (e.g. mounted read-only); nothing was changed (409).
    /// </summary>
    [JsonStringEnumMemberName("trash.not_writable")]
    TrashNotWritable,

    /// <summary>
    /// A scan or an organize run works on the media folders; the clean-up removed nothing and can be started again
    /// once it is done (409).
    /// </summary>
    [JsonStringEnumMemberName("cleanup.busy")]
    CleanupBusy,

    /// <summary>
    /// There is no import with this id that the profile may see (404).
    /// </summary>
    [JsonStringEnumMemberName("import.not_found")]
    ImportNotFound,

    /// <summary>
    /// The library does not use files with this extension, or they are neither audio nor video (415).
    /// </summary>
    [JsonStringEnumMemberName("import.unsupported_format")]
    ImportUnsupportedFormat,

    /// <summary>
    /// The file or the part is larger than an import takes, or a part goes beyond the announced size of the file
    /// (413).
    /// </summary>
    [JsonStringEnumMemberName("import.too_large")]
    ImportTooLarge,

    /// <summary>
    /// The part does not start at the received bytes of the upload; GetImport tells where to go on (409).
    /// </summary>
    [JsonStringEnumMemberName("import.offset_mismatch")]
    ImportOffsetMismatch,

    /// <summary>
    /// The import takes no more parts: the file is complete, or the import ended (409).
    /// </summary>
    [JsonStringEnumMemberName("import.not_uploading")]
    ImportNotUploading,

    /// <summary>
    /// The pipeline works on the file; the import can be removed once it ended (409).
    /// </summary>
    [JsonStringEnumMemberName("import.in_progress")]
    ImportInProgress,

    /// <summary>
    /// There is no ripped CD with this id that the profile may see (404).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.not_found")]
    CdRipNotFound,

    /// <summary>
    /// The disc of the rip has no track with this number (404).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.track_not_found")]
    CdRipTrackNotFound,

    /// <summary>
    /// The rip takes no more WAV files: all tracks are there, or it ended (409).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.not_uploading")]
    CdRipNotUploading,

    /// <summary>
    /// The rip is processed or waits for the imports of its tracks; it can be removed once it ended (409).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.in_progress")]
    CdRipInProgress,

    /// <summary>
    /// The WAV file is larger than its track can be (413).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.track_too_large")]
    CdRipTrackTooLarge,

    /// <summary>
    /// The content is no WAV file (415).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.not_wave")]
    CdRipNotWave,

    /// <summary>
    /// The WAV file holds no audio of a CD: only uncompressed PCM with two channels of 16 bits at 44.1 kHz is taken
    /// (415).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.not_cd_audio")]
    CdRipNotCdAudio,

    /// <summary>
    /// The length of the audio differs from the length of the track in the table of contents by more than 10 seconds,
    /// e.g. the file of another track (422).
    /// </summary>
    [JsonStringEnumMemberName("cdrip.length_mismatch")]
    CdRipLengthMismatch,

    /// <summary>
    /// The profile has no API key with this id, or, for the admin, there is none (404).
    /// </summary>
    [JsonStringEnumMemberName("apikey.not_found")]
    ApiKeyNotFound,

    /// <summary>
    /// The profile already has 50 API keys; revoke one first (409).
    /// </summary>
    [JsonStringEnumMemberName("apikey.limit_reached")]
    ApiKeyLimitReached,

    /// <summary>
    /// Too many wrong API keys came from this address within a minute: its requests with the header X-API-Key are
    /// refused until the minute ends; try again after Retry-After seconds (429).
    /// </summary>
    [JsonStringEnumMemberName("apikey.too_many_failures")]
    ApiKeyTooManyFailures,

    /// <summary>
    /// The track has no open proposal of a genre (404).
    /// </summary>
    [JsonStringEnumMemberName("genreproposal.not_found")]
    GenreProposalNotFound,

    /// <summary>
    /// The profile made too many requests of this kind within a minute, e.g. connecting and testing media servers;
    /// try again after Retry-After seconds (429).
    /// </summary>
    [JsonStringEnumMemberName("request.too_many_requests")]
    RequestTooManyRequests,
}
