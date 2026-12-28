import type { Page } from '@playwright/test'

// A model of how WebKit on iPhone and iPad pauses and interrupts the audio of a page by itself, for
// the WebKit of Playwright, which knows nothing of headphones, calls or the lock screen (#376). It is
// taken from the sources of WebKit (MediaSessionManagerIOS, AudioContext, MediaElementSession):
//
// - Headphones taken out (a change of the audio route with "old device unavailable"): WebKit pauses
//   every session that can produce audio, each element that sounds and every audio graph, which it
//   suspends like a player of its own (state "suspended"). Which of them the page hears of first
//   varies, so the model can report the graph first or the elements first.
// - A pause or play of the lock screen or the headphones goes to the first session that may take
//   it. That may be the audio graph instead of an element: WebKit then only suspends or resumes the
//   graph, the action handlers of the page never run, and its elements play on unheard.
// - A call or another app interrupts every session: the elements pause and the graph is
//   "interrupted"; WebKit keeps the promise of resume() pending as long as it interrupts the graph,
//   which may last until the page is reloaded. At the end of the interruption WebKit may start the
//   elements again by itself while the graph stays interrupted.
// - A graph may also report "running" while it renders nothing (its clock stands still).
//
// What a listener hears is measured, not assumed (heard): an element that plays is heard on its own
// when it is not routed through Web Audio (and not muted), or through a graph that really runs, whose
// clock goes on and whose analyser carries a signal. The model wraps AudioContext only to note the
// graphs, the routed elements and the analysers; the app uses them unchanged.

/** Touch points of an iPhone and an iPad. */
const appleTouchPoints = 5

/** What heard found. */
export interface Hearing {
    /** Whether a listener hears the song. */
    readonly heard: boolean
    /** How: through an audio graph (effects) or an element of its own (plain); null when silent. */
    readonly through: 'graph' | 'element' | null
    /** Elements that play (not paused, with a source), heard or not. */
    readonly playing: number
}

/** State of the model in the page. */
interface SystemAudioWindow {
    e2eAudio: {
        readonly contexts: AudioContext[]
        readonly routed: Map<HTMLMediaElement, AudioContext>
        readonly analysers: Map<AudioContext, AnalyserNode[]>
        readonly elements: Set<HTMLMediaElement>
        /** Graphs the model keeps interrupted or lets report "running" while they render nothing. */
        readonly faked: Map<AudioContext, 'interrupted' | 'running'>
    }
}

/** iPhone and iPad as the player recognizes them: Web Audio, touch points and gesture events. */
export async function emulateAppleDevice(page: Page): Promise<void> {
    await page.addInitScript((touchPoints) => {
        if (!('GestureEvent' in window)) {
            class GestureEvent extends UIEvent {}
            Object.defineProperty(window, 'GestureEvent', {
                configurable: true,
                writable: true,
                value: GestureEvent,
            })
        }
        if (!navigator.maxTouchPoints) {
            Object.defineProperty(Navigator.prototype, 'maxTouchPoints', {
                configurable: true,
                get: () => touchPoints,
            })
        }
    }, appleTouchPoints)
}

/** The app installed on the home screen: (display-mode: standalone) matches. */
export async function emulateStandalone(page: Page): Promise<void> {
    await page.addInitScript(() => {
        const matchMedia = window.matchMedia.bind(window)
        window.matchMedia = (query: string) => {
            const list = matchMedia(query)
            if (!/display-mode:\s*standalone/.test(query)) {
                return list
            }

            return {
                matches: true,
                media: query,
                onchange: null,
                addEventListener: () => {},
                removeEventListener: () => {},
                addListener: () => {},
                removeListener: () => {},
                dispatchEvent: () => false,
            } as MediaQueryList
        }
    })
}

/** Notes the audio graphs, routed elements and analysers of the page (see the top of the file). */
export async function observeSystemAudio(page: Page): Promise<void> {
    await page.addInitScript(() => {
        const audio = {
            contexts: [] as AudioContext[],
            routed: new Map<HTMLMediaElement, AudioContext>(),
            analysers: new Map<AudioContext, AnalyserNode[]>(),
            elements: new Set<HTMLMediaElement>(),
            faked: new Map<AudioContext, 'interrupted' | 'running'>(),
        }
        ;(window as unknown as SystemAudioWindow).e2eAudio = audio
        const Native = window.AudioContext
        if (!Native) {
            return
        }

        class ObservedContext extends Native {
            constructor(options?: AudioContextOptions) {
                super(options)
                audio.contexts.push(this)
                audio.analysers.set(this, [])
            }
        }
        const prototype = Native.prototype
        const { createMediaElementSource, createAnalyser } = prototype
        prototype.createMediaElementSource = function (
            this: AudioContext,
            element: HTMLMediaElement,
        ) {
            audio.routed.set(element, this)
            return createMediaElementSource.call(this, element)
        }
        prototype.createAnalyser = function (this: AudioContext) {
            const analyser = createAnalyser.call(this)
            audio.analysers.get(this)?.push(analyser)
            return analyser
        }
        // A faked state wins over the real one (see the top of the file).
        const state = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'state')!
        Object.defineProperty(BaseAudioContext.prototype, 'state', {
            configurable: true,
            get(this: AudioContext) {
                return audio.faked.get(this) ?? state.get!.call(this)
            },
        })
        const { resume } = prototype
        prototype.resume = function (this: AudioContext) {
            // WebKit keeps the promise pending while it interrupts the graph.
            if (audio.faked.get(this) === 'interrupted') {
                return new Promise<void>(() => undefined)
            }

            return resume.call(this)
        }
        Object.defineProperty(window, 'AudioContext', {
            configurable: true,
            writable: true,
            value: ObservedContext,
        })
        const { play } = HTMLMediaElement.prototype
        HTMLMediaElement.prototype.play = function (this: HTMLMediaElement) {
            audio.elements.add(this)
            return play.call(this)
        }
        // A timeline of the graphs and elements for the attachments of a failed test (the last
        // 30 seconds).
        const timeline: unknown[] = []
        ;(window as unknown as { e2eAudioTimeline: unknown[] }).e2eAudioTimeline = timeline
        window.setInterval(() => {
            if (audio.contexts.length === 0 && audio.elements.size === 0) {
                return
            }

            const real = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'state')!
            timeline.push({
                at: Math.round(performance.now()),
                bar:
                    document
                        .querySelector("[data-part='app'] [data-part='transport']")
                        ?.getAttribute('data-state') ?? '',
                graphs: audio.contexts.map(
                    (context) =>
                        `${real.get!.call(context) as string}${audio.faked.has(context) ? '*' : ''}` +
                        ` ${context.currentTime.toFixed(2)}`,
                ),
                elements: [...audio.elements].map((element) => {
                    const graph = audio.routed.get(element)
                    const routed = graph ? String(audio.contexts.indexOf(graph)) : '-'
                    return (
                        `${element.paused ? 'paused' : 'plays'} ${element.currentTime.toFixed(2)}` +
                        ` r${element.readyState} g${routed}` +
                        ` ${element.currentSrc.replace(/\?.*$/, '').slice(-24)}`
                    )
                }),
            })
            if (timeline.length > 120) {
                timeline.shift()
            }
        }, 250)
    })
}

/** WebKit when the headphones are taken out: everything that sounds pauses (see the top). */
export function takeHeadphonesOut(page: Page, graphFirst: boolean): Promise<void> {
    return page.evaluate(async (first) => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        const pauseElements = (): void => {
            for (const element of audio.elements) {
                if (!element.paused && !element.muted && element.volume > 0) {
                    HTMLMediaElement.prototype.pause.call(element)
                }
            }
        }
        const suspendGraphs = async (): Promise<void> => {
            for (const context of audio.contexts) {
                if (context.state === 'running') {
                    await context.suspend()
                }
            }
        }
        if (first) {
            await suspendGraphs()
            pauseElements()
        } else {
            pauseElements()
            await suspendGraphs()
        }
    }, graphFirst)
}

/** A pause of the lock screen or the headphones that WebKit gives the audio graph. */
export function pauseTheGraph(page: Page): Promise<void> {
    return page.evaluate(async () => {
        for (const context of (window as unknown as SystemAudioWindow).e2eAudio.contexts) {
            if (context.state === 'running') {
                await context.suspend()
            }
        }
    })
}

/** A play of the lock screen or the headphones that WebKit gives the audio graph. */
export function playTheGraph(page: Page): Promise<void> {
    return page.evaluate(async () => {
        for (const context of (window as unknown as SystemAudioWindow).e2eAudio.contexts) {
            if (context.state === 'suspended') {
                await context.resume()
            }
        }
    })
}

/**
 * A call or another app: the elements pause, and the graphs are interrupted until the page is
 * reloaded (see the top of the file); the page hears of the graphs or of the elements first.
 */
export function interruptAudio(page: Page, graphFirst: boolean): Promise<void> {
    return page.evaluate(async (first) => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        const pauseElements = (): void => {
            for (const element of audio.elements) {
                if (!element.paused) {
                    HTMLMediaElement.prototype.pause.call(element)
                }
            }
        }
        if (!first) {
            pauseElements()
        }

        for (const context of audio.contexts) {
            if (context.state === 'closed') {
                continue
            }

            audio.faked.set(context, 'interrupted')
            await AudioContext.prototype.suspend.call(context)
        }
        if (first) {
            // Right after the graph, as WebKit pauses all its sessions in one go: the statechange
            // reaches the page first, the pause of the elements follows before anything else.
            pauseElements()
        }
    }, graphFirst)
}

/**
 * The end of the interruption: WebKit starts the elements it paused for it again by itself, while
 * the graphs stay interrupted.
 */
export function endInterruption(page: Page): Promise<void> {
    return page.evaluate(() => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        for (const element of audio.elements) {
            if (element.paused && element.currentSrc !== '' && !element.ended) {
                // Not awaited: WebKit may keep the promise pending while the graph does not run.
                void HTMLMediaElement.prototype.play.call(element).catch(() => undefined)
            }
        }
    })
}

/** A graph that reports "running" but renders nothing any longer: its clock stands still. */
export function stallTheGraph(page: Page): Promise<void> {
    return page.evaluate(async () => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        for (const context of audio.contexts) {
            const state = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'state')
            if (state?.get?.call(context) !== 'running') {
                continue
            }

            audio.faked.set(context, 'running')
            // Suspended for real, so it renders nothing; no statechange reaches the page.
            const silence = (event: Event): void => event.stopImmediatePropagation()
            context.addEventListener('statechange', silence, { capture: true })
            await AudioContext.prototype.suspend.call(context)
            await new Promise((resolve) => setTimeout(resolve, 200))
            context.removeEventListener('statechange', silence, { capture: true })
        }
    })
}

/** How many audio graphs the page built so far. */
export function graphCount(page: Page): Promise<number> {
    return page.evaluate(() => (window as unknown as SystemAudioWindow).e2eAudio.contexts.length)
}

/** What a listener hears right now (see the top of the file); measures for 400 milliseconds. */
export function heard(page: Page): Promise<Hearing> {
    return page.evaluate(async () => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        const playing = [...audio.elements].filter(
            (element) => !element.paused && element.currentSrc !== '' && !element.ended,
        )
        const audible = playing.filter((element) => !element.muted && element.volume > 0)
        if (audible.some((element) => !audio.routed.has(element))) {
            return { heard: true, through: 'element' as const, playing: playing.length }
        }

        const graphs = new Set(audible.map((element) => audio.routed.get(element)!))
        const real = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'state')!
        const before = new Map([...graphs].map((context) => [context, context.currentTime]))
        await new Promise((resolve) => setTimeout(resolve, 400))
        for (const context of graphs) {
            const runs =
                !audio.faked.has(context) &&
                (real.get!.call(context) as string) === 'running' &&
                context.currentTime > before.get(context)! + 0.1
            const signal = (audio.analysers.get(context) ?? []).some((analyser) => {
                const data = new Float32Array(analyser.fftSize)
                analyser.getFloatTimeDomainData(data)
                return data.some((value) => Math.abs(value) > 0.001)
            })
            if (runs && signal) {
                return { heard: true, through: 'graph' as const, playing: playing.length }
            }
        }

        return { heard: false, through: null, playing: playing.length }
    })
}

/**
 * Everything heard looks at, for the attachments of a failed test: the graphs (real and faked state,
 * the clock twice 400 milliseconds apart, the strongest value of each analyser) and the elements.
 */
export function audioReport(page: Page): Promise<unknown> {
    return page.evaluate(async () => {
        const audio = (window as unknown as SystemAudioWindow).e2eAudio
        const real = Object.getOwnPropertyDescriptor(BaseAudioContext.prototype, 'state')!
        const peak = (analyser: AnalyserNode): number => {
            const data = new Float32Array(analyser.fftSize)
            analyser.getFloatTimeDomainData(data)
            return data.reduce((max, value) => Math.max(max, Math.abs(value)), 0)
        }
        const before = audio.contexts.map((context) => context.currentTime)
        await new Promise((resolve) => setTimeout(resolve, 400))
        return {
            timeline: (window as unknown as { e2eAudioTimeline?: unknown[] }).e2eAudioTimeline ?? [],
            contexts: audio.contexts.map((context, index) => ({
                state: real.get!.call(context) as string,
                faked: audio.faked.get(context) ?? null,
                clockBefore: before[index],
                clockAfter: context.currentTime,
                analyserPeaks: (audio.analysers.get(context) ?? []).map(peak),
            })),
            elements: [...audio.elements].map((element) => ({
                src: element.currentSrc.replace(/\?.*$/, ''),
                paused: element.paused,
                ended: element.ended,
                time: element.currentTime,
                readyState: element.readyState,
                networkState: element.networkState,
                muted: element.muted,
                volume: element.volume,
                error: element.error?.code ?? null,
                graph: audio.routed.has(element)
                    ? audio.contexts.indexOf(audio.routed.get(element)!)
                    : null,
            })),
        }
    })
}
