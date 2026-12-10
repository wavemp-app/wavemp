import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { SpotifyPlayer } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import type { StreamingRow } from '@/streaming/presentation'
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
const player = vi.hoisted(() => ({ playback: 'idle', pause: vi.fn() }))

vi.mock('@/streaming/api', () => api)
vi.mock('@/stores/player', () => ({ usePlayerStore: () => player }))

const { default: StreamingTransport } = await import('../StreamingTransport.vue')
const { default: StreamingList } = await import('../StreamingList.vue')
const { default: SpotifyPanel } = await import('../SpotifyPanel.vue')
const { useStreamingStore } = await import('@/stores/streaming')

const playing: SpotifyPlayer = {
    isActive: true,
    isPlaying: true,
    positionMilliseconds: 10_000,
    device: fixture({
        id: 'kitchen',
        name: 'Kitchen',
        isActive: true,
        supportsVolume: true,
        volumePercent: 50,
    }),
    track: {
        id: 't1',
        uri: 'spotify:track:t1',
        name: 'Glass Harbour',
        artists: ['Lumen Field'],
        durationMilliseconds: 200_000,
        image: { url: 'https://i.scdn.co/image/large', thumbnailUrl: 'https://i.scdn.co/image/s' },
        isPlayable: true,
    },
}

async function plugins() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/streaming/spotify')
    return { router, plugins: [router, createWaveMpI18n('en')] }
}

describe('streaming components', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.getStreamingServices.mockResolvedValue({
            spotify: { status: 'Connected', accountName: 'ana', premium: true },
        })
        api.getSpotifyPlayer.mockResolvedValue(playing)
        api.getSpotifyDevices.mockResolvedValue({
            devices: [playing.device, { id: 'phone', name: 'Phone', isActive: false }],
        })
        api.sendSpotifyCommand.mockResolvedValue(undefined)
        api.listSpotifyPlaylists.mockResolvedValue({
            items: [
                {
                    id: 'p1',
                    uri: 'spotify:playlist:p1',
                    name: 'Sunday',
                    owner: 'Ana',
                    trackCount: 2,
                },
            ],
            offset: 0,
            limit: 50,
            total: 1,
        })
        api.listSpotifyPlaylistTracks.mockResolvedValue({
            items: [playing.track, { ...playing.track, id: 't2', uri: 'spotify:track:t2' }],
            total: 2,
        })
    })

    it('shows the service in the transport bar with its artwork and goes back to the own music', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        await streaming.refreshSpotify()
        streaming.activate('spotify')
        const { plugins: used } = await plugins()
        const wrapper = mount(StreamingTransport, {
            props: { service: 'spotify' },
            global: { plugins: used },
        })

        const transport = wrapper.get('[data-part="transport"]')
        expect(transport.attributes('data-source')).toBe('spotify')
        expect(transport.attributes('data-state')).toBe('playing streaming')
        expect(wrapper.get('[data-part="streaming-source"]').text()).toBe(
            'Plays at Spotify on Kitchen',
        )
        expect(wrapper.get('[data-part="cover-image"]').attributes('src')).toBe(
            'https://i.scdn.co/image/s',
        )

        await wrapper.get('[data-part="btn-play"]').trigger('click')
        expect(api.sendSpotifyCommand).toHaveBeenCalledWith({ type: 'Pause' })

        await wrapper.get('[data-part="btn-own-music"]').trigger('click')
        expect(streaming.active).toBeNull()
    })

    it('lists rows with their state and plays and opens them', async () => {
        const rows: StreamingRow[] = [
            {
                kind: 'playlist',
                id: 'p1',
                uri: 'spotify:playlist:p1',
                title: 'Sunday',
                detail: '',
                playable: true,
            },
            {
                kind: 'track',
                id: 't1',
                uri: 'spotify:track:t1',
                title: 'A',
                detail: '',
                playable: true,
                duration: 61,
            },
            {
                kind: 'track',
                id: 't2',
                uri: 'spotify:track:t2',
                title: 'B',
                detail: '',
                playable: false,
            },
        ]
        const wrapper = mount(StreamingList, {
            props: { rows, label: 'Playlists', current: 'spotify:track:t1' },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        const items = wrapper.findAll('[data-part="streaming-item"]')
        expect(items.map((item) => item.attributes('data-kind'))).toEqual([
            'playlist',
            'track',
            'track',
        ])
        expect(items[1]!.attributes('data-state')).toBe('current')
        expect(items[1]!.attributes('aria-current')).toBe('true')
        expect(items[1]!.get('[data-part="streaming-item-duration"]').text()).toBe('1:01')
        expect(items[2]!.attributes('data-state')).toBe('unavailable')
        expect(items[2]!.attributes('aria-disabled')).toBe('true')
        expect(items[0]!.attributes('aria-disabled')).toBeUndefined()
        expect(items[2]!.get('button[data-item="play"]').attributes('disabled')).toBeDefined()

        await items[0]!.get('button[data-part="streaming-item-info"]').trigger('click')
        await items[1]!.get('button[data-item="play"]').trigger('click')
        expect(wrapper.emitted('open')?.[0]).toEqual([rows[0]])
        expect(wrapper.emitted('play')?.[0]).toEqual([rows[1], 1])
    })

    it('remotes Spotify, opens a playlist and plays it from a song', async () => {
        const streaming = useStreamingStore()
        await streaming.load()
        const { plugins: used } = await plugins()
        const wrapper = mount(SpotifyPanel, { global: { plugins: used } })
        await flushPromises()

        expect(wrapper.get('[data-part="streaming-panel"]').attributes('data-state')).toBe(
            'connected',
        )
        expect(wrapper.get('[data-part="streaming-title"]').text()).toBe('Glass Harbour')
        expect(
            wrapper
                .findAll('[data-field="streaming-device"] option')
                .map((option) => option.text()),
        ).toEqual(['Kitchen', 'Phone'])
        const playlist = wrapper.get('[data-part="streaming-item"]')
        expect(playlist.get('[data-part="streaming-item-meta"]').text()).toBe('by Ana, 2 songs')

        await playlist.get('[data-part="streaming-item-info"]').trigger('click')
        await flushPromises()
        expect(api.listSpotifyPlaylistTracks).toHaveBeenCalledWith('p1', { offset: 0, limit: 50 })
        expect(
            wrapper.get('[data-part="streaming-detail"] [data-part="section-title"]').text(),
        ).toBe('Sunday')

        const songs = wrapper.findAll('[data-part="streaming-item"]')
        await songs[1]!.get('button[data-item="play"]').trigger('click')
        await flushPromises()
        expect(api.sendSpotifyCommand).toHaveBeenCalledWith({
            type: 'Play',
            deviceId: 'kitchen',
            contextUri: 'spotify:playlist:p1',
            offsetUri: 'spotify:track:t2',
        })
        expect(streaming.active).toBe('spotify')
        wrapper.unmount()
    })

    it('leads to the settings while Spotify is not connected', async () => {
        api.getStreamingServices.mockResolvedValue({ spotify: { status: 'NotConnected' } })
        const streaming = useStreamingStore()
        await streaming.load()
        const { plugins: used } = await plugins()
        const wrapper = mount(SpotifyPanel, { global: { plugins: used } })
        await flushPromises()

        expect(wrapper.get('[data-part="empty-state"]').attributes('data-state')).toBe(
            'not-connected',
        )
        expect(wrapper.get('[data-item="streaming-settings"]').attributes('href')).toBe(
            '/settings#streaming',
        )
        expect(api.getSpotifyPlayer).not.toHaveBeenCalled()
        expect(api.listSpotifyPlaylists).not.toHaveBeenCalled()
        wrapper.unmount()
    })
})
