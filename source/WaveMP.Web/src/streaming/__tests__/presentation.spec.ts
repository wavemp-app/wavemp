import { describe, expect, it } from 'vitest'
import { problemCodeValues, type SpotifyPlayer } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import {
    isAcceptedRedirectUri,
    nothingPlaying,
    spotifyAlbumRow,
    spotifyConnectionState,
    spotifyConnectionStateKey,
    spotifyDeviceTokens,
    spotifyNowPlaying,
    spotifyPlaylistRow,
    spotifyRedirectUri,
    spotifyTrackRow,
    streamingErrorKey,
    streamingRetryAfter,
    streamingServicePattern,
    type StreamingRowTexts,
} from '../presentation'
import { fixture } from '@/api/__tests__/fixtures'

const i18n = createWaveMpI18n('en').global

const texts: StreamingRowTexts = {
    songs: (count) => `${count} songs`,
    owner: (name) => `by ${name}`,
}

const player: SpotifyPlayer = {
    isActive: true,
    isPlaying: true,
    positionMilliseconds: 60_000,
    device: fixture({
        id: 'kitchen',
        name: 'Kitchen',
        isActive: true,
        supportsVolume: true,
        volumePercent: 40,
    }),
    track: {
        id: 't1',
        uri: 'spotify:track:t1',
        name: 'Glass Harbour',
        artists: ['Lumen Field', 'Ana Ray'],
        album: 'Tidewater',
        durationMilliseconds: 200_000,
        image: { url: 'https://i.scdn.co/image/large', thumbnailUrl: 'https://i.scdn.co/image/s' },
        externalUrl: 'https://open.spotify.com/track/t1',
        isPlayable: true,
    },
}

describe('presentation of the streaming services', () => {
    it('routes only to the known services', () => {
        expect(streamingServicePattern).toBe('spotify|apple-music')
    })

    it.each([
        [undefined, 'not-configured'],
        [{ status: 'NotConfigured' as const }, 'not-configured'],
        [{ status: 'NotConnected' as const }, 'not-connected'],
        [{ status: 'Connected' as const }, 'connected'],
        [{ status: 'AuthorizationFailed' as const }, 'authorization-failed'],
    ])('shows the connection %o as %s', (connection, state) => {
        const shown = spotifyConnectionState(connection)
        expect(shown).toBe(state)
        expect(i18n.te(spotifyConnectionStateKey(shown), 'en')).toBe(true)
        expect(i18n.te(spotifyConnectionStateKey(shown), 'de')).toBe(true)
    })

    it('has a message in English and German for every problem of a streaming service', () => {
        const codes = problemCodeValues.filter((code) => code.startsWith('streaming.'))
        expect(codes.length).toBeGreaterThanOrEqual(11)
        const keys = new Set(codes.map((code) => streamingErrorKey({ code, status: 409 })))
        // Every code has its own message.
        expect(keys.size).toBe(codes.length)
        for (const key of keys) {
            expect(i18n.te(key, 'en'), key).toBe(true)
            expect(i18n.te(key, 'de'), key).toBe(true)
        }
        expect(streamingErrorKey(new Error('offline'))).toBe('streaming.errors.unavailable')
    })

    it('waits as long as Spotify asks after a rate limit', () => {
        expect(
            streamingRetryAfter({
                code: 'streaming.rate_limited',
                status: 503,
                headers: new Headers({ 'Retry-After': '12' }),
            }),
        ).toBe(12)
        expect(streamingRetryAfter({ code: 'streaming.rate_limited', status: 503 })).toBe(30)
        expect(streamingRetryAfter({ code: 'streaming.restricted' })).toBeUndefined()
    })

    it('moves the position on while Spotify plays, but not past the end', () => {
        const now = spotifyNowPlaying(player, 5_000)

        expect(now).toEqual({
            playback: 'playing',
            title: 'Glass Harbour',
            artist: 'Lumen Field, Ana Ray',
            album: 'Tidewater',
            artworkUrl: 'https://i.scdn.co/image/large',
            thumbnailUrl: 'https://i.scdn.co/image/s',
            position: 65,
            duration: 200,
            device: 'Kitchen',
            volume: 0.4,
            externalUrl: 'https://open.spotify.com/track/t1',
        })
        expect(spotifyNowPlaying(player, 500_000).position).toBe(200)
        expect(spotifyNowPlaying({ ...player, isPlaying: false }, 5_000)).toMatchObject({
            playback: 'paused',
            position: 60,
        })
    })

    it('shows nothing without an active player and no volume where the device has none', () => {
        expect(spotifyNowPlaying(null)).toBe(nothingPlaying)
        expect(spotifyNowPlaying({ ...player, isActive: false })).toBe(nothingPlaying)
        expect(
            spotifyNowPlaying({ ...player, device: { ...player.device!, supportsVolume: false } })
                .volume,
        ).toBeUndefined()
    })

    it('marks active and restricted devices', () => {
        expect(spotifyDeviceTokens(fixture({ isActive: true, isRestricted: true }))).toBe(
            'active restricted',
        )
        expect(spotifyDeviceTokens(fixture({ isActive: false }))).toBeUndefined()
    })

    it('turns playlists, albums and songs into rows', () => {
        expect(
            spotifyPlaylistRow(
                {
                    id: 'p1',
                    uri: 'spotify:playlist:p1',
                    name: 'Sunday',
                    owner: 'Ana',
                    trackCount: 3,
                },
                texts,
            ),
        ).toMatchObject({ kind: 'playlist', title: 'Sunday', detail: 'by Ana, 3 songs' })
        expect(
            spotifyAlbumRow(
                {
                    id: 'a1',
                    uri: 'spotify:album:a1',
                    name: 'Tidewater',
                    artists: ['Lumen Field'],
                    year: 2024,
                    trackCount: 9,
                },
                texts,
            ),
        ).toMatchObject({ kind: 'album', detail: 'Lumen Field, 2024, 9 songs' })
        expect(spotifyTrackRow({ ...player.track!, isPlayable: false })).toMatchObject({
            kind: 'track',
            detail: 'Lumen Field, Ana Ray, Tidewater',
            playable: false,
            duration: 200,
            thumbnailUrl: 'https://i.scdn.co/image/s',
        })
        expect(spotifyTrackRow(fixture({ name: 'Removed' }))).toBeNull()
        expect(spotifyPlaylistRow(fixture({ name: 'No id' }), texts)).toBeNull()
    })

    it('accepts only redirect addresses Spotify accepts', () => {
        expect(spotifyRedirectUri('/settings/streaming/spotify', 'https://music.example')).toBe(
            'https://music.example/settings/streaming/spotify',
        )
        expect(isAcceptedRedirectUri('https://music.example/settings/streaming/spotify')).toBe(true)
        expect(isAcceptedRedirectUri('http://127.0.0.1:8080/settings/streaming/spotify')).toBe(true)
        expect(isAcceptedRedirectUri('http://[::1]:8080/settings/streaming/spotify')).toBe(true)
        expect(isAcceptedRedirectUri('http://localhost:8080/settings/streaming/spotify')).toBe(
            false,
        )
        expect(isAcceptedRedirectUri('http://192.168.1.2:8080/settings/streaming/spotify')).toBe(
            false,
        )
        expect(isAcceptedRedirectUri('not an address')).toBe(false)
    })
})
