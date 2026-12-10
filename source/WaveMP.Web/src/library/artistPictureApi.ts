// Requests of the artist pictures. The only place of the web app that calls the endpoints of the
// artist pictures and their settings, so components and tests can replace it as a whole
// (vi.mock('@/library/artistPictureApi')).
//
// The server already repeats a request that a service refuses as busy and then answers itself
// (artist.picture_lookup_unavailable, or artist.picture_lookup_rate_limited while a service limits
// the requests). The client never repeats such an answer of the API (src/api/retries.ts),
// otherwise every busy answer would cause several further requests to the services and keep the
// admin waiting.

import { apiClient } from '@/api/client'
import { multipartFile } from '@/api/fileUpload'
import type {
    Artist,
    ArtistPictureCandidatePage,
    ArtistPictureCrop,
    ArtistPictureSettings,
    MusicBrainzArtistMatchPage,
    UpdateArtistPictureSettings,
} from '@/api/generated/schema'
import type { CoverSize } from './covers'

/** Matches of MusicBrainz per page; the API allows up to 25. */
export const artistMatchPageSize = 10

/** Candidates per page; one page holds all pictures the services know of an artist. */
export const pictureCandidatePageSize = 50

/** The picture an artist shows (its own or the picture of its folder), as WebP in the size. */
export async function fetchArtistPicture(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/picture', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** The uploaded picture of an artist, also while a picture in its folder hides it (admins). */
export async function fetchUploadedArtistPicture(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/uploaded-picture', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** The online picture of an artist, also while another picture hides it (admins). */
export async function fetchOnlineArtistPicture(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/online-picture', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** Uploads a JPEG, PNG or WebP picture of an artist; the server stores a square of it. */
export async function uploadArtistPicture(
    id: string,
    picture: Blob,
    fileName: string,
): Promise<Artist | undefined> {
    return (
        await apiClient.PUT('/api/v1/artists/{id}/uploaded-picture', {
            params: { path: { id } },
            ...multipartFile(picture, fileName),
        })
    ).data
}

/** Removes the uploaded picture of an artist; nothing happens if it has none. */
export async function removeUploadedArtistPicture(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/artists/{id}/uploaded-picture', { params: { path: { id } } })
}

/** Removes the online picture of an artist; nothing happens if it has none. */
export async function removeOnlineArtistPicture(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/artists/{id}/online-picture', { params: { path: { id } } })
}

/** Artists of MusicBrainz whose name matches the artist, the best first. */
export async function listMusicBrainzMatches(
    id: string,
    offset = 0,
    limit = artistMatchPageSize,
): Promise<MusicBrainzArtistMatchPage | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/musicbrainz-matches', {
            params: { path: { id }, query: { offset, limit } },
        })
    ).data
}

/**
 * Pictures of the MusicBrainz artist on Wikimedia Commons and (with a key) fanart.tv. Without a
 * MusicBrainz artist the server uses the one remembered for the artist.
 */
export async function listPictureCandidates(
    id: string,
    musicBrainzArtistId?: string | null,
): Promise<ArtistPictureCandidatePage | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/online-picture-candidates', {
            params: {
                path: { id },
                query: {
                    limit: pictureCandidatePageSize,
                    ...(musicBrainzArtistId ? { musicBrainzArtistId } : {}),
                },
            },
        })
    ).data
}

/**
 * The preview of a candidate as WebP (300 or 500 pixels), downloaded by the server, for the crop:
 * through the API client, so a failure carries its problem code. Lists show the signed previewUrl
 * of the candidate in an img element instead.
 */
export async function fetchCandidatePreview(
    id: string,
    candidateId: string,
    size: number,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET(
            '/api/v1/artists/{id}/online-picture-candidates/{candidateId}/preview',
            { params: { path: { id, candidateId }, query: { size } }, parseAs: 'arrayBuffer' },
        )
    ).data
}

/** Takes a candidate over as the online picture, optionally cropped to a square of it. */
export async function takeOverPicture(
    id: string,
    candidateId: string,
    crop: ArtistPictureCrop | null,
): Promise<Artist | undefined> {
    return (
        await apiClient.PUT('/api/v1/artists/{id}/online-picture', {
            params: { path: { id } },
            body: { candidateId, ...(crop ? { crop } : {}) },
        })
    ).data
}

export async function getArtistPictureSettings(): Promise<ArtistPictureSettings | undefined> {
    return (await apiClient.GET('/api/v1/settings/artist-pictures')).data
}

/**
 * Changes the settings of the online lookup. A fanart.tv key is only ever sent, never read: the
 * answer only tells whether one is stored; an empty key removes it.
 */
export async function updateArtistPictureSettings(
    changes: UpdateArtistPictureSettings,
): Promise<ArtistPictureSettings | undefined> {
    return (await apiClient.PATCH('/api/v1/settings/artist-pictures', { body: changes })).data
}
