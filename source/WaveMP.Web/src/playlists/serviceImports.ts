// Logic of the import of playlists from streaming services: which services the profile can import
// from, how a playlist of a service is shown and picked, and the messages of failures. The server
// lists the playlists and reads their songs; the web app only shows them and passes the choice on.

import type { ServicePlaylist, StreamingServices } from '@/api/generated/schema'
import { spotifyConnectionState } from '@/streaming/presentation'

/** A service playlists are imported from. */
export type ImportService = 'spotify' | 'apple-music'

/** Playlists of a service per page. */
export const servicePageSize: Record<ImportService, number> = {
    spotify: 50,
    'apple-music': 100,
}

/**
 * The services the profile can import from: Spotify once its account is connected, Apple Music
 * once the server has a MusicKit key (the user signs in when importing).
 */
export function importServicesOf(services: StreamingServices | null | undefined): ImportService[] {
    const result: ImportService[] = []
    if (spotifyConnectionState(services?.spotify) === 'connected') {
        result.push('spotify')
    }

    if (services?.appleMusic?.available === true) {
        result.push('apple-music')
    }

    return result
}

/** Message key of the name of a service, e.g. in "From Spotify". */
export function serviceNameKey(service: ImportService): string {
    return service === 'spotify'
        ? 'playlistImport.services.spotify'
        : 'playlistImport.services.appleMusic'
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
        case 'playlist.import_empty':
            return 'playlistImport.serviceErrors.empty'
        case 'playlist.import_too_large':
            return 'playlistImport.serviceErrors.tooLarge'
        default:
            return 'playlistImport.serviceErrors.unavailable'
    }
}
