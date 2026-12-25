// How the web app shows the YouTube connection of the profile: tokens for data-state, the keys of
// the messages and the rules of Google for redirect addresses. Pure data and functions only.

import type { YouTubeConnection } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

/** Route Google sends the browser back to after the user allowed WaveMP. */
export const youTubeCallbackRoute = 'settings-streaming-youtube'

/** Page of the Google account where the access of apps is removed. */
export const googleConnectionsUrl = 'https://myaccount.google.com/connections'

/** State of the YouTube connection for data-state. */
export type YouTubeConnectionState =
    'not-configured' | 'not-connected' | 'connected' | 'authorization-failed'

export function youTubeConnectionState(
    connection: YouTubeConnection | null | undefined,
): YouTubeConnectionState {
    switch (connection?.status) {
        case 'Connected':
            return 'connected'
        case 'AuthorizationFailed':
            return 'authorization-failed'
        case 'NotConnected':
            return 'not-connected'
        default:
            return 'not-configured'
    }
}

/** Key of the badge of a connection state. */
export function youTubeConnectionStateKey(state: YouTubeConnectionState): string {
    switch (state) {
        case 'connected':
            return 'streaming.states.connected'
        case 'authorization-failed':
            return 'streaming.states.authorizationFailed'
        case 'not-connected':
            return 'streaming.states.notConnected'
        default:
            return 'youtube.notConfigured'
    }
}

/** The redirect address of this installation: the callback route at the address of the app. */
export function youTubeRedirectUri(callbackPath: string, origin: string): string {
    return new URL(callbackPath, origin).toString()
}

const loopbackHosts = new Set(['localhost', '127.0.0.1', '[::1]'])

/**
 * Whether Google accepts the address as redirect address of a web client: HTTPS with a domain name
 * (no IP address, and a top-level domain of the public suffix list, which the server cannot check
 * here), or HTTP and HTTPS on localhost and the loopback addresses.
 */
export function isAcceptedGoogleRedirectUri(uri: string): boolean {
    try {
        const url = new URL(uri)
        if (url.protocol !== 'https:' && url.protocol !== 'http:') {
            return false
        }

        if (loopbackHosts.has(url.hostname)) {
            return true
        }

        const ipAddress =
            /^\d{1,3}(\.\d{1,3}){3}$/.test(url.hostname) || url.hostname.startsWith('[')
        return url.protocol === 'https:' && !ipAddress && url.hostname.includes('.')
    } catch {
        return false
    }
}

/** Message key of a failed request of the connection, by its problem code. */
export function youTubeErrorKey(error: unknown): string {
    switch (problemCodeOf(error)) {
        case 'streaming.not_configured':
            return 'youtube.errors.notConfigured'
        case 'streaming.authorization_failed':
            return 'youtube.authorizationFailedHint'
        case 'streaming.authorization_invalid':
            return 'youtube.errors.authorizationInvalid'
        case 'streaming.authorization_rejected':
            return 'youtube.errors.authorizationRejected'
        case 'streaming.rate_limited':
            return 'playlistImport.serviceErrors.rateLimited'
        default:
            return 'youtube.errors.unavailable'
    }
}
