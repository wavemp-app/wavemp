// Logic of the import of playlists from streaming services and media servers: which services the
// profile can import from, how a playlist of a service is shown and picked, and the messages of
// failures. The server lists the playlists and reads their songs; the web app only shows them and
// passes the choice on.

import type {
    MediaServer,
    ServicePlaylist,
    ServicePlaylistPage,
    StreamingServices,
    YouTubeConnection,
} from '@/api/generated/schema'
import {
    mediaServerConnectionState,
    mediaServerKindOf,
    mediaServerNameKey,
    mediaServerServiceOf,
    type MediaServerService,
} from '@/mediaServers/presentation'
import { spotifyConnectionState } from '@/streaming/presentation'
import { youTubeConnectionState } from '@/youtube/presentation'

/** A streaming service or media server playlists are imported from. */
export type ImportService = 'spotify' | 'apple-music' | 'youtube' | MediaServerService

/** Playlists of a service per page. */
export const servicePageSize: Record<ImportService, number> = {
    spotify: 50,
    'apple-music': 100,
    youtube: 50,
    plex: 100,
    jellyfin: 100,
    emby: 100,
    subsonic: 100,
}

/**
 * Where the next page of playlists starts: Spotify, Apple Music and the media servers page by
 * offset, YouTube by the token of the previous page.
 */
export type ServicePageCursor =
    | { readonly offset: number; readonly pageToken?: undefined }
    | { readonly pageToken: string; readonly offset?: undefined }

/** The first page of every service. */
export const firstServicePage: ServicePageCursor = { offset: 0 }

/** The cursor of the page after this one; null on the last page. */
export function nextServicePage(
    page: Pick<ServicePlaylistPage, 'nextOffset' | 'nextPageToken'> | null | undefined,
): ServicePageCursor | null {
    if (page?.nextPageToken) {
        return { pageToken: page.nextPageToken }
    }

    return typeof page?.nextOffset === 'number' ? { offset: page.nextOffset } : null
}

/**
 * The services the profile can import from: Spotify once its account is connected, Apple Music
 * once the server has a MusicKit key (the user signs in when importing), YouTube Music once the
 * Google account of the profile is connected, and every connected media server in the order of the
 * server.
 */
export function importServicesOf(
    services: StreamingServices | null | undefined,
    youTube?: YouTubeConnection | null,
    mediaServers: readonly MediaServer[] = [],
): ImportService[] {
    const result: ImportService[] = []
    if (spotifyConnectionState(services?.spotify) === 'connected') {
        result.push('spotify')
    }

    if (services?.appleMusic?.available === true) {
        result.push('apple-music')
    }

    if (youTubeConnectionState(youTube) === 'connected') {
        result.push('youtube')
    }

    for (const server of mediaServers) {
        if (mediaServerConnectionState(server) === 'connected') {
            result.push(mediaServerServiceOf(server.kind))
        }
    }

    return result
}

/** Message key of the name of a service, e.g. in "From Spotify". */
export function serviceNameKey(service: ImportService): string {
    const kind = mediaServerKindOf(service)
    if (kind) {
        return mediaServerNameKey(kind)
    }

    switch (service) {
        case 'spotify':
            return 'playlistImport.services.spotify'
        case 'youtube':
            return 'playlistImport.services.youTubeMusic'
        default:
            return 'playlistImport.services.appleMusic'
    }
}

/** Message key of the name of the saved songs of a service, which have no name of their own. */
export function likedSongsNameKey(service: ImportService): string {
    return service === 'youtube' ? 'playlistImport.likedMusic' : 'playlistImport.likedSongs'
}

/** Whether a playlist is the saved songs of the account, which has no name of its own. */
export function isLikedSongs(playlist: Pick<ServicePlaylist, 'kind'>): boolean {
    return playlist.kind === 'LikedSongs'
}

/** The state of a playlist in the list, as data-state of its row. */
export type ServicePlaylistState = 'chosen' | 'available' | 'unavailable'

export function servicePlaylistStateOf(
    playlist: ServicePlaylist,
    chosen: ReadonlySet<string>,
): ServicePlaylistState {
    if (!playlist.canImport) {
        return 'unavailable'
    }

    return chosen.has(playlist.id) ? 'chosen' : 'available'
}

/** The playlists that can be picked, in their order, by id; a later page never repeats one. */
export function mergePages(
    loaded: readonly ServicePlaylist[],
    page: readonly ServicePlaylist[],
): ServicePlaylist[] {
    const known = new Set(loaded.map((playlist) => playlist.id))
    return [...loaded, ...page.filter((playlist) => !known.has(playlist.id))]
}

/** Message key of a request to a service that failed, by its problem code. */
export function serviceImportFailureKey(code: string | null | undefined): string {
    switch (code) {
        case 'streaming.not_configured':
        case 'streaming.not_connected':
            return 'playlistImport.serviceErrors.notSetUp'
        case 'streaming.authorization_failed':
            return 'playlistImport.serviceErrors.signIn'
        case 'streaming.restricted':
            return 'playlistImport.serviceErrors.restricted'
        case 'streaming.item_not_found':
            return 'playlistImport.serviceErrors.notFound'
        case 'streaming.rate_limited':
            return 'playlistImport.serviceErrors.rateLimited'
        case 'request.too_many_requests':
            return 'playlistImport.serviceErrors.previewRunning'
        case 'playlist.import_empty':
            return 'playlistImport.serviceErrors.empty'
        case 'playlist.import_too_large':
            return 'playlistImport.serviceErrors.tooLarge'
        default:
            return 'playlistImport.serviceErrors.unavailable'
    }
}
