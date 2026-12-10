// Requests of the smart playlists. The only place of the web app that calls their endpoints, so
// components and tests can replace it as a whole (vi.mock('@/playlists/smartApi')).

import { apiClient, type QueryOf } from '@/api/client'
import type {
    Playlist,
    SaveSmartPlaylist,
    SmartPlaylist,
    SmartPlaylistPage,
    SmartPlaylistTemplatePage,
    TrackPage,
} from '@/api/generated/schema'

export type SmartPlaylistQuery = QueryOf<'ListMySmartPlaylists'>

const smartPlaylist = (id: string) => ({ params: { path: { id } } })

export async function listSmartPlaylists(
    query: SmartPlaylistQuery,
): Promise<SmartPlaylistPage | undefined> {
    return (await apiClient.GET('/api/v1/me/smart-playlists', { params: { query } })).data
}

export async function getSmartPlaylist(id: string): Promise<SmartPlaylist | undefined> {
    return (await apiClient.GET('/api/v1/me/smart-playlists/{id}', smartPlaylist(id))).data
}

export async function createSmartPlaylist(
    body: SaveSmartPlaylist,
): Promise<SmartPlaylist | undefined> {
    return (await apiClient.POST('/api/v1/me/smart-playlists', { body })).data
}

export async function updateSmartPlaylist(
    id: string,
    body: SaveSmartPlaylist,
): Promise<SmartPlaylist | undefined> {
    return (await apiClient.PUT('/api/v1/me/smart-playlists/{id}', { ...smartPlaylist(id), body }))
        .data
}

export async function deleteSmartPlaylist(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/smart-playlists/{id}', smartPlaylist(id))
}

/** The songs of the smart playlist as the server computes them now, in its order. */
export async function listSmartPlaylistTracks(
    id: string,
    offset: number,
    limit: number,
): Promise<TrackPage | undefined> {
    return (
        await apiClient.GET('/api/v1/me/smart-playlists/{id}/tracks', {
            params: { path: { id }, query: { offset, limit } },
        })
    ).data
}

/** Turns the smart playlist into a normal playlist with its songs of now; the smart one is gone. */
export async function convertSmartPlaylist(id: string): Promise<Playlist | undefined> {
    return (await apiClient.POST('/api/v1/me/smart-playlists/{id}/conversions', smartPlaylist(id)))
        .data
}

export async function listSmartPlaylistTemplates(
    offset: number,
    limit: number,
): Promise<SmartPlaylistTemplatePage | undefined> {
    return (
        await apiClient.GET('/api/v1/smart-playlist-templates', {
            params: { query: { offset, limit } },
        })
    ).data
}
