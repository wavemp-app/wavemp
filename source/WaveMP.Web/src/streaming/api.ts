// Requests of the streaming services. The only place of the web app that calls the endpoints of
// Spotify and Apple Music on the server, so components and tests can replace it as a whole
// (vi.mock('@/streaming/api')). WaveMP only controls the services: no audio of them passes the
// server or the app.

import { apiClient } from '@/api/client'
import type {
    AppleMusicDeveloperToken,
    SpotifyAlbumPage,
    SpotifyAuthorization,
    SpotifyCommand,
    SpotifyConnection,
    SpotifyDevices,
    SpotifyPlayer,
    SpotifyPlaylistPage,
    SpotifyTrackPage,
    StreamingServices,
} from '@/api/generated/schema'

/** One page of a list of the account at Spotify. */
export interface PageRequest {
    readonly offset: number
    readonly limit: number
}

/** The streaming services of the profile with their state. */
export async function getStreamingServices(): Promise<StreamingServices | undefined> {
    return (await apiClient.GET('/api/v1/me/streaming-services')).data
}

/** The address at Spotify that asks the user to allow WaveMP, back to the redirect address. */
export async function getSpotifyAuthorization(
    redirectUri: string,
): Promise<SpotifyAuthorization | undefined> {
    return (
        await apiClient.GET('/api/v1/me/spotify/authorization', {
            params: { query: { redirectUri } },
        })
    ).data
}

/** Connects the account with the answer of Spotify (code and state of the redirect address). */
export async function connectSpotify(
    code: string,
    state: string,
): Promise<SpotifyConnection | undefined> {
    return (await apiClient.PUT('/api/v1/me/spotify/connection', { body: { code, state } })).data
}

export async function disconnectSpotify(): Promise<void> {
    await apiClient.DELETE('/api/v1/me/spotify/connection')
}

/** Asks Spotify for the account; the connection follows the answer. */
export async function testSpotify(): Promise<SpotifyConnection | undefined> {
    return (await apiClient.POST('/api/v1/me/spotify/connection/tests')).data
}

export async function getSpotifyPlayer(): Promise<SpotifyPlayer | undefined> {
    return (await apiClient.GET('/api/v1/me/spotify/player')).data
}

export async function getSpotifyDevices(): Promise<SpotifyDevices | undefined> {
    return (await apiClient.GET('/api/v1/me/spotify/devices')).data
}

export async function sendSpotifyCommand(command: SpotifyCommand): Promise<void> {
    await apiClient.POST('/api/v1/me/spotify/player/commands', { body: command })
}

export async function listSpotifyPlaylists(
    page: PageRequest,
): Promise<SpotifyPlaylistPage | undefined> {
    return (await apiClient.GET('/api/v1/me/spotify/playlists', { params: { query: { ...page } } }))
        .data
}

export async function listSpotifyPlaylistTracks(
    id: string,
    page: PageRequest,
): Promise<SpotifyTrackPage | undefined> {
    return (
        await apiClient.GET('/api/v1/me/spotify/playlists/{id}/tracks', {
            params: { path: { id }, query: { ...page } },
        })
    ).data
}

export async function listSpotifySavedTracks(
    page: PageRequest,
): Promise<SpotifyTrackPage | undefined> {
    return (await apiClient.GET('/api/v1/me/spotify/tracks', { params: { query: { ...page } } }))
        .data
}

export async function listSpotifySavedAlbums(
    page: PageRequest,
): Promise<SpotifyAlbumPage | undefined> {
    return (await apiClient.GET('/api/v1/me/spotify/albums', { params: { query: { ...page } } }))
        .data
}

export async function listSpotifyAlbumTracks(
    id: string,
    page: PageRequest,
): Promise<SpotifyTrackPage | undefined> {
    return (
        await apiClient.GET('/api/v1/me/spotify/albums/{id}/tracks', {
            params: { path: { id }, query: { ...page } },
        })
    ).data
}

/** A developer token of Apple Music for MusicKit on the web, signed by the server. */
export async function getAppleMusicDeveloperToken(): Promise<AppleMusicDeveloperToken | undefined> {
    return (await apiClient.GET('/api/v1/me/apple-music/developer-token')).data
}
