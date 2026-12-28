import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import type { Track, TrackPlayback } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import type { DeckSource, EngineEvents } from '@/player/engine'
import { getPlayback } from '@/player/api'
import { playerDependencies, usePlayerStore, type PlayerEngine } from '../player'

// A pause of the system (WebKit of iPhone and iPad when the headphones are taken out, a call or
// another app) always ends in the paused state of the player, also while a song waits for data
// (HLS); a play the system gives the audio graph plays again; and when the sound was interrupted and
// nothing could take over, the player waits paused with a notice of its own (#376).

vi.mock('@/lyrics/api', () => ({
    getLyrics: vi.fn(() => Promise.resolve(null)),
}))

vi.mock('@/player/api', () => ({
    getPlayback: vi.fn(),
    getVideoPlayback: vi.fn(),
    recordPlay: vi.fn(() => Promise.resolve()),
    recordSkip: vi.fn(() => Promise.resolve()),
    getRadioTracks: vi.fn(),
    reportNowPlaying: vi.fn(() => Promise.resolve()),
}))

class FakeEngine implements PlayerEngine {
    position = 0
    hasPrepared = false
    equalizerAvailable = true
    analyser: AnalyserNode | null = null
    paused: boolean | undefined = undefined
    elementsLocked = true
    readonly load = vi.fn()
    readonly prepare = vi.fn((source: DeckSource | null) => {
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
    readonly unlockElements = vi.fn()
    readonly resumeEffects = vi.fn()

    constructor(readonly events: EngineEvents) {}
}

function track(id: string): Track {
    return fixture({ id, title: id.toUpperCase(), hasAudio: true, durationMilliseconds: 200_000 })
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

const abc = [track('a'), track('b'), track('c')]

describe('player store: a pause of the system and a sound that could not be restored', () => {
    let engine: FakeEngine | null
    const original = { ...playerDependencies }

    beforeEach(() => {
        setActivePinia(createPinia())
        window.localStorage.clear()
        engine = null
        vi.mocked(getPlayback).mockReset()
        vi.mocked(getPlayback).mockImplementation((id) => Promise.resolve(direct(id)))
        playerDependencies.createEngine = (events) => (engine = new FakeEngine(events))
        playerDependencies.audioFormats = () => ['Mp3']
        playerDependencies.random = () => 0
        playerDependencies.mediaSession = false
        playerDependencies.userGesture = () => true
    })

    afterEach(() => {
        Object.assign(playerDependencies, original)
    })

    async function playingFirst(): Promise<FakeEngine> {
        const player = usePlayerStore()
        player.playTracks(abc, 0)
        await flushPromises()
        expect(player.playback).toBe('playing')
        return engine!
    }

    it('pauses when the system pauses the song', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()

        current.events.paused?.(true)

        expect(player.playback).toBe('paused')
        expect(player.loading).toBe(false)
    })

    it('pauses when the system pauses a song that waits for data', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        current.events.waiting?.()
        expect(player.loading).toBe(true)

        current.events.paused?.(true)

        expect(player.playback).toBe('paused')
        expect(player.loading).toBe(false)
        expect(player.state.playback).toBe('paused')
    })

    it('keeps playing through the pause of an element that loads the next source', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        current.events.waiting?.()

        current.events.paused?.(false)

        expect(player.playback).toBe('playing')
    })

    it('plays again when the system gives the play to the audio graph', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        current.events.paused?.(true)
        const plays = current.play.mock.calls.length

        current.events.systemPlay?.()
        await flushPromises()

        expect(current.play.mock.calls.length).toBe(plays + 1)
        expect(player.playback).toBe('playing')
    })

    it('does not start a player the user paused when the system plays the graph', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        player.stop()
        const plays = current.play.mock.calls.length

        current.events.systemPlay?.()
        await flushPromises()

        expect(current.play.mock.calls.length).toBe(plays)
        expect(player.playback).toBe('idle')
    })

    it('waits paused with a notice when the sound could not be restored', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()

        current.events.outputLost?.()

        expect(player.playback).toBe('paused')
        expect(player.loading).toBe(false)
        expect(player.message).toBe('interrupted')
        expect(player.state.message).toBe('interrupted')
        expect(player.current?.track.id).toBe('a')
    })

    it('ends the notice when the user plays the song', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        current.events.outputLost?.()
        const plays = current.play.mock.calls.length

        player.play()
        await flushPromises()

        expect(current.play.mock.calls.length).toBe(plays + 1)
        expect(player.playback).toBe('playing')
        expect(player.message).toBeNull()
    })

    it('ends the notice once the song plays after all', async () => {
        const player = usePlayerStore()
        const current = await playingFirst()
        current.events.outputLost?.()

        current.events.playing?.()

        expect(player.playback).toBe('playing')
        expect(player.message).toBeNull()
    })
})
