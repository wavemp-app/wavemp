// Requests of the media servers of the profile (Plex, Jellyfin, Emby, Subsonic). The only place of
// the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/mediaServers/api')). The server signs in at the media server and stores the address
// and the credentials encrypted; it never sends them back.

import { apiClient } from '@/api/client'
import type {
    MediaServer,
    MediaServerKind,
    MediaServers,
    MediaServerStatistics,
} from '@/api/generated/schema'

/** What the user enters to connect a server; the user name is ignored for Plex. */
export interface MediaServerLogin {
    readonly address: string
    readonly userName?: string
    readonly secret: string
}

/** What an import of the statistics takes over. */
export interface MediaServerStatisticsParts {
    readonly ratings: boolean
    readonly playCounts: boolean
}

/** The connection of the profile to every kind of media server. */
export async function listMediaServers(): Promise<MediaServers | undefined> {
    return (await apiClient.GET('/api/v1/me/media-servers')).data
}

/** Connects the server of the kind, or replaces its connection. */
export async function connectMediaServer(
    kind: MediaServerKind,
    login: MediaServerLogin,
): Promise<MediaServer | undefined> {
    return (
        await apiClient.PUT('/api/v1/me/media-servers/{kind}', {
            params: { path: { kind } },
            body: {
                address: login.address,
                userName: kind === 'Plex' ? null : (login.userName ?? null),
                secret: login.secret,
            },
        })
    ).data
}

/** Asks the server whether it still accepts the connection; the connection follows the answer. */
export async function testMediaServer(kind: MediaServerKind): Promise<MediaServer | undefined> {
    return (
        await apiClient.POST('/api/v1/me/media-servers/{kind}/tests', {
            params: { path: { kind } },
        })
    ).data
}

/** Disconnects the server and deletes its stored address and credentials. */
export async function disconnectMediaServer(kind: MediaServerKind): Promise<void> {
    await apiClient.DELETE('/api/v1/me/media-servers/{kind}', { params: { path: { kind } } })
}

/** Takes over the ratings and plays of the songs of the playlists. */
export async function importMediaServerStatistics(
    kind: MediaServerKind,
    playlistIds: readonly string[],
    parts: MediaServerStatisticsParts,
): Promise<MediaServerStatistics | undefined> {
    return (
        await apiClient.POST('/api/v1/me/media-servers/{kind}/statistics-imports', {
            params: { path: { kind } },
            body: { playlistIds: [...playlistIds], ...parts },
        })
    ).data
}
