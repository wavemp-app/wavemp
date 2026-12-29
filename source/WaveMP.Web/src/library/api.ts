// Requests of the library. The only place of the web app that calls the library endpoints, so
// components and tests can replace it as a whole (vi.mock('@/library/api')).

import { apiClient, type QueryOf } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type {
    Album,
    AlbumPage,
    Artist,
    ArtistPage,
    GenrePage,
    MoodPage,
    LibraryCover,
    ListGroupPage,
    MediaFilePage,
    PictureCandidates,
    SearchResult,
    Track,
    TrackCoverState,
    TrackMetadata,
    SongAnalysesStarted,
    TrackPage,
    TrackSongSegments,
    UpdateTrackMetadata,
    YearPage,
} from '@/api/generated/schema'
import type { CoverSize } from './covers'

/** The file of a track whose song segment is meant. */
export type SongSegmentKind = 'audio' | 'video'

const songSegmentKinds = { audio: 'Audio', video: 'Video' } as const

export type TrackQuery = QueryOf<'ListTracks'>
export type AlbumQuery = QueryOf<'ListAlbums'>
export type ArtistQuery = QueryOf<'ListArtists'>
export type GenreQuery = QueryOf<'ListGenres'>
export type MoodQuery = QueryOf<'ListMoods'>
export type YearQuery = QueryOf<'ListYears'>
type AlbumTrackQuery = QueryOf<'ListAlbumTracks'>
type AlbumGetQuery = QueryOf<'GetAlbum'>
type ArtistGetQuery = QueryOf<'GetArtist'>
type ArtistAlbumQuery = QueryOf<'ListArtistAlbums'>
export type TrackFileQuery = QueryOf<'ListTrackFiles'>
export type AlbumGroupQuery = QueryOf<'ListAlbumGroups'>
export type ArtistGroupQuery = QueryOf<'ListArtistGroups'>
export type GenreGroupQuery = QueryOf<'ListGenreGroups'>
export type TrackGroupQuery = QueryOf<'ListTrackGroups'>

export async function listTracks(query: TrackQuery): Promise<TrackPage | undefined> {
    return (await apiClient.GET('/api/v1/tracks', { params: { query } })).data
}

/**
 * The groups of the track list with the same query (offset and limit page the groups): the groups
 * of its sort order with their position in the list, the same each track carries.
 */
export async function listTrackGroups(query: TrackGroupQuery): Promise<ListGroupPage | undefined> {
    return (await apiClient.GET('/api/v1/tracks/groups', { params: { query } })).data
}

export async function getTrack(id: string): Promise<Track | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}', { params: { path: { id } } })).data
}

export async function listTrackFiles(
    id: string,
    query: TrackFileQuery,
): Promise<MediaFilePage | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/files', { params: { path: { id }, query } }))
        .data
}

/** The cover of a track, scaled by the API to fit into a square of the size (see coverSizes). */
export async function fetchTrackCover(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/cover', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

export async function getTrackMetadata(id: string): Promise<TrackMetadata | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/metadata', { params: { path: { id } } })).data
}

export async function updateTrackMetadata(
    id: string,
    changes: UpdateTrackMetadata,
): Promise<TrackMetadata | undefined> {
    return (
        await apiClient.PATCH('/api/v1/tracks/{id}/metadata', {
            params: { path: { id } },
            body: changes,
        })
    ).data
}

/**
 * Where the song lies in the audio file and the video of a track: what the song analysis found,
 * the corrections of the admin and what the players use (admins only).
 */
export async function getTrackSongSegments(id: string): Promise<TrackSongSegments | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/song-segments', { params: { path: { id } } }))
        .data
}

/**
 * Corrects where the song starts and ends in a file of a track, in milliseconds of the file; null
 * leaves the value to the analysis (admins only).
 */
export async function setTrackSongSegment(
    id: string,
    kind: SongSegmentKind,
    startMilliseconds: number | null,
    endMilliseconds: number | null,
): Promise<TrackSongSegments | undefined> {
    return (
        await apiClient.PUT('/api/v1/tracks/{id}/song-segments/{kind}', {
            params: { path: { id, kind: songSegmentKinds[kind] } },
            body: { startMilliseconds, endMilliseconds },
        })
    ).data
}

/** Removes the correction of a file of a track; the analysis decides again (admins only). */
export async function resetTrackSongSegment(
    id: string,
    kind: SongSegmentKind,
): Promise<TrackSongSegments | undefined> {
    return (
        await apiClient.DELETE('/api/v1/tracks/{id}/song-segments/{kind}', {
            params: { path: { id, kind: songSegmentKinds[kind] } },
        })
    ).data
}

/** Lets the song analysis look at the files of a track again in the background (admins only). */
export async function analyzeTrackSong(id: string): Promise<void> {
    await apiClient.POST('/api/v1/tracks/{id}/song-analyses', { params: { path: { id } } })
}

/** Lets the song analysis look at every file of the library again (admins only). */
export async function analyzeAllSongs(): Promise<SongAnalysesStarted | undefined> {
    return (await apiClient.POST('/api/v1/song-analyses')).data
}

export async function listAlbums(query: AlbumQuery): Promise<AlbumPage | undefined> {
    return (await apiClient.GET('/api/v1/albums', { params: { query } })).data
}

/** The groups of the album list with the same query: by album artist, letter or year. */
export async function listAlbumGroups(query: AlbumGroupQuery): Promise<ListGroupPage | undefined> {
    return (await apiClient.GET('/api/v1/albums/groups', { params: { query } })).data
}

/** An album; with myMusic, its numbers count only its songs of the "my music" of the profile. */
export async function getAlbum(id: string, query: AlbumGetQuery = {}): Promise<Album | undefined> {
    return (await apiClient.GET('/api/v1/albums/{id}', { params: { path: { id }, query } })).data
}

export async function listAlbumTracks(
    id: string,
    query: AlbumTrackQuery,
): Promise<TrackPage | undefined> {
    return (await apiClient.GET('/api/v1/albums/{id}/tracks', { params: { path: { id }, query } }))
        .data
}

/** The cover of an album, scaled by the API to fit into a square of the size (see coverSizes). */
export async function fetchAlbumCover(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/albums/{id}/cover', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

export async function listArtists(query: ArtistQuery): Promise<ArtistPage | undefined> {
    return (await apiClient.GET('/api/v1/artists', { params: { query } })).data
}

/** The groups of the artist list with the same query: by the letter of the name. */
export async function listArtistGroups(
    query: ArtistGroupQuery,
): Promise<ListGroupPage | undefined> {
    return (await apiClient.GET('/api/v1/artists/groups', { params: { query } })).data
}

/** An artist; with myMusic, its numbers count only its songs of the "my music" of the profile. */
export async function getArtist(
    id: string,
    query: ArtistGetQuery = {},
): Promise<Artist | undefined> {
    return (await apiClient.GET('/api/v1/artists/{id}', { params: { path: { id }, query } })).data
}

export async function listArtistAlbums(
    id: string,
    query: ArtistAlbumQuery,
): Promise<AlbumPage | undefined> {
    return (await apiClient.GET('/api/v1/artists/{id}/albums', { params: { path: { id }, query } }))
        .data
}

export async function listGenres(query: GenreQuery): Promise<GenrePage | undefined> {
    return (await apiClient.GET('/api/v1/genres', { params: { query } })).data
}

/** The groups of the genre list with the same query (sorted by name: one per letter). */
export async function listGenreGroups(query: GenreGroupQuery): Promise<ListGroupPage | undefined> {
    return (await apiClient.GET('/api/v1/genres/groups', { params: { query } })).data
}

export async function listMoods(query: MoodQuery): Promise<MoodPage | undefined> {
    return (await apiClient.GET('/api/v1/moods', { params: { query } })).data
}

export async function listYears(query: YearQuery): Promise<YearPage | undefined> {
    return (await apiClient.GET('/api/v1/years', { params: { query } })).data
}

export async function searchLibrary(q: string, limit: number): Promise<SearchResult | undefined> {
    return (await apiClient.GET('/api/v1/search', { params: { query: { q, limit } } })).data
}

/** What a cover belongs to: an album or a song. */
export type CoverOwner = 'album' | 'track'

/**
 * Sets the picture of an album or of a song from a JPEG, PNG or WebP picture (admins only). The
 * server writes it anew as JPEG under the fixed name next to the media files (the picture it
 * replaces goes to the trash), or keeps it in its data folder where it cannot (storage).
 */
export async function setLibraryCover(
    owner: CoverOwner,
    id: string,
    picture: ArrayBuffer,
    contentType: string,
): Promise<LibraryCover | undefined> {
    const options = { params: { path: { id } }, ...fileBody(picture, contentType) }
    return owner === 'album'
        ? (await apiClient.PUT('/api/v1/albums/{id}/cover', options)).data
        : (await apiClient.PUT('/api/v1/tracks/{id}/cover', options)).data
}

/** What a song shows as cover and where its own cover comes from (admins only). */
export async function getTrackCoverState(id: string): Promise<TrackCoverState | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/cover/state', { params: { path: { id } } }))
        .data
}

/** The own cover of a song, also while the picture of its album hides it (admins only). */
export async function fetchTrackOwnCover(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/own-cover', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** Keeps the picture embedded in the file of a song as its picture file Song.jpg (admins only). */
export async function keepTrackEmbeddedCover(id: string): Promise<LibraryCover | undefined> {
    return (
        await apiClient.POST('/api/v1/tracks/{id}/cover/embedded', { params: { path: { id } } })
    ).data
}

/** The releases found online whose front cover may become the picture (admins only). */
export async function searchPictureCandidates(
    owner: CoverOwner,
    id: string,
): Promise<PictureCandidates | undefined> {
    const options = { params: { path: { id } } }
    return owner === 'album'
        ? (await apiClient.GET('/api/v1/albums/{id}/picture-candidates', options)).data
        : (await apiClient.GET('/api/v1/tracks/{id}/picture-candidates', options)).data
}

/** Sets the front cover of a release as the picture of an album or song (admins only). */
export async function setCoverFromRelease(
    owner: CoverOwner,
    id: string,
    releaseId: string,
): Promise<LibraryCover | undefined> {
    const options = { params: { path: { id } }, body: { releaseId } }
    return owner === 'album'
        ? (await apiClient.PUT('/api/v1/albums/{id}/cover/release', options)).data
        : (await apiClient.PUT('/api/v1/tracks/{id}/cover/release', options)).data
}
