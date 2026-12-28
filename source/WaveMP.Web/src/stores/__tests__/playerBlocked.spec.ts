import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import type { Track, TrackPlayback } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import type { DeckSource, EngineEvents } from '@/player/engine'
import { getPlayback } from '@/player/api'
import { playerDependencies, usePlayerStore, type PlayerEngine } from '../player'

// The browser may refuse to start a song without a gesture of the user (WebKit on iPhone, iPad and
// Safari). The player lets the audio elements start within every gesture until all of them may,
// and a refused start of a song that should play shows as a notice of its own, not as a pause.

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

/** What the browser answers to a play it does not allow without a gesture of the user. */
const refused = new DOMException('User gesture required for audio rate change', 'NotAllowedError')

describe('player store: a start the browser refuses', () => {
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

    /** Plays the first song and lets the second one take over at its end. */
    async function advanceToSecond(): Promise<FakeEngine> {
        const player = usePlayerStore()
        player.playTracks(abc, 0)
        await flushPromises()
        const current = engine!
        current.events.timeupdate?.(195, 200)
        await flushPromises()
        expect(current.prepare).toHaveBeenCalled()
        current.events.advanced?.()
        return current
    }

    it('shows the refused start of the next song as a notice instead of a pause', async () => {
        const player = usePlayerStore()
        const current = await advanceToSecond()

        current.events.error?.(refused)

        expect(player.current?.track.id).toBe('b')
        expect(player.playback).toBe('paused')
        expect(player.loading).toBe(false)
        expect(player.message).toBe('blocked')
        expect(player.state.message).toBe('blocked')
    })

    it('ends the notice when the user plays the song', async () => {
        const player = usePlayerStore()
        const current = await advanceToSecond()
        current.events.error?.(refused)
        const plays = current.play.mock.calls.length

        player.play()
        await flushPromises()

        expect(current.play.mock.calls.length).toBe(plays + 1)
        expect(player.playback).toBe('playing')
        expect(player.message).toBeNull()
    })

    it('ends the notice once the song plays after all', async () => {
        const player = usePlayerStore()
        const current = await advanceToSecond()
        current.events.error?.(refused)

        current.events.playing?.()

        expect(player.playback).toBe('playing')
        expect(player.message).toBeNull()
    })

    it('shows no notice for a refused start while the player waits paused', async () => {
        const player = usePlayerStore()
        player.playTracks(abc, 0)
        await flushPromises()
        player.pause()

        engine!.events.error?.(refused)

        expect(player.playback).toBe('paused')
        expect(player.message).toBeNull()
    })

    it('lets the audio elements start within every gesture until all of them may', () => {
        usePlayerStore()
        // A click a script sends is no gesture of the user.
        let byUser = false
        playerDependencies.userGesture = () => byUser
        document.dispatchEvent(new Event('click'))
        expect(engine).toBeNull()

        byUser = true

        document.dispatchEvent(new Event('touchend'))
        const created = engine!
        expect(created.unlockElements).toHaveBeenCalledOnce()

        document.dispatchEvent(new Event('click'))
        expect(created.unlockElements).toHaveBeenCalledTimes(2)

        created.elementsLocked = false
        document.dispatchEvent(new Event('keydown'))
        expect(created.unlockElements).toHaveBeenCalledTimes(3)
        document.dispatchEvent(new Event('click'))
        expect(created.unlockElements).toHaveBeenCalledTimes(3)
    })
})
