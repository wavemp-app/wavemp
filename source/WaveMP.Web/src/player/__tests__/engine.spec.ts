import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
    AudioEngine,
    crossfadeUnloadDelay,
    deckPosition,
    handoverLead,
    outputRetryDelay,
    outputRetryMaxDelay,
    playResumeTimeout,
    sourceSwitchCrossfade,
    type AudioEnvironment,
    type EngineEvents,
} from '../engine'
import type { HlsAttachment, HlsSupport } from '../hls'
import { keepPlaybackState } from '../mediaSession'

/** An audio element without a browser: the tests drive time and events. */
class FakeAudio extends EventTarget {
    /**
     * The media session whose playback state the elements write like WebKit: on each play and
     * pause, also of an element that is paused already.
     */
    static webKitSession: { playbackState: MediaSessionPlaybackState } | null = null

    src = ''
    currentTime = 0
    duration = Number.NaN
    /** HAVE_ENOUGH_DATA unless a test lets the element wait for its metadata. */
    readyState = 4
    seeking = false
    paused = true
    ended = false
    volume = 1
    muted = false
    preload = ''
    error: MediaError | null = null
    readonly play = vi.fn(() => {
        if (FakeAudio.webKitSession) {
            FakeAudio.webKitSession.playbackState = 'playing'
        }

        this.paused = false
        this.dispatchEvent(new Event('playing'))
        return Promise.resolve()
    })
    readonly pause = vi.fn(() => {
        if (FakeAudio.webKitSession) {
            FakeAudio.webKitSession.playbackState = 'paused'
        }

        if (!this.paused) {
            this.paused = true
            this.dispatchEvent(new Event('pause'))
        }
    })
    readonly load = vi.fn()

    getAttribute(name: string): string | null {
        return name === 'src' && this.src !== '' ? this.src : null
    }

    removeAttribute(name: string): void {
        if (name === 'src') {
            this.src = ''
        }
    }

    advance(time: number, duration = 10): void {
        this.duration = duration
        this.currentTime = time
        this.dispatchEvent(new Event('timeupdate'))
    }

    end(): void {
        this.ended = true
        this.paused = true
        this.dispatchEvent(new Event('pause'))
        this.dispatchEvent(new Event('ended'))
    }
}

/** HLS support that records attachments; the tests resolve or reject them. */
class FakeHls implements HlsSupport {
    readonly attached: {
        media: HTMLMediaElement
        url: string
        onFatalError: (error: unknown) => void
        resolve: (attachment: HlsAttachment) => void
        reject: (error: unknown) => void
        destroy: ReturnType<typeof vi.fn<() => void>>
    }[] = []

    attach(
        media: HTMLMediaElement,
        url: string,
        onFatalError: (error: unknown) => void,
    ): Promise<HlsAttachment> {
        return new Promise((resolve, reject) => {
            this.attached.push({
                media,
                url,
                onFatalError,
                resolve,
                reject,
                destroy: vi.fn<() => void>(),
            })
        })
    }

    /** Completes the attachment with the given index. */
    async complete(index: number): Promise<void> {
        const entry = this.attached[index]!
        entry.resolve({ destroy: entry.destroy })
        await flush()
    }
}

async function flush(): Promise<void> {
    await Promise.resolve()
    await Promise.resolve()
}

/** An AudioParam that takes the target of every automation at once, so the tests can read it. */
class FakeParam {
    constructor(public value: number) {}

    readonly setTargetAtTime = vi.fn((target: number) => {
        this.value = target
    })
    readonly setValueAtTime = vi.fn((value: number) => {
        this.value = value
    })
    readonly linearRampToValueAtTime = vi.fn()
    readonly cancelScheduledValues = vi.fn()
    readonly setValueCurveAtTime = vi.fn()
}

class FakeGain {
    readonly gain = new FakeParam(1)
    readonly connect = vi.fn()
}

class FakeFilter {
    type = 'lowpass'
    readonly frequency = new FakeParam(350)
    readonly Q = new FakeParam(1)
    readonly gain = new FakeParam(0)
    readonly connect = vi.fn()
}

class FakeContext extends EventTarget {
    state = 'suspended'
    currentTime = 100
    readonly destination = {}
    readonly gains: FakeGain[] = []
    readonly filters: FakeFilter[] = []
    readonly sources: { element: unknown; connect: ReturnType<typeof vi.fn> }[] = []
    readonly analyser = { connect: vi.fn() }
    readonly resume = vi.fn(() => {
        this.state = 'running'
        return Promise.resolve()
    })
    readonly close = vi.fn(() => Promise.resolve())
    readonly suspend = vi.fn(() => {
        this.state = 'suspended'
        return Promise.resolve()
    })

    createGain(): FakeGain {
        const gain = new FakeGain()
        this.gains.push(gain)
        return gain
    }

    createBiquadFilter(): FakeFilter {
        const filter = new FakeFilter()
        this.filters.push(filter)
        return filter
    }

    createAnalyser() {
        return this.analyser
    }

    createMediaElementSource(element: unknown) {
        const source = { element, connect: vi.fn() }
        this.sources.push(source)
        return source
    }
}

interface Setup {
    engine: AudioEngine
    decks: FakeAudio[]
    events: Required<EngineEvents>
    timers: (() => void)[]
    delays: number[]
    context: FakeContext | null
    hls: FakeHls
}

function setup(withContext = false): Setup {
    const hls = new FakeHls()
    const decks: FakeAudio[] = []
    const timers: (() => void)[] = []
    const delays: number[] = []
    const context = withContext ? new FakeContext() : null
    const environment: AudioEnvironment = {
        createAudio: () => {
            const audio = new FakeAudio()
            decks.push(audio)
            return audio as unknown as HTMLAudioElement
        },
        createContext: () => context as unknown as AudioContext | null,
        webAudio: withContext,
        setTimeout: (callback, delay) => {
            delays.push(delay)
            return timers.push(callback)
        },
        clearTimeout: (handle) => {
            timers[handle - 1] = () => undefined
        },
        hls,
    }
    const events: Required<EngineEvents> = {
        timeupdate: vi.fn(),
        playing: vi.fn(),
        paused: vi.fn(),
        waiting: vi.fn(),
        ended: vi.fn(),
        advanced: vi.fn(),
        error: vi.fn(),
        interrupted: vi.fn(),
        outputStarted: vi.fn(),
        outputPaused: vi.fn(),
        outputResumed: vi.fn(),
        systemPlay: vi.fn(),
        outputLost: vi.fn(),
    }
    return {
        engine: new AudioEngine(events, environment),
        decks,
        events,
        timers,
        delays,
        context,
        hls,
    }
}

describe('AudioEngine', () => {
    let s: Setup

    beforeEach(() => {
        s = setup()
    })

    it('loads and plays a track on the first deck', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()

        expect(s.decks[0]!.src).toBe('/a')
        expect(s.decks[0]!.play).toHaveBeenCalledOnce()
        expect(s.events.playing).toHaveBeenCalledOnce()
        expect(s.engine.source).toEqual({ url: '/a', gain: 1 })
    })

    it('seeks to the start position once the metadata is known', () => {
        s.engine.load({ url: '/a', gain: 1 }, 42)
        s.decks[0]!.dispatchEvent(new Event('loadedmetadata'))

        expect(s.decks[0]!.currentTime).toBe(42)
    })

    describe('seeking before the element is there', () => {
        /** The element of the current deck right after a new source: no metadata yet. */
        function waitingForMetadata(): FakeAudio {
            const audio = s.decks[0]!
            audio.readyState = 0
            audio.currentTime = 0
            return audio
        }

        /** The metadata arrives; a browser without a start position of its own is still at 0. */
        function metadata(audio: FakeAudio, duration = 2): void {
            audio.readyState = 1
            audio.duration = duration
            audio.dispatchEvent(new Event('durationchange'))
            audio.dispatchEvent(new Event('loadedmetadata'))
        }

        /** The element finished seeking to where it was sent. */
        function seeked(audio: FakeAudio): void {
            audio.seeking = false
            audio.readyState = 4
            audio.dispatchEvent(new Event('timeupdate'))
            audio.dispatchEvent(new Event('seeked'))
        }

        it('lets a seek replace the start position of the track', () => {
            s.engine.load({ url: '/a', gain: 1 }, 42)
            const audio = waitingForMetadata()

            s.engine.seek(1)
            audio.currentTime = 0
            metadata(audio, 60)

            expect(audio.currentTime).toBe(1)
            expect(s.engine.position).toBe(1)
        })

        it('reports the sought position until the element is there', () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = waitingForMetadata()

            s.engine.seek(1)
            // Events of the element from before the seek still tell its start.
            audio.currentTime = 0
            audio.dispatchEvent(new Event('timeupdate'))
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(1, 0)
            expect(s.engine.position).toBe(1)

            metadata(audio)
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(1, 2)
            expect(audio.currentTime).toBe(1)

            audio.seeking = true
            audio.dispatchEvent(new Event('timeupdate'))
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(1, 2)

            seeked(audio)
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(1, 2)
            // From now on the element tells the position again.
            audio.currentTime = 1.25
            audio.dispatchEvent(new Event('timeupdate'))
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(1.25, 2)
        })

        it('keeps a seek the browser applied with the metadata by itself', () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = waitingForMetadata()

            s.engine.seek(1)
            audio.seeking = true
            metadata(audio)
            expect(audio.currentTime).toBe(1)

            seeked(audio)
            audio.currentTime = 0
            audio.dispatchEvent(new Event('timeupdate'))
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(0, 2)
        })

        it('clamps a seek before the metadata to the track', () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = waitingForMetadata()

            s.engine.seek(30)
            metadata(audio, 2)

            expect(audio.currentTime).toBe(2)
        })

        it('reports the newest seek while an older one still runs', () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = s.decks[0]!
            audio.duration = 10

            s.engine.seek(0)
            audio.seeking = true
            s.engine.seek(4)
            audio.currentTime = 0
            audio.dispatchEvent(new Event('seeked'))

            expect(s.engine.position).toBe(4)
        })

        it('does not take the start position of a track to the next one', () => {
            s.engine.load({ url: '/a', gain: 1 }, 42)
            s.engine.load({ url: '/b', gain: 1 })
            const audio = waitingForMetadata()

            metadata(audio, 60)

            expect(audio.currentTime).toBe(0)
            expect(s.engine.position).toBe(0)
        })

        it('starts the prepared track at its start', () => {
            s.engine.load({ url: '/a', gain: 1 })
            s.engine.seek(5)
            s.engine.prepare({ url: '/b', gain: 1 })
            const next = s.decks[1]!
            next.readyState = 0

            next.readyState = 1
            next.duration = 10
            next.dispatchEvent(new Event('loadedmetadata'))

            expect(next.currentTime).toBe(0)
        })
    })

    describe('deckPosition', () => {
        const element = (currentTime: number, readyState: number, seeking = false) => ({
            currentTime,
            readyState,
            seeking,
        })

        const sent = { position: 3, sent: true }

        it('tells the target until the element is there', () => {
            expect(deckPosition({ position: 3, sent: false }, element(0, 4))).toBe(3)
            expect(deckPosition(sent, element(0, 0))).toBe(3)
            expect(deckPosition(sent, element(0, 4, true))).toBe(3)
        })

        it('tells the time of the element once it is there or without a target', () => {
            expect(deckPosition(sent, element(3.5, 4))).toBe(3.5)
            expect(deckPosition(null, element(2, 0))).toBe(2)
            expect(deckPosition(null, element(Number.NaN, 0))).toBe(0)
        })
    })

    it('reports time, pause and the end', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.decks[0]!.advance(3, 10)
        s.engine.pause()
        s.decks[0]!.end()

        expect(s.events.timeupdate).toHaveBeenCalledWith(3, 10)
        expect(s.events.paused).toHaveBeenCalledOnce()
        expect(s.events.ended).toHaveBeenCalledOnce()
        expect(s.events.advanced).not.toHaveBeenCalled()
    })

    it('ignores a playing event the element fires after it was paused', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        const deck = s.decks[0]!
        // The element starts and queues its playing event; a pause comes before the event fires.
        deck.play.mockImplementationOnce(() => {
            deck.paused = false
            return Promise.resolve()
        })
        await s.engine.play()
        s.engine.pause()
        deck.dispatchEvent(new Event('playing'))

        expect(deck.paused).toBe(true)
        expect(s.events.playing).not.toHaveBeenCalled()
        expect(s.events.paused).toHaveBeenCalledOnce()
    })

    it('ignores a pause event the element fires after it plays again', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        const deck = s.decks[0]!
        await s.engine.play()
        // Paused and played again before the queued pause event fires.
        deck.paused = true
        await s.engine.play()
        deck.dispatchEvent(new Event('pause'))

        expect(deck.paused).toBe(false)
        expect(s.events.paused).not.toHaveBeenCalled()
    })

    it('starts the prepared track right before the current one ends', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.engine.prepare({ url: '/b', gain: 0.5 })
        expect(s.decks[1]!.src).toBe('/b')
        expect(s.engine.hasPrepared).toBe(true)

        s.decks[0]!.advance(5, 10)
        expect(s.timers).toHaveLength(0)
        s.decks[0]!.advance(9.7, 10)
        expect(s.timers).toHaveLength(1)

        s.timers[0]!()

        expect(s.decks[1]!.play).toHaveBeenCalledOnce()
        expect(s.events.advanced).toHaveBeenCalledOnce()
        expect(s.engine.source).toEqual({ url: '/b', gain: 0.5 })
        expect(s.engine.hasPrepared).toBe(false)
        // The old deck plays its last moments and is unloaded afterwards.
        expect(s.decks[0]!.src).toBe('/a')
        s.decks[0]!.end()
        expect(s.events.ended).not.toHaveBeenCalled()
        s.timers[1]!()
        expect(s.decks[0]!.src).toBe('')
        expect(handoverLead).toBeLessThan(0.1)
    })

    it('takes over at the end when the timer did not fire', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.engine.prepare({ url: '/b', gain: 1 })

        s.decks[0]!.end()

        expect(s.events.advanced).toHaveBeenCalledOnce()
        expect(s.events.ended).not.toHaveBeenCalled()
        expect(s.decks[0]!.src).toBe('')
        expect(s.decks[1]!.play).toHaveBeenCalledOnce()
    })

    it('forgets the prepared track when another one is loaded', async () => {
        s.engine.prepare({ url: '/b', gain: 1 })
        s.engine.load({ url: '/c', gain: 1 })
        await s.engine.play()
        s.decks[0]!.end()

        expect(s.decks[1]!.src).toBe('')
        expect(s.events.ended).toHaveBeenCalledOnce()
    })

    it('stops and unloads both decks', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        s.engine.prepare({ url: '/b', gain: 1 })
        await s.engine.play()

        s.engine.stop()

        expect(s.decks.map((deck) => deck.src)).toEqual(['', ''])
        expect(s.engine.source).toBeNull()
    })

    it('clamps seeking to the track', () => {
        s.engine.load({ url: '/a', gain: 1 })
        s.decks[0]!.duration = 10

        s.engine.seek(20)
        expect(s.decks[0]!.currentTime).toBe(10)
        s.engine.seek(-5)
        expect(s.decks[0]!.currentTime).toBe(0)
    })

    it('sets volume and track gain on the elements without Web Audio', async () => {
        s.engine.setVolume(0.5)
        s.engine.load({ url: '/a', gain: 0.5 })
        await s.engine.play()
        expect(s.decks[0]!.volume).toBe(0.25)

        s.engine.setTrackGain(4)
        expect(s.decks[0]!.volume).toBe(1)
    })

    it('reports errors of the current deck only', () => {
        s.engine.load({ url: '/a', gain: 1 })
        s.engine.prepare({ url: '/b', gain: 1 })

        s.decks[1]!.dispatchEvent(new Event('error'))
        expect(s.events.error).not.toHaveBeenCalled()
        s.decks[0]!.dispatchEvent(new Event('error'))
        expect(s.events.error).toHaveBeenCalledOnce()
    })

    it('reports a rejected play', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        s.decks[0]!.play.mockRejectedValueOnce(new DOMException('blocked', 'NotAllowedError'))

        await s.engine.play()

        expect(s.events.error).toHaveBeenCalledOnce()
    })

    it('attaches HLS sources through the HLS support instead of the src', async () => {
        s.engine.load({ url: '/master.m3u8', gain: 1, hls: true })

        expect(s.hls.attached).toHaveLength(1)
        expect(s.hls.attached[0]!.url).toBe('/master.m3u8')
        expect(s.hls.attached[0]!.media).toBe(s.decks[0])
        expect(s.decks[0]!.src).toBe('')
        expect(s.decks[0]!.load).not.toHaveBeenCalled()

        await s.hls.complete(0)
        s.engine.stop()

        expect(s.hls.attached[0]!.destroy).toHaveBeenCalledOnce()
    })

    it('destroys an HLS attachment that completes after another track was loaded', async () => {
        s.engine.load({ url: '/master.m3u8', gain: 1, hls: true })
        s.engine.load({ url: '/b', gain: 1 })

        await s.hls.complete(0)

        expect(s.hls.attached[0]!.destroy).toHaveBeenCalledOnce()
        expect(s.decks[0]!.src).toBe('/b')
    })

    it('reports HLS errors of the current deck only', async () => {
        s.engine.load({ url: '/a.m3u8', gain: 1, hls: true })
        s.engine.prepare({ url: '/b.m3u8', gain: 1, hls: true })

        s.hls.attached[1]!.onFatalError(new Error('fatal'))
        expect(s.events.error).not.toHaveBeenCalled()
        s.hls.attached[0]!.reject(new Error('no HLS'))
        await flush()
        expect(s.events.error).toHaveBeenCalledOnce()
    })

    it('plays an HLS stream only once it is attached', async () => {
        // The previous track is still on the deck while the stream of the next one attaches.
        s.engine.load({ url: '/a', gain: 1 })
        s.engine.load({ url: '/b.m3u8', gain: 1, hls: true })

        expect(s.decks[0]!.src).toBe('')
        const playing = s.engine.play()
        await flush()
        expect(s.decks[0]!.play).not.toHaveBeenCalled()

        await s.hls.complete(0)
        await playing

        expect(s.decks[0]!.play).toHaveBeenCalledOnce()
        expect(s.events.error).not.toHaveBeenCalled()
    })

    it('does not play an HLS stream that attached after a pause or failed to attach', async () => {
        s.engine.load({ url: '/a.m3u8', gain: 1, hls: true })
        const paused = s.engine.play()
        s.engine.pause()
        await s.hls.complete(0)
        await paused

        s.engine.load({ url: '/b.m3u8', gain: 1, hls: true })
        const failed = s.engine.play()
        s.hls.attached[1]!.reject(new Error('no HLS'))
        await failed

        expect(s.decks[0]!.play).not.toHaveBeenCalled()
        expect(s.events.error).toHaveBeenCalledOnce()
    })

    it('plays the HLS stream that replaced the one it waited for', async () => {
        s.engine.load({ url: '/a.m3u8', gain: 1, hls: true })
        const playing = s.engine.play()
        s.engine.load({ url: '/b.m3u8', gain: 1, hls: true })
        await s.hls.complete(0)
        expect(s.decks[0]!.play).not.toHaveBeenCalled()

        await s.hls.complete(1)
        await playing

        expect(s.decks[0]!.play).toHaveBeenCalledOnce()
        expect(s.hls.attached[0]!.destroy).toHaveBeenCalledOnce()
    })

    it('takes over a prepared HLS stream once it is attached', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.engine.prepare({ url: '/b.m3u8', gain: 1, hls: true })

        s.decks[0]!.end()
        expect(s.events.advanced).toHaveBeenCalledOnce()
        expect(s.decks[1]!.play).not.toHaveBeenCalled()

        await s.hls.complete(0)
        await flush()
        expect(s.decks[1]!.play).toHaveBeenCalledOnce()
    })

    it('stays paused when paused while the audio context resumes', async () => {
        s = setup(true)
        let resume: () => void = () => undefined
        s.context!.resume.mockImplementationOnce(
            () =>
                new Promise<void>((resolve) => {
                    resume = resolve
                }),
        )
        s.engine.load({ url: '/a', gain: 1 })

        const playing = s.engine.play()
        s.engine.pause()
        resume()
        await playing

        expect(s.decks[0]!.play).not.toHaveBeenCalled()
    })

    it('does not play unheard when the browser keeps the audio graph interrupted', async () => {
        s = setup(true)
        s.context!.state = 'interrupted'
        s.context!.resume.mockImplementation(() => new Promise<void>(() => undefined))
        s.engine.load({ url: '/a', gain: 1 })

        const playing = s.engine.play()
        expect(s.delays.at(-1)).toBe(playResumeTimeout)
        s.timers.at(-1)!()
        await playing

        // The elements are heard only through the graph: the path engine plays the track elsewhere.
        expect(s.decks[0]!.play).not.toHaveBeenCalled()
        expect(s.events.interrupted).toHaveBeenCalledOnce()
        expect(s.engine.outputSuspended).toBe(true)
    })

    it('routes both decks through their gains into the master with Web Audio', async () => {
        s = setup(true)
        s.engine.setVolume(0.3)
        s.engine.load({ url: '/a', gain: 0.5 })

        await s.engine.play()

        const context = s.context!
        expect(context.resume).toHaveBeenCalledOnce()
        expect(context.sources.map((source) => source.element)).toEqual(s.decks)
        const graph = graphOf(context)
        expect(graph.master.gain.value).toBe(0.3)
        expect(graph.deckGains[0]!.gain.value).toBe(0.5)
        expect(graph.deckGains[1]!.gain.value).toBe(1)
        expect(graph.master.connect).toHaveBeenCalledWith(context.analyser)
        expect(context.analyser.connect).toHaveBeenCalledWith(context.destination)
        expect(s.decks[0]!.volume).toBe(1)
        expect(s.engine.analyser).toBe(context.analyser)

        s.engine.setVolume(0.8)
        expect(graph.master.gain.value).toBe(0.8)
    })

    it('routes the decks through their fades, the equalizer and the output fade', async () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })

        await s.engine.play()

        const context = s.context!
        const graph = graphOf(context)
        expect(context.sources[0]!.connect).toHaveBeenCalledWith(graph.deckGains[0])
        expect(graph.deckGains[0]!.connect).toHaveBeenCalledWith(graph.fades[0])
        expect(graph.fades[0]!.connect).toHaveBeenCalledWith(graph.preamp)
        expect(graph.fades[1]!.connect).toHaveBeenCalledWith(graph.preamp)
        expect(graph.preamp.connect).toHaveBeenCalledWith(context.filters[0])
        context.filters.slice(0, -1).forEach((filter, index) => {
            expect(filter.connect).toHaveBeenCalledWith(context.filters[index + 1])
        })
        expect(context.filters.at(-1)!.connect).toHaveBeenCalledWith(graph.outputFade)
        expect(graph.outputFade.connect).toHaveBeenCalledWith(graph.master)
    })

    it('builds ten filters with the frequencies and types of the bands', async () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })

        await s.engine.play()

        const filters = s.context!.filters
        expect(filters.map((filter) => filter.frequency.value)).toEqual([
            31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000,
        ])
        expect(filters[0]!.type).toBe('lowshelf')
        expect(filters.slice(1, -1).every((filter) => filter.type === 'peaking')).toBe(true)
        expect(filters[9]!.type).toBe('highshelf')
    })

    it('applies an equalizer set before the graph once it is built', async () => {
        s = setup(true)
        s.engine.setEqualizer({
            enabled: true,
            preampDb: -6,
            gainsDb: [6, 0, 0, 0, 0, 0, 0, 0, 0, -3],
        })
        s.engine.load({ url: '/a', gain: 1 })

        await s.engine.play()

        const filters = s.context!.filters
        expect(filters[0]!.gain.value).toBe(6)
        expect(filters[9]!.gain.value).toBe(-3)
        expect(graphOf(s.context!).preamp.gain.value).toBeCloseTo(0.501, 3)
    })

    it('changes the equalizer smoothly during playback', async () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()

        s.engine.setEqualizer({
            enabled: true,
            preampDb: 0,
            gainsDb: [0, 0, 0, 0, 0, 4, 0, 0, 0, 0],
        })

        const band = s.context!.filters[5]!
        expect(band.gain.setTargetAtTime).toHaveBeenLastCalledWith(4, 100, 0.02)
        expect(band.gain.value).toBe(4)
    })

    it('lets the signal through unchanged when the equalizer is off', async () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.engine.setEqualizer({
            enabled: true,
            preampDb: 6,
            gainsDb: [9, 9, 9, 9, 9, 9, 9, 9, 9, 9],
        })

        s.engine.setEqualizer({
            enabled: false,
            preampDb: 6,
            gainsDb: [9, 9, 9, 9, 9, 9, 9, 9, 9, 9],
        })

        expect(s.context!.filters.every((filter) => filter.gain.value === 0)).toBe(true)
        expect(graphOf(s.context!).preamp.gain.value).toBe(1)
    })

    it('reports the equalizer as unavailable without Web Audio', () => {
        expect(s.engine.equalizerAvailable).toBe(false)
        expect(setup(true).engine.equalizerAvailable).toBe(true)
    })

    describe('with WebKit, which writes the playback state of the media session', () => {
        const session = { playbackState: 'none' as MediaSessionPlaybackState }
        let stop = (): void => undefined

        beforeEach(() => {
            FakeAudio.webKitSession = session
            // The player plays all along.
            stop = keepPlaybackState(() => 'playing', session as unknown as MediaSession)
        })

        afterEach(() => {
            stop()
            FakeAudio.webKitSession = null
        })

        it('shows playing after the old track of a takeover is unloaded', async () => {
            s.engine.load({ url: '/a', gain: 1 })
            await s.engine.play()
            s.engine.prepare({ url: '/b', gain: 1 })
            s.decks[0]!.advance(9.7, 10)
            s.timers[0]!()
            s.decks[0]!.end()

            // The old deck is unloaded: its element, paused at its end, is paused once more.
            s.timers[1]!()

            expect(s.decks[0]!.src).toBe('')
            expect(s.decks[0]!.pause).toHaveBeenCalled()
            expect(session.playbackState).toBe('playing')
        })

        it('shows playing after a crossfade', async () => {
            s = setup(true)
            s.engine.load({ url: '/a', gain: 1 })
            await s.engine.play()
            s.timers.length = 0
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.decks[0]!.advance(25, 30)
            s.timers[0]!()

            // The end of the crossfade pauses the old track.
            s.timers.at(-1)!()

            expect(s.engine.crossfading).toBe(false)
            expect(s.decks[0]!.paused).toBe(true)
            expect(session.playbackState).toBe('playing')
        })
    })

    describe('crossfade', () => {
        beforeEach(async () => {
            s = setup(true)
            s.engine.load({ url: '/a', gain: 1 })
            await s.engine.play()
            // Only the timers of the crossfade count: the one of the resumed graph has ended.
            s.timers.length = 0
            s.delays.length = 0
        })

        it('starts the next track the length of the crossfade before the end', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })

            s.decks[0]!.advance(20, 30)
            expect(s.timers).toHaveLength(0)
            s.decks[0]!.advance(24.5, 30)
            expect(s.timers).toHaveLength(1)
            expect(s.delays[0]).toBeCloseTo((30 - 24.5 - 5 - handoverLead) * 1000, 5)
        })

        it('plays both tracks with equal-power curves and unloads the old one afterwards', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.decks[0]!.advance(24.6, 30)
            s.decks[0]!.currentTime = 25

            s.timers[0]!()

            const graph = graphOf(s.context!)
            expect(s.events.advanced).toHaveBeenCalledOnce()
            expect(s.engine.crossfading).toBe(true)
            expect(s.decks[1]!.play).toHaveBeenCalledOnce()
            expect(s.decks[0]!.paused).toBe(false)
            const [fadeIn, start, duration] = graph.fades[1]!.gain.setValueCurveAtTime.mock
                .calls[0] as [Float32Array, number, number]
            expect(fadeIn[0]).toBe(0)
            expect(fadeIn.at(-1)).toBeCloseTo(1)
            expect(start).toBe(100)
            expect(duration).toBe(5)
            const [fadeOut] = graph.fades[0]!.gain.setValueCurveAtTime.mock.calls[0] as [
                Float32Array,
            ]
            expect(fadeOut[0]).toBe(1)
            expect(fadeOut.at(-1)).toBeCloseTo(0)
            expect(s.delays.at(-1)).toBe((5 + crossfadeUnloadDelay) * 1000)

            s.timers.at(-1)!()

            expect(s.engine.crossfading).toBe(false)
            expect(s.decks[0]!.src).toBe('')
            expect(s.decks[1]!.src).toBe('/b')
        })

        it('shortens the crossfade to the rest of the track when the timer comes late', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.decks[0]!.advance(24.6, 30)
            s.decks[0]!.currentTime = 28

            s.timers[0]!()

            const [, , duration] = graphOf(s.context!).fades[1]!.gain.setValueCurveAtTime.mock
                .calls[0] as [Float32Array, number, number]
            expect(duration).toBe(2)
        })

        it('ends the crossfade when paused or seeking', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.decks[0]!.advance(25, 30)
            s.timers[0]!()

            s.engine.seek(3)

            expect(s.engine.crossfading).toBe(false)
            expect(s.decks[0]!.src).toBe('')
            expect(s.decks[0]!.pause).toHaveBeenCalled()
            expect(graphOf(s.context!).fades[1]!.gain.value).toBe(1)
        })

        it('loads a track prepared during the crossfade once it ended', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.decks[0]!.advance(25, 30)
            s.timers[0]!()

            s.engine.prepare({ url: '/c', gain: 1 })

            expect(s.decks[0]!.src).toBe('/a')
            expect(s.engine.hasPrepared).toBe(true)
            s.decks[0]!.end()
            expect(s.engine.crossfading).toBe(false)
            expect(s.decks[0]!.src).toBe('/c')
            expect(s.events.ended).not.toHaveBeenCalled()
        })

        it('changes gapless after an end without a timer', () => {
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })

            s.decks[0]!.end()

            expect(s.engine.crossfading).toBe(false)
            expect(s.decks[0]!.src).toBe('')
            expect(graphOf(s.context!).fades[1]!.gain.setValueCurveAtTime).not.toHaveBeenCalled()
        })
    })

    it('changes gapless without Web Audio even with a crossfade', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })

        s.decks[0]!.advance(25, 30)
        expect(s.timers).toHaveLength(0)
        s.decks[0]!.advance(29.6, 30)
        s.timers[0]!()

        expect(s.engine.crossfading).toBe(false)
        expect(s.events.advanced).toHaveBeenCalledOnce()
    })

    it('fades the output out and back with Web Audio', async () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()
        const outputFade = graphOf(s.context!).outputFade.gain

        s.engine.fadeOut(10)
        expect(outputFade.linearRampToValueAtTime).toHaveBeenCalledWith(0, 110)

        s.engine.restoreOutput()
        expect(outputFade.cancelScheduledValues).toHaveBeenLastCalledWith(100)
        expect(outputFade.value).toBe(1)
    })

    it('fades the output out in steps of the element volume without Web Audio', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()

        s.engine.fadeOut(1)
        for (let step = 0; step < 5; step++) {
            s.timers.at(-1)!()
        }
        expect(s.decks[0]!.volume).toBeCloseTo(0.5)
        for (let step = 0; step < 5; step++) {
            s.timers.at(-1)!()
        }
        expect(s.decks[0]!.volume).toBe(0)

        s.engine.restoreOutput()
        expect(s.decks[0]!.volume).toBe(1)
    })

    it('mutes an element at no volume without Web Audio', async () => {
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()

        s.engine.setVolume(0)
        expect(s.decks[0]!.muted).toBe(true)
        s.engine.setVolume(0.5)
        expect(s.decks[0]!.muted).toBe(false)

        s.engine.fadeOut(0.1)
        s.timers.at(-1)!()
        expect(s.decks[0]!.volume).toBe(0)
        expect(s.decks[0]!.muted).toBe(true)
    })

    it('keeps the elements unmuted with Web Audio', async () => {
        s = setup(true)
        s.engine.setVolume(0)
        s.engine.load({ url: '/a', gain: 1 })
        await s.engine.play()

        expect(s.decks.every((deck) => deck.muted === false)).toBe(true)
        expect(graphOf(s.context!).master.gain.value).toBe(0)
    })

    it('tells the prepared track', () => {
        s = setup(true)
        s.engine.load({ url: '/a', gain: 1 })
        expect(s.engine.preparedSource).toBeNull()
        s.engine.prepare({ url: '/b', gain: 1 })
        expect(s.engine.preparedSource).toEqual({ url: '/b', gain: 1 })

        s.engine.load({ url: '/c', gain: 1 })
        expect(s.engine.preparedSource).toBeNull()
    })

    describe('whenReady', () => {
        it('is ready at once when the element has data', async () => {
            s.engine.load({ url: '/a', gain: 1 })

            await expect(s.engine.whenReady(1000)).resolves.toBe(true)
        })

        it('is not ready without a track', async () => {
            await expect(s.engine.whenReady(1000)).resolves.toBe(false)
        })

        it('waits for data and the end of a seek', async () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = s.decks[0]!
            audio.readyState = 1
            const ready = s.engine.whenReady(1000)

            audio.readyState = 3
            audio.seeking = true
            audio.dispatchEvent(new Event('canplay'))
            audio.seeking = false
            audio.dispatchEvent(new Event('seeked'))

            await expect(ready).resolves.toBe(true)
        })

        it('is not ready after an error, a new track, a stop or the time', async () => {
            s.engine.load({ url: '/a', gain: 1 })
            const audio = s.decks[0]!
            audio.readyState = 1

            const failed = s.engine.whenReady(1000)
            audio.dispatchEvent(new Event('error'))
            await expect(failed).resolves.toBe(false)

            const replaced = s.engine.whenReady(1000)
            s.engine.load({ url: '/b', gain: 1 })
            await expect(replaced).resolves.toBe(false)

            audio.readyState = 1
            const stopped = s.engine.whenReady(1000)
            s.engine.stop()
            await expect(stopped).resolves.toBe(false)

            s.engine.load({ url: '/c', gain: 1 })
            audio.readyState = 1
            const late = s.engine.whenReady(1000)
            expect(s.delays.at(-1)).toBe(1000)
            s.timers.at(-1)!()
            await expect(late).resolves.toBe(false)
        })
    })

    describe('resumeOutput', () => {
        it('builds and resumes the audio graph', async () => {
            s = setup(true)

            await expect(s.engine.resumeOutput()).resolves.toBe(true)
            expect(s.context!.resume).toHaveBeenCalledOnce()
            expect(s.context!.sources).toHaveLength(2)
        })

        it('tells when the browser keeps the graph suspended', async () => {
            s = setup(true)
            s.context!.resume.mockImplementation(() => new Promise<void>(() => undefined))

            const resumed = s.engine.resumeOutput(500)
            expect(s.delays.at(-1)).toBe(500)
            s.timers.at(-1)!()

            await expect(resumed).resolves.toBe(false)
        })

        it('runs without Web Audio', async () => {
            await expect(s.engine.resumeOutput()).resolves.toBe(true)
        })
    })

    describe('interruption of the audio graph', () => {
        async function playing(): Promise<FakeContext> {
            s = setup(true)
            s.engine.load({ url: '/a', gain: 1 })
            await s.engine.play()
            return s.context!
        }

        function changeState(context: FakeContext, state: string): void {
            context.state = state
            context.dispatchEvent(new Event('statechange'))
        }

        it('reports an interruption while a track should play', async () => {
            const context = await playing()

            changeState(context, 'interrupted')
            expect(s.events.interrupted).toHaveBeenCalledOnce()
            changeState(context, 'running')
            changeState(context, 'suspended')
            expect(s.events.interrupted).toHaveBeenCalledTimes(2)
        })

        it('does not report a graph that stops after a pause', async () => {
            const context = await playing()
            s.engine.pause()

            changeState(context, 'interrupted')
            expect(s.events.interrupted).not.toHaveBeenCalled()
        })

        it('reports the first start of a graph that play stopped waiting for, once', async () => {
            s = setup(true)
            const context = s.context!
            context.resume.mockImplementation(() => new Promise<void>(() => undefined))
            s.engine.load({ url: '/a', gain: 1 })
            const played = s.engine.play()
            s.timers.at(-1)!()
            await played
            expect(s.engine.outputSuspended).toBe(true)
            expect(s.events.outputStarted).not.toHaveBeenCalled()
            // Play did not start the element unheard and said so.
            expect(s.events.interrupted).toHaveBeenCalledOnce()

            // The browser starts the output late, by itself.
            changeState(context, 'running')
            expect(s.events.outputStarted).toHaveBeenCalledOnce()
            expect(s.events.interrupted).toHaveBeenCalledOnce()

            // Running again after an interruption is no first start.
            changeState(context, 'interrupted')
            changeState(context, 'running')
            expect(s.events.interrupted).toHaveBeenCalledTimes(2)
            expect(s.events.outputStarted).toHaveBeenCalledOnce()
        })

        /** The browser reports that the audio device failed and suspends the graph (Chromium). */
        function failDevice(context: FakeContext): void {
            context.dispatchEvent(new Event('error'))
            changeState(context, 'suspended')
        }

        it('starts the output anew after its audio device failed and reports it running', async () => {
            const context = await playing()
            context.resume.mockClear()

            failDevice(context)
            expect(s.events.interrupted).toHaveBeenCalledOnce()
            expect(s.delays.at(-1)).toBe(outputRetryDelay)
            expect(context.resume).not.toHaveBeenCalled()

            // No gesture: the engine tries the device again by itself, suspended first, as
            // Chromium tries it again only then.
            context.resume.mockImplementation(() => Promise.resolve())
            s.timers.at(-1)!()
            await flush()
            expect(context.suspend).toHaveBeenCalledOnce()
            expect(context.resume).toHaveBeenCalledOnce()
            expect(context.suspend.mock.invocationCallOrder[0]).toBeLessThan(
                context.resume.mock.invocationCallOrder[0]!,
            )

            changeState(context, 'running')
            expect(s.events.outputStarted).toHaveBeenCalledOnce()
            expect(s.engine.outputSuspended).toBe(false)
        })

        it('waits longer after every failed new start, up to a limit, and starts over once it runs', async () => {
            const context = await playing()
            context.resume.mockImplementation(() => new Promise<void>(() => undefined))
            const waits: number[] = []
            for (let attempt = 0; attempt < 7; attempt++) {
                failDevice(context)
                waits.push(s.delays.at(-1)!)
                s.timers.at(-1)!()
                await flush()
            }

            expect(waits).toEqual([1000, 2000, 4000, 8000, 10_000, 10_000, 10_000])
            expect(waits[0]).toBe(outputRetryDelay)
            expect(waits.at(-1)).toBe(outputRetryMaxDelay)
            expect(context.suspend).toHaveBeenCalledTimes(7)

            changeState(context, 'running')
            expect(s.events.outputStarted).toHaveBeenCalledOnce()
            failDevice(context)
            expect(s.delays.at(-1)).toBe(outputRetryDelay)
        })

        it('tries a failed device once at a time and waits for no timer once it runs', async () => {
            const context = await playing()
            context.resume.mockClear()
            failDevice(context)
            const retry = s.timers.at(-1)!
            let started: () => void = () => undefined
            context.resume.mockImplementation(
                () =>
                    new Promise<void>((resolve) => {
                        started = () => {
                            context.state = 'running'
                            resolve()
                        }
                    }),
            )

            // A tap and the handover after it ask for the output at the same time.
            s.engine.unlock()
            const resumed = s.engine.resumeOutput(500)
            await flush()
            expect(context.suspend).toHaveBeenCalledOnce()
            expect(context.resume).toHaveBeenCalledOnce()

            started()
            await expect(resumed).resolves.toBe(true)
            // Play waited for the graph, so its start is no surprise; the timer does nothing.
            changeState(context, 'running')
            retry()
            await flush()
            expect(s.events.outputStarted).not.toHaveBeenCalled()
            expect(context.suspend).toHaveBeenCalledOnce()
        })

        it('starts a device that failed while paused anew without reporting an interruption', async () => {
            const context = await playing()
            s.engine.pause()

            failDevice(context)
            s.timers.at(-1)!()
            await flush()
            changeState(context, 'running')

            expect(s.events.interrupted).not.toHaveBeenCalled()
            expect(context.suspend).toHaveBeenCalledOnce()
            expect(s.events.outputStarted).toHaveBeenCalledOnce()
        })

        it('does not start an interrupted graph anew by itself', async () => {
            const context = await playing()
            context.resume.mockClear()

            changeState(context, 'interrupted')
            s.timers.forEach((timer) => timer())
            await flush()

            expect(context.resume).not.toHaveBeenCalled()
            expect(context.suspend).not.toHaveBeenCalled()
            expect(s.events.outputStarted).not.toHaveBeenCalled()
        })

        it('reports no first start of a graph that ran within play', async () => {
            const context = await playing()

            changeState(context, 'running')
            changeState(context, 'interrupted')
            changeState(context, 'running')

            expect(s.events.outputStarted).not.toHaveBeenCalled()
        })
    })
    describe('switching the source of the same song', () => {
        const toVideo = (position: number): number => position + 20

        it('starts the other source at the mapped position and stops the old one', async () => {
            s.engine.load({ url: '/audio', gain: 1 })
            await s.engine.play()
            s.decks[0]!.advance(42, 200)

            const switched = await s.engine.switchTo({ url: '/video', gain: 0.8 }, toVideo)

            expect(switched).toBe(true)
            expect(s.decks[1]!.src).toBe('/video')
            expect(s.decks[1]!.currentTime).toBe(62)
            expect(s.decks[1]!.play).toHaveBeenCalledOnce()
            expect(s.decks[0]!.paused).toBe(true)
            expect(s.decks[0]!.src).toBe('')
            expect(s.engine.source).toEqual({ url: '/video', gain: 0.8 })
            expect(s.events.timeupdate).toHaveBeenLastCalledWith(62, 0)
        })

        it('crossfades briefly between both sources with Web Audio', async () => {
            s = setup(true)
            s.engine.load({ url: '/audio', gain: 1 })
            await s.engine.play()
            s.decks[0]!.advance(42, 200)

            await s.engine.switchTo({ url: '/video', gain: 1 }, toVideo)

            expect(s.engine.crossfading).toBe(true)
            const [, , duration] = graphOf(s.context!).fades[1]!.gain.setValueCurveAtTime.mock
                .calls[0] as [Float32Array, number, number]
            expect(duration).toBe(sourceSwitchCrossfade)
        })

        it('catches up the time the other source needed to load', async () => {
            s.engine.load({ url: '/audio', gain: 1 })
            await s.engine.play()
            s.decks[0]!.advance(42, 200)
            s.engine.prepare({ url: '/next', gain: 1 })
            s.decks[1]!.readyState = 0
            const switching = s.engine.switchTo({ url: '/video', gain: 1 }, toVideo)
            await flush()

            s.decks[0]!.currentTime = 43.5
            s.decks[1]!.readyState = 4
            s.decks[1]!.dispatchEvent(new Event('canplay'))
            await switching

            expect(s.decks[1]!.currentTime).toBe(63.5)
            expect(s.engine.source?.url).toBe('/video')
            // The next song is prepared again once the old source is gone.
            expect(s.engine.hasPrepared).toBe(true)
            expect(s.decks[0]!.src).toBe('/next')
        })

        it('keeps the old source when the other one does not become ready', async () => {
            s.engine.load({ url: '/audio', gain: 1 })
            await s.engine.play()
            s.engine.prepare({ url: '/next', gain: 1 })
            s.decks[1]!.readyState = 0
            const switching = s.engine.switchTo({ url: '/video', gain: 1 }, toVideo)
            await flush()

            s.decks[1]!.dispatchEvent(new Event('error'))

            expect(await switching).toBe(false)
            expect(s.engine.source?.url).toBe('/audio')
            expect(s.decks[0]!.paused).toBe(false)
            expect(s.decks[1]!.src).toBe('/next')
            expect(s.engine.hasPrepared).toBe(true)
            expect(s.events.error).not.toHaveBeenCalled()
        })

        it('loads the other source in place while paused', async () => {
            s.engine.load({ url: '/audio', gain: 1 })
            s.decks[0]!.advance(10, 200)

            expect(await s.engine.switchTo({ url: '/video', gain: 1 }, toVideo)).toBe(true)
            s.decks[0]!.dispatchEvent(new Event('loadedmetadata'))

            expect(s.decks[0]!.src).toBe('/video')
            expect(s.decks[0]!.currentTime).toBe(30)
            expect(s.decks[0]!.play).not.toHaveBeenCalled()
        })
    })

    describe('a source with start and end (intro and outro skipped)', () => {
        it('starts at the start of the source', () => {
            s.engine.load({ url: '/video', gain: 1, start: 20 })
            s.decks[0]!.dispatchEvent(new Event('loadedmetadata'))

            expect(s.decks[0]!.currentTime).toBe(20)
        })

        it('ends at the end of the source and reports its end as the duration', async () => {
            s.engine.load({ url: '/video', gain: 1, start: 20, end: 220 })
            s.decks[0]!.dispatchEvent(new Event('loadedmetadata'))
            await s.engine.play()

            s.decks[0]!.advance(100, 260)
            expect(s.engine.duration).toBe(220)
            expect(s.events.ended).not.toHaveBeenCalled()

            s.decks[0]!.advance(220.1, 260)
            expect(s.events.ended).toHaveBeenCalledOnce()
            expect(s.decks[0]!.paused).toBe(true)
        })

        it('moves on to the prepared song at the end of the source', async () => {
            s.engine.load({ url: '/video', gain: 1, end: 220 })
            await s.engine.play()
            s.engine.prepare({ url: '/next', gain: 1 })

            s.decks[0]!.advance(220.2, 260)

            expect(s.events.advanced).toHaveBeenCalledOnce()
            expect(s.engine.source?.url).toBe('/next')
        })
    })
})

interface Graph {
    master: FakeGain
    outputFade: FakeGain
    preamp: FakeGain
    deckGains: FakeGain[]
    fades: FakeGain[]
}

/** The gains in the order the engine creates them. */
function graphOf(context: FakeContext): Graph {
    const [master, outputFade, preamp, gainA, fadeA, gainB, fadeB] = context.gains
    return {
        master: master!,
        outputFade: outputFade!,
        preamp: preamp!,
        deckGains: [gainA!, gainB!],
        fades: [fadeA!, fadeB!],
    }
}
