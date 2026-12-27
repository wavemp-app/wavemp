import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import type { RadioResult, Track, TrackPlayback } from '@/api/generated/schema'
import { addDislike } from '@/collection/api'
import { sourceSwitchCrossfade, type DeckSource, type EngineEvents } from '@/player/engine'
import {
    getAutoplayTracks,
    getPlayback,
    getRadioTracks,
    recordPlay,
    recordSkip,
    reportNowPlaying,
} from '@/player/api'
import { personalStation } from '@/player/radio'
import { useCollectionStore } from '../collection'
import { playerDependencies, usePlayerStore, type PlayerEngine } from '../player'
import { useSessionStore } from '../session'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/lyrics/api', () => ({
    getLyrics: vi.fn().mockResolvedValue(null),
}))

vi.mock('@/collection/api', () => ({
    addDislike: vi.fn(),
    removeDislike: vi.fn(),
    addFavorite: vi.fn(),
    removeFavorite: vi.fn(),
    setTrackRating: vi.fn(),
}))

vi.mock('@/player/api', () => ({
    getAutoplayTracks: vi.fn(),
    getPlayback: vi.fn(),
    getVideoPlayback: vi.fn(),
    getRadioTracks: vi.fn(),
    recordPlay: vi.fn(),
    recordSkip: vi.fn(),
    reportNowPlaying: vi.fn(),
}))

/** The engine of the browser; it plays once play was called, until pause. */
class FakeEngine implements PlayerEngine {
    position = 0
    hasPrepared = false
    paused: boolean | undefined = undefined
    loaded: string[] = []
    /** The songs the engine played, loaded or faded into, in order. */
    played: string[] = []
    switched: { url: string; position: number; seconds: number | undefined }[] = []
    /** Whether the next switch fails, like one a pause ended meanwhile. */
    failSwitch = false
    readonly load = vi.fn((source: DeckSource) => {
        this.loaded.push(source.url)
        this.played.push(source.url)
    })
    readonly prepare = vi.fn((source: DeckSource | null) => {
        this.hasPrepared = source !== null
    })
    readonly play = vi.fn(() => {
        this.paused = false
        this.events.playing?.()
        return Promise.resolve()
    })
    readonly pause = vi.fn(() => {
        this.paused = true
    })
    readonly stop = vi.fn()
    readonly seek = vi.fn()
    readonly setVolume = vi.fn()
    readonly setTrackGain = vi.fn()
    readonly setEqualizer = vi.fn()
    readonly fadeOut = vi.fn()
    readonly restoreOutput = vi.fn()
    readonly switchTo = vi.fn(
        (source: DeckSource, map: (position: number) => number, seconds?: number) => {
            if (this.failSwitch) {
                return Promise.resolve(false)
            }

            this.switched.push({ url: source.url, position: map(this.position), seconds })
            this.played.push(source.url)
            return Promise.resolve(true)
        },
    )
    equalizerAvailable = true
    analyser: AnalyserNode | null = null

    constructor(readonly events: EngineEvents) {}
}

const now = Date.parse('2026-12-01T20:00:00Z')

function track(id: string): Track {
    return fixture({
        id,
        title: id.toUpperCase(),
        hasAudio: true,
        durationMilliseconds: 200_000,
        artist: { id: 'ar', name: 'Band' },
    })
}

function direct(id: string, streamUrl = `/stream/${id}`): TrackPlayback {
    return fixture({
        trackId: id,
        method: 'DirectPlay',
        format: 'Mp3',
        contentType: 'audio/mpeg',
        streamUrl,
        durationMilliseconds: 200_000,
        expiresAt: new Date(now + 3_600_000).toISOString(),
    })
}

function answer(...ids: string[]): RadioResult {
    return {
        items: ids.map((id) => ({
            track: track(id),
            playback: direct(id, `/radio/${id}`),
            reason: 'YourTaste',
        })),
    }
}

/** The engine plays the current song up to the second. */
function listen(engine: FakeEngine, seconds: number): void {
    for (let time = 0; time <= seconds; time += 0.25) {
        engine.events.timeupdate?.(time, 200)
    }
}

describe('player store: thumbs down in the radio', () => {
    let engine: FakeEngine
    const original = { ...playerDependencies }

    beforeEach(() => {
        setActivePinia(createPinia())
        window.localStorage.clear()
        vi.mocked(getPlayback)
            .mockReset()
            .mockImplementation((id) => Promise.resolve(direct(id)))
        vi.mocked(getAutoplayTracks).mockReset().mockResolvedValue(answer('auto1', 'auto2'))
        vi.mocked(getRadioTracks)
            .mockReset()
            .mockResolvedValueOnce(answer('r1', 'r2', 'r3', 'r4'))
            .mockResolvedValue(answer('r5', 'r6', 'r7'))
        vi.mocked(recordPlay).mockReset().mockResolvedValue(undefined)
        vi.mocked(recordSkip).mockReset().mockResolvedValue(undefined)
        vi.mocked(reportNowPlaying).mockReset().mockResolvedValue(undefined)
        vi.mocked(addDislike).mockReset().mockResolvedValue(undefined)
        playerDependencies.createEngine = (events) => (engine = new FakeEngine(events))
        playerDependencies.audioFormats = () => ['Mp3']
        playerDependencies.random = () => 0
        playerDependencies.now = () => now
        playerDependencies.mediaSession = false
    })

    afterEach(() => {
        Object.assign(playerDependencies, original)
    })

    function waiting(player: ReturnType<typeof usePlayerStore>): string[] {
        return player.autoplay.map((entry) => entry.track.id ?? '')
    }

    function queued(player: ReturnType<typeof usePlayerStore>): string[] {
        return player.queue.items.map((item) => `${item.track.id}${item.autoplay ? '*' : ''}`)
    }

    function lastRequest(): Parameters<typeof getRadioTracks>[0] {
        return vi.mocked(getRadioTracks).mock.lastCall![0]
    }

    async function radio() {
        const player = usePlayerStore()
        const collection = useCollectionStore()
        player.startRadio({ station: personalStation })
        await flushPromises()
        expect(player.state.trackId).toBe('r1')
        return { player, collection }
    }

    async function dislike(id: string): Promise<void> {
        await useCollectionStore().setDisliked(id, true)
        await flushPromises()
    }

    describe('with the setting on (the default)', () => {
        it('is on until the settings are loaded', () => {
            expect(useSessionStore().radio.skipDisliked).toBe(true)
        })

        it('skips the current song at once with the short crossfade and counts the skip', async () => {
            const { player } = await radio()
            listen(engine, 3)

            await dislike('r1')

            expect(addDislike).toHaveBeenCalledWith('r1')
            expect(player.state.trackId).toBe('r2')
            expect(player.state.playback).toBe('playing')
            expect(engine.switched).toEqual([
                { url: '/radio/r2', position: 0, seconds: sourceSwitchCrossfade },
            ])
            expect(engine.loaded).toEqual(['/radio/r1'])
            // Like a skip of the user: recorded, and the radio hears of it.
            expect(vi.mocked(recordSkip).mock.calls[0]![0]).toBe('r1')
            for (let removed = 0; removed < 3; removed++) {
                player.removeAutoplayEntry(player.autoplay[0]!.key)
            }

            await flushPromises()
            expect(lastRequest().skippedTrackIds).toEqual(['r1'])
        })

        it('goes on with the radio after the faded song as usual', async () => {
            const { player } = await radio()
            await dislike('r1')

            listen(engine, 2)
            engine.events.ended?.()
            await flushPromises()

            expect(player.state.trackId).toBe('r3')
            expect(engine.played.at(-1)).toBe('/radio/r3')
        })

        it('moves on to the next song of the radio while paused, which waits paused', async () => {
            const { player } = await radio()
            player.pause()
            await flushPromises()

            await dislike('r1')

            expect(player.state.trackId).toBe('r2')
            expect(player.state.playback).toBe('paused')
            expect(engine.switchTo).not.toHaveBeenCalled()
            expect(engine.loaded.at(-1)).toBe('/radio/r2')
        })

        it('loads the next song when the crossfade cannot start', async () => {
            const { player } = await radio()
            engine.failSwitch = true

            await dislike('r1')

            expect(player.state.trackId).toBe('r2')
            expect(player.state.playback).toBe('playing')
            expect(engine.loaded.at(-1)).toBe('/radio/r2')
        })

        it('skips a song of the radio that plays from the queue as well', async () => {
            const { player } = await radio()
            player.addToQueue([track('mine')])
            engine.events.ended?.()
            await flushPromises()
            expect(player.state.trackId).toBe('mine')

            await dislike('mine')

            expect(player.state.trackId).toBe('r2')
        })

        it('skips only the song that plays: the same thumbs down again changes nothing', async () => {
            const { player } = await radio()

            // E.g. once given here and once more from the hub (see trackDisliked of the devices store).
            await dislike('r1')
            expect(player.state.trackId).toBe('r2')
            await dislike('r1')

            expect(player.state.trackId).toBe('r2')
            expect(engine.switchTo).toHaveBeenCalledOnce()
        })
    })

    describe('with the setting off', () => {
        beforeEach(() => {
            useSessionStore().radio = { skipDisliked: false }
        })

        it('plays the current song on; the thumbs down only counts for later choices', async () => {
            const { player } = await radio()

            await dislike('r1')

            expect(addDislike).toHaveBeenCalledWith('r1')
            expect(player.state.trackId).toBe('r1')
            expect(player.state.playback).toBe('playing')
            expect(engine.switchTo).not.toHaveBeenCalled()
            expect(recordSkip).not.toHaveBeenCalled()
            expect(waiting(player)).toEqual(['r2', 'r3', 'r4'])
        })
    })

    describe.each([
        ['on', true],
        ['off', false],
    ])('with the setting %s', (_name, skipDisliked) => {
        beforeEach(() => {
            useSessionStore().radio = { skipDisliked }
        })

        it('takes a waiting song out of the songs of the radio; it does not come again', async () => {
            const { player } = await radio()

            await dislike('r3')

            expect(player.state.trackId).toBe('r1')
            expect(waiting(player).slice(0, 2)).toEqual(['r2', 'r4'])
            expect(waiting(player)).not.toContain('r3')
            // The radio filled its waiting songs up again and was told to leave the song out.
            expect(lastRequest().excludedTrackIds).toContain('r3')
        })

        it('takes the next song of the radio out of the queue when it is already there', async () => {
            const { player } = await radio()
            // Shortly before its end, the next song of the radio moves into the queue and loads.
            engine.events.timeupdate?.(190, 200)
            await flushPromises()
            expect(queued(player)).toEqual(['r1*', 'r2*'])
            expect(engine.hasPrepared).toBe(true)

            await dislike('r2')

            expect(queued(player)).toEqual(['r1*'])
            expect(engine.hasPrepared).toBe(false)
            expect(player.state.trackId).toBe('r1')
            engine.events.ended?.()
            await flushPromises()
            expect(player.state.trackId).toBe('r3')
        })
    })

    it('never skips an album or a playlist, also with the setting on', async () => {
        const player = usePlayerStore()
        player.playTracks([track('a'), track('b')], 0)
        await flushPromises()

        await dislike('a')
        await dislike('b')

        expect(player.state.trackId).toBe('a')
        expect(player.queue.items.map((item) => item.track.id)).toEqual(['a', 'b'])
        expect(engine.switchTo).not.toHaveBeenCalled()
        expect(recordSkip).not.toHaveBeenCalled()
    })

    it('never skips the shuffle of an album or a playlist', async () => {
        const player = usePlayerStore()
        player.playTracks([track('a'), track('b'), track('c')], 0, { shuffle: true })
        await flushPromises()
        const playing = player.state.trackId!
        engine.events.timeupdate?.(190, 200)
        await flushPromises()

        await dislike(playing)

        expect(player.state.trackId).toBe(playing)
        expect(player.queue.items).toHaveLength(3)
        expect(engine.switchTo).not.toHaveBeenCalled()
    })

    it('never skips a song of autoplay after the list', async () => {
        const player = usePlayerStore()
        player.playTracks([track('a')], 0)
        await flushPromises()
        engine.events.ended?.()
        await flushPromises()
        expect(player.state.trackId).toBe('auto1')

        await dislike('auto1')
        await dislike('auto2')

        expect(player.state.trackId).toBe('auto1')
        expect(waiting(player)).toContain('auto2')
    })

    it('does nothing when the thumbs down could not be saved', async () => {
        vi.mocked(addDislike).mockRejectedValue(new Error('offline'))
        const { player } = await radio()

        await dislike('r1')

        expect(player.state.trackId).toBe('r1')
        expect(engine.switchTo).not.toHaveBeenCalled()
    })

    it('does nothing when the thumbs down is taken back', async () => {
        const { player, collection } = await radio()

        await collection.setDisliked('r1', false)
        await flushPromises()

        expect(player.state.trackId).toBe('r1')
    })
})
