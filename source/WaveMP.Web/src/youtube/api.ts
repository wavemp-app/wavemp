// Requests of the YouTube connection of the profile. The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/youtube/api')). The
// connection only reads the playlists of the account for their import; WaveMP never plays YouTube.

import { apiClient } from '@/api/client'
import type { YouTubeAuthorization, YouTubeConnection } from '@/api/generated/schema'

/** The YouTube connection of the profile and whether the server has an OAuth client of Google. */
export async function getYouTubeConnection(): Promise<YouTubeConnection | undefined> {
    return (await apiClient.GET('/api/v1/me/youtube/connection')).data
}

/** The address at Google that asks the user to allow WaveMP, back to the redirect address. */
export async function getYouTubeAuthorization(
    redirectUri: string,
): Promise<YouTubeAuthorization | undefined> {
    return (
        await apiClient.GET('/api/v1/me/youtube/authorization', {
            params: { query: { redirectUri } },
        })
    ).data
}

/** Connects the account with the answer of Google (code and state of the redirect address). */
export async function connectYouTube(
    code: string,
    state: string,
): Promise<YouTubeConnection | undefined> {
    return (await apiClient.PUT('/api/v1/me/youtube/connection', { body: { code, state } })).data
}

/** Disconnects the account; the server also revokes the access at Google. */
export async function disconnectYouTube(): Promise<void> {
    await apiClient.DELETE('/api/v1/me/youtube/connection')
}

/** Asks YouTube for the channel of the account; the connection follows the answer. */
export async function testYouTube(): Promise<YouTubeConnection | undefined> {
    return (await apiClient.POST('/api/v1/me/youtube/connection/tests')).data
}
