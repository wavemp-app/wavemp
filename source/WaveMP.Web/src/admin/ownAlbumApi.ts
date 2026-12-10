// Requests of the own albums (admins only): the albums, their songs in their order and their
// covers. The only place of the web app that calls these endpoints, so components and tests can
// replace it as a whole (vi.mock('@/admin/ownAlbumApi')).

import { apiClient, type QueryOf } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type {
    CreateOwnAlbum,
    OwnAlbum,
    OwnAlbumPage,
    OwnAlbumTrackPage,
    UpdateOwnAlbum,
} from '@/api/generated/schema'

export type OwnAlbumQuery = QueryOf<'ListOwnAlbums'>

/** Most songs an own album holds (the API checks it as well). */
export const maxOwnAlbumTracks = 1000

const ownAlbum = (id: string) => ({ params: { path: { id } } })

export async function listOwnAlbums(query: OwnAlbumQuery): Promise<OwnAlbumPage | undefined> {
    return (await apiClient.GET('/api/v1/own-albums', { params: { query } })).data
}

export async function getOwnAlbum(id: string): Promise<OwnAlbum | undefined> {
    return (await apiClient.GET('/api/v1/own-albums/{id}', ownAlbum(id))).data
}

/** Creates an own album without songs; no file changes. */
export async function createOwnAlbum(album: CreateOwnAlbum): Promise<OwnAlbum | undefined> {
    return (await apiClient.POST('/api/v1/own-albums', { body: album })).data
}

/** Changes the values of an own album; no file changes until it is applied. */
export async function updateOwnAlbum(
    id: string,
    changes: UpdateOwnAlbum,
): Promise<OwnAlbum | undefined> {
    return (await apiClient.PATCH('/api/v1/own-albums/{id}', { ...ownAlbum(id), body: changes }))
        .data
}

/** Deletes the definition of an own album; its files and tags stay as they are. */
export async function deleteOwnAlbum(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/own-albums/{id}', ownAlbum(id))
}

/** The songs of an own album by position, then the songs taken out since the last apply. */
export async function listOwnAlbumTracks(
    id: string,
    offset: number,
    limit: number,
): Promise<OwnAlbumTrackPage | undefined> {
    return (
        await apiClient.GET('/api/v1/own-albums/{id}/tracks', {
            params: { path: { id }, query: { offset, limit } },
        })
    ).data
}

/** Replaces the songs of an own album with these, in this order. */
export async function setOwnAlbumTracks(
    id: string,
    trackIds: readonly string[],
): Promise<OwnAlbum | undefined> {
    return (
        await apiClient.PUT('/api/v1/own-albums/{id}/tracks', {
            ...ownAlbum(id),
            body: { trackIds: [...trackIds] },
        })
    ).data
}

/** Adds songs to the end of an own album. */
export async function addOwnAlbumTracks(
    id: string,
    trackIds: readonly string[],
): Promise<OwnAlbum | undefined> {
    return (
        await apiClient.POST('/api/v1/own-albums/{id}/tracks', {
            ...ownAlbum(id),
            body: { trackIds: [...trackIds] },
        })
    ).data
}

/** The cover the admin uploaded for an own album, as it was uploaded. */
export async function fetchOwnAlbumCover(id: string): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/own-albums/{id}/cover', {
            ...ownAlbum(id),
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** Uploads a JPEG, PNG or WebP picture as the cover of an own album. */
export async function uploadOwnAlbumCover(
    id: string,
    picture: ArrayBuffer,
    contentType: string,
): Promise<OwnAlbum | undefined> {
    return (
        await apiClient.PUT('/api/v1/own-albums/{id}/cover', {
            ...ownAlbum(id),
            ...fileBody(picture, contentType),
        })
    ).data
}

export async function deleteOwnAlbumCover(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/own-albums/{id}/cover', ownAlbum(id))
}
