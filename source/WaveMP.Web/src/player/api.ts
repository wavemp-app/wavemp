// Requests of the player. The only place of the web app that calls the playback and history
// endpoints, so the player store and its tests can replace it as a whole (vi.mock('@/player/api')).
// The settings of the profile (ReplayGain, equalizer, crossfade) belong to the session store.

import { apiClient } from '@/api/client'
import type {
    AudioFormat,
    AutoplayResult,
    Equalizer,
    PlaybackState,
    PlaybackTarget,
    PlayHistoryEntry,
    RadioResult,
    RadioStation,
    RadioStations,
    SoundSource,
    TrackPlayback,
    TrackVideoPlayback,
    UpdatePlaybackState,
} from '@/api/generated/schema'
import type { VideoFormats } from './videoFormats'

/**
 * How the client plays a track, with the signed stream URL for direct play. With the target Cast,
 * the formats are those of a casting device; the URLs then stay valid longer and the cover is
 * signed as well. With the sound Video, the sound of the video plays (the audio file without one).
 */
export async function getPlayback(
    trackId: string,
    audioFormats: readonly AudioFormat[],
    sound?: SoundSource,
    target?: PlaybackTarget,
): Promise<TrackPlayback | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/playback', {
            params: {
                path: { id: trackId },
                query: {
                    audioFormats: [...audioFormats],
                    ...(target ? { target } : {}),
                    ...(sound ? { sound } : {}),
                },
            },
        })
    ).data
}

/** How the client (or a casting device) plays the video of a track: the file or an HLS stream. */
export async function getVideoPlayback(
    trackId: string,
    formats: VideoFormats,
    target?: PlaybackTarget,
): Promise<TrackVideoPlayback | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/video/playback', {
            params: {
                path: { id: trackId },
                query: {
                    videoContainers: [...formats.containers],
                    videoCodecs: [...formats.videoCodecs],
                    audioCodecs: [...formats.audioCodecs],
                    ...(target ? { target } : {}),
                },
            },
        })
    ).data
}

/**
 * The songs autoplay plays after a list: chosen by the server from the songs of the list, without
 * the excluded ones, each with its playback for the formats of the browser.
 */
export async function getAutoplayTracks(
    trackIds: readonly string[],
    excludedTrackIds: readonly string[],
    audioFormats: readonly AudioFormat[],
    count: number,
): Promise<AutoplayResult | undefined> {
    return (
        await apiClient.POST('/api/v1/me/autoplay/next', {
            body: {
                trackIds: [...trackIds],
                excludedTrackIds: [...excludedTrackIds],
                audioFormats: [...audioFormats],
                count,
            },
        })
    ).data
}

/** What the player sends along when it asks for the next songs of a radio. */
export interface RadioTracksRequest {
    readonly station: RadioStation
    /** The songs the radio played so far, the oldest first. */
    readonly playedTrackIds: readonly string[]
    /** The songs of the radio the user skipped. */
    readonly skippedTrackIds: readonly string[]
    /** Songs that must not come: those waiting below the queue and those the user removed. */
    readonly excludedTrackIds: readonly string[]
    readonly audioFormats: readonly AudioFormat[]
    readonly count: number
}

/**
 * The next songs of a radio, chosen by the server from the library and the listening of the
 * profile, each with its playback for the formats of the browser.
 */
export async function getRadioTracks(
    request: RadioTracksRequest,
): Promise<RadioResult | undefined> {
    return (
        await apiClient.POST('/api/v1/me/radio/next', {
            body: {
                station: request.station,
                playedTrackIds: [...request.playedTrackIds],
                skippedTrackIds: [...request.skippedTrackIds],
                excludedTrackIds: [...request.excludedTrackIds],
                audioFormats: [...request.audioFormats],
                count: request.count,
            },
        })
    ).data
}

/** The radios the home page offers the current profile: genres, moods and artists. */
export async function listRadioStations(): Promise<RadioStations | undefined> {
    return (await apiClient.GET('/api/v1/me/radio/stations')).data
}

/**
 * Records that the current profile skipped a song: it moved on before the play counted. Songs it
 * skips often come less often on its radios.
 */
export async function recordSkip(trackId: string, skippedAt: Date): Promise<void> {
    await apiClient.POST('/api/v1/me/skips', {
        body: { trackId, skippedAt: skippedAt.toISOString() },
    })
}

/**
 * Tells the scrobbling services of the current profile which track is playing now. The server
 * answers 204 even if no service is connected.
 */
export async function reportNowPlaying(trackId: string): Promise<void> {
    await apiClient.PUT('/api/v1/me/now-playing', { body: { trackId } })
}

/** Records a play in the history of the current profile. */
export async function recordPlay(
    trackId: string,
    playedAt: Date,
): Promise<PlayHistoryEntry | undefined> {
    return (
        await apiClient.POST('/api/v1/me/history', {
            body: { trackId, playedAt: playedAt.toISOString() },
        })
    ).data
}

/** The equalizer of the server: bands, limits and the curves of the presets. */
export async function getEqualizer(): Promise<Equalizer | undefined> {
    return (await apiClient.GET('/api/v1/equalizer')).data
}

/** The saved playback state of the current profile; the request fails with 404 before the first save. */
export async function getPlaybackState(): Promise<PlaybackState | undefined> {
    return (await apiClient.GET('/api/v1/me/playback-state')).data
}

/**
 * Saves the playback state of this device for the current profile. A state of another device that
 * changed later stays; the request then fails with 409 (playback.state_outdated).
 */
export async function savePlaybackState(state: UpdatePlaybackState): Promise<void> {
    await apiClient.PUT('/api/v1/me/playback-state', { body: state })
}

/** Clears the saved playback state of the current profile; succeeds also without one. */
export async function clearPlaybackState(): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playback-state')
}
