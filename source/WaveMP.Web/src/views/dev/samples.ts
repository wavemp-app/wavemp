// Sample data of the component overview (/dev/components) in the shape of the API models. Names
// come from the messages (placeholders.*), so they are recognizable as samples in every language.
// Covers are marked as missing, so the overview never calls the API.

import {
    type AutoOrganizeQueueEntry,
    type ImportedPlaylist,
    type ServicePlaylist,
    type LayoutTemplatePath,
    type LibraryIssue,
    type LibraryIssueSummary,
    type MediaFile,
    type OrganizeItem,
    type OrganizeOperation,
    type OwnAlbum,
    type PlaylistImportPreset,
    type PlaylistMapping,
    type PreviewedPlaylist,
    type Track,
    type TrackFileSelection,
    type TrackFileSummary,
    type TrackMetadataBatchPreview,
    type TrackReview,
    type WantedTrack,
} from '@/api/generated/schema'
import type { Tile } from '@/components/library/TileList.vue'
import type { OverviewGroup } from '@/library/groupOverview'
import type { OnlineMatch, OnlineValues } from '@/library/onlineMetadata'
import type { GroupRun } from '@/library/listGroups'
import type { LyricsMatch } from '@/lyrics/api'
import type { LyricsLineTiming, TrackLyrics } from '@/lyrics/timing'
import type { VideoDiagnosticsSnapshot } from '@/player/videoDiagnostics'

/** A sample of a schema of the API with only the members the components show, at every depth. */
type Sample<T> = T extends readonly (infer Item)[]
    ? Sample<Item>[]
    : T extends object
      ? { [Member in keyof T]?: Sample<T[Member]> }
      : T

/**
 * Samples name only what the overview shows; the API always sends the other required members, and
 * the components read them only when they are there.
 */
export function sample<T>(value: Sample<T>): T {
    return value as T
}

type Translate = (key: string, values?: Record<string, unknown>) => string

interface SampleAlbum {
    readonly number: number
    readonly artistNumber: number
    readonly genreNumber: number
    readonly year: number
    readonly tracks: readonly {
        readonly title: number
        readonly seconds: number
        readonly video?: 'with-audio' | 'only'
    }[]
}

const albums: readonly SampleAlbum[] = [
    {
        number: 1,
        artistNumber: 1,
        genreNumber: 1,
        year: 2006,
        tracks: [
            { title: 1, seconds: 225, video: 'with-audio' },
            { title: 2, seconds: 198 },
            { title: 3, seconds: 254 },
            { title: 4, seconds: 187, video: 'only' },
        ],
    },
    {
        number: 2,
        artistNumber: 2,
        genreNumber: 2,
        year: 2007,
        tracks: [
            { title: 5, seconds: 242 },
            { title: 6, seconds: 3725, video: 'with-audio' },
        ],
    },
]

/** Tracks of two sample albums. */
export function sampleTracks(t: Translate): Track[] {
    return sample<Track[]>(
        albums.flatMap((album) =>
            album.tracks.map((track, index) => {
                const artist = {
                    id: `sample-artist-${album.artistNumber}`,
                    name: t('placeholders.artist', { number: album.artistNumber }),
                }
                const albumReference = {
                    id: `sample-album-${album.number}`,
                    title: t('placeholders.album', { number: album.number }),
                    artist,
                    artists: [{ ...artist, role: 'Main' as const }],
                    isCompilation: false,
                }
                return {
                    id: `sample-track-${track.title}`,
                    title: t('placeholders.track', { number: track.title }),
                    artist,
                    // The second song of every album has a guest, so the lists show several artists.
                    artists:
                        index === 1
                            ? [
                                  { ...artist, role: 'Main' as const },
                                  {
                                      id: 'sample-artist-guest',
                                      name: t('placeholders.artist', { number: 9 }),
                                      role: 'Featured' as const,
                                  },
                              ]
                            : [{ ...artist, role: 'Main' as const }],
                    album: albumReference,
                    // The groups of the server in the default order: one per album.
                    group: {
                        key: `album:${albumReference.id}`,
                        kind: 'Album',
                        album: albumReference,
                        letter: 'P',
                        hasCover: false,
                    },
                    trackNumber: index + 1,
                    discNumber: 1,
                    year: album.year,
                    genre: t('placeholders.genre', { number: album.genreNumber }),
                    durationMilliseconds: track.seconds * 1000,
                    hasAudio: track.video !== 'only',
                    hasVideo: track.video !== undefined,
                    hasCover: false,
                    // Some songs are rated or favorites, so the overview shows every state.
                    isFavorite: track.title % 2 === 1,
                    rating: track.title % 6,
                }
            }),
        ),
    )
}

/** One tile of every kind. */
export function sampleTiles(t: Translate): Tile[] {
    return [
        {
            id: 'album',
            kind: 'album',
            title: t('placeholders.album', { number: 1 }),
            subtitle: t('placeholders.artist', { number: 1 }),
            to: { name: 'library-album', params: { id: 'sample-album-1' } },
            cover: { id: 'sample-album-1', available: false },
        },
        {
            id: 'artist',
            kind: 'artist',
            title: t('placeholders.artist', { number: 1 }),
            subtitle: t('library.songCount', { count: 4 }),
            to: { name: 'library-artist', params: { id: 'sample-artist-1' } },
        },
        {
            id: 'genre',
            kind: 'genre',
            title: t('placeholders.genre', { number: 1 }),
            subtitle: t('library.songCount', { count: 6 }),
            to: { name: 'library-genre', params: { genre: 'sample' } },
        },
        {
            id: 'year',
            kind: 'year',
            title: '2006',
            subtitle: t('library.songCount', { count: 4 }),
            to: { name: 'library-year', params: { year: '2006' } },
        },
        {
            id: 'playlist',
            kind: 'playlist',
            title: t('placeholders.playlist', { number: 1 }),
            subtitle: t('library.songCount', { count: 3 }),
            to: { name: 'playlist', params: { id: 'sample-playlist-1' } },
        },
        {
            id: 'smart-playlist',
            kind: 'smart-playlist',
            title: t('placeholders.playlist', { number: 2 }),
            subtitle: t('library.songCount', { count: 12 }),
            to: { name: 'smart-playlist', params: { id: 'sample-smart-playlist-1' } },
            badge: 'smart-playlist',
        },
        {
            id: 'recently-played',
            kind: 'recently-played',
            title: t('playlists.recentlyPlayed'),
            subtitle: t('playlists.automatic'),
            to: { name: 'playlists-recently-played' },
        },
    ]
}

/**
 * Artist tiles grouped by letter as the server groups the artists sorted by name: a letter, a
 * digit and the group of names without letters or digits, the first group starting further down
 * a long list.
 */
export function sampleTileGroups(t: Translate): GroupRun<Tile>[] {
    const artist = (number: number): Tile => ({
        id: `artist-${number}`,
        kind: 'artist',
        title: t('placeholders.artist', { number }),
        subtitle: t('library.songCount', { count: number + 2 }),
        to: { name: 'library-artist', params: { id: `sample-artist-${number}` } },
    })
    const letter = (key: string) => ({ key, kind: 'Letter' as const, letter: key, hasCover: false })
    return [
        { id: 'P', group: letter('P'), position: 120, items: [artist(1), artist(2)] },
        { id: 'Q', group: letter('Q'), position: 122, items: [artist(3)] },
        { id: '#', group: letter('#'), position: 123, items: [artist(4)] },
    ]
}

/**
 * The groups of a long list of songs for the overview of the groups: 40 albums of artists whose
 * names start with 18 different letters and digits (so the letter bar shows), then the songs
 * without album of an artist and those without album and artist. The first groups are at the top
 * of the list, the current one is the third.
 */
export function sampleOverviewGroups(t: Translate): OverviewGroup[] {
    const letters = '2ABCDEFGHKLMNPRSTW'
    const albums = Array.from({ length: 40 }, (_, index): OverviewGroup => {
        const number = index + 1
        const artistNumber = Math.floor(index / 3) + 1
        return {
            id: `album-${number}`,
            kind: 'album',
            position: index * 10,
            count: 10,
            album: {
                id: `sample-album-${number}`,
                title: t('placeholders.album', { number }),
                artist: {
                    id: `sample-artist-${artistNumber}`,
                    name: t('placeholders.artist', { number: artistNumber }),
                },
                artists: [],
                isCompilation: false,
            },
            hasCover: false,
            letter: letters[Math.floor((index * letters.length) / 40)],
        }
    })
    return [
        ...albums,
        {
            id: 'without-album',
            kind: 'artist',
            position: 400,
            count: 3,
            artist: { id: 'sample-artist-20', name: t('placeholders.artist', { number: 20 }) },
            letter: 'W',
        },
        { id: 'unknown', kind: 'unknown', unknown: 'album', position: 403, count: 1, letter: '#' },
    ]
}

/** The groups of the artists by letter for the overview: the letters as short tiles. */
export function sampleLetterGroups(): OverviewGroup[] {
    let position = 0
    return [...'1ABCDEFGHIJKLMNOPRSTUVWZ#'].map((letter, index) => {
        const count = (index % 5) + 1
        const group: OverviewGroup = {
            id: `letter-${letter}`,
            kind: 'letter',
            position,
            count,
            letter,
        }
        position += count
        return group
    })
}

/** The files of a sample track: lossless audio, a lower quality copy, a video and a picture. */
export function sampleFiles(): MediaFile[] {
    const modifiedAt = new Date(Date.UTC(2026, 10, 1, 9, 30)).toISOString()
    const base = { modifiedAt, isWritable: false, isLossless: false, hasEmbeddedPicture: false }
    return sample<MediaFile[]>([
        {
            ...base,
            id: 'flac',
            kind: 'Audio',
            relativePath: 'Artist/Album/02 - Song.flac',
            isPrimary: true,
            codec: 'flac',
            bitrate: 912_000,
            sampleRate: 44_100,
            bitDepth: 16,
            channels: 2,
            isLossless: true,
            isWritable: true,
            durationMilliseconds: 225_000,
            size: 25_600_000,
        },
        {
            ...base,
            id: 'mp3',
            kind: 'Audio',
            relativePath: 'Artist/Album/02 - Song.mp3',
            isPrimary: false,
            codec: 'mp3',
            bitrate: 320_000,
            sampleRate: 44_100,
            channels: 2,
            durationMilliseconds: 225_000,
            size: 9_000_000,
            issue: 'file.tags_unreadable',
        },
        {
            ...base,
            id: 'mkv',
            kind: 'Video',
            relativePath: 'Artist/Album/02 - Song.mkv',
            isPrimary: true,
            codec: 'h264',
            width: 1920,
            height: 1080,
            durationMilliseconds: 226_000,
            size: 152_000_000,
        },
        {
            ...base,
            id: 'jpg',
            kind: 'Image',
            relativePath: 'Artist/Album/02 - Song.jpg',
            isPrimary: false,
            width: 600,
            height: 600,
            size: 84_000,
        },
    ])
}

/** Songs of the file selection: one with a selected audio file and a missing video, one plain. */
/** The result of a library check: every kind of problem once, the duplicate with its twin. */
export function sampleLibraryIssueSummary(): LibraryIssueSummary {
    return {
        checkedAt: new Date(Date.UTC(2026, 10, 19, 8, 30)).toISOString(),
        trackCount: 1240,
        problemCount: 12,
        hintCount: 31,
        counts: [
            { type: 'UnreadableFile', severity: 'Problem', count: 1 },
            { type: 'MissingTags', severity: 'Problem', count: 4 },
            { type: 'UnknownAlbum', severity: 'Problem', count: 3 },
            { type: 'MissingCover', severity: 'Problem', count: 2 },
            { type: 'PossibleDuplicate', severity: 'Problem', count: 2 },
            { type: 'VideoWithoutAudio', severity: 'Hint', count: 0 },
            { type: 'AudioWithoutVideo', severity: 'Hint', count: 31 },
            { type: 'PossibleMultipleArtists', severity: 'Hint', count: 2 },
        ],
    }
}

export function sampleLibraryIssues(t: Translate): LibraryIssue[] {
    const artist = { id: 'artist-1', name: t('placeholders.artist', { number: 1 }) }
    const album = { id: 'album-1', title: t('placeholders.album', { number: 1 }) }
    const duo = [1, 2].map((number) => t('placeholders.artist', { number })).join(' & ')
    const track = (number: number, directoryPath: string, values = {}) => ({
        id: `sample-track-${number}`,
        title: t('placeholders.track', { number }),
        artist,
        album,
        sourceId: 'source-1',
        sourceName: 'Music',
        directoryPath,
        baseName: `0${number} - Song`,
        durationMilliseconds: 201_000 + number * 1_000,
        hasAudio: true,
        hasVideo: false,
        ...values,
    })
    const detectedAt = new Date(Date.UTC(2026, 10, 19, 8, 30)).toISOString()
    return sample<LibraryIssue[]>([
        {
            id: 'sample-issue-tags',
            type: 'MissingTags',
            severity: 'Problem',
            detectedAt,
            track: track(2, 'Artist/Album', { album: null }),
            missingTags: ['Album', 'Year'],
            fixes: ['EditMetadata', 'SearchOnline', 'ShowFiles'],
        },
        {
            id: 'sample-issue-duplicate',
            type: 'PossibleDuplicate',
            severity: 'Problem',
            detectedAt,
            track: track(3, 'Artist/Album'),
            missingTags: [],
            relatedTrack: track(3, 'Artist/Best Of'),
            fixes: ['EditMetadata', 'ShowFiles'],
        },
        {
            id: 'sample-issue-unreadable',
            type: 'UnreadableFile',
            severity: 'Problem',
            detectedAt,
            track: track(4, 'Artist/Album'),
            file: {
                id: 'sample-file',
                sourceId: 'source-1',
                sourceName: 'Music',
                relativePath: 'Artist/Album/04 - Song.flac',
                kind: 'Audio',
            },
            fileIssue: 'file.probe_failed',
            missingTags: [],
            fixes: ['ShowFiles'],
        },
        {
            id: 'sample-issue-artists',
            type: 'PossibleMultipleArtists',
            severity: 'Hint',
            detectedAt,
            track: track(6, 'Artist/Album', {
                artist: { id: 'artist-duo', name: duo },
                artists: [{ id: 'artist-duo', name: duo, role: 'Main' as const }],
            }),
            missingTags: [],
            suggestedArtists: [
                { name: t('placeholders.artist', { number: 1 }), role: 'Main' as const },
                { name: t('placeholders.artist', { number: 2 }), role: 'Main' as const },
            ],
            fixes: ['EditMetadata', 'SplitArtists', 'ShowFiles'],
        },
        {
            id: 'sample-issue-hint',
            type: 'AudioWithoutVideo',
            severity: 'Hint',
            detectedAt,
            track: track(5, 'Artist/Album'),
            missingTags: [],
            fixes: ['ShowFiles'],
        },
    ])
}

export function sampleFileSummaries(t: Translate): TrackFileSummary[] {
    return sample<TrackFileSummary[]>([
        {
            trackId: 'sample-selected',
            title: t('placeholders.track', { number: 2 }),
            artist: { id: 'artist-1', name: t('placeholders.artist', { number: 1 }) },
            album: { id: 'album-1', title: t('placeholders.album', { number: 1 }) },
            directoryPath: 'Artist/Album',
            baseName: '02 - Song',
            audioCount: 2,
            videoCount: 1,
            coverCount: 2,
            audio: 'Selected',
            video: 'Missing',
        },
        {
            trackId: 'sample-automatic',
            title: t('placeholders.track', { number: 3 }),
            artist: { id: 'artist-1', name: t('placeholders.artist', { number: 1 }) },
            album: null,
            directoryPath: 'Artist/Album',
            baseName: '03 - Song',
            audioCount: 1,
            videoCount: 0,
            coverCount: 0,
            audio: 'Automatic',
            video: 'Automatic',
        },
    ])
}

/** Songs of the review inbox: one with missing tags and a proposed genre, one with complete tags, one reviewed. */
export function sampleTrackReviews(t: Translate): TrackReview[] {
    const artist = { id: 'artist-1', name: t('placeholders.artist', { number: 1 }) }
    const album = { id: 'album-1', title: t('placeholders.album', { number: 1 }) }
    return sample<TrackReview[]>([
        {
            trackId: 'sample-review-missing',
            title: t('placeholders.track', { number: 4 }),
            artist,
            album: null,
            directoryPath: 'Unsorted',
            baseName: 'Track 04',
            hasAudio: true,
            hasVideo: false,
            hasCover: false,
            firstSeenAt: new Date(Date.UTC(2026, 10, 16, 18, 30)).toISOString(),
            missingTags: ['Album', 'Year', 'TrackNumber', 'Genre'],
            genreProposal: {
                genre: 'Synth-pop',
                source: 'MusicBrainzReleaseGroup',
                identification: 'Search',
                lookedUpAt: new Date(Date.UTC(2026, 10, 16, 19, 0)).toISOString(),
            },
            status: 'Unreviewed',
        },
        {
            trackId: 'sample-review-complete',
            title: t('placeholders.track', { number: 5 }),
            artist,
            album,
            directoryPath: 'Artist/Album',
            baseName: '05 - Song',
            hasAudio: true,
            hasVideo: true,
            hasCover: false,
            firstSeenAt: new Date(Date.UTC(2026, 10, 15, 9, 0)).toISOString(),
            missingTags: [],
            songSegmentNotice: 'LowConfidence',
            status: 'Unreviewed',
        },
        {
            trackId: 'sample-review-done',
            title: t('placeholders.track', { number: 6 }),
            artist,
            album,
            directoryPath: 'Artist/Album',
            baseName: '06 - Song',
            hasAudio: true,
            hasVideo: false,
            hasCover: false,
            firstSeenAt: new Date(Date.UTC(2026, 10, 14, 12, 0)).toISOString(),
            missingTags: ['Genre'],
            status: 'Reviewed',
        },
    ])
}

/**
 * The editor of several songs: three songs numbered in the order of the selection, one of them a
 * video only, with a different year and a new genre for two of them.
 */
export function sampleTrackMetadataBatch(t: Translate): TrackMetadataBatchPreview {
    const artist = t('placeholders.artist', { number: 1 })
    return {
        trackCount: 3,
        editableCount: 2,
        noAudioCount: 1,
        notWritableCount: 0,
        missingCount: 0,
        changedTrackCount: 2,
        values: {
            artists: { state: 'Same', artists: [{ name: artist, role: 'Main' }] },
            album: { state: 'Same', value: t('placeholders.album', { number: 1 }) },
            albumArtists: { state: 'Same', names: [artist] },
            year: { state: 'Different', value: null },
            discNumber: { state: 'Same', value: null },
            genre: { state: 'Different', value: null },
            mood: { state: 'Same', value: null },
        },
        changes: [
            { field: 'TrackNumber', trackCount: 2 },
            { field: 'Genre', trackCount: 2 },
        ],
        tracks: [
            {
                trackId: 'sample-batch-1',
                title: t('placeholders.track', { number: 4 }),
                status: 'Editable',
                trackNumber: 1,
                changedFields: ['TrackNumber', 'Genre'],
            },
            {
                trackId: 'sample-batch-2',
                title: t('placeholders.track', { number: 5 }),
                status: 'Editable',
                trackNumber: 2,
                changedFields: ['TrackNumber', 'Genre'],
            },
            {
                trackId: 'sample-batch-3',
                title: t('placeholders.track', { number: 6 }),
                status: 'NoAudio',
                trackNumber: 3,
                changedFields: [],
            },
        ],
    }
}

/**
 * Word-synchronized lyrics of four seconds per line with a part without singing after the second
 * line; at sampleLyricsPosition the third line is sung, in its second word.
 */
export function sampleLyrics(t: Translate, trackId: string): TrackLyrics {
    const texts = [1, 2, null, 3, 4, 5].map((number) =>
        number === null ? '' : t('placeholders.lyricsLine', { number }),
    )
    const lines: LyricsLineTiming[] = texts.map((text, index) => {
        const start = index * 4
        const parts = text === '' ? [] : text.split(' ')
        const share = 4 / Math.max(1, parts.length)
        return {
            start,
            end: index < texts.length - 1 ? start + 4 : null,
            text,
            words: parts.map((part, wordIndex) => ({
                start: start + wordIndex * share,
                end: wordIndex < parts.length - 1 ? start + (wordIndex + 1) * share : null,
                text: wordIndex < parts.length - 1 ? `${part} ` : part,
            })),
        }
    })
    return { trackId, type: 'WordSynchronized', source: 'File', lines }
}

/** Plain lyrics of another version of the song: they carry the note and do not follow it. */
export function sampleOtherVersionLyrics(t: Translate, trackId: string): TrackLyrics {
    const lines = [1, 2, null, 3, 4].map((number) => ({
        start: null,
        end: null,
        text: number === null ? '' : t('placeholders.lyricsLine', { number }),
        words: [],
    }))
    return { trackId, type: 'Static', source: 'Download', lines, fromOtherVersion: true }
}

/** Three tracks of the search of lyrics: synced and fitting, plain text, and another version. */
export function sampleLyricsMatches(t: Translate): LyricsMatch[] {
    const title = t('placeholders.track', { number: 2 })
    const artist = t('placeholders.artist', { number: 1 })
    return [
        {
            id: 1,
            title,
            artist,
            album: t('placeholders.album', { number: 1 }),
            duration: 203,
            synchronized: true,
            fitsDuration: true,
        },
        {
            id: 2,
            title,
            artist,
            album: null,
            duration: 204,
            synchronized: false,
            fitsDuration: true,
        },
        {
            id: 3,
            title,
            artist,
            album: t('placeholders.album', { number: 2 }),
            duration: 251,
            synchronized: true,
            fitsDuration: false,
        },
    ]
}

/** Position of the music in the lyrics sample, in seconds. */
export const sampleLyricsPosition = 12.9

/** Diagnostics of a transcoded video that stuttered once and plays smoothly again. */
export function sampleVideoDiagnostics(): VideoDiagnosticsSnapshot {
    const event = { position: 61.2, rate: 1, readyState: 4, bufferedAhead: 8.4, action: 'rate' }
    return {
        delivery: 'hls',
        elapsed: 74.5,
        drift: -0.062,
        rate: 1.02,
        readyState: 4,
        action: 'rate',
        buffered: { start: 54, end: 84 },
        bufferedAhead: 9.6,
        seeks: 2,
        missedSeeks: 0,
        seekLatency: 0.38,
        droppedFrames: 14,
        totalFrames: 1862,
        stuttering: false,
        stutters: 1,
        events: [
            { ...event, at: 58.1, kind: 'waiting', drift: -0.21, readyState: 2, value: null },
            { ...event, at: 58.4, kind: 'stutter-start', drift: -0.34, readyState: 2, value: 6 },
            { ...event, at: 60.2, kind: 'seek', drift: -0.58, value: 61.6 },
            { ...event, at: 61.5, kind: 'rate', drift: -0.09, value: 1.02 },
            { ...event, at: 66.3, kind: 'stutter-end', drift: -0.05, value: 2.1 },
        ],
    }
}

/** The selection of the sample files: the mp3 selected and a selected video missing. */
export function sampleFileSelection(): TrackFileSelection {
    return {
        trackId: 'sample-selected',
        audio: {
            state: 'Selected',
            selectedFileId: 'mp3',
            selectedPath: 'Artist/Album/02 - Song.mp3',
            activeFileId: 'mp3',
            automaticFileId: 'flac',
            candidateFileIds: ['flac', 'mp3'],
        },
        video: {
            state: 'Missing',
            selectedFileId: 'mp4',
            selectedPath: 'Artist/Album/02 - Song.mp4',
            activeFileId: 'mkv',
            automaticFileId: 'mkv',
            candidateFileIds: ['mkv'],
        },
    }
}

/** Two matches of the online search for a song: one with a release, one without. */
export function sampleOnlineMatches(t: Translate): OnlineMatch[] {
    const values = {
        title: t('placeholders.track', { number: 2 }),
        artist: t('placeholders.artist', { number: 1 }),
        albumArtist: t('placeholders.artist', { number: 1 }),
        trackNumber: 2,
        discNumber: 1,
        genre: null,
    }
    return [
        {
            key: 'sample-match-1',
            release: { id: 'sample-release-1', date: '2006-05-01', country: 'DE', trackCount: 4 },
            agreement: 92,
            values: { ...values, album: t('placeholders.album', { number: 1 }), year: 2006 },
        },
        {
            key: 'sample-match-2',
            release: null,
            agreement: 47,
            values: { ...values, album: null, year: null },
        },
    ]
}

/** The current values of the song the sample matches belong to. */
export function sampleOnlineCurrent(t: Translate): OnlineValues {
    return {
        title: t('placeholders.track', { number: 2 }),
        artist: t('placeholders.artist', { number: 1 }),
        album: t('placeholders.album', { number: 1 }),
        albumArtist: null,
        year: 2007,
        trackNumber: 2,
        discNumber: null,
        genre: t('placeholders.genre', { number: 1 }),
    }
}

/** Own albums in every state; without covers, so nothing is loaded. */
export function sampleOwnAlbums(t: Translate): OwnAlbum[] {
    const album = (number: number, status: OwnAlbum['status'], trackCount: number): OwnAlbum =>
        sample<OwnAlbum>({
            id: `sample-own-album-${number}`,
            title: t('placeholders.album', { number }),
            albumArtist: t('placeholders.artist', { number }),
            year: 2020 + number,
            status,
            trackCount,
            removedTrackCount: status === 'Changed' ? 1 : 0,
            hasCover: false,
        })
    return [album(7, 'Draft', 4), album(8, 'Applied', 12), album(9, 'Changed', 9)]
}

/** Operations of the organize log: a run that can be undone, an undone one and a stopped one. */
export function sampleOrganizeOperations(t: Translate): OrganizeOperation[] {
    const createdAt = new Date(Date.UTC(2026, 10, 19, 8, 30)).toISOString()
    return sample<OrganizeOperation[]>([
        {
            id: 'sample-organize-1',
            kind: 'OwnAlbum',
            status: 'Completed',
            displayTitle: t('placeholders.album', { number: 8 }),
            totalItems: 12,
            doneItems: 12,
            conflictItems: 0,
            warningItems: 2,
            canUndo: true,
            createdAt,
        },
        {
            id: 'sample-organize-2',
            kind: 'Library',
            status: 'Completed',
            totalItems: 240,
            doneItems: 236,
            conflictItems: 4,
            warningItems: 0,
            skipConflicts: true,
            undoneById: 'sample-organize-3',
            createdAt,
        },
        {
            id: 'sample-organize-3',
            kind: 'Undo',
            status: 'Stopped',
            errorCode: 'item_failed',
            totalItems: 236,
            doneItems: 120,
            failedItems: 1,
            createdAt,
        },
        {
            id: 'sample-organize-4',
            kind: 'Library',
            status: 'Previewed',
            totalItems: 18,
            conflictItems: 1,
            warningItems: 1,
            createdAt,
        },
    ])
}

/** Songs waiting for automatic organizing: one about to move, one playing, one still being edited. */
export function sampleAutoOrganizeQueue(t: Translate): AutoOrganizeQueueEntry[] {
    const at = (minute: number) => new Date(Date.UTC(2026, 10, 19, 8, minute)).toISOString()
    const entry = (
        number: number,
        trigger: AutoOrganizeQueueEntry['trigger'],
        wait: AutoOrganizeQueueEntry['wait'],
        minute: number,
    ) => ({
        trackId: `sample-auto-organize-${number}`,
        title: t('placeholders.track', { number }),
        artist: { id: `sample-artist-${number}`, name: t('placeholders.artist', { number }) },
        sourceId: 'sample-source',
        sourceName: 'Music',
        directoryPath: 'Inbox',
        baseName: `${number.toString().padStart(2, '0')} Track`,
        trigger,
        wait,
        queuedAt: at(minute),
        changedAt: at(minute),
        dueAt: at(minute + 1),
    })
    return sample<AutoOrganizeQueueEntry[]>([
        entry(1, 'MetadataEdit', 'Ready', 10),
        entry(2, 'Cover', 'Playing', 12),
        entry(3, 'Review', 'Delay', 14),
    ])
}

/** A running operation for organize-progress. */
export function sampleRunningOperation(): OrganizeOperation {
    return sample<OrganizeOperation>({
        id: 'sample-organize-5',
        kind: 'Library',
        status: 'Running',
        totalItems: 240,
        doneItems: 96,
    })
}

/** Items of a preview: a move with tags, a conflict, a warning and the cover of an own album. */
export function sampleOrganizeItems(t: Translate): OrganizeItem[] {
    const artist = t('placeholders.artist', { number: 1 })
    const album = t('placeholders.album', { number: 8 })
    const title = (number: number) => t('placeholders.track', { number })
    return sample<OrganizeItem[]>([
        {
            id: 'sample-item-1',
            kind: 'Track',
            status: 'Pending',
            displayTitle: title(1),
            displayArtist: artist,
            fromDirectoryPath: 'Downloads/Mixed',
            fromBaseName: title(1),
            toDirectoryPath: `${artist}/${album}`,
            toBaseName: `01 ${title(1)}`,
            moves: [
                { id: 'sample-move-1', fileKind: 'Audio', fromPath: 'a.flac', toPath: 'b.flac' },
                { id: 'sample-move-2', fileKind: 'Video', fromPath: 'a.mkv', toPath: 'b.mkv' },
            ],
            tagChanges: {
                fields: ['Album', 'TrackNumber', 'Year'],
                album,
                trackNumber: 1,
                year: 2028,
            },
        },
        {
            id: 'sample-item-2',
            kind: 'Track',
            status: 'Conflict',
            conflict: 'target_exists',
            displayTitle: title(2),
            displayArtist: artist,
            fromDirectoryPath: `${artist}/Singles`,
            fromBaseName: title(2),
            toDirectoryPath: `${artist}/${album}`,
            toBaseName: `02 ${title(2)}`,
            moves: [{ id: 'sample-move-3', fileKind: 'Audio', fromPath: 'c.mp3', toPath: 'd.mp3' }],
        },
        {
            id: 'sample-item-3',
            kind: 'Track',
            status: 'Pending',
            warnings: ['album_merges'],
            displayTitle: title(3),
            displayArtist: artist,
            fromDirectoryPath: `${artist}/${album}`,
            fromBaseName: title(3),
            toDirectoryPath: `${artist}/${album}`,
            toBaseName: `03 ${title(3)}`,
            moves: [{ id: 'sample-move-4', fileKind: 'Audio', fromPath: 'e.ogg', toPath: 'f.ogg' }],
        },
        {
            id: 'sample-item-4',
            kind: 'AlbumCover',
            status: 'Pending',
            displayTitle: album,
            toDirectoryPath: `${artist}/${album}`,
            moves: [
                {
                    id: 'sample-move-5',
                    fileKind: 'AlbumCover',
                    toPath: `${artist}/${album}/cover.jpg`,
                },
            ],
        },
    ])
}

/** Paths of the template preview, one of them too long. */
export function sampleTemplatePaths(t: Translate): LayoutTemplatePath[] {
    const artist = t('placeholders.artist', { number: 1 })
    const album = t('placeholders.album', { number: 1 })
    return sample<LayoutTemplatePath[]>([
        {
            folders: [artist, album],
            baseName: `01 ${t('placeholders.track', { number: 1 })}`,
            extension: 'flac',
        },
        {
            folders: [artist, album],
            baseName: `02 ${t('placeholders.track', { number: 2 })}`,
            extension: 'mp3',
            isTooLong: true,
        },
    ])
}

/** Wanted songs: one with a possible match and two wishes, one marked as "will not be added". */
export function sampleWantedTracks(t: Translate): WantedTrack[] {
    const artist = t('placeholders.artist', { number: 2 })
    const album = t('placeholders.album', { number: 2 })
    const since = new Date(Date.UTC(2026, 11, 1, 19, 0)).toISOString()
    return [
        {
            id: 'sample-wanted-match',
            title: t('placeholders.track', { number: 7 }),
            artist,
            album,
            durationMilliseconds: 215_000,
            createdAt: since,
            declinedAt: null,
            wishes: [
                {
                    userId: 'user-1',
                    userName: t('dev.samples.profileName'),
                    playlistId: 'playlist-1',
                    playlistName: t('placeholders.playlist', { number: 1 }),
                    addedAt: since,
                },
                {
                    userId: 'user-2',
                    userName: t('dev.samples.secondProfileName'),
                    playlistId: 'playlist-2',
                    playlistName: t('placeholders.playlist', { number: 2 }),
                    addedAt: since,
                },
            ],
            profiles: [
                {
                    userId: 'user-1',
                    userName: t('dev.samples.profileName'),
                    playlists: [
                        { id: 'playlist-1', name: t('placeholders.playlist', { number: 1 }) },
                    ],
                },
                {
                    userId: 'user-2',
                    userName: t('dev.samples.secondProfileName'),
                    playlists: [
                        { id: 'playlist-2', name: t('placeholders.playlist', { number: 2 }) },
                    ],
                },
            ],
            possibleMatches: [
                {
                    score: 82,
                    foundAt: since,
                    track: {
                        id: 'sample-track-match',
                        title: t('placeholders.track', { number: 9 }),
                        artists: [artist],
                        album: t('placeholders.album', { number: 3 }),
                        durationMilliseconds: 216_000,
                        hasAudio: true,
                    },
                    comparison: {
                        title: 'Different',
                        artist: 'Same',
                        album: 'Different',
                        duration: 'Same',
                    },
                },
            ],
        },
        {
            id: 'sample-wanted-declined',
            title: t('placeholders.track', { number: 8 }),
            artist: null,
            album: null,
            durationMilliseconds: null,
            createdAt: since,
            declinedAt: new Date(Date.UTC(2026, 11, 2, 8, 0)).toISOString(),
            wishes: [
                {
                    userId: 'user-1',
                    userName: t('dev.samples.profileName'),
                    playlistId: 'playlist-1',
                    playlistName: t('placeholders.playlist', { number: 1 }),
                    addedAt: since,
                },
            ],
            profiles: [
                {
                    userId: 'user-1',
                    userName: t('dev.samples.profileName'),
                    playlists: [
                        { id: 'playlist-1', name: t('placeholders.playlist', { number: 1 }) },
                    ],
                },
            ],
            possibleMatches: [],
        },
    ]
}

/** A playlist of a file to import: one song of the library and two wanted songs. */
export function sampleImportPlaylists(t: Translate): PreviewedPlaylist[] {
    const artist = t('placeholders.artist', { number: 1 })
    return [
        {
            name: t('placeholders.playlist', { number: 1 }),
            songs: [
                {
                    title: t('placeholders.track', { number: 1 }),
                    artists: [artist],
                    durationMilliseconds: 181_000,
                    status: 'InLibrary',
                    trackId: 'sample-track-1',
                    possibleMatchCount: 0,
                },
                {
                    title: t('placeholders.track', { number: 7 }),
                    artists: [t('placeholders.artist', { number: 2 })],
                    durationMilliseconds: 215_000,
                    status: 'Missing',
                    possibleMatchCount: 1,
                },
                {
                    title: t('placeholders.track', { number: 8 }),
                    artists: [],
                    status: 'Wanted',
                    possibleMatchCount: 0,
                },
            ],
            songCount: 3,
            inLibraryCount: 1,
            wantedCount: 2,
            possibleMatchCount: 1,
        },
        {
            name: t('placeholders.playlist', { number: 2 }),
            songs: [],
            songCount: 0,
            inLibraryCount: 0,
            wantedCount: 0,
            possibleMatchCount: 0,
        },
    ]
}

/** Playlists an import created. */
export function sampleImportedPlaylists(t: Translate): ImportedPlaylist[] {
    return sample<ImportedPlaylist[]>([
        {
            playlist: { id: 'sample-imported-1', name: t('placeholders.playlist', { number: 1 }) },
            inLibraryCount: 1,
            wantedCount: 2,
        },
        {
            playlist: { id: 'sample-imported-2', name: t('placeholders.playlist', { number: 2 }) },
            inLibraryCount: 3,
            wantedCount: 0,
            updated: true,
        },
    ])
}

/**
 * The playlists of a streaming service for an import: the saved songs, one imported before, one
 * to pick and one the service does not share.
 */
export function sampleServicePlaylists(t: Translate): ServicePlaylist[] {
    const name = (number: number) => t('placeholders.playlist', { number })
    return sample<ServicePlaylist[]>([
        { id: 'liked-songs', kind: 'LikedSongs', name: '', songCount: 120, canImport: true },
        {
            id: 'sample-service-1',
            kind: 'Playlist',
            name: name(1),
            owner: 'listener',
            songCount: 24,
            canImport: true,
            importedPlaylistId: 'sample-imported-1',
            importedPlaylistName: name(1),
        },
        {
            id: 'sample-service-2',
            kind: 'Playlist',
            name: name(2),
            owner: 'listener',
            songCount: 8,
            canImport: true,
        },
        {
            id: 'sample-service-3',
            kind: 'Playlist',
            name: name(3),
            owner: 'Spotify',
            songCount: 50,
            canImport: false,
        },
    ])
}

/** The mapping of a table of the playlist import: three columns, one of them ignored. */
export function sampleImportMapping(t: Translate): PlaylistMapping {
    const title = (number: number) => t('placeholders.track', { number })
    const artist = (number: number) => t('placeholders.artist', { number })
    const album = (number: number) => t('placeholders.album', { number })
    return sample<PlaylistMapping>({
        delimiter: 'Comma',
        hasHeader: true,
        rowCount: 2,
        columns: [
            { key: '1', name: 'title', samples: [title(1), title(2)], field: 'Title' },
            { key: '2', name: 'artist', samples: [artist(1), artist(2)], field: 'Artists' },
            { key: '3', name: 'album', samples: [album(1), album(2)], field: 'Album' },
            { key: '4', name: 'trackId', samples: ['1', '2'], field: 'Ignore' },
        ],
        presetId: 'sample-preset',
        detectedPresets: [{ id: 'sample-preset', name: 'Soundiiz', kind: 'Shipped' }],
        songs: [
            {
                title: title(1),
                artists: [artist(1)],
                album: album(1),
                durationMilliseconds: 157_000,
                playlist: t('placeholders.playlist', { number: 1 }),
            },
            {
                title: title(2),
                artists: [artist(2)],
                album: album(2),
                durationMilliseconds: 60_000,
                playlist: t('placeholders.playlist', { number: 1 }),
            },
        ],
        songCount: 2,
        playlistCount: 1,
        problems: [{ code: 'DuplicateField', field: 'Album' }],
        canImport: false,
    })
}

/** The presets of the playlist import: a shipped one and a personal one. */
export function sampleImportPresets(): PlaylistImportPreset[] {
    return sample<PlaylistImportPreset[]>([
        {
            id: 'sample-preset',
            name: 'Soundiiz',
            kind: 'Shipped',
            tableKind: 'Delimited',
            columns: [],
            sources: [],
        },
        {
            id: 'sample-personal-preset',
            name: 'Mine',
            kind: 'Personal',
            tableKind: 'Delimited',
            columns: [],
            sources: [],
        },
    ])
}
