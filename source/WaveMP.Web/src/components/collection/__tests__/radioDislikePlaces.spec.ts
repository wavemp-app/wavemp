import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { RadioResult, Track, TrackPlayback } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import type { DeckSource, EngineEvents } from '@/player/engine'

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))
vi.mock('@/lyrics/api', () => ({ getLyrics: vi.fn().mockResolvedValue(null) }))
vi.mock('@/collection/api', () => ({
    addDislike: vi.fn(() => Promise.resolve()),
    removeDislike: vi.fn(() => Promise.resolve()),
    addFavorite: vi.fn(() => Promise.resolve()),
    removeFavorite: vi.fn(() => Promise.resolve()),
    setTrackRating: vi.fn(() => Promise.resolve()),
}))
vi.mock('@/player/api', () => ({
    getAutoplayTracks: vi.fn(),
    getPlayback: vi.fn(),
    getVideoPlayback: vi.fn(),
    getRadioTracks: vi.fn(),
    recordPlay: vi.fn(() => Promise.resolve()),
    recordSkip: vi.fn(() => Promise.resolve()),
    reportNowPlaying: vi.fn(() => Promise.resolve()),
}))

const { getPlayback, getRadioTracks, getAutoplayTracks } = await import('@/player/api')
const { default: AppTransport } = await import('@/components/shell/AppTransport.vue')
const { default: ContextMenuHost } = await import('@/components/menus/ContextMenuHost.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { personalStation } = await import('@/player/radio')
const { useContextMenuStore } = await import('@/stores/contextMenu')
const { playerDependencies, usePlayerStore } = await import('@/stores/player')
const { useSessionStore } = await import('@/stores/session')

function track(id: string): Track {
    return fixture({
        id,
        title: id.toUpperCase(),
        hasAudio: true,
        hasCover: false,
        durationMilliseconds: 200_000,
        artist: { id: 'band', name: 'Band' },
    })
}

function direct(id: string): TrackPlayback {
    return fixture({
        trackId: id,
        method: 'DirectPlay',
        format: 'Mp3',
        contentType: 'audio/mpeg',
        streamUrl: `/stream/${id}`,
        durationMilliseconds: 200_000,
    })
}

function answer(...ids: string[]): RadioResult {
    return {
        items: ids.map((id) => ({ track: track(id), playback: direct(id), reason: 'YourTaste' })),
    }
}

/** The engine of the browser: it plays once play was called. */
function fakeEngine(events: EngineEvents) {
    let paused = true
    return {
        position: 0,
        hasPrepared: false,
        get paused() {
            return paused
        },
        load: vi.fn(),
        prepare: vi.fn(),
        play: vi.fn(() => {
            paused = false
            events.playing?.()
            return Promise.resolve()
        }),
        pause: vi.fn(() => {
            paused = true
        }),
        stop: vi.fn(),
        seek: vi.fn(),
        setVolume: vi.fn(),
        setTrackGain: vi.fn(),
        setEqualizer: vi.fn(),
        fadeOut: vi.fn(),
        restoreOutput: vi.fn(),
        switchTo: vi.fn((_source: DeckSource) => Promise.resolve(true)),
        equalizerAvailable: true,
        analyser: null,
    }
}

/**
 * Every place where a song gets the thumbs down ends in the same rule of the radio: the transport
 * bar, the mini player and the full-screen player (the same DOM, in three modes), and the one song
 * menu, which every list, Now Playing and the queue open. The lock screen and the notification of
 * the system offer no thumbs down for web pages (the Media Session API has no such action); another
 * device reaches the radio through the hub (see playerDevices.spec.ts).
 */
describe('thumbs down in the radio from every place', () => {
    const original = { ...playerDependencies }

    beforeEach(() => {
        setActivePinia(createPinia())
        window.localStorage.clear()
        vi.mocked(getPlayback)
            .mockReset()
            .mockImplementation((id) => Promise.resolve(direct(id)))
        vi.mocked(getAutoplayTracks).mockReset().mockResolvedValue(undefined)
        vi.mocked(getRadioTracks)
            .mockReset()
            .mockResolvedValueOnce(answer('r1', 'r2', 'r3', 'r4'))
            .mockResolvedValue(answer('r5', 'r6', 'r7'))
        playerDependencies.createEngine = (events) => fakeEngine(events)
        playerDependencies.audioFormats = () => ['Mp3']
        playerDependencies.mediaSession = false
    })

    afterEach(() => {
        Object.assign(playerDependencies, original)
        document.body.innerHTML = ''
    })

    async function playRadio() {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()
        expect(player.state.trackId).toBe('r1')
        return player
    }

    it.each([
        ['the transport bar', { expanded: false, compact: false }],
        ['the mini player', { expanded: false, compact: true }],
        ['the full-screen player', { expanded: true, compact: false }],
    ])('skips the current song from %s', async (_place, mode) => {
        const player = await playRadio()
        const wrapper = mount(AppTransport, {
            props: { state: player.state, ...mode },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        await wrapper
            .get('[data-part="now-playing-actions"] [data-part="btn-dislike"]')
            .trigger('click')
        await flushPromises()

        expect(player.state.trackId).toBe('r2')
        wrapper.unmount()
    })

    async function mountMenu() {
        const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
        await router.push('/now-playing')
        const wrapper = mount(ContextMenuHost, {
            global: { plugins: [router, createWaveMpI18n('en')] },
            attachTo: document.body,
        })
        await flushPromises()
        return wrapper
    }

    async function dislikeFromMenu(song: Track): Promise<void> {
        useContextMenuStore().open({ type: 'song', tracks: [song] }, 10, 20)
        await flushPromises()
        ;(document.querySelector('[data-item="dislike"]') as HTMLElement).click()
        await flushPromises()
    }

    it('skips the current song from its song menu', async () => {
        const player = await playRadio()
        const wrapper = await mountMenu()

        await dislikeFromMenu(player.current!.track)

        expect(player.state.trackId).toBe('r2')
        wrapper.unmount()
    })

    it('takes a waiting song out of the radio from its song menu, with the setting off too', async () => {
        useSessionStore().radio = { skipDisliked: false }
        const player = await playRadio()
        const wrapper = await mountMenu()

        await dislikeFromMenu(player.autoplay[1]!.track)

        expect(player.autoplay.map((entry) => entry.track.id)).not.toContain('r3')
        expect(player.state.trackId).toBe('r1')
        await dislikeFromMenu(player.current!.track)
        expect(player.state.trackId).toBe('r1')
        wrapper.unmount()
    })
})
