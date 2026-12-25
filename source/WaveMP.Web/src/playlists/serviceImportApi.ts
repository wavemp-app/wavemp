// Requests of the import of playlists from streaming services and media servers. The only place of
// the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/playlists/serviceImportApi')). The server reads the playlists through the official
// APIs of the services; the import itself is the same as for files (importPlaylists).

import { apiClient } from '@/api/client'
import type { PlaylistImportPreview, ServicePlaylistPage } from '@/api/generated/schema'
import { mediaServerKindOf } from '@/mediaServers/presentation'
import type { ImportService, ServicePageCursor } from './serviceImports'

/** One page of the playlists of a service: where it starts and how many it holds. */
export type ServicePageRequest = ServicePageCursor & { readonly limit: number }

/**
 * A page of the playlists of the service that can be imported. Apple Music needs the Music User
 * Token of the sign-in through MusicKit; the server neither stores nor logs it. YouTube pages by
 * the token of the previous page.
 */
export async function listServicePlaylists(
    service: ImportService,
    page: ServicePageRequest,
    musicUserToken?: string,
): Promise<ServicePlaylistPage | undefined> {
    const kind = mediaServerKindOf(service)
    if (kind) {
        return (
            await apiClient.GET('/api/v1/me/media-servers/{kind}/import-playlists', {
                params: {
                    path: { kind },
                    query: { offset: page.offset ?? 0, limit: page.limit },
                },
            })
        ).data
    }

    switch (service) {
        case 'spotify':
            return (
                await apiClient.GET('/api/v1/me/spotify/import-playlists', {
                    params: { query: { offset: page.offset ?? 0, limit: page.limit } },
                })
            ).data
        case 'youtube':
            return (
                await apiClient.GET('/api/v1/me/youtube/import-playlists', {
                    params: {
                        query: {
                            limit: page.limit,
                            ...(page.pageToken ? { pageToken: page.pageToken } : {}),
                        },
                    },
                })
            ).data
        default:
            return (
                await apiClient.GET('/api/v1/me/apple-music/import-playlists', {
                    params: {
                        header: { 'Music-User-Token': musicUserToken ?? '' },
                        query: { offset: page.offset ?? 0, limit: page.limit },
                    },
                })
            ).data
    }
}

/** The songs of the chosen playlists of the service compared with the library; stores nothing. */
export async function previewServicePlaylists(
    service: ImportService,
    playlistIds: readonly string[],
    musicUserToken?: string,
): Promise<PlaylistImportPreview | undefined> {
    const body = { playlistIds: [...playlistIds] }
    const kind = mediaServerKindOf(service)
    if (kind) {
        return (
            await apiClient.POST('/api/v1/me/media-servers/{kind}/playlist-import-previews', {
                params: { path: { kind } },
                body,
            })
        ).data
    }

    switch (service) {
        case 'spotify':
            return (await apiClient.POST('/api/v1/me/spotify/playlist-import-previews', { body }))
                .data
        case 'youtube':
            return (await apiClient.POST('/api/v1/me/youtube/playlist-import-previews', { body }))
                .data
        default:
            return (
                await apiClient.POST('/api/v1/me/apple-music/playlist-import-previews', {
                    params: { header: { 'Music-User-Token': musicUserToken ?? '' } },
                    body,
                })
            ).data
    }
}
