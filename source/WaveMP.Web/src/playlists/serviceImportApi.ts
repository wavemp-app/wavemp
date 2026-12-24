// Requests of the import of playlists from streaming services. The only place of the web app that
// calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/playlists/serviceImportApi')). The server reads the playlists through the official
// APIs of the services; the import itself is the same as for files (importPlaylists).

import { apiClient } from '@/api/client'
import type { PlaylistImportPreview, ServicePlaylistPage } from '@/api/generated/schema'
import type { ImportService } from './serviceImports'

/** One page of the playlists of a service. */
export interface ServicePageRequest {
    readonly offset: number
    readonly limit: number
}

/**
 * A page of the playlists of the service that can be imported. Apple Music needs the Music User
 * Token of the sign-in through MusicKit; the server neither stores nor logs it.
 */
export async function listServicePlaylists(
    service: ImportService,
    page: ServicePageRequest,
    musicUserToken?: string,
): Promise<ServicePlaylistPage | undefined> {
    if (service === 'spotify') {
        return (
            await apiClient.GET('/api/v1/me/spotify/import-playlists', {
                params: { query: { ...page } },
            })
        ).data
    }

    return (
        await apiClient.GET('/api/v1/me/apple-music/import-playlists', {
            params: {
                header: { 'Music-User-Token': musicUserToken ?? '' },
                query: { ...page },
            },
        })
    ).data
}

/** The songs of the chosen playlists of the service compared with the library; stores nothing. */
export async function previewServicePlaylists(
    service: ImportService,
    playlistIds: readonly string[],
    musicUserToken?: string,
): Promise<PlaylistImportPreview | undefined> {
    const body = { playlistIds: [...playlistIds] }
    if (service === 'spotify') {
        return (await apiClient.POST('/api/v1/me/spotify/playlist-import-previews', { body })).data
    }

    return (
        await apiClient.POST('/api/v1/me/apple-music/playlist-import-previews', {
            params: { header: { 'Music-User-Token': musicUserToken ?? '' } },
            body,
        })
    ).data
}
