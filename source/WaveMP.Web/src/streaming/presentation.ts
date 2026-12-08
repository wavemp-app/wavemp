// How the web app shows the streaming services: tokens for data-item and data-state, the keys of
// the messages and the state of the transport bar while a service plays. Pure data and functions
// only. WaveMP is a remote control for these services: their audio never passes WaveMP.

import {
    ProblemCodeObject,
    SpotifyConnectionStatusObject,
    type SpotifyAlbum,
    type SpotifyConnection,
    type SpotifyDevice,
    type SpotifyPlayer,
    type SpotifyPlaylist,
    type SpotifyTrack,
} from '@/api/generated/models'
import { problemCodeOf, retryAfterSecondsOf } from '@/api/problems'
import type { PlaybackState } from '@/components/shell/transport'
import type { IconSlotName } from '@/themes/iconSlots'

/** A streaming service as the route and data-item name it. */
export type StreamingServiceId = 'spotify' | 'apple-music'

export interface StreamingServicePresentation {
    readonly id: StreamingServiceId
    /** Key of the name of the service. */
    readonly nameKey: string
    readonly icon: IconSlotName
}

/** The services in the order of the app. */
export const streamingServices: readonly StreamingServicePresentation[] = [
    { id: 'spotify', nameKey: 'streaming.services.spotify', icon: 'tree-streaming-service' },
    { id: 'apple-music', nameKey: 'streaming.services.appleMusic', icon: 'tree-streaming-service' },
]

/** Route of the page of a streaming service (param service). */
export const streamingRoute = 'streaming'

/** Route Spotify sends the browser back to after the user allowed WaveMP. */
export const spotifyCallbackRoute = 'settings-streaming-spotify'

/** Route pattern of the services, e.g. "spotify|apple-music". */
export const streamingServicePattern = streamingServices.map((service) => service.id).join('|')

export function isStreamingServiceId(value: unknown): value is StreamingServiceId {
    return streamingServices.some((service) => service.id === value)
}

export function streamingServicePresentation(id: StreamingServiceId): StreamingServicePresentation {
    return streamingServices.find((service) => service.id === id)!
}

/** Page of the account of Spotify where the access of apps is removed. */
export const spotifyAppsUrl = 'https://www.spotify.com/account/apps/'

/** Script of MusicKit on the web, from the servers of Apple. */
export const musicKitScriptUrl = 'https://js-cdn.music.apple.com/musickit/v3/musickit.js'

/** State of the Spotify connection for data-state. */
export type SpotifyConnectionState =
    'not-configured' | 'not-connected' | 'connected' | 'authorization-failed'

export function spotifyConnectionState(
    connection: SpotifyConnection | null | undefined,
): SpotifyConnectionState {
    switch (connection?.status) {
        case SpotifyConnectionStatusObject.Connected:
            return 'connected'
        case SpotifyConnectionStatusObject.AuthorizationFailed:
            return 'authorization-failed'
        case SpotifyConnectionStatusObject.NotConnected:
            return 'not-connected'
        default:
            return 'not-configured'
    }
}

/** Key of the badge of a connection state. */
export function spotifyConnectionStateKey(state: SpotifyConnectionState): string {
    switch (state) {
        case 'connected':
            return 'streaming.states.connected'
        case 'authorization-failed':
            return 'streaming.states.authorizationFailed'
        case 'not-connected':
            return 'streaming.states.notConnected'
        default:
            return 'streaming.states.notConfigured'
    }
}

/** Key of the message of a failed request to a streaming service, by its problem code. */
export function streamingErrorKey(error: unknown): string {
    switch (problemCodeOf(error)) {
        case ProblemCodeObject.StreamingNot_configured:
            return 'streaming.errors.notConfigured'
        case ProblemCodeObject.StreamingNot_connected:
            return 'streaming.errors.notConnected'
        case ProblemCodeObject.StreamingAuthorization_failed:
            return 'streaming.errors.authorizationFailed'
        case ProblemCodeObject.StreamingAuthorization_invalid:
            return 'streaming.errors.authorizationInvalid'
        case ProblemCodeObject.StreamingAuthorization_rejected:
            return 'streaming.errors.authorizationRejected'
        case ProblemCodeObject.StreamingPremium_required:
            return 'streaming.errors.premiumRequired'
        case ProblemCodeObject.StreamingNo_active_device:
            return 'streaming.errors.noActiveDevice'
        case ProblemCodeObject.StreamingItem_not_found:
            return 'streaming.errors.notFound'
        case ProblemCodeObject.StreamingRestricted:
            return 'streaming.errors.restricted'
        case ProblemCodeObject.StreamingRate_limited:
            return 'streaming.errors.rateLimited'
        default:
            return 'streaming.errors.unavailable'
    }
}

/** Seconds to wait after a request Spotify limited; undefined for other errors. */
export function streamingRetryAfter(error: unknown): number | undefined {
    return problemCodeOf(error) === ProblemCodeObject.StreamingRate_limited
        ? (retryAfterSecondsOf(error) ?? 30)
        : undefined
}

/** What plays at a streaming service, as the transport bar and the remote of the page show it. */
export interface StreamingNowPlaying {
    readonly playback: PlaybackState
    readonly title?: string
    readonly artist?: string
    readonly album?: string
    /** Artwork from the servers of the service; undefined without one. */
    readonly artworkUrl?: string
    readonly thumbnailUrl?: string
    /** Position and length in seconds. */
    readonly position: number
    readonly duration: number
    /** Name of the device that plays, e.g. "Kitchen"; undefined in this browser (Apple Music). */
    readonly device?: string
    /** Volume between 0 and 1; undefined if the device cannot change it. */
    readonly volume?: number
    /** Address of the song at the service, to open it there. */
    readonly externalUrl?: string
}

/** Nothing plays. */
export const nothingPlaying: StreamingNowPlaying = { playback: 'idle', position: 0, duration: 0 }

/** Artists of a song as one text, in the order of the service. */
export function artistsText(artists: readonly (string | null)[] | null | undefined): string {
    return (artists ?? []).filter((name): name is string => !!name).join(', ')
}

/**
 * The playback at Spotify as WaveMP shows it, with the position moved on by the time since the
 * answer while it plays (the app asks Spotify only every few seconds).
 */
export function spotifyNowPlaying(
    player: SpotifyPlayer | null | undefined,
    elapsedMilliseconds = 0,
): StreamingNowPlaying {
    const track = player?.track
    if (!player?.isActive || !track) {
        return nothingPlaying
    }

    const duration = Math.max(0, track.durationMilliseconds ?? 0)
    const playing = player.isPlaying === true
    const position = Math.min(
        duration,
        Math.max(0, (player.positionMilliseconds ?? 0) + (playing ? elapsedMilliseconds : 0)),
    )
    return {
        playback: playing ? 'playing' : 'paused',
        title: track.name ?? undefined,
        artist: artistsText(track.artists),
        album: track.album ?? undefined,
        artworkUrl: track.image?.url ?? undefined,
        thumbnailUrl: track.image?.thumbnailUrl ?? undefined,
        position: position / 1000,
        duration: duration / 1000,
        device: player.device?.name ?? undefined,
        volume: volumeOf(player.device),
        externalUrl: track.externalUrl ?? undefined,
    }
}

function volumeOf(device: SpotifyDevice | null | undefined): number | undefined {
    return device?.supportsVolume && typeof device.volumePercent === 'number'
        ? Math.min(1, Math.max(0, device.volumePercent / 100))
        : undefined
}

/** data-state of a device: active, restricted. */
export function spotifyDeviceTokens(device: SpotifyDevice): string | undefined {
    const tokens = [
        ...(device.isActive ? ['active'] : []),
        ...(device.isRestricted ? ['restricted'] : []),
    ]
    return tokens.length > 0 ? tokens.join(' ') : undefined
}

/** The lists of the account at Spotify that the page shows. */
export type SpotifyCollection = 'playlists' | 'tracks' | 'albums'

export const spotifyCollections: readonly SpotifyCollection[] = ['playlists', 'tracks', 'albums']

/** The address Spotify sends the browser back to, from the address of the callback page. */
export function spotifyRedirectUri(callbackPath: string, origin: string): string {
    return new URL(callbackPath, origin).toString()
}

/**
 * Whether Spotify accepts the address as redirect address: HTTPS, or HTTP on the loopback address
 * 127.0.0.1 or [::1] (Spotify accepts no "localhost" and no other HTTP addresses).
 */
export function isAcceptedRedirectUri(uri: string): boolean {
    try {
        const url = new URL(uri)
        return (
            url.protocol === 'https:' ||
            (url.protocol === 'http:' && (url.hostname === '127.0.0.1' || url.hostname === '[::1]'))
        )
    } catch {
        return false
    }
}

/** A row of a list of a streaming service: a playlist, an album or a song. */
export interface StreamingRow {
    readonly kind: 'playlist' | 'album' | 'track'
    readonly id: string
    /** Address of the item at the service, which a play command takes. */
    readonly uri: string
    readonly title: string
    /** Artists, owner or the number of songs, already as text; empty without one. */
    readonly detail: string
    readonly thumbnailUrl?: string
    /** Whether the service can play it here, e.g. false for songs that are not available. */
    readonly playable: boolean
    /** Length of a song in seconds. */
    readonly duration?: number
    readonly externalUrl?: string
}

/** The texts a row needs from the messages, so the function stays free of i18n. */
export interface StreamingRowTexts {
    /** E.g. "12 songs". */
    songs(count: number): string
    /** E.g. "by Ana". */
    owner(name: string): string
}

export function spotifyPlaylistRow(
    playlist: SpotifyPlaylist,
    texts: StreamingRowTexts,
): StreamingRow | null {
    if (!playlist.id || !playlist.uri) {
        return null
    }

    return {
        kind: 'playlist',
        id: playlist.id,
        uri: playlist.uri,
        title: playlist.name ?? '',
        detail: [
            ...(playlist.owner ? [texts.owner(playlist.owner)] : []),
            texts.songs(playlist.trackCount ?? 0),
        ].join(', '),
        thumbnailUrl: playlist.image?.thumbnailUrl ?? playlist.image?.url ?? undefined,
        playable: true,
        externalUrl: playlist.externalUrl ?? undefined,
    }
}

export function spotifyAlbumRow(
    album: SpotifyAlbum,
    texts: StreamingRowTexts,
): StreamingRow | null {
    if (!album.id || !album.uri) {
        return null
    }

    return {
        kind: 'album',
        id: album.id,
        uri: album.uri,
        title: album.name ?? '',
        detail: [
            artistsText(album.artists),
            ...(album.year ? [String(album.year)] : []),
            texts.songs(album.trackCount ?? 0),
        ]
            .filter((part) => part !== '')
            .join(', '),
        thumbnailUrl: album.image?.thumbnailUrl ?? album.image?.url ?? undefined,
        playable: true,
        externalUrl: album.externalUrl ?? undefined,
    }
}

export function spotifyTrackRow(track: SpotifyTrack): StreamingRow | null {
    if (!track.id || !track.uri) {
        return null
    }

    return {
        kind: 'track',
        id: track.id,
        uri: track.uri,
        title: track.name ?? '',
        detail: [artistsText(track.artists), track.album ?? '']
            .filter((part) => part !== '')
            .join(', '),
        thumbnailUrl: track.image?.thumbnailUrl ?? track.image?.url ?? undefined,
        playable: track.isPlayable !== false,
        duration: Math.max(0, track.durationMilliseconds ?? 0) / 1000,
        externalUrl: track.externalUrl ?? undefined,
    }
}

/** Number of rows a page of a list of a streaming service asks for (Spotify allows up to 50). */
export const streamingPageSize = 50
