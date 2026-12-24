import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { nextTick } from 'vue'
import type { SpotifyPlayer, StreamingServices } from '@/api/generated/schema'
import type { AppleMusicPlayer } from '@/streaming/musicKit'
import { nothingPlaying, type StreamingNowPlaying } from '@/streaming/presentation'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    getStreamingServices: vi.fn(),
    getSpotifyAuthorization: vi.fn(),
    connectSpotify: vi.fn(),
    disconnectSpotify: vi.fn(),
    testSpotify: vi.fn(),
    getSpotifyPlayer: vi.fn(),
    getSpotifyDevices: vi.fn(),
    sendSpotifyCommand: vi.fn(),
    listSpotifyPlaylists: vi.fn(),
    listSpotifyPlaylistTracks: vi.fn(),
    listSpotifySavedTracks: vi.fn(),
    listSpotifySavedAlbums: vi.fn(),
    listSpotifyAlbumTracks: vi.fn(),
    getAppleMusicDeveloperToken: vi.fn(),
}))
const musicKit = vi.hoisted(() => ({ createAppleMusicPlayer: vi.fn() }))
const player = vi.hoisted(() => ({ playback: 'idle', pause: vi.fn() }))

vi.mock('@/streaming/api', () => api)
vi.mock('@/streaming/musicKit', () => musicKit)
vi.mock('@/stores/player', () => ({ usePlayerStore: () => player }))

const { useStreamingStore } = await import('../streaming')
const { useSessionStore } = await import('../session')

const connected: StreamingServices = {
    spotify: { status: 'Connected', accountName: 'ana', premium: true },
    appleMusic: { available: true },
}

const playing: SpotifyPlayer = {
    isActive: true,
    isPlaying: true,
    positionMilliseconds: 10_000,
    device: fixture({ id: 'kitchen', name: 'Kitchen', isActive: true }),
    track: fixture({
        id: 't1',
        uri: 'spotify:track:t1',
        name: 'Glass Harbour',
        durationMilliseconds: 200_000,
    }),
}

function fakeAppleMusic(): AppleMusicPlayer & { now: StreamingNowPlaying } {
    const listeners: (() => void)[] = []
    const fake = {
        authorized: false,
        now: nothingPlaying,
        authorize: vi.fn(async () => {
            fake.authorized = true
            return true
        }),
        unauthorize: vi.fn(async () => {
            fake.authorized = false
        }),
        userToken: () => (fake.authorized ? 'user-token' : undefined),
        playlists: vi.fn(async () => ({ items: [], total: 0 })),
        playPlaylist: vi.fn(async () => {
            fake.now = { ...nothingPlaying, playback: 'playing', title: 'Song' }
            listeners.forEach((listener) => listener())
        }),
        play: vi.fn(async () => undefined),
        pause: vi.fn(),
        next: vi.fn(async () => undefined),
        previous: vi.fn(async () => undefined),
        seek: vi.fn(async () => undefined),
        setVolume: vi.fn(),
        nowPlaying: () => fake.now,
        subscribe: (listener: () => void) => {
            listeners.push(listener)
            return () => undefined
        },
    }
    return fake
}

describe('streaming store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of [...Object.values(api), ...Object.values(musicKit)]) {
            mock.mockReset()
        }
        player.playback = 'idle'
        player.pause.mockReset()
        api.getStreamingServices.mockResolvedValue(connected)
        api.getSpotifyPlayer.mockResolvedValue(playing)
        api.getSpotifyDevices.mockResolvedValue({ devices: [playing.device] })
        api.sendSpotifyCommand.mockResolvedValue(undefined)
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    it('offers the services the profile set up', async () => {
        const streaming = useStreamingStore()
        expect(streaming.available).toBe(false)

        await streaming.load()

        expect(streaming.status).toBe('ready')
        expect(streaming.spotifyState).toBe('connected')
        expect(streaming.appleMusicAvailable).toBe(true)
        expect(streaming.available).toBe(true)
    })

    it('asks Spotify what plays and on which device', async () => {
        const streaming = useStreamingStore()
        await streaming.load()

        await streaming.refreshSpotify()

        expect(streaming.spotifyNow).toMatchObject({
            playback: 'playing',
            title: 'Glass Harbour',
            device: 'Kitchen',
        })
        expect(streaming.spotifyDevice).toBe('kitchen')
        expect(streaming.spotifyError).toBeNull()
    })

    it('does not ask Spotify before the account is connected', async () => {
        api.getStreamingServices.mockResolvedValue({ spotify: { status: 'NotConnected' } })
        const streaming = useStreamingStore()
        await streaming.load()

        await streaming.refreshSpotify()

        expect(api.getSpotifyPlayer).not.toHaveBeenCalled()
    })

    it('waits as long as Spotify asks after a rate limit', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        api.getSpotifyPlayer.mockRejectedValueOnce({
            code: 'streaming.rate_limited',
            status: 503,
            headers: new Headers({ 'Retry-After': '60' }),
        })

        await streaming.refreshSpotify()
        await streaming.refreshSpotify()

        expect(streaming.spotifyError).toBe('streaming.errors.rateLimited')
        expect(api.getSpotifyPlayer).toHaveBeenCalledTimes(1)
    })

    it('pauses the own player when Spotify starts, on the chosen device', async () => {
        player.playback = 'playing'
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.refreshSpotify()

        await streaming.playSpotify({ contextUri: 'spotify:playlist:p1' })

        expect(player.pause).toHaveBeenCalled()
        expect(streaming.active).toBe('spotify')
        expect(api.sendSpotifyCommand).toHaveBeenCalledWith({
            type: 'Play',
            deviceId: 'kitchen',
            contextUri: 'spotify:playlist:p1',
        })
    })

    it('shows a pause at once and keeps the error of a refused command', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.refreshSpotify()

        await streaming.commandSpotify({ type: 'Pause' })
        expect(streaming.spotifyNow.playback).toBe('paused')

        api.sendSpotifyCommand.mockRejectedValueOnce({ code: 'streaming.premium_required' })
        expect(await streaming.commandSpotify({ type: 'Next' })).toBe(false)
        expect(streaming.spotifyError).toBe('streaming.errors.premiumRequired')
    })

    it('moves the playback to the device the profile chooses', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.refreshSpotify()

        await streaming.chooseSpotifyDevice('phone')

        expect(streaming.spotifyDevice).toBe('phone')
        expect(api.sendSpotifyCommand).toHaveBeenCalledWith({
            type: 'Transfer',
            deviceId: 'phone',
            play: true,
        })
    })

    it('pauses Spotify and leaves the transport bar when the own player starts', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.refreshSpotify()
        streaming.activate('spotify')

        streaming.yieldToOwnPlayer()

        expect(api.sendSpotifyCommand).toHaveBeenCalledWith({ type: 'Pause' })
        expect(streaming.active).toBeNull()
    })

    it('plays Apple Music through MusicKit with a developer token of the server', async () => {
        const music = fakeAppleMusic()
        api.getAppleMusicDeveloperToken.mockResolvedValue({ token: 'jwt' })
        musicKit.createAppleMusicPlayer.mockResolvedValue(music)
        player.playback = 'playing'
        const streaming = useStreamingStore()

        await streaming.authorizeAppleMusic()
        await streaming.playAppleMusicPlaylist('p.1')

        expect(musicKit.createAppleMusicPlayer).toHaveBeenCalledWith('jwt', expect.any(String))
        expect(streaming.appleMusicAuthorized).toBe(true)
        expect(player.pause).toHaveBeenCalled()
        expect(streaming.active).toBe('apple-music')
        expect(streaming.nowPlaying.title).toBe('Song')
    })

    it('signs in to Apple Music for the token of an import of its playlists', async () => {
        const music = fakeAppleMusic()
        api.getAppleMusicDeveloperToken.mockResolvedValue({ token: 'jwt' })
        musicKit.createAppleMusicPlayer.mockResolvedValue(music)
        const streaming = useStreamingStore()

        expect(await streaming.appleMusicUserToken()).toBe('user-token')
        expect(music.authorize).toHaveBeenCalledTimes(1)
        expect(await streaming.appleMusicUserToken()).toBe('user-token')
        expect(music.authorize).toHaveBeenCalledTimes(1)
    })

    it('has no token of Apple Music when the sign-in is canceled', async () => {
        const music = fakeAppleMusic()
        music.authorize = vi.fn(async () => false)
        api.getAppleMusicDeveloperToken.mockResolvedValue({ token: 'jwt' })
        musicKit.createAppleMusicPlayer.mockResolvedValue(music)

        expect(await useStreamingStore().appleMusicUserToken()).toBeNull()
    })

    it('says when MusicKit cannot be loaded', async () => {
        api.getAppleMusicDeveloperToken.mockResolvedValue({ token: 'jwt' })
        musicKit.createAppleMusicPlayer.mockRejectedValue(new Error('blocked'))
        const streaming = useStreamingStore()

        expect(await streaming.startAppleMusic()).toBeNull()
        expect(streaming.appleMusicError).toBe('streaming.errors.musicKitUnavailable')
    })

    it('forgets the services and signs out of Apple Music when the profile changes', async () => {
        const music = fakeAppleMusic()
        api.getAppleMusicDeveloperToken.mockResolvedValue({ token: 'jwt' })
        musicKit.createAppleMusicPlayer.mockResolvedValue(music)
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.authorizeAppleMusic()
        streaming.activate('apple-music')

        const session = useSessionStore()
        session.$patch({ token: 'other' })
        await nextTick()

        expect(streaming.services).toBeNull()
        expect(streaming.active).toBeNull()
        expect(music.unauthorize).toHaveBeenCalled()
        expect(streaming.appleMusicAuthorized).toBe(false)
    })
})
