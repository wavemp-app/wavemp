// The audio engine of the player: two decks (audio elements) that take turns, so the next track is
// loaded while the current one plays and starts the moment it ends (gapless as far as the browser
// allows), or fades into it with a crossfade. With Web Audio, each deck runs through its own gain
// (ReplayGain) and fade (crossfade) into the equalizer, the output fade (sleep timer), the master gain
// (volume) and an analyser, which the visualizations read, so they see the sound as it is heard:
//
//   deck -> track gain -> fade -> equalizer (preamp, 10 bands) -> output fade -> master -> analyser
//
// Without Web Audio, the volume of the elements does gain, volume and fading of the sleep timer; the
// equalizer is unavailable and tracks change gapless instead of fading. Transcoded tracks arrive as
// HLS and are attached through hls.js. The engine knows nothing about the queue: the player store
// decides what plays.

import { crossfadeCurveSteps, equalPowerCurve } from './crossfade'
import { fallbackEqualizerBands, type EqualizerBandLayout, type EqualizerState } from './equalizer'
import { EqualizerChain } from './equalizerChain'
import { browserHlsSupport, MediaSourceSlot, type HlsSupport } from './hls'
import { pauseMediaElement, playMediaElement, watchMediaElement } from './mediaSession'
import type { CastMedia } from '@/casting/types'

export interface DeckSource {
    /** URL of the stream. */
    readonly url: string
    /** Gain factor of the track (ReplayGain), 1 for none. */
    readonly gain: number
    /** Whether the URL is an HLS master playlist instead of a file. */
    readonly hls?: boolean
    /** Seconds the previous track fades into this one when it ends on its own; gapless without. */
    readonly crossfade?: number
    /** What a casting device plays instead (see src/casting/engine.ts); the audio engine ignores it. */
    readonly cast?: CastMedia
    /**
     * Seconds of the file at which the track starts for the player (the intro of a music video is
     * skipped): a prepared track starts there, and a load without a position as well.
     */
    readonly start?: number
    /**
     * Seconds of the file at which the track ends for the player (the outro of a music video is
     * skipped): the next track follows from there as if the file ended. To the end of the file
     * without.
     */
    readonly end?: number
}

export interface EngineEvents {
    /** Position and duration in seconds; the duration is 0 while unknown. */
    timeupdate?(position: number, duration: number): void
    playing?(): void
    /**
     * The current track paused. bySystem: not on a command of the player but by the browser or the
     * system, e.g. WebKit on iPhone and iPad when the headphones are taken out, a call comes in or
     * another app takes the audio; the player then is paused, whatever it waited for.
     */
    paused?(bySystem?: boolean): void
    /** The playback waits for data. */
    waiting?(): void
    /** The current track ended and no next one was prepared. */
    ended?(): void
    /** The prepared track took over from the current one, which ended or fades out. */
    advanced?(): void
    /** The current track failed to load or play. */
    error?(error: unknown): void
    /**
     * The browser interrupted or suspended the audio graph while a track should play (e.g. WebKit
     * when the page goes to the background, or in the foreground when the native full screen of a
     * video, a call or another app takes over the audio): the elements may run on but are not heard.
     */
    interrupted?(): void
    /**
     * The audio graph runs by itself while nothing waits for it: for the first time after play
     * stopped waiting for it (the browser started the output late, e.g. under load), or again after
     * the engine started the output anew because its audio device failed (see outputRetryDelay).
     * Never when the graph runs again after an interruption.
     */
    outputStarted?(): void
    /**
     * The browser suspended the running audio graph by itself, not on a request of the engine. WebKit
     * on iPhone and iPad treats the graph like a player of its own: it suspends it together with the
     * elements when the headphones are taken out (a route change pauses everything that can sound),
     * and it may give a pause of the lock screen or the headphones to the graph instead of the page,
     * which then plays on unheard. Interrupted reports the same graph when a track should play.
     */
    outputPaused?(): void
    /**
     * The browser runs the graph again by itself after outputPaused, without a request of the engine:
     * WebKit gives a play of the lock screen or the headphones to the graph instead of the page.
     */
    outputResumed?(): void
    /**
     * The system resumed the graph by itself after it paused the playback that way (outputResumed):
     * the player plays again, as for a play of the lock screen (only the path engine sends it).
     */
    systemPlay?(): void
    /**
     * The audio graph stopped while a track should play and the sound could not be brought back
     * without the user: the plain audio elements did not start either (only the path engine sends
     * it). The track waits paused at its position; play tries again within the gesture.
     */
    outputLost?(): void
}

/** Options of an audio engine. */
export interface AudioEngineOptions {
    /**
     * Whether the engine watches that a running audio graph renders while a track plays (see
     * outputStallSeconds); the path engine sets it where WebKit of iPhone and iPad plays.
     */
    readonly watchOutput?: boolean
}

/** What the engine needs from the browser; tests replace it. */
export interface AudioEnvironment {
    createAudio(): HTMLAudioElement
    /** A new audio context, or null without Web Audio. */
    createContext(): AudioContext | null
    setTimeout(callback: () => void, delay: number): number
    clearTimeout(handle: number): void
    /** HLS playback; the browser's by default. */
    hls?: HlsSupport
    /** Whether the browser has Web Audio at all; assumed when not given. */
    webAudio?: boolean
}

function audioContextClass(): typeof AudioContext | undefined {
    return typeof window === 'undefined'
        ? undefined
        : (window.AudioContext ??
              (window as unknown as { webkitAudioContext?: typeof AudioContext })
                  .webkitAudioContext)
}

export const browserAudioEnvironment: AudioEnvironment = {
    createAudio: () => {
        const audio = new Audio()
        audio.preload = 'auto'
        return audio
    },
    createContext: () => {
        const Context = audioContextClass()
        try {
            return Context ? new Context({ latencyHint: 'playback' }) : null
        } catch {
            return null
        }
    },
    setTimeout: (callback, delay) => window.setTimeout(callback, delay),
    clearTimeout: (handle) => window.clearTimeout(handle),
    hls: browserHlsSupport,
    get webAudio() {
        return audioContextClass() !== undefined
    },
}

/**
 * The next track starts this many seconds before the current one ends, which roughly makes up for
 * the time a starting element needs until it sounds.
 */
export const handoverLead = 0.05

/** Seconds before the end of a track (or of its crossfade) from which the start of the next one is timed. */
export const handoverWindow = 0.6

/** Shorter crossfades than this are played as a gapless change. */
export const minimumCrossfade = 0.1

/** The fading deck is unloaded this long after its crossfade. */
export const crossfadeUnloadDelay = 0.25

/** Seconds the sources of a track fade into each other when the player switches between them. */
export const sourceSwitchCrossfade = 0.25

/** Milliseconds a switch of the source waits for the new one (a transcoded stream may take a while). */
export const sourceSwitchTimeout = 10000

/** Steps per second of the fade of the sleep timer without Web Audio. */
export const elementFadeStepsPerSecond = 10

/** Time constant in seconds with which the output returns after the sleep timer. */
export const outputRestoreSmoothing = 0.05

/**
 * Milliseconds play waits for a suspended or interrupted audio graph to run again. WebKit keeps the
 * promise of resume pending as long as it interrupts the graph (e.g. after the native full screen of a
 * video, a call or another app), which can last until the page is reloaded; play never waits longer.
 */
export const playResumeTimeout = 1000

/**
 * Milliseconds before the engine starts the audio output anew after the browser reported a failure
 * of its audio device. Chromium does that with an error event of the audio context and suspends it,
 * for example when the device could not be opened in time on a busy machine or was lost, and tries
 * the device again only when the page asks it to. Every further failure waits twice as long, up to
 * outputRetryMaxDelay.
 */
export const outputRetryDelay = 1000

/** The longest wait between two new starts of an audio output whose device failed. */
export const outputRetryMaxDelay = 10_000

/**
 * Seconds of a track over which the engine compares the clock of a running audio graph with the
 * time of the element that plays through it (see AudioEngineOptions.watchOutput). A graph renders as
 * long as it is heard, so its clock goes on with the element. WebKit may keep a graph "running"
 * that renders nothing any longer (e.g. after a change of the audio route or an interruption) while
 * the element plays on unheard; its clock then stands still.
 */
export const outputStallSeconds = 2

/** The share of the time of the element the clock of the graph has to keep up with, at least. */
export const outputStallRatio = 0.25

interface Deck {
    readonly audio: HTMLAudioElement
    gain: GainNode | null
    /** Gain of the crossfade, 1 outside of one. */
    fade: GainNode | null
    source: DeckSource | null
    /** The file or HLS stream of the element. */
    readonly slot: MediaSourceSlot
    /**
     * Where the deck was last sent (start position of the track or seek) until the element is
     * there; null without one. Cleared by seeked and with every new source.
     */
    target: SeekTarget | null
    /** Whether the deck reached the end of its source (DeckSource.end) and reported it. */
    endReached: boolean
    /**
     * Whether the engine itself paused the playing element (or changed its source) and its pause
     * event may still come: that pause is none of the system. Cleared by that event, by playing and
     * by a new source.
     */
    pausing: boolean
    /**
     * Whether the element may start without a gesture of the user: it was loaded within one
     * (unlockElements) or it played. WebKit (Safari, and every browser on iPhone and iPad) lets an
     * element with sound start without a gesture only once it was loaded or played within one, and
     * keeps that for the element; a prepared deck that never was is refused when it takes over.
     */
    unlocked: boolean
}

interface Crossfade {
    /** The deck that fades out. */
    readonly deck: Deck
    readonly timer: number
}

/** A position a deck was sent to. */
export interface SeekTarget {
    readonly position: number
    /**
     * Whether the element was sent there: false while it waits for its metadata, before which it
     * cannot seek; the deck moves it there once the metadata is known.
     */
    readonly sent: boolean
}

/** A time of a media element in seconds, 0 while unknown. */
export function finiteOrZero(value: number): number {
    return Number.isFinite(value) && value > 0 ? value : 0
}

/** The ready state from which a media element knows its duration and can seek (HAVE_METADATA). */
const haveMetadata = 1

/** The ready state from which a media element can play on for a while (HAVE_FUTURE_DATA). */
const haveFutureData = 3

/** What deckPosition needs of a media element. */
export interface SeekableElement {
    readonly currentTime: number
    readonly readyState: number
    readonly seeking: boolean
}

/**
 * The position of a deck: the position it was sent to until the element is there (it waits for the
 * metadata to go there, has no metadata or still seeks), otherwise the time of the element. So no
 * event of the element from before the seek or the metadata moves the player back.
 */
export function deckPosition(target: SeekTarget | null, element: SeekableElement): number {
    if (target !== null && (!target.sent || element.readyState < haveMetadata || element.seeking)) {
        return target.position
    }

    return finiteOrZero(element.currentTime)
}

/** A position within the duration of a track; without a known duration only not below 0. */
function clampPosition(position: number, duration: number): number {
    return Math.max(0, duration > 0 ? Math.min(position, duration) : position)
}

export class AudioEngine {
    private readonly decks: [Deck, Deck]
    private current = 0
    private prepared: DeckSource | null = null
    private context: AudioContext | null = null
    private master: GainNode | null = null
    private outputFade: GainNode | null = null
    private equalizer: EqualizerChain | null = null
    private analyserNode: AnalyserNode | null = null
    private graphReady = false
    private graphFailed = false
    /** Whether the audio graph ran at least once. */
    private graphStarted = false
    /** The browser reported a failure of the audio device, and the graph has not run since. */
    private outputFailed = false
    private outputRetryTimer: number | null = null
    /** The new start of a failed output that is on its way (see startOutput). */
    private outputRestart: Promise<void> | null = null
    /** Milliseconds the next new start of a failed output waits. */
    private outputRetryWait = outputRetryDelay
    /** Whether the last request was play; a pause while the context resumes cancels it. */
    private wantsPlay = false
    private volume = 1
    private handover: number | null = null
    private crossfade: Crossfade | null = null
    /** A next track prepared while a crossfade still uses the other deck; set once it ended. */
    private deferredPrepare: DeckSource | null = null
    /** Increases with every switch of the source and every command that ends one. */
    private switchGeneration = 0
    /** Whether a switch of the source loads the other deck. */
    private switching = false
    private equalizerState: EqualizerState = { enabled: false, preampDb: 0, gainsDb: [] }
    private equalizerLayout: readonly EqualizerBandLayout[] = fallbackEqualizerBands
    /** Factor of the output without Web Audio while the sleep timer fades it out. */
    private elementFade = 1
    private elementFadeTimer: number | null = null
    /** Waits of whenReady; a new track or a stop ends them as not ready. */
    private readonly readyWaits = new Set<() => void>()
    /** The state of the graph at its last change, to tell where it came from. */
    private contextState = ''
    /**
     * The browser suspended the running graph by itself (outputPaused), and the engine has not asked
     * it to run since: a run of the graph then comes from the browser as well (outputResumed).
     */
    private suspendedBySystem = false
    /** The graph runs but renders nothing (see outputStallSeconds); a new graph is needed. */
    private stalled = false
    /** Where the comparison of the clocks began: the element, its time and the clock of the graph. */
    private stallCheck: { deck: Deck; media: number; graph: number } | null = null
    private disposed = false

    constructor(
        private readonly events: EngineEvents = {},
        private readonly environment: AudioEnvironment = browserAudioEnvironment,
        private readonly options: AudioEngineOptions = {},
    ) {
        this.decks = [this.createDeck(0), this.createDeck(1)]
    }

    /**
     * Whether the audio graph runs but renders nothing (see outputStallSeconds): a resume does not
     * bring it back, only a new engine, built within a gesture of the user.
     */
    get outputStalled(): boolean {
        return this.stalled
    }

    /**
     * Ends the engine for good: stops both decks, frees their elements and closes the audio graph.
     * The elements stay bound to the graph, so the path engine builds a new engine instead.
     */
    dispose(): void {
        this.stop()
        this.disposed = true
        this.unload(this.deck)
        this.unload(this.other)
        if (this.outputRetryTimer !== null) {
            this.environment.clearTimeout(this.outputRetryTimer)
            this.outputRetryTimer = null
        }

        this.cancelElementFade()
        const context = this.context
        this.context = null
        void context?.close().catch(() => undefined)
    }

    /** The analyser of the output; null without Web Audio or before the first playback. */
    get analyser(): AnalyserNode | null {
        return this.analyserNode
    }

    /** Whether the equalizer (and the crossfade) can work: Web Audio exists and its graph was built. */
    get equalizerAvailable(): boolean {
        return this.environment.webAudio !== false && !this.graphFailed
    }

    /** Whether the audio graph exists but does not run (suspended or interrupted by the browser). */
    get outputSuspended(): boolean {
        return this.context !== null && !outputRunning(this.context)
    }

    /** The source of the current deck. */
    get source(): DeckSource | null {
        return this.deck.source
    }

    get position(): number {
        return this.positionOf(this.deck)
    }

    get duration(): number {
        return this.durationOf(this.deck)
    }

    get paused(): boolean {
        return this.deck.audio.paused
    }

    /** Whether a next track is loaded (or waits for the end of a crossfade to be loaded). */
    get hasPrepared(): boolean {
        return this.prepared !== null || this.deferredPrepare !== null
    }

    /** The next track that is loaded (or waits for the end of a crossfade to be loaded). */
    get preparedSource(): DeckSource | null {
        return this.deferredPrepare ?? this.prepared
    }

    /** Whether the previous track still fades out. */
    get crossfading(): boolean {
        return this.crossfade !== null
    }

    /** Whether an element of the decks may still need a gesture of the user to start. */
    get elementsLocked(): boolean {
        return this.decks.some((deck) => !deck.unlocked)
    }

    /**
     * Loads a track on the current deck, optionally at a position, and starts it with play. The
     * element moves to the position once it knows the metadata; a seek before that replaces it.
     */
    load(source: DeckSource, position = 0): void {
        this.cancelSwitch()
        this.endReadyWaits()
        this.cancelHandover()
        this.finishCrossfade()
        this.prepare(null)
        const deck = this.deck
        deck.source = source
        this.applyGain(deck)
        this.attach(deck, source)
        const start = position > 0 ? position : (source.start ?? 0)
        deck.target = start > 0 ? { position: start, sent: false } : null
    }

    /** Loads the next track on the other deck, or forgets it with null. */
    prepare(source: DeckSource | null): void {
        if (this.crossfade || this.switching) {
            // The other deck still fades out; the track is loaded there once it is done.
            this.deferredPrepare = source
            return
        }

        const other = this.other
        if (source && sameSource(source, this.prepared)) {
            return
        }

        this.prepared = source
        if (source) {
            other.source = source
            this.applyGain(other)
            this.attach(other, source)
            const start = source.start ?? 0
            other.target = start > 0 ? { position: start, sent: false } : null
        } else {
            this.unload(other)
        }
    }

    async play(): Promise<void> {
        this.wantsPlay = true
        this.ensureGraph()
        if (this.context && !outputRunning(this.context)) {
            // At most for a while: a graph that stays interrupted must not block play for good.
            await this.resumeOutput(playResumeTimeout)
            // Paused or stopped while the context resumed: stay paused.
            if (!this.wantsPlay) {
                return
            }
        }

        // The elements are heard only through the graph: one that does not run (or renders nothing)
        // would play the track unheard. The path engine plays it on the plain path instead.
        if (this.context && (!outputRunning(this.context) || this.stalled)) {
            this.events.interrupted?.()
            return
        }

        // An HLS stream that still attaches would drop the play once it sets the src of the element.
        const deck = this.deck
        if (deck.slot.pending && !(await this.sourceAttached(deck))) {
            return
        }

        try {
            await playMediaElement(deck.audio)
        } catch (error) {
            this.playFailed(error)
        }
    }

    /**
     * Unlocks playback within a gesture of the user without playing anything, so a later play()
     * without a gesture (a command of another device) is allowed: builds and resumes the Web Audio
     * graph and unlocks the elements of both decks (see unlockElements).
     */
    unlock(): void {
        this.ensureGraph()
        if (this.context && !outputRunning(this.context)) {
            void this.startOutput(this.context).catch(() => undefined)
        }

        this.unlockElements()
    }

    /**
     * Within a gesture of the user: lets the elements of both decks start later without one, as
     * the next track does when it takes over at the end of the current one. WebKit counts loading
     * an element within a gesture as its start: an empty deck loads, a paused deck with a track
     * loads it again at its position (once per element, so mostly at the first tap), and a deck
     * that plays may start anyway. Browsers without this restriction lose nothing by the loads.
     */
    unlockElements(): void {
        for (const deck of this.decks) {
            if (deck.unlocked) {
                continue
            }

            if (!deck.audio.paused) {
                deck.unlocked = true
                continue
            }

            if (deck.source) {
                this.reloadWithinGesture(deck, deck.source)
            } else {
                deck.audio.load()
            }

            deck.unlocked = true
        }
    }

    pause(): void {
        this.wantsPlay = false
        this.cancelSwitch()
        this.cancelHandover()
        this.finishCrossfade()
        this.pauseDeck(this.deck)
    }

    /**
     * Waits until the current track can play on (its element has data beyond the position): true
     * then, false when it fails, another track is loaded, the engine stops or the time runs out.
     */
    whenReady(timeoutMs: number): Promise<boolean> {
        return this.deckReady(this.deck, timeoutMs)
    }

    /**
     * Switches the current track to another source of the same song (the audio file or the sound
     * of its video) without a gap: the source loads on the other deck at the position mapPosition
     * gives for the current position, catches up once it is ready and fades in shortly while the
     * old one fades out (without Web Audio it takes over directly). A paused track just moves to
     * the new source. True once the new source plays (or waits paused); false when it does not
     * start in time, another command ended the switch, or a newer switch replaced it. A prepared
     * next track is loaded again after the switch.
     */
    async switchTo(
        source: DeckSource,
        mapPosition: (position: number) => number,
        crossfadeSeconds = sourceSwitchCrossfade,
    ): Promise<boolean> {
        const prepared = this.preparedSource
        if (!this.wantsPlay || this.deck.audio.paused) {
            this.load(source, mapPosition(this.position))
            this.prepare(prepared)
            return true
        }

        this.cancelSwitch()
        this.cancelHandover()
        this.finishCrossfade()
        const generation = ++this.switchGeneration
        this.prepared = null
        this.deferredPrepare = prepared
        this.switching = true
        const target = this.other
        target.source = source
        this.applyGain(target)
        this.attach(target, source)
        target.target = { position: mapPosition(this.position), sent: false }
        const ready = await this.deckReady(target, sourceSwitchTimeout)
        if (generation !== this.switchGeneration) {
            return false
        }

        this.switching = false
        if (!ready || !this.wantsPlay) {
            this.unload(target)
            this.restoreDeferredPrepare()
            return false
        }

        // Catch up the time the new source needed to load.
        const position = mapPosition(this.position)
        target.target = { position, sent: true }
        target.audio.currentTime = position
        const previous = this.deck
        this.current = 1 - this.current
        const fade = this.context !== null && target.fade !== null
        if (fade && crossfadeSeconds >= minimumCrossfade) {
            this.startCrossfade(previous, crossfadeSeconds)
        } else {
            this.setFade(target, 1)
            this.pauseDeck(previous)
            this.unload(previous)
            this.restoreDeferredPrepare()
        }

        try {
            await playMediaElement(target.audio)
        } catch (error) {
            this.playFailed(error)
        }

        this.events.timeupdate?.(this.positionOf(target), this.durationOf(target))
        return true
    }

    /** Waits until a deck can play on (see whenReady). */
    private deckReady(deck: Deck, timeoutMs: number): Promise<boolean> {
        const audio = deck.audio
        const ready = (): boolean => audio.readyState >= haveFutureData && !audio.seeking
        if (!deck.source) {
            return Promise.resolve(false)
        }

        if (ready()) {
            return Promise.resolve(true)
        }

        return new Promise((resolve) => {
            const readyEvents = ['canplay', 'canplaythrough', 'seeked', 'playing']
            const check = (): void => {
                if (ready()) {
                    finish(true)
                }
            }
            const fail = (): void => finish(false)
            const finish = (result: boolean): void => {
                this.readyWaits.delete(fail)
                this.environment.clearTimeout(timer)
                readyEvents.forEach((name) => audio.removeEventListener(name, check))
                audio.removeEventListener('error', fail)
                resolve(result)
            }
            const timer = this.environment.setTimeout(fail, timeoutMs)
            this.readyWaits.add(fail)
            readyEvents.forEach((name) => audio.addEventListener(name, check))
            audio.addEventListener('error', fail)
        })
    }

    /**
     * Builds and resumes the audio graph (some browsers allow that only within a gesture of the
     * user): true once it runs, or without Web Audio; false when the browser keeps it suspended or
     * interrupted, or it does not run within the time.
     */
    async resumeOutput(timeoutMs = 3000): Promise<boolean> {
        this.ensureGraph()
        const context = this.context
        if (!context) {
            return true
        }

        if (outputRunning(context)) {
            this.outputRan()
            return true
        }

        let timer: number | null = null
        await Promise.race([
            this.startOutput(context).catch(() => undefined),
            new Promise<void>((resolve) => {
                timer = this.environment.setTimeout(resolve, timeoutMs)
            }),
        ])
        if (timer !== null) {
            this.environment.clearTimeout(timer)
        }

        const running = outputRunning(context)
        if (running) {
            this.outputRan()
        }

        return running
    }

    /** Stops and unloads both decks. */
    stop(): void {
        this.cancelSwitch()
        this.endReadyWaits()
        this.wantsPlay = false
        this.cancelHandover()
        this.finishCrossfade()
        this.prepare(null)
        this.unload(this.deck)
    }

    /**
     * Moves the current track to the position. Without metadata the element cannot seek yet: it
     * moves there once the metadata is known, and the deck reports the position until then.
     */
    seek(position: number): void {
        this.cancelSwitch()
        this.cancelHandover()
        this.finishCrossfade()
        const deck = this.deck
        const audio = deck.audio
        const target = clampPosition(position, finiteOrZero(audio.duration))
        this.stallCheck = null
        deck.endReached = false
        deck.target = { position: target, sent: audio.readyState >= haveMetadata }
        // Without metadata the browser keeps it as its start position; the deck makes sure of it.
        audio.currentTime = target
    }

    /** Output gain between 0 and 1 (already shaped by the volume curve). */
    setVolume(gain: number): void {
        this.volume = gain
        if (this.master) {
            this.master.gain.value = gain
        }

        this.decks.forEach((deck) => this.applyGain(deck))
    }

    /** Changes the gain of the current track, e.g. when the ReplayGain mode changes. */
    setTrackGain(gain: number): void {
        const deck = this.deck
        if (deck.source) {
            deck.source = { ...deck.source, gain }
            this.applyGain(deck)
        }
    }

    /**
     * Applies the equalizer at once, also during playback. Before the graph exists the settings are
     * kept and applied when it is built.
     */
    setEqualizer(state: EqualizerState, layout?: readonly EqualizerBandLayout[]): void {
        this.equalizerState = state
        if (layout) {
            this.equalizerLayout = layout
        }

        this.equalizer?.apply(state, layout)
    }

    /** Fades the output out to silence within the seconds from now on (sleep timer). */
    fadeOut(seconds: number): void {
        const duration = Math.max(0, seconds)
        if (this.outputFade && this.context) {
            const gain = this.outputFade.gain
            const now = this.context.currentTime
            gain.cancelScheduledValues(now)
            gain.setValueAtTime(gain.value, now)
            gain.linearRampToValueAtTime(0, now + duration)
            return
        }

        this.cancelElementFade()
        const steps = Math.max(1, Math.round(duration * elementFadeStepsPerSecond))
        const start = this.elementFade
        let step = 0
        const next = (): void => {
            step++
            this.elementFade = Math.max(0, start * (1 - step / steps))
            this.decks.forEach((deck) => this.applyGain(deck))
            this.elementFadeTimer =
                step < steps
                    ? this.environment.setTimeout(next, 1000 / elementFadeStepsPerSecond)
                    : null
        }
        this.elementFadeTimer = this.environment.setTimeout(next, 1000 / elementFadeStepsPerSecond)
    }

    /** Ends a fade of the sleep timer and brings the output back smoothly. */
    restoreOutput(): void {
        if (this.outputFade && this.context) {
            const gain = this.outputFade.gain
            const now = this.context.currentTime
            gain.cancelScheduledValues(now)
            gain.setValueAtTime(gain.value, now)
            gain.setTargetAtTime(1, now, outputRestoreSmoothing)
        }

        this.cancelElementFade()
        this.elementFade = 1
        this.decks.forEach((deck) => this.applyGain(deck))
    }

    private get deck(): Deck {
        return this.decks[this.current]!
    }

    /** The position of a deck: its target while the element is not there yet (see deckPosition). */
    private positionOf(deck: Deck): number {
        return deckPosition(deck.target, deck.audio)
    }

    private get other(): Deck {
        return this.decks[1 - this.current]!
    }

    /** Where the track of a deck ends: the end of its source or of the file, 0 while unknown. */
    private durationOf(deck: Deck): number {
        const file = finiteOrZero(deck.audio.duration)
        const end = deck.source?.end
        return typeof end === 'number' && end > 0 && (file === 0 || end < file) ? end : file
    }

    /**
     * Waits until the source of a deck is on its element (an HLS stream attaches asynchronously):
     * true when the deck should play it now, false when the stream failed, the engine should no
     * longer play or the deck is no longer the current one (a takeover plays the new one itself).
     */
    private async sourceAttached(deck: Deck): Promise<boolean> {
        const attached = await deck.slot.ready()
        return attached && this.wantsPlay && deck === this.deck && deck.source !== null
    }

    /**
     * Plays the deck that just became the current one: at once when its source is on the element
     * (gapless), otherwise once its stream is attached.
     */
    private playCurrentDeck(deck: Deck): void {
        const play = (): void => {
            void playMediaElement(deck.audio).catch((error: unknown) =>
                this.playFailed(error, true),
            )
        }
        if (!deck.slot.pending) {
            play()
            return
        }

        void this.sourceAttached(deck).then((attached) => attached && play())
    }

    /**
     * A play of an element failed. An interrupted one (a pause or a new source meanwhile, AbortError)
     * is no error unless reportAbort; one the browser refused (isPlayRefused) ends the wish to play,
     * as nothing plays until the user starts it.
     */
    private playFailed(error: unknown, reportAbort = false): void {
        if (!reportAbort && error instanceof DOMException && error.name === 'AbortError') {
            return
        }

        if (isPlayRefused(error)) {
            this.wantsPlay = false
        }

        this.events.error?.(error)
    }

    /** Ends a running switch of the source; the deck it loaded is freed. */
    private cancelSwitch(): void {
        if (!this.switching) {
            return
        }

        this.switchGeneration++
        this.switching = false
        this.unload(this.other)
        this.restoreDeferredPrepare()
    }

    /** Loads the next track that waited for a switch or crossfade to end. */
    private restoreDeferredPrepare(): void {
        const deferred = this.deferredPrepare
        this.deferredPrepare = null
        if (deferred && !this.crossfade) {
            this.prepare(deferred)
        }
    }

    /**
     * The track reached the end of its source before the end of the file (a skipped outro): it ends
     * there as if the file ended.
     */
    private checkSourceEnd(deck: Deck): void {
        const end = deck.source?.end
        if (
            deck.endReached ||
            typeof end !== 'number' ||
            end <= 0 ||
            deck.audio.paused ||
            this.positionOf(deck) < end
        ) {
            return
        }

        deck.endReached = true
        this.cancelHandover()
        if (this.prepared) {
            this.takeOver(true)
        } else {
            this.pauseDeck(deck)
            this.events.ended?.()
        }
    }

    private createDeck(index: number): Deck {
        const audio = this.environment.createAudio()
        const deck: Deck = {
            audio,
            gain: null,
            fade: null,
            source: null,
            slot: new MediaSourceSlot(audio, this.environment.hls ?? browserHlsSupport),
            target: null,
            endReached: false,
            pausing: false,
            unlocked: false,
        }
        const active = (): boolean => this.decks[this.current] === deck
        audio.addEventListener('loadedmetadata', () => {
            // The start position of the track, or a seek from before the metadata.
            const target = deck.target
            if (target === null) {
                return
            }

            const position = clampPosition(target.position, finiteOrZero(audio.duration))
            deck.target = { position, sent: true }
            if (finiteOrZero(audio.currentTime) !== position) {
                audio.currentTime = position
            }

            // Already there: the browser applied it as its start position, and no seeked follows.
            if (!audio.seeking && finiteOrZero(audio.currentTime) === position) {
                deck.target = null
            }
        })
        audio.addEventListener('seeked', () => {
            // The time of the element jumped: the comparison of the clocks starts anew.
            this.stallCheck = null
            // A newer seek may still run (its own seeked follows), or the metadata is still missing.
            if (!audio.seeking && deck.target?.sent !== false) {
                deck.target = null
            }
        })
        audio.addEventListener('timeupdate', () => {
            if (active()) {
                this.events.timeupdate?.(this.positionOf(deck), this.durationOf(deck))
                this.scheduleHandover()
                this.checkSourceEnd(deck)
                this.checkOutput(deck)
            }
        })
        audio.addEventListener('durationchange', () => {
            if (active()) {
                this.events.timeupdate?.(this.positionOf(deck), this.durationOf(deck))
            }
        })
        // The element queues these events and fires them later: a pause or play in between (a
        // click on a busy page) makes them stale, and only the state of the element counts.
        audio.addEventListener('playing', () => {
            // An element that played may start again without a gesture.
            deck.unlocked = true
            if (!active() || audio.paused) {
                return
            }

            // It may also play because the system started it again (after an interruption).
            deck.pausing = false
            this.wantsPlay = true
            this.stallCheck = null
            this.events.playing?.()
            // Through a graph that does not run it is not heard: the path engine moves it.
            if (this.context && !outputRunning(this.context)) {
                this.events.interrupted?.()
            }
        })
        audio.addEventListener('pause', () => {
            if (!active()) {
                // The engine paused a deck it left (pauseDeck, unload): that pause has come.
                deck.pausing = false
                return
            }

            if (!audio.paused || audio.ended) {
                return
            }

            // A pause the engine did not cause while it wants to play comes from the system
            // (headphones taken out, a call, another app), also during a crossfade.
            const bySystem = this.wantsPlay && !deck.pausing
            deck.pausing = false
            if (bySystem) {
                this.wantsPlay = false
                this.cancelSwitch()
                this.cancelHandover()
                this.finishCrossfade()
            }

            this.events.paused?.(bySystem)
        })
        audio.addEventListener('waiting', () => active() && this.events.waiting?.())
        audio.addEventListener('ended', () => {
            if (active()) {
                this.onEnded()
            } else if (this.crossfade?.deck === deck) {
                // The fading track ended before its timer: the crossfade is over.
                this.finishCrossfade()
            }
        })
        audio.addEventListener('error', () => {
            if (active() && deck.source) {
                this.events.error?.(audio.error ?? new Error(`Deck ${index} failed to play.`))
            }
        })
        // After the listeners of the engine, so the player already has its new state.
        watchMediaElement(audio)
        return deck
    }

    /** Builds the Web Audio graph once, within the first play (a user gesture). */
    private ensureGraph(): void {
        if (this.graphReady || this.disposed) {
            return
        }

        this.graphReady = true
        const context = this.environment.createContext()
        if (!context) {
            this.graphFailed = true
            return
        }

        try {
            const master = context.createGain()
            const outputFade = context.createGain()
            const analyser = context.createAnalyser()
            const equalizer = new EqualizerChain(context, this.equalizerLayout)
            equalizer.output.connect(outputFade)
            outputFade.connect(master)
            master.connect(analyser)
            analyser.connect(context.destination)
            for (const deck of this.decks) {
                const gain = context.createGain()
                const fade = context.createGain()
                context.createMediaElementSource(deck.audio).connect(gain)
                gain.connect(fade)
                fade.connect(equalizer.input)
                deck.gain = gain
                deck.fade = fade
            }

            master.gain.value = this.volume
            outputFade.gain.value = this.elementFade
            context.addEventListener('statechange', () => this.onContextState(context))
            context.addEventListener('error', () => this.onContextError(context))
            this.cancelElementFade()
            this.elementFade = 1
            this.contextState = context.state
            this.context = context
            this.master = master
            this.outputFade = outputFade
            this.equalizer = equalizer
            this.analyserNode = analyser
            equalizer.apply(this.equalizerState, this.equalizerLayout)
        } catch {
            // Without the graph the elements play on their own.
            this.graphFailed = true
            this.decks.forEach((deck) => {
                deck.gain = null
                deck.fade = null
            })
            void context.close().catch(() => undefined)
        }

        this.decks.forEach((deck) => this.applyGain(deck))
        if (!this.graphFailed) {
            this.reloadLoadingDecks()
        }
    }

    /**
     * Loads the track of a paused deck again whose element was still loading when its source joined
     * the graph, as at the first tap of a session, which loads the elements again (unlockElements)
     * right before play builds the graph: the element then loads with its source in the graph, as
     * every later track does. The WebKit of Linux (GStreamer) sometimes lost the source in that
     * moment: the graph ran and the element played, but nothing reached the graph. Decks that
     * already have data keep it.
     */
    private reloadLoadingDecks(): void {
        for (const deck of this.decks) {
            if (deck.source && deck.audio.paused && deck.audio.readyState < haveMetadata) {
                this.reloadWithinGesture(deck, deck.source)
            }
        }
    }

    /**
     * The graph stopped running while a track should play, not through a pause of the engine, or it
     * runs while nothing waits for it any longer: for the first time, or again after its audio
     * device failed.
     */
    private onContextState(context: AudioContext): void {
        if (this.context !== context) {
            return
        }

        const previous = this.contextState
        this.contextState = context.state
        this.stallCheck = null
        if (outputRunning(context)) {
            const unexpected = !this.graphStarted || this.outputFailed
            const bySystem = this.suspendedBySystem
            this.suspendedBySystem = false
            this.outputRan()
            if (unexpected) {
                this.events.outputStarted?.()
            } else if (bySystem) {
                this.events.outputResumed?.()
            }

            return
        }

        // Running before and suspended now, without a request of the engine (it suspends only to
        // start a failed device anew): the browser paused the graph like a player.
        if (
            previous === 'running' &&
            context.state === 'suspended' &&
            !this.outputFailed &&
            this.outputRestart === null
        ) {
            this.suspendedBySystem = true
            this.events.outputPaused?.()
        }

        // The listener of outputPaused may have paused the player meanwhile.
        if (this.wantsPlay) {
            this.events.interrupted?.()
        }
    }

    /**
     * The browser reports a failure of the audio device of the graph (Chromium: it could not be
     * opened, e.g. in time on a busy machine, or it was lost) and suspends the graph. Nothing else
     * takes the audio, so the engine starts the output anew after a while, without a gesture of the
     * user, until it runs (see outputRetryDelay); each new failure reports the error again.
     */
    private onContextError(context: AudioContext): void {
        if (this.context !== context) {
            return
        }

        this.outputFailed = true
        // A new start that failed is over; the next one tries the device again.
        this.outputRestart = null
        if (this.outputRetryTimer !== null) {
            return
        }

        const wait = this.outputRetryWait
        this.outputRetryWait = Math.min(wait * 2, outputRetryMaxDelay)
        this.outputRetryTimer = this.environment.setTimeout(() => {
            this.outputRetryTimer = null
            if (this.context === context && !outputRunning(context)) {
                void this.startOutput(context).catch(() => undefined)
            }
        }, wait)
    }

    /**
     * Asks the graph to run. After a failure of the device it is suspended first: Chromium tries the
     * device again only then, a resume alone waits for good once a new start failed. Such a new
     * start runs once at a time until it succeeds or fails, so a second one never suspends the graph
     * the first one just started.
     */
    private startOutput(context: AudioContext): Promise<void> {
        // The engine asks for the graph itself: the run that follows is none of the system.
        this.suspendedBySystem = false
        if (!this.outputFailed) {
            return context.resume()
        }

        this.outputRestart ??= context.suspend().then(() => context.resume())
        return this.outputRestart
    }

    /** The graph runs: its device works (again), and no new start waits any longer. */
    private outputRan(): void {
        this.graphStarted = true
        this.outputFailed = false
        this.outputRestart = null
        this.outputRetryWait = outputRetryDelay
        if (this.outputRetryTimer !== null) {
            this.environment.clearTimeout(this.outputRetryTimer)
            this.outputRetryTimer = null
        }
    }

    /** Ends all waits of whenReady as not ready. */
    private endReadyWaits(): void {
        // Each wait removes itself; a Set iterates on safely.
        for (const end of this.readyWaits) {
            end()
        }
    }

    private applyGain(deck: Deck): void {
        const trackGain = deck.source?.gain ?? 1
        if (deck.gain && this.master) {
            deck.gain.gain.value = trackGain
            deck.audio.volume = 1
            deck.audio.muted = false
        } else {
            const volume = Math.min(1, Math.max(0, this.volume * trackGain * this.elementFade))
            deck.audio.volume = volume
            // WebKit on iOS ignores the volume of an element, but silences it when muted.
            deck.audio.muted = volume === 0
        }
    }

    private cancelElementFade(): void {
        if (this.elementFadeTimer !== null) {
            this.environment.clearTimeout(this.elementFadeTimer)
            this.elementFadeTimer = null
        }
    }

    /** Seconds of the crossfade into the prepared track; 0 without Web Audio. */
    private preparedCrossfade(): number {
        const seconds = this.prepared?.crossfade ?? 0
        return this.context && this.deck.fade && seconds >= minimumCrossfade ? seconds : 0
    }

    /** Starts the prepared deck shortly before the current one ends, or before its crossfade. */
    private scheduleHandover(): void {
        if (!this.prepared || this.handover !== null || this.crossfade || this.deck.audio.paused) {
            return
        }

        const audio = this.deck.audio
        const crossfade = this.preparedCrossfade()
        const length = this.durationOf(this.deck)
        const remaining = length - audio.currentTime
        if (length === 0 || remaining > crossfade + handoverWindow) {
            return
        }

        const delay = Math.max(0, (remaining - crossfade - handoverLead) * 1000)
        this.handover = this.environment.setTimeout(() => {
            this.handover = null
            this.takeOver(false)
        }, delay)
    }

    private cancelHandover(): void {
        if (this.handover !== null) {
            this.environment.clearTimeout(this.handover)
            this.handover = null
        }
    }

    private onEnded(): void {
        this.cancelHandover()
        if (this.prepared) {
            this.takeOver(true)
        } else {
            this.events.ended?.()
        }
    }

    /**
     * The prepared deck becomes the current one and plays. With a crossfade, the old one fades out
     * while the new one fades in, and is unloaded afterwards. Otherwise the old one is unloaded at
     * once if it ended, or once its last moments have played, unless it was prepared again meanwhile.
     */
    private takeOver(ended: boolean): void {
        if (!this.prepared) {
            return
        }

        const previous = this.deck
        const remaining = this.durationOf(previous) - previous.audio.currentTime
        const crossfade = ended ? 0 : Math.min(this.preparedCrossfade(), Math.max(0, remaining))
        this.current = 1 - this.current
        this.prepared = null
        if (crossfade >= minimumCrossfade) {
            this.startCrossfade(previous, crossfade)
        } else {
            this.setFade(this.deck, 1)
        }

        this.playCurrentDeck(this.deck)
        previous.source = null
        if (ended) {
            this.unload(previous)
        } else if (crossfade < minimumCrossfade) {
            this.environment.setTimeout(() => {
                if (
                    previous !== this.deck &&
                    previous.source === null &&
                    this.crossfade?.deck !== previous
                ) {
                    this.unload(previous)
                }
            }, 1000)
        }

        this.events.advanced?.()
        this.events.timeupdate?.(this.positionOf(this.deck), this.durationOf(this.deck))
    }

    private startCrossfade(previous: Deck, seconds: number): void {
        const now = this.context?.currentTime ?? 0
        this.rampFade(this.deck, equalPowerCurve('in', crossfadeCurveSteps), now, seconds)
        this.rampFade(previous, equalPowerCurve('out', crossfadeCurveSteps), now, seconds)
        const timer = this.environment.setTimeout(
            () => this.finishCrossfade(),
            (seconds + crossfadeUnloadDelay) * 1000,
        )
        this.crossfade = { deck: previous, timer }
    }

    /**
     * Ends a crossfade at once: the old track stops and is unloaded, the current one plays at full
     * level. A track prepared meanwhile is loaded on the freed deck.
     */
    private finishCrossfade(): void {
        const crossfade = this.crossfade
        if (!crossfade) {
            return
        }

        this.crossfade = null
        this.environment.clearTimeout(crossfade.timer)
        if (crossfade.deck !== this.deck) {
            this.pauseDeck(crossfade.deck)
            this.unload(crossfade.deck)
            this.setFade(crossfade.deck, 1)
        }

        this.setFade(this.deck, 1)
        this.restoreDeferredPrepare()
    }

    private rampFade(deck: Deck, curve: Float32Array, start: number, seconds: number): void {
        const fade = deck.fade?.gain
        if (!fade) {
            return
        }

        fade.cancelScheduledValues(start)
        fade.setValueCurveAtTime(curve, start, seconds)
    }

    private setFade(deck: Deck, value: number): void {
        const fade = deck.fade?.gain
        if (!fade) {
            return
        }

        const now = this.context?.currentTime ?? 0
        fade.cancelScheduledValues(now)
        fade.setValueAtTime(value, now)
    }

    /**
     * Loads the track of a paused deck again at its position, within a gesture of the user (see
     * unlockElements): the element loads at once, also for an HLS stream that attaches later.
     */
    private reloadWithinGesture(deck: Deck, source: DeckSource): void {
        const position = this.positionOf(deck)
        deck.audio.load()
        this.attach(deck, source)
        deck.target = position > 0 ? { position, sent: false } : null
    }

    /** Sets the source of a deck: a file directly, an HLS stream through the HLS support. */
    private attach(deck: Deck, source: DeckSource): void {
        deck.target = null
        deck.endReached = false
        // A new source on a playing element may pause it.
        deck.pausing = !deck.audio.paused
        deck.slot.set(source.url, source.hls === true, (error) => {
            if (this.decks[this.current] === deck) {
                this.events.error?.(error)
            }
        })
    }

    private unload(deck: Deck): void {
        deck.source = null
        deck.target = null
        deck.endReached = false
        if (!deck.audio.paused) {
            deck.pausing = true
        }

        deck.slot.clear()
    }

    /** Pauses the element of a deck as a command of the engine (see Deck.pausing). */
    private pauseDeck(deck: Deck): void {
        if (!deck.audio.paused) {
            deck.pausing = true
        }

        pauseMediaElement(deck.audio)
    }

    /**
     * Compares the clock of a running graph with the time of the element that plays through it
     * (see outputStallSeconds): a clock that stands still while the element plays on means nothing
     * is heard; the engine reports the graph as interrupted, and only a new one brings it back.
     */
    private checkOutput(deck: Deck): void {
        const context = this.context
        const audio = deck.audio
        if (
            !this.options.watchOutput ||
            !context ||
            !outputRunning(context) ||
            this.stalled ||
            audio.paused ||
            audio.seeking
        ) {
            this.stallCheck = null
            return
        }

        const media = audio.currentTime
        const graph = context.currentTime
        const check = this.stallCheck
        // A new element, a seek back or a jump ahead starts the comparison anew.
        if (
            !check ||
            check.deck !== deck ||
            media < check.media ||
            media - check.media > outputStallSeconds * 4
        ) {
            this.stallCheck = { deck, media, graph }
            return
        }

        const played = media - check.media
        if (played < outputStallSeconds) {
            return
        }

        this.stallCheck = { deck, media, graph }
        if (graph - check.graph < played * outputStallRatio) {
            this.stalled = true
            this.stallCheck = null
            if (this.wantsPlay) {
                this.events.interrupted?.()
            }
        }
    }
}

/**
 * Whether the browser refused to start an element (NotAllowedError of play()): it needs a gesture of
 * the user first, e.g. WebKit for an element that was never loaded or played within one.
 */
export function isPlayRefused(error: unknown): boolean {
    return error instanceof DOMException && error.name === 'NotAllowedError'
}

/** Whether the audio graph runs: not suspended, closed or interrupted (WebKit). */
function outputRunning(context: AudioContext): boolean {
    return (context.state as string) === 'running'
}

function sameSource(source: DeckSource, other: DeckSource | null): boolean {
    return (
        !!other &&
        source.url === other.url &&
        source.gain === other.gain &&
        (source.crossfade ?? 0) === (other.crossfade ?? 0) &&
        source.start === other.start &&
        source.end === other.end
    )
}
