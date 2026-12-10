// Requests of the playlists. The only place of the web app that calls the playlist endpoints, so
// components and tests can replace it as a whole (vi.mock('@/playlists/api')).

import { apiClient, type QueryOf } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type {
    AddedPlaylistEntries,
    Playlist,
    PlaylistEntry,
    PlaylistEntryPage,
    PlaylistPage,
    RecentlyPlayedTrackPage,
} from '@/api/generated/schema'
import type { CoverSize } from '@/library/covers'

export type PlaylistQuery = QueryOf<'ListMyPlaylists'>

const playlist = (id: string) => ({ params: { path: { id } } })

export async function listPlaylists(query: PlaylistQuery): Promise<PlaylistPage | undefined> {
    return (await apiClient.GET('/api/v1/me/playlists', { params: { query } })).data
}

export async function getPlaylist(id: string): Promise<Playlist | undefined> {
    return (await apiClient.GET('/api/v1/me/playlists/{id}', playlist(id))).data
}

export async function createPlaylist(
    name: string,
    trackIds: readonly string[] = [],
): Promise<Playlist | undefined> {
    return (
        await apiClient.POST('/api/v1/me/playlists', { body: { name, trackIds: [...trackIds] } })
    ).data
}

export async function renamePlaylist(id: string, name: string): Promise<Playlist | undefined> {
    return (await apiClient.PATCH('/api/v1/me/playlists/{id}', { ...playlist(id), body: { name } }))
        .data
}

export async function deletePlaylist(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playlists/{id}', playlist(id))
}

export async function listPlaylistEntries(
    id: string,
    offset: number,
    limit: number,
): Promise<PlaylistEntryPage | undefined> {
    return (
        await apiClient.GET('/api/v1/me/playlists/{id}/tracks', {
            params: { path: { id }, query: { offset, limit } },
        })
    ).data
}

/** Adds tracks at the position (from 0), or at the end without one. */
export async function addPlaylistEntries(
    id: string,
    trackIds: readonly string[],
    position?: number,
): Promise<AddedPlaylistEntries | undefined> {
    return (
        await apiClient.POST('/api/v1/me/playlists/{id}/tracks', {
            ...playlist(id),
            body: { trackIds: [...trackIds], position },
        })
    ).data
}

export async function movePlaylistEntry(
    id: string,
    entryId: string,
    position: number,
): Promise<PlaylistEntry | undefined> {
    return (
        await apiClient.PATCH('/api/v1/me/playlists/{id}/tracks/{entryId}', {
            params: { path: { id, entryId } },
            body: { position },
        })
    ).data
}

export async function removePlaylistEntry(id: string, entryId: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playlists/{id}/tracks/{entryId}', {
        params: { path: { id, entryId } },
    })
}

/** The own cover of a playlist as square WebP; the API rounds the size up to 96, 300 or 1000. */
export async function fetchPlaylistCover(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/me/playlists/{id}/cover', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** Uploads a JPEG, PNG or WebP picture as own cover; the server crops it to a square. */
export async function uploadPlaylistCover(
    id: string,
    picture: ArrayBuffer,
    contentType: string,
): Promise<Playlist | undefined> {
    return (
        await apiClient.PUT('/api/v1/me/playlists/{id}/cover', {
            ...playlist(id),
            ...fileBody(picture, contentType),
        })
    ).data
}

export async function deletePlaylistCover(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playlists/{id}/cover', playlist(id))
}

export async function listRecentlyPlayed(
    offset: number,
    limit: number,
): Promise<RecentlyPlayedTrackPage | undefined> {
    return (
        await apiClient.GET('/api/v1/me/recently-played', {
            params: { query: { offset, limit } },
        })
    ).data
}
