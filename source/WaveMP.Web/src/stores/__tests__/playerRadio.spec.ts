import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import type { RadioResult, Track, TrackPlayback } from '@/api/generated/schema'
import type { EngineEvents } from '@/player/engine'
import {
    getAutoplayTracks,
    getPlayback,
    getRadioTracks,
    recordPlay,
    recordSkip,
    reportNowPlaying,
} from '@/player/api'
import { personalStation, stationOf } from '@/player/radio'
import { playerDependencies, usePlayerStore, type PlayerEngine } from '../player'
import { useSessionStore } from '../session'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/lyrics/api', () => ({
    getLyrics: vi.fn().mockResolvedValue(null),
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

class FakeEngine implements PlayerEngine {
    position = 0
    hasPrepared = false
    loaded: { url: string; gain: number; position: number }[] = []
    readonly load = vi.fn((source: { url: string; gain: number }, position = 0) => {
        this.loaded.push({ ...source, position })
    })
    readonly prepare = vi.fn((source: { url: string; gain: number } | null) => {
        this.hasPrepared = source !== null
    })
    readonly play = vi.fn(() => {
        this.events.playing?.()
        return Promise.resolve()
    })
    readonly pause = vi.fn()
    readonly stop = vi.fn()
    readonly seek = vi.fn()
    readonly setVolume = vi.fn()
    readonly setTrackGain = vi.fn()
    readonly setEqualizer = vi.fn()
    readonly fadeOut = vi.fn()
    readonly restoreOutput = vi.fn()
    equalizerAvailable = true
    analyser: AnalyserNode | null = null

    constructor(readonly events: EngineEvents) {}

    get lastUrl(): string | undefined {
        return this.loaded.at(-1)?.url
    }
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

/** An answer of the radio with its own stream URLs, so tests see which playback was used. */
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

describe('player store: radio', () => {
    let engine: FakeEngine
    const original = { ...playerDependencies }

    beforeEach(() => {
        setActivePinia(createPinia())
        window.localStorage.clear()
        vi.mocked(getPlayback)
            .mockReset()
            .mockImplementation((id) => Promise.resolve(direct(id)))
        vi.mocked(getAutoplayTracks).mockReset().mockResolvedValue(answer('auto'))
        vi.mocked(getRadioTracks)
            .mockReset()
            .mockResolvedValueOnce(answer('r1', 'r2', 'r3', 'r4'))
            .mockResolvedValue(answer('r5', 'r6', 'r7'))
        vi.mocked(recordPlay).mockReset().mockResolvedValue(undefined)
        vi.mocked(recordSkip).mockReset().mockResolvedValue(undefined)
        vi.mocked(reportNowPlaying).mockReset().mockResolvedValue(undefined)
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

    it('replaces the queue and plays the first song the radio chose, the next ones waiting', async () => {
        const player = usePlayerStore()
        player.playTracks([track('a'), track('b')], 0)
        await flushPromises()

        player.startRadio({ station: personalStation })
        expect(player.radioStarting).toBe(true)
        await flushPromises()

        expect(vi.mocked(getRadioTracks).mock.calls[0]![0]).toEqual({
            station: personalStation,
            playedTrackIds: [],
            skippedTrackIds: [],
            excludedTrackIds: [],
            audioFormats: ['Mp3'],
            count: 10,
        })
        expect(player.radioStarting).toBe(false)
        expect(player.radio?.station).toEqual(personalStation)
        expect(queued(player)).toEqual(['r1*'])
        expect(player.state.trackId).toBe('r1')
        expect(player.state.playback).toBe('playing')
        expect(engine.lastUrl).toBe('/radio/r1')
        expect(waiting(player)).toEqual(['r2', 'r3', 'r4'])
    })

    it('goes on endlessly and tells the server the songs it played', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()

        engine.events.ended?.()
        await flushPromises()
        engine.events.ended?.()
        await flushPromises()

        expect(queued(player)).toEqual(['r1*', 'r2*', 'r3*'])
        expect(waiting(player)).toEqual(['r4', 'r5', 'r6', 'r7'])
        // The refill went out as the second song moved into the queue.
        expect(getRadioTracks).toHaveBeenCalledTimes(2)
        expect(lastRequest().playedTrackIds).toEqual(['r1'])
        expect(lastRequest().excludedTrackIds).toEqual(['r2', 'r3', 'r4'])
        expect(getAutoplayTracks).not.toHaveBeenCalled()
    })

    it('plays also while autoplay is off for the profile', async () => {
        useSessionStore().autoplay = { enabled: false, includeVideoOnly: true }
        const player = usePlayerStore()

        player.startRadio({ station: stationOf('Genre', 'rock'), name: 'Rock' })
        await flushPromises()

        expect(player.autoplayActive).toBe(true)
        expect(player.state.trackId).toBe('r1')
        expect(lastRequest().station).toEqual({ kind: 'Genre', seedId: 'rock' })
    })

    it('plays the song of a song radio first and follows it with the radio', async () => {
        const player = usePlayerStore()

        player.startRadio({ station: stationOf('Track', 's'), name: 'S' }, [track('s')])
        await flushPromises()

        expect(player.state.trackId).toBe('s')
        expect(queued(player)).toEqual(['s'])
        expect(waiting(player)).toEqual(['r1', 'r2', 'r3', 'r4'])
        expect(lastRequest().playedTrackIds).toEqual(['s'])

        engine.events.ended?.()
        await flushPromises()
        expect(player.state.trackId).toBe('r1')
    })

    it('turns repeat off, since the radio never ends', async () => {
        const player = usePlayerStore()
        player.cycleRepeat()

        player.startRadio({ station: personalStation })
        await flushPromises()

        expect(player.repeat).toBe('off')
        expect(player.state.trackId).toBe('r1')
    })

    it('records a skip and tells the radio when the user moves on before the play counted', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()
        listen(engine, 3)

        player.next()
        await flushPromises()

        expect(recordSkip).toHaveBeenCalledOnce()
        expect(vi.mocked(recordSkip).mock.calls[0]![0]).toBe('r1')
        expect(player.state.trackId).toBe('r2')

        expect(lastRequest().skippedTrackIds).toEqual(['r1'])

        // Songs the user removed from the waiting ones do not come again either.
        for (let removed = 0; removed < 3; removed++) {
            player.removeAutoplayEntry(player.autoplay[0]!.key)
        }
        await flushPromises()
        expect(lastRequest()).toMatchObject({
            playedTrackIds: ['r1', 'r2'],
            skippedTrackIds: ['r1'],
            excludedTrackIds: ['r3', 'r4', 'r5', 'r6', 'r7'],
        })
    })

    it('records no skip for a song that counted or never started', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()
        player.next()
        await flushPromises()

        listen(engine, 110)
        player.next()
        await flushPromises()

        expect(recordSkip).not.toHaveBeenCalled()
    })

    it('records skips outside the radio as well', async () => {
        const player = usePlayerStore()
        player.playTracks([track('a'), track('b')], 0)
        await flushPromises()
        listen(engine, 3)

        player.next()
        await flushPromises()

        expect(vi.mocked(recordSkip).mock.calls[0]![0]).toBe('a')
    })

    it('keeps its songs when the user adds songs to the queue; they play first', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()

        player.addToQueue([track('mine')])
        await flushPromises()

        expect(player.radio).not.toBeNull()
        expect(waiting(player)).toEqual(['r2', 'r3', 'r4'])
        engine.events.ended?.()
        await flushPromises()
        expect(player.state.trackId).toBe('mine')
        engine.events.ended?.()
        await flushPromises()
        expect(player.state.trackId).toBe('r2')
    })

    it('stops when another list plays', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()

        player.playTracks([track('a')], 0)
        await flushPromises()

        expect(player.radio).toBeNull()
        expect(getAutoplayTracks).toHaveBeenCalledWith(['a'], [], ['Mp3'], 10)
        expect(waiting(player)).toEqual(['auto'])
    })

    it('stops on request: the song plays on, its waiting songs go', async () => {
        useSessionStore().autoplay = { enabled: false, includeVideoOnly: true }
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()

        player.stopRadio()
        await flushPromises()

        expect(player.radio).toBeNull()
        expect(player.autoplayActive).toBe(false)
        expect(player.state.trackId).toBe('r1')
        expect(player.state.playback).toBe('playing')
        expect(waiting(player)).toEqual([])
    })

    it('reports a radio without songs and one whose request failed', async () => {
        vi.mocked(getRadioTracks).mockReset().mockResolvedValueOnce({ items: [] })
        const player = usePlayerStore()

        player.startRadio({ station: stationOf('Mood', 'calm'), name: 'Calm' })
        await flushPromises()
        expect(player.radio).toBeNull()
        expect(player.radioFailure).toBe('empty')
        expect(player.state.loading).toBe(false)

        vi.mocked(getRadioTracks).mockRejectedValueOnce(new Error('offline'))
        player.startRadio({ station: personalStation })
        await flushPromises()
        expect(player.radioFailure).toBe('error')
        expect(player.radio).toBeNull()
    })

    it('starts a new radio of the same kind with fresh songs', async () => {
        const player = usePlayerStore()
        player.startRadio({ station: personalStation })
        await flushPromises()

        player.startRadio({ station: personalStation })
        await flushPromises()

        expect(getRadioTracks).toHaveBeenCalledTimes(2)
        expect(queued(player)).toEqual(['r5*'])
    })
})
