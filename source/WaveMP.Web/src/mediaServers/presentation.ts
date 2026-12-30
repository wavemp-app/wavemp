// How the web app shows the media servers of the profile: tokens for data-*, the keys of the
// messages and which fields a kind of server needs. Pure data and functions only.

import type { MediaServer, MediaServerKind } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

/** The kinds in the order of the settings. */
export const mediaServerKinds: readonly MediaServerKind[] = ['Plex', 'Jellyfin', 'Emby', 'Subsonic']

/** A media server as service of the import of playlists, also its data-item token. */
export type MediaServerService = 'plex' | 'jellyfin' | 'emby' | 'subsonic'

const services: Readonly<Record<MediaServerKind, MediaServerService>> = {
    Plex: 'plex',
    Jellyfin: 'jellyfin',
    Emby: 'emby',
    Subsonic: 'subsonic',
}

export function mediaServerServiceOf(kind: MediaServerKind): MediaServerService {
    return services[kind]
}

/** The kind of a service of the import; undefined for streaming services. */
export function mediaServerKindOf(service: string): MediaServerKind | undefined {
    return mediaServerKinds.find((kind) => services[kind] === service)
}

/** State of a connection for data-state. */
export type MediaServerConnectionState = 'not-connected' | 'connected' | 'authorization-failed'

export function mediaServerConnectionState(
    server: Pick<MediaServer, 'status'> | null | undefined,
): MediaServerConnectionState {
    switch (server?.status) {
        case 'Connected':
            return 'connected'
        case 'AuthorizationFailed':
            return 'authorization-failed'
        default:
            return 'not-connected'
    }
}

/** Key of the badge of a connection state. */
export function mediaServerStateKey(state: MediaServerConnectionState): string {
    switch (state) {
        case 'connected':
            return 'streaming.states.connected'
        case 'authorization-failed':
            return 'streaming.states.authorizationFailed'
        default:
            return 'streaming.states.notConnected'
    }
}

/** Message key of the name of the kind, e.g. "Navidrome (Subsonic)". */
export function mediaServerNameKey(kind: MediaServerKind): string {
    return `mediaServers.kinds.${services[kind]}.name`
}

/** Whether the server needs the name of the user whose playlists are read (all but Plex). */
export function needsUserName(kind: MediaServerKind): boolean {
    return kind !== 'Plex'
}

/** Message keys of the form of a kind: hint, label of the secret and example address. */
export function mediaServerFormKeys(kind: MediaServerKind): {
    readonly hint: string
    readonly secret: string
    readonly address: string
} {
    const service = services[kind]
    return {
        hint: `mediaServers.kinds.${service}.hint`,
        secret: `mediaServers.kinds.${service}.secret`,
        address: `mediaServers.kinds.${service}.address`,
    }
}

/** The field of the form a failed connection belongs to. */
export type MediaServerField = 'address' | 'userName' | 'secret'

/** Message key of a failed request of a connection, by its problem code. */
export function mediaServerErrorKey(error: unknown): string {
    switch (problemCodeOf(error)) {
        case 'streaming.credentials_rejected':
            return 'mediaServers.errors.credentialsRejected'
        case 'streaming.user_not_found':
            return 'mediaServers.errors.userNotFound'
        case 'streaming.sign_in_unsupported':
            return 'mediaServers.errors.signInUnsupported'
        case 'streaming.server_unreachable':
            return 'mediaServers.errors.unreachable'
        case 'streaming.not_connected':
            return 'mediaServers.errors.notConnected'
        case 'streaming.rate_limited':
            return 'mediaServers.errors.rateLimited'
        case 'request.too_many_requests':
            return 'mediaServers.errors.tooManyAttempts'
        case 'request.invalid':
            return 'mediaServers.errors.invalid'
        default:
            return 'mediaServers.errors.unavailable'
    }
}

/** The field a failed connection points to, for the focus and aria-invalid; undefined for none. */
export function mediaServerErrorField(error: unknown): MediaServerField | undefined {
    switch (problemCodeOf(error)) {
        case 'streaming.credentials_rejected':
        case 'streaming.sign_in_unsupported':
            return 'secret'
        case 'streaming.user_not_found':
            return 'userName'
        case 'streaming.server_unreachable':
            return 'address'
        default:
            return undefined
    }
}
