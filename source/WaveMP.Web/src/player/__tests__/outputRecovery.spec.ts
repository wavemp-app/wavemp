import { describe, expect, it, vi } from 'vitest'
import type { AudioEnvironment, EngineEvents } from '../engine'
import { outputStallSeconds } from '../engine'
import { PlaybackPathEngine } from '../pathEngine'

// The audio graph of the effects path in the states WebKit of iPhone and iPad gives it, and how the
// player gets out of each of them (#376): running, suspended by the system (the headphones taken
// out, or a pause or play of the lock screen and the headphones that WebKit gives the graph instead
// of the page), interrupted (a call, another app; WebKit may keep it so until the page is reloaded)
// and running without rendering. The elements of the effects path are heard only through their
// graph, so the player must never play them while it does not run, and a pause of the system must
// always end paused. heard() is the model of what a listener hears.

/** An audio element without a browser: the tests drive time, data and events. */
class FakeAudio extends EventTarget {
    src = ''
    currentTime = 0
    duration = Number.NaN
    readyState = 4
    seeking = false
    paused = true
    ended = false
    volume = 1
    muted = false
    preload = ''
    error: MediaError | null = null
    readonly play = vi.fn(() => {
        this.paused = false
        this.dispatchEvent(new Event('playing'))
        return Promise.resolve()
    })
    readonly pause = vi.fn(() => {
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

    advance(time: number, duration = 200): void {
        this.duration = duration
        this.currentTime = time
        this.dispatchEvent(new Event('timeupdate'))
    }

    /** The system pauses the element by itself (WebKit: headphones taken out, a call). */
    pauseBySystem(): void {
        if (!this.paused) {
            this.paused = true
            this.dispatchEvent(new Event('pause'))
        }
    }

    /** The system starts the element again by itself (WebKit at the end of an interruption). */
    playBySystem(): void {
        this.paused = false
        this.dispatchEvent(new Event('playing'))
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

/**
 * An audio graph as WebKit runs it: resume() sets the state when its promise resolves and reports
 * the change in a task of its own; a stuck graph (interrupted until a reload) never resumes.
 */
class FakeContext extends EventTarget {
    state = 'suspended'
    currentTime = 0
    stuck = false
    readonly destination = {}
    /** The elements routed through this graph, which are heard only through it. */
    readonly routed: FakeAudio[] = []
    readonly resume = vi.fn(() => {
        if (this.stuck) {
            return new Promise<void>(() => undefined)
        }

        this.state = 'running'
        setTimeout(() => this.dispatchEvent(new Event('statechange')), 0)
        return Promise.resolve()
    })
    readonly suspend = vi.fn(() => {
        this.state = 'suspended'
        setTimeout(() => this.dispatchEvent(new Event('statechange')), 0)
        return Promise.resolve()
    })
    readonly close = vi.fn(() => {
        this.state = 'closed'
        return Promise.resolve()
    })
    createGain = () => new FakeNode()
    createBiquadFilter = () => new FakeNode()
    createAnalyser = () => new FakeNode()
    createMediaElementSource = (element: FakeAudio) => {
        this.routed.push(element)
        return new FakeNode()
    }

    /** The browser changes the state by itself and reports it at once. */
    change(state: string): void {
        this.state = state
        this.dispatchEvent(new Event('statechange'))
    }
}

/** Lets all pending promises and tasks of the engine settle. */
async function settle(): Promise<void> {
    for (let i = 0; i < 3; i++) {
        await new Promise((resolve) => setTimeout(resolve, 0))
    }
}

function setup(supported = true) {
    const elements: FakeAudio[] = []
    const contexts: FakeContext[] = []
    const timers: (() => void)[] = []
    const environment: AudioEnvironment = {
        createAudio: () => {
            const audio = new FakeAudio()
            elements.push(audio)
            return audio as unknown as HTMLAudioElement
        },
        // Every effects path builds a graph of its own.
        createContext: () => {
            const context = new FakeContext()
            contexts.push(context)
            return context as unknown as AudioContext
        },
        webAudio: true,
        setTimeout: (callback) => timers.push(callback),
        clearTimeout: (handle) => {
            timers[handle - 1] = () => undefined
        },
    }
    const events = {
        timeupdate: vi.fn<(position: number, duration: number) => void>(),
        playing: vi.fn<() => void>(),
        paused: vi.fn<(bySystem?: boolean) => void>(),
        waiting: vi.fn<() => void>(),
        ended: vi.fn<() => void>(),
        advanced: vi.fn<() => void>(),
        error: vi.fn<(error: unknown) => void>(),
        interrupted: vi.fn<() => void>(),
        outputStarted: vi.fn<() => void>(),
        outputPaused: vi.fn<() => void>(),
        outputResumed: vi.fn<() => void>(),
        systemPlay: vi.fn<() => void>(),
        outputLost: vi.fn<() => void>(),
    } satisfies Required<EngineEvents>
    const engine = new PlaybackPathEngine(events, { supported, environment })
    // The first effects path owns the first two elements, the plain path the next two.
    const [effectsA, effectsB, plainA] = elements as [FakeAudio, FakeAudio, FakeAudio]
    return { engine, events, elements, contexts, timers, effectsA, effectsB, plainA }
}

type Setup = ReturnType<typeof setup>

/** The graph of the effects path the engine built first. */
function graph(s: Setup): FakeContext {
    return s.contexts[0]!
}

/**
 * Whether a listener hears the track: an element plays, and it is heard on its own (the plain
 * path) or through a graph that runs and whose clock goes on.
 */
function heard(s: Setup, clockRuns = true): boolean {
    return s.elements.some((element) => {
        if (element.paused || element.src === '') {
            return false
        }

        const owner = s.contexts.find((context) => context.routed.includes(element))
        return !owner || (owner.state === 'running' && clockRuns)
    })
}

/** A track that plays on the effects path at the position. */
async function playing(s: Setup, position = 42, url = '/a'): Promise<void> {
    s.engine.load({ url, gain: 1 })
    await s.engine.play()
    await settle()
    s.effectsA.advance(position)
}

/** The track plays on for a while: the element and the clock of its graph go on together. */
function playOn(element: FakeAudio, context: FakeContext | null, seconds: number): void {
    for (let step = 0; step < seconds * 4; step++) {
        if (context) {
            context.currentTime += 0.25
        }

        element.advance(element.currentTime + 0.25)
    }
}

/** WebKit when the headphones are taken out: every element that sounds and the graph pause. */
function headphonesOut(s: Setup, graphFirst: boolean): void {
    const pauseElements = (): void => s.elements.forEach((element) => element.pauseBySystem())
    if (graphFirst) {
        s.contexts.forEach((context) => context.change('suspended'))
        pauseElements()
    } else {
        pauseElements()
        s.contexts.forEach((context) => context.change('suspended'))
    }
}

describe('the audio graph of the effects path', () => {
    describe('running', () => {
        it('plays heard through the graph and keeps doing so while its clock goes on', async () => {
            const s = setup()
            await playing(s)

            playOn(s.effectsA, graph(s), outputStallSeconds * 3)

            expect(s.engine.path).toBe('effects')
            expect(heard(s)).toBe(true)
            expect(s.engine.effectsPending).toBe(false)
        })

        it('takes its own pause and the end of a track for no pause of the system', async () => {
            const s = setup()
            await playing(s)

            s.engine.pause()
            await s.engine.play()
            await settle()

            expect(s.events.paused).toHaveBeenCalledWith(false)
            expect(s.events.paused).not.toHaveBeenCalledWith(true)
            expect(heard(s)).toBe(true)
        })
    })

    describe('suspended by the system (headphones taken out)', () => {
        it.each([false, true])(
            'pauses the player and plays nothing elsewhere (graph reported first: %s)',
            async (graphFirst) => {
                const s = setup()
                await playing(s, 42)

                headphonesOut(s, graphFirst)
                await settle()

                expect(s.events.paused).toHaveBeenLastCalledWith(true)
                expect(heard(s)).toBe(false)
                expect(s.elements.every((element) => element.paused)).toBe(true)
                expect(s.plainA.play).not.toHaveBeenCalled()
                expect(s.engine.path).toBe('effects')
                expect(s.engine.effectsPending).toBe(false)
                expect(s.engine.position).toBe(42)
            },
        )

        it('pauses both songs of a crossfade', async () => {
            const s = setup()
            s.engine.load({ url: '/a', gain: 1, crossfade: 0 })
            await s.engine.play()
            await settle()
            s.effectsA.advance(190, 200)
            s.engine.prepare({ url: '/b', gain: 1, crossfade: 5 })
            s.effectsA.advance(195, 200)
            // The handover timer starts the next song and the fade of the previous one.
            s.timers.at(-1)!()
            expect(s.effectsA.paused).toBe(false)
            expect(s.effectsB.paused).toBe(false)

            headphonesOut(s, false)
            await settle()

            expect(s.events.paused).toHaveBeenLastCalledWith(true)
            expect(heard(s)).toBe(false)
            expect(s.engine.source?.url).toBe('/b')
        })

        it('resumes the graph before it plays again, so the song is heard', async () => {
            const s = setup()
            await playing(s, 42)
            headphonesOut(s, false)
            await settle()
            const context = graph(s)
            context.resume.mockClear()
            s.effectsA.play.mockImplementation(() => {
                // The graph runs before the element starts: it is heard from its first moment.
                expect(context.state).toBe('running')
                s.effectsA.paused = false
                s.effectsA.dispatchEvent(new Event('playing'))
                return Promise.resolve()
            })

            await s.engine.play()
            await settle()

            expect(context.resume).toHaveBeenCalledOnce()
            expect(s.engine.path).toBe('effects')
            expect(heard(s)).toBe(true)
            expect(s.engine.position).toBe(42)
        })

        it('pauses when the pause of the lock screen reaches the graph instead of the page', async () => {
            const s = setup()
            await playing(s, 42)

            // WebKit suspends the graph alone; the element would play on unheard.
            graph(s).change('suspended')
            await settle()

            expect(s.events.paused).toHaveBeenLastCalledWith(true)
            expect(s.effectsA.paused).toBe(true)
            expect(s.plainA.play).not.toHaveBeenCalled()
            expect(heard(s)).toBe(false)
        })

        it('pauses the plain path when the pause of the lock screen reaches the graph', async () => {
            const s = setup()
            await playing(s, 42)
            // An interruption in the foreground moved the song to the plain path.
            graph(s).stuck = true
            graph(s).change('interrupted')
            await settle()
            expect(s.engine.path).toBe('plain')
            graph(s).stuck = false
            graph(s).change('running')
            await settle()

            graph(s).change('suspended')
            await settle()

            expect(s.events.paused).toHaveBeenLastCalledWith(true)
            expect(s.plainA.paused).toBe(true)
            expect(heard(s)).toBe(false)
        })

        it('plays again when the play of the lock screen reaches the graph', async () => {
            const s = setup()
            await playing(s, 42)
            graph(s).change('suspended')
            await settle()

            graph(s).change('running')
            await settle()

            expect(s.events.systemPlay).toHaveBeenCalledOnce()
        })

        it('takes a run of the graph it asked for itself for no play of the system', async () => {
            const s = setup()
            await playing(s, 42)
            headphonesOut(s, false)
            await settle()

            await s.engine.play()
            await settle()

            expect(s.events.systemPlay).not.toHaveBeenCalled()
            expect(heard(s)).toBe(true)
        })

        it('leaves a suspended graph of other browsers to the interruption', async () => {
            const s = setup(false)
            await playing(s, 42)

            graph(s).change('suspended')
            await settle()

            expect(s.events.paused).not.toHaveBeenCalledWith(true)
            expect(s.engine.path).toBe('plain')
            expect(heard(s)).toBe(true)
        })
    })

    describe('interrupted (a call or another app)', () => {
        it('pauses with the elements and ends paused at the position', async () => {
            const s = setup()
            await playing(s, 42)

            s.effectsA.pauseBySystem()
            graph(s).stuck = true
            graph(s).change('interrupted')
            await settle()

            expect(s.events.paused).toHaveBeenLastCalledWith(true)
            expect(heard(s)).toBe(false)
            expect(s.engine.paused).toBe(true)
            expect(s.engine.position).toBe(42)
        })

        it('does not play unheard when the system starts the element while the graph stays interrupted', async () => {
            const s = setup()
            await playing(s, 42)
            s.effectsA.pauseBySystem()
            graph(s).stuck = true
            graph(s).change('interrupted')
            await settle()

            // The end of the interruption: WebKit plays the element again, the graph stays.
            s.effectsA.playBySystem()
            await settle()

            expect(s.engine.path).toBe('plain')
            expect(s.plainA.paused).toBe(false)
            expect(heard(s)).toBe(true)
        })

        it('plays on the plain path and builds a new graph with the next gesture', async () => {
            const s = setup()
            await playing(s, 42)
            s.effectsA.pauseBySystem()
            graph(s).stuck = true
            graph(s).change('interrupted')
            await settle()

            // Play of the page: the graph does not run again within the time.
            const played = s.engine.play()
            await settle()
            s.timers.at(-1)!()
            await played
            await settle()
            expect(s.engine.path).toBe('plain')
            expect(heard(s)).toBe(true)

            // The next tap: the old graph cannot come back, a new one does.
            s.plainA.dispatchEvent(new Event('loadedmetadata'))
            s.plainA.advance(50)
            s.engine.resumeEffects()
            await settle()

            expect(s.contexts).toHaveLength(2)
            expect(graph(s).close).toHaveBeenCalledOnce()
            const fresh = s.contexts[1]!
            expect(fresh.state).toBe('running')
            expect(s.engine.path).toBe('effects')
            const playingElement = s.elements.find((element) => !element.paused)
            expect(fresh.routed).toContain(playingElement)
            expect(playingElement?.currentTime).toBe(50)
            expect(heard(s)).toBe(true)
            expect(s.engine.effectsPending).toBe(false)
        })

        it('waits paused and says so when the plain path cannot start either', async () => {
            const s = setup()
            await playing(s, 42)
            s.plainA.play.mockRejectedValue(new DOMException('gesture', 'NotAllowedError'))

            graph(s).stuck = true
            graph(s).change('interrupted')
            await settle()

            expect(s.events.outputLost).toHaveBeenCalledOnce()
            expect(s.engine.paused).toBe(true)
            expect(heard(s)).toBe(false)
            expect(s.engine.effectsPending).toBe(true)
        })
    })

    describe('running but not rendering (its clock stands still)', () => {
        it('moves to the plain path and builds a new graph with the next gesture', async () => {
            const s = setup()
            await playing(s, 42)

            // The element plays on, the clock of the graph does not.
            playOn(s.effectsA, null, outputStallSeconds + 0.5)
            await settle()

            expect(s.engine.effectsPending).toBe(true)
            expect(s.engine.path).toBe('plain')
            expect(heard(s)).toBe(true)

            s.engine.resumeEffects()
            await settle()

            expect(s.contexts).toHaveLength(2)
            expect(s.engine.path).toBe('effects')
            expect(heard(s)).toBe(true)
        })

        it('does not take a seek for a still clock', async () => {
            const s = setup()
            await playing(s, 42)

            s.engine.seek(48)
            s.effectsA.dispatchEvent(new Event('seeked'))
            playOn(s.effectsA, graph(s), outputStallSeconds * 2)

            expect(s.engine.path).toBe('effects')
            expect(s.engine.effectsPending).toBe(false)
        })

        it('is not watched where the browser does not need the plain path', async () => {
            const s = setup(false)
            await playing(s, 42)

            playOn(s.effectsA, null, outputStallSeconds * 2)
            await settle()

            expect(s.engine.path).toBe('effects')
            expect(s.engine.effectsPending).toBe(false)
        })
    })
})
