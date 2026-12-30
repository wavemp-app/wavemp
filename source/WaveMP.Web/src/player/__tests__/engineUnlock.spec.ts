import { describe, expect, it, vi } from 'vitest'
import { AudioEngine, type AudioEnvironment, type EngineEvents } from '../engine'
import type { HlsAttachment, HlsSupport } from '../hls'

/** An audio element that records what the engine does with it. */
class FakeAudio extends EventTarget {
    src = ''
    currentTime = 0
    duration = Number.NaN
    readyState = 4
    seeking = false
    paused = true
    ended = false
    volume = 1
    preload = ''
    error: MediaError | null = null
    readonly play = vi.fn(() => {
        this.paused = false
        this.dispatchEvent(new Event('playing'))
        return Promise.resolve()
    })
    readonly pause = vi.fn(() => {
        this.paused = true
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
}

class FakeNode {
    readonly gain = {
        value: 1,
        setTargetAtTime: vi.fn(),
        setValueAtTime: vi.fn(),
        linearRampToValueAtTime: vi.fn(),
        cancelScheduledValues: vi.fn(),
        setValueCurveAtTime: vi.fn(),
    }
    readonly frequency = { value: 0, setTargetAtTime: vi.fn(), setValueAtTime: vi.fn() }
    readonly Q = { value: 0, setTargetAtTime: vi.fn(), setValueAtTime: vi.fn() }
    type = ''
    readonly connect = vi.fn()
}

class FakeContext extends EventTarget {
    state = 'suspended'
    currentTime = 0
    readonly destination = {}
    readonly resume = vi.fn(() => {
        this.state = 'running'
        return Promise.resolve()
    })
    readonly close = vi.fn(() => Promise.resolve())
    createGain = () => new FakeNode()
    createBiquadFilter = () => new FakeNode()
    createAnalyser = () => new FakeNode()
    createMediaElementSource = (_element: unknown) => new FakeNode()
}

/** HLS support whose streams attach only when the test lets them. */
class PendingHls implements HlsSupport {
    readonly attached: string[] = []

    attach(_media: HTMLMediaElement, url: string): Promise<HlsAttachment> {
        this.attached.push(url)
        return new Promise(() => undefined)
    }
}

function setup(withContext: boolean) {
    const decks: FakeAudio[] = []
    const context = withContext ? new FakeContext() : null
    const hls = new PendingHls()
    const environment: AudioEnvironment = {
        hls,
        createAudio: () => {
            const audio = new FakeAudio()
            decks.push(audio)
            return audio as unknown as HTMLAudioElement
        },
        createContext: () => context as unknown as AudioContext | null,
        webAudio: withContext,
        setTimeout: () => 0,
        clearTimeout: () => undefined,
    }
    const events: EngineEvents = { playing: vi.fn(), paused: vi.fn(), error: vi.fn() }
    return { engine: new AudioEngine(events, environment), decks, context, events, hls }
}

describe('AudioEngine.unlock', () => {
    it('resumes the audio graph and loads the empty decks without playing', () => {
        const { engine, decks, context, events } = setup(true)
        engine.unlock()

        expect(context?.resume).toHaveBeenCalledOnce()
        expect(decks.every((deck) => deck.load.mock.calls.length === 1)).toBe(true)
        expect(decks.every((deck) => deck.play.mock.calls.length === 0)).toBe(true)
        expect(events.playing).not.toHaveBeenCalled()
    })

    it('loads a paused track again with its source and works without Web Audio', async () => {
        const { engine, decks } = setup(false)
        engine.load({ url: '/a', gain: 1 })
        const loads = decks.map((deck) => deck.load.mock.calls.length)
        engine.unlock()

        expect(decks[0]?.load.mock.calls.length).toBeGreaterThan(loads[0] ?? 0)
        expect(decks[1]?.load.mock.calls.length).toBe((loads[1] ?? 0) + 1)
        expect(decks[0]?.src).toBe('/a')
        await engine.play()
        expect(decks[0]?.play).toHaveBeenCalledOnce()
    })
})

describe('AudioEngine.unlockElements', () => {
    it('loads every element once, the prepared track again at its position', () => {
        const { engine, decks } = setup(true)
        engine.load({ url: '/a', gain: 1 })
        engine.prepare({ url: '/b', gain: 1, start: 4 })
        const next = decks[1]!
        expect(engine.elementsLocked).toBe(true)
        const loads = next.load.mock.calls.length

        engine.unlockElements()

        // Within the gesture, so WebKit lets the prepared deck start when it takes over.
        expect(next.load.mock.calls.length).toBeGreaterThan(loads)
        expect(next.src).toBe('/b')
        expect(engine.preparedSource?.url).toBe('/b')
        expect(engine.elementsLocked).toBe(false)
        next.duration = 10
        next.dispatchEvent(new Event('loadedmetadata'))
        expect(next.currentTime).toBe(4)

        // Once per element: later gestures load nothing again.
        const after = decks.map((deck) => deck.load.mock.calls.length)
        engine.unlockElements()
        expect(decks.map((deck) => deck.load.mock.calls.length)).toEqual(after)
    })

    it('counts an element that played as unlocked without loading it again', async () => {
        const { engine, decks } = setup(true)
        engine.load({ url: '/a', gain: 1 })
        await engine.play()
        const current = decks[0]!
        const loads = current.load.mock.calls.length

        engine.unlockElements()

        expect(current.load.mock.calls.length).toBe(loads)
        expect(current.paused).toBe(false)
        expect(decks[1]?.load).toHaveBeenCalledOnce()
        expect(engine.elementsLocked).toBe(false)
    })

    it('loads a prepared HLS stream within the gesture although it attaches later', () => {
        const { engine, decks, hls } = setup(true)
        engine.load({ url: '/a', gain: 1 })
        engine.prepare({ url: '/b.m3u8', gain: 1, hls: true })
        const next = decks[1]!
        const loads = next.load.mock.calls.length

        engine.unlockElements()

        expect(next.load.mock.calls.length).toBeGreaterThan(loads)
        expect(hls.attached).toEqual(['/b.m3u8', '/b.m3u8'])
        expect(engine.elementsLocked).toBe(false)
    })

    it('loads a track again that still loads when the first play builds the graph', async () => {
        const { engine, decks, context } = setup(true)
        engine.load({ url: '/a', gain: 1, start: 3 })
        engine.prepare({ url: '/b', gain: 1 })
        const [current, next] = [decks[0]!, decks[1]!]
        // The first tap: the gesture loads the elements again (they have no data yet), then play
        // builds the graph and attaches their sources.
        for (const deck of decks) {
            deck.load.mockImplementation(() => {
                deck.readyState = 0
            })
        }
        const before = decks.map((deck) => deck.load.mock.calls.length)
        engine.unlockElements()
        const loads = decks.map((deck) => deck.load.mock.calls.length)
        // As many loads again as the gesture made.
        const again = loads.map((count, index) => 2 * count - before[index]!)
        const sources = vi.spyOn(context!, 'createMediaElementSource')

        await engine.play()

        expect(sources.mock.calls.map(([element]) => element)).toEqual([current, next])
        expect(decks.map((deck) => deck.load.mock.calls.length)).toEqual(again)
        expect(again[0]).toBeGreaterThan(loads[0]!)
        expect([current.src, next.src]).toEqual(['/a', '/b'])
        expect(current.play).toHaveBeenCalledOnce()
        current.duration = 10
        current.dispatchEvent(new Event('loadedmetadata'))
        expect(current.currentTime).toBe(3)
    })

    it('keeps the data of loaded tracks when the first play builds the graph', async () => {
        const { engine, decks } = setup(true)
        engine.load({ url: '/a', gain: 1 })
        engine.prepare({ url: '/b', gain: 1 })
        const loads = decks.map((deck) => deck.load.mock.calls.length)

        await engine.play()

        expect(decks.map((deck) => deck.load.mock.calls.length)).toEqual(loads)
        expect(decks[0]?.play).toHaveBeenCalledOnce()
    })

    it('reports a refused start of the next track, which waits paused', async () => {
        const { engine, decks, events } = setup(true)
        engine.load({ url: '/a', gain: 1 })
        engine.prepare({ url: '/b', gain: 1 })
        await engine.play()
        const refused = new DOMException('User gesture required', 'NotAllowedError')
        decks[1]!.play.mockImplementationOnce(() => Promise.reject(refused))

        decks[0]!.dispatchEvent(new Event('ended'))
        await Promise.resolve()
        await Promise.resolve()

        expect(events.error).toHaveBeenCalledWith(refused)
        expect(engine.source?.url).toBe('/b')
        expect(engine.paused).toBe(true)
    })
})
