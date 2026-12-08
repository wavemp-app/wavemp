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
} from '@/api/generated/models'

/** One page of a list of the account at Spotify. */
export interface PageRequest {
    readonly offset: number
    readonly limit: number
}

/** The streaming services of the profile with their state. */
export function getStreamingServices(): Promise<StreamingServices | undefined> {
    return apiClient.api.v1.me.streamingServices.get()
}

/** The address at Spotify that asks the user to allow WaveMP, back to the redirect address. */
export function getSpotifyAuthorization(
    redirectUri: string,
): Promise<SpotifyAuthorization | undefined> {
    return apiClient.api.v1.me.spotify.authorization.get({ queryParameters: { redirectUri } })
}

/** Connects the account with the answer of Spotify (code and state of the redirect address). */
export function connectSpotify(
    code: string,
    state: string,
): Promise<SpotifyConnection | undefined> {
    return apiClient.api.v1.me.spotify.connection.put({ code, state })
}

export async function disconnectSpotify(): Promise<void> {
    await apiClient.api.v1.me.spotify.connection.delete()
}

/** Asks Spotify for the account; the connection follows the answer. */
export function testSpotify(): Promise<SpotifyConnection | undefined> {
    return apiClient.api.v1.me.spotify.connection.tests.post()
}

export function getSpotifyPlayer(): Promise<SpotifyPlayer | undefined> {
    return apiClient.api.v1.me.spotify.player.get()
}

export function getSpotifyDevices(): Promise<SpotifyDevices | undefined> {
    return apiClient.api.v1.me.spotify.devices.get()
}

export async function sendSpotifyCommand(command: SpotifyCommand): Promise<void> {
    await apiClient.api.v1.me.spotify.player.commands.post(command)
}

export function listSpotifyPlaylists(page: PageRequest): Promise<SpotifyPlaylistPage | undefined> {
    return apiClient.api.v1.me.spotify.playlists.get({ queryParameters: { ...page } })
}

export function listSpotifyPlaylistTracks(
    id: string,
    page: PageRequest,
): Promise<SpotifyTrackPage | undefined> {
    return apiClient.api.v1.me.spotify.playlists
        .byId(id)
        .tracks.get({ queryParameters: { ...page } })
}

export function listSpotifySavedTracks(page: PageRequest): Promise<SpotifyTrackPage | undefined> {
    return apiClient.api.v1.me.spotify.tracks.get({ queryParameters: { ...page } })
}

export function listSpotifySavedAlbums(page: PageRequest): Promise<SpotifyAlbumPage | undefined> {
    return apiClient.api.v1.me.spotify.albums.get({ queryParameters: { ...page } })
}

export function listSpotifyAlbumTracks(
    id: string,
    page: PageRequest,
): Promise<SpotifyTrackPage | undefined> {
    return apiClient.api.v1.me.spotify.albums.byId(id).tracks.get({ queryParameters: { ...page } })
}

/** A developer token of Apple Music for MusicKit on the web, signed by the server. */
export function getAppleMusicDeveloperToken(): Promise<AppleMusicDeveloperToken | undefined> {
    return apiClient.api.v1.me.appleMusic.developerToken.get()
}
