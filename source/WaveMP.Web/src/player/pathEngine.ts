// The engine of the browser with two playback paths (see backgroundAudio.ts): the effects path, an
// audio engine through Web Audio with equalizer, crossfade, ReplayGain and the analyser of the
// visualization, and the plain path, an audio engine whose two elements never touch Web Audio, so
// they keep playing where the browser stops the audio graph in the background (iPhone and iPad).
// There, ReplayGain, volume and the sleep timer fade work through the element volume; equalizer,
// crossfade and visualization pause. The player store talks to this engine as to a single one.
//
// When the wanted path changes, the engine hands the track over at its position: a paused track
// moves silently; a playing one starts on the new path (loaded, ready and caught up to the position)
// before the old path stops, so it plays on without a gap. Every command of the store during a
// handover cancels it; the newest wanted path wins.
//
// The browser may also interrupt the audio graph in the foreground (WebKit when the native full
// screen of a video, a call or another app takes over the audio) and keep it interrupted, sometimes
// until the page is reloaded. Then the effects path waits for a gesture of the user and the music
// plays on through the plain path meanwhile: play never waits for the graph longer than a moment,
// and the next tap or click tries the effects path again. A browser under load may also start the
// graph for the first time only after that moment, or report that the audio device of the graph
// failed (Chromium), which the audio engine then starts anew by itself; then no other player took
// the audio, and the track moves to the effects path as soon as the graph runs, without a gesture.
//
// WebKit of iPhone and iPad also pauses the audio graph like a player of its own: when the
// headphones are taken out it pauses every element and the graph, and it may give a pause or a play
// of the lock screen or the headphones to the graph instead of the page. A pause of the system
// always pauses the player, also when only the graph learned of it, and a play the system gave the
// graph after such a pause plays again. A graph that WebKit keeps interrupted or that runs without
// rendering is built anew with the next gesture, as its elements stay bound to it. The effects path
// never plays a track unheard: it moves to the plain path, and when that cannot start either, the
// player waits paused and says so (outputLost).

import { wantedPath, type PlaybackPath } from './backgroundAudio'
import {
    AudioEngine,
    browserAudioEnvironment,
    isPlayRefused,
    playResumeTimeout,
    type AudioEnvironment,
    type DeckSource,
    type EngineEvents,
} from './engine'
import type { EqualizerBandLayout, EqualizerState } from './equalizer'
import type { PlayerEngine } from '@/stores/player'

/** Milliseconds a handover waits for the new path to be ready or for the audio graph to run. */
export const handoverTimeout = 3000

export interface PathEngineOptions {
    /** Whether the browser needs the plain path in the background (backgroundPathSupported). */
    readonly supported: boolean
    /** The browser parts of both paths; the plain one gets no audio context. */
    readonly environment?: AudioEnvironment
    /** Milliseconds of a handover to wait; handoverTimeout by default. */
    readonly timeout?: number
    /** Milliseconds play waits for the audio graph of the effects path; playResumeTimeout by default. */
    readonly resumeTimeout?: number
    /** The active path changed. */
    readonly onPathChange?: (path: PlaybackPath) => void
    /**
     * The effects path waits for a gesture of the user (true) because the browser kept its audio
     * graph suspended, or no longer (false); see resumeEffects.
     */
    readonly onEffectsPending?: (pending: boolean) => void
}

interface Handover {
    readonly generation: number
    readonly target: PlaybackPath
}

export class PlaybackPathEngine implements PlayerEngine {
    /** The effects path; built anew when its audio graph cannot be heard again (rebuildEffects). */
    private effects: AudioEngine
    private readonly plain: AudioEngine
    private readonly environment: AudioEnvironment
    private active: PlaybackPath = 'effects'
    private hidden = false
    /** The browser interrupted the audio graph while the page was in the background. */
    private interrupted = false
    /** The effects path waits for a gesture of the user to resume its audio graph. */
    private pendingEffects = false
    /**
     * The graph of the effects path did not run again although the page asked for it in the
     * foreground (with play, or within a gesture): WebKit may keep it interrupted until the page
     * is reloaded, so the next gesture builds a new one (see resumeEffects).
     */
    private effectsStuck = false
    /** The handover that follows starts within a gesture of the user (resumeEffects). */
    private gestureResume = false
    /** Whether the track should play: set by play, cleared by pause, stop and its end. */
    private wantsPlay = false
    private plainUnlocked = false
    private generation = 0
    private handover: Handover | null = null
    /**
     * The system paused the playback (an element or the graph, see EngineEvents.outputPaused) and
     * no command came since: a play the system then gives the graph plays again (systemPlay).
     */
    private pausedBySystem = false
    /** What a new effects path takes over: the volume and the equalizer. */
    private volume = 1
    private equalizer: {
        readonly state: EqualizerState
        readonly layout?: readonly EqualizerBandLayout[]
    } | null = null

    constructor(
        private readonly events: EngineEvents = {},
        private readonly options: PathEngineOptions = { supported: false },
    ) {
        this.environment = options.environment ?? browserAudioEnvironment
        this.effects = this.createEffects()
        this.plain = new AudioEngine(
            this.eventsOf('plain', () => true),
            {
                ...this.environment,
                createContext: () => null,
                webAudio: false,
            },
        )
    }

    /** The path that plays now. */
    get path(): PlaybackPath {
        return this.active
    }

    /** Whether the effects path waits for a gesture of the user (see resumeEffects). */
    get effectsPending(): boolean {
        return this.pendingEffects
    }

    /** The analyser of the effects path; null on the plain path, so the visualization pauses. */
    get analyser(): AnalyserNode | null {
        return this.current.analyser
    }

    /** Whether the browser can run the equalizer, also while the plain path plays for a while. */
    get equalizerAvailable(): boolean {
        return this.effects.equalizerAvailable
    }

    get hasPrepared(): boolean {
        return this.current.hasPrepared
    }

    get position(): number {
        return this.current.position
    }

    get paused(): boolean {
        return this.current.paused
    }

    get source(): DeckSource | null {
        return this.current.source
    }

    /** A new track starts directly on the wanted path; a running handover ends. */
    load(source: DeckSource, position = 0): void {
        this.pausedBySystem = false
        this.cancelHandover()
        const target = this.targetPath()
        if (target !== this.active) {
            const previous = this.current
            this.setPath(target)
            previous.stop()
        }

        this.current.load(source, position)
    }

    prepare(source: DeckSource | null): void {
        // A running handover takes the prepared track along when it completes.
        this.current.prepare(source)
    }

    /** Switches the source of the current track on the active path (see AudioEngine.switchTo). */
    switchTo(
        source: DeckSource,
        mapPosition: (position: number) => number,
        crossfadeSeconds?: number,
    ): Promise<boolean> {
        this.cancelHandover()
        return this.current.switchTo(source, mapPosition, crossfadeSeconds)
    }

    async play(): Promise<void> {
        this.wantsPlay = true
        this.pausedBySystem = false
        // Within the gesture of this play: the plain path may start later without one.
        if (this.options.supported && !this.plainUnlocked) {
            this.plainUnlocked = true
            this.plain.unlock()
        }

        this.cancelHandover()
        if (this.targetPath() === 'effects') {
            // The audio graph runs again (also within this gesture), or the browser keeps it
            // interrupted: then the plain path plays until a later gesture resumes the graph.
            const running = await this.effects.resumeOutput(
                this.options.resumeTimeout ?? playResumeTimeout,
            )
            // Paused, stopped or another track meanwhile: that command decides.
            if (!this.wantsPlay) {
                return
            }

            if (!running) {
                this.effectsStuck = !this.hidden
                this.setEffectsPending(true)
            }
        }

        const target = this.targetPath()
        if (target !== this.active) {
            if (!this.current.paused) {
                // It still plays on the other path (unheard through an interrupted graph):
                // handed over at its position.
                this.sync()
                return
            }

            this.switchSilently(target)
        }

        await this.current.play()
        this.sync()
    }

    pause(): void {
        this.wantsPlay = false
        this.pausedBySystem = false
        this.cancelHandover()
        this.current.pause()
        this.sync()
    }

    stop(): void {
        this.wantsPlay = false
        this.pausedBySystem = false
        this.cancelHandover()
        this.current.stop()
        const target = this.targetPath()
        if (target !== this.active) {
            this.setPath(target)
        }
    }

    seek(position: number): void {
        this.cancelHandover()
        this.current.seek(position)
        this.sync()
    }

    /** Volume, gain and fades go to both paths, so a handover finds them as they are. */
    setVolume(gain: number): void {
        this.volume = gain
        this.effects.setVolume(gain)
        this.plain.setVolume(gain)
    }

    setTrackGain(gain: number): void {
        this.effects.setTrackGain(gain)
        this.plain.setTrackGain(gain)
    }

    setEqualizer(state: EqualizerState, layout?: readonly EqualizerBandLayout[]): void {
        this.equalizer = { state, layout: layout ?? this.equalizer?.layout }
        this.effects.setEqualizer(state, layout)
        this.plain.setEqualizer(state, layout)
    }

    fadeOut(seconds: number): void {
        this.effects.fadeOut(seconds)
        this.plain.fadeOut(seconds)
    }

    restoreOutput(): void {
        this.effects.restoreOutput()
        this.plain.restoreOutput()
    }

    /** Unlocks playback within a gesture of the user (see AudioEngine.unlock), on both paths. */
    unlock(): void {
        this.effects.unlock()
        if (this.options.supported) {
            this.plainUnlocked = true
            this.plain.unlock()
        }
    }

    /**
     * Lets the elements of both paths start later without a gesture, within a gesture of the user
     * (see AudioEngine.unlockElements); those of the plain path only where it is needed.
     */
    unlockElements(): void {
        this.effects.unlockElements()
        if (this.options.supported) {
            this.plainUnlocked = true
            this.plain.unlockElements()
        }
    }

    /** Whether an element of a path may still need a gesture of the user to start. */
    get elementsLocked(): boolean {
        return this.effects.elementsLocked || (this.options.supported && this.plain.elementsLocked)
    }

    /** The page went to the background or came back: the playback moves to the wanted path. */
    setPageHidden(hidden: boolean): void {
        this.hidden = hidden
        if (hidden) {
            // The browser may have stopped the audio graph before it told about the background.
            if (this.active === 'effects' && this.wantsPlay && this.effects.outputSuspended) {
                this.interrupted = true
            }
        } else {
            this.interrupted = false
            this.setEffectsPending(false)
        }

        this.sync()
    }

    /**
     * Resumes the effects path within a gesture of the user after the browser kept its audio graph
     * suspended on the return to the foreground or interrupted it in the foreground.
     */
    resumeEffects(): void {
        if (!this.pendingEffects) {
            return
        }

        this.setEffectsPending(false)
        // A graph that renders nothing or that WebKit keeps interrupted (it did not run again when
        // asked before) does not come back by a resume; a new one, built within this gesture, does.
        if (this.effects.outputStalled || this.effectsStuck) {
            this.rebuildEffects()
        }

        this.effects.unlock()
        this.gestureResume = true
        this.sync()
        this.gestureResume = false
    }

    /** A new effects path with elements and an audio graph of its own (see resumeEffects). */
    private createEffects(): AudioEngine {
        const engine: AudioEngine = new AudioEngine(
            this.eventsOf('effects', () => this.effects === engine),
            this.environment,
            { watchOutput: this.options.supported },
        )
        engine.setVolume(this.volume)
        if (this.equalizer) {
            engine.setEqualizer(this.equalizer.state, this.equalizer.layout)
        }

        return engine
    }

    /**
     * Replaces the effects path, whose elements stay bound to its broken graph. A track on it moves
     * to the new one, paused at its position.
     */
    private rebuildEffects(): void {
        const old = this.effects
        const source = this.active === 'effects' ? old.source : null
        const position = old.position
        const prepared = old.preparedSource
        this.cancelHandover()
        this.effectsStuck = false
        this.effects = this.createEffects()
        old.dispose()
        if (source) {
            this.effects.load(source, position)
            this.effects.prepare(prepared)
        }
    }

    private get current(): AudioEngine {
        return this.engineOf(this.active)
    }

    private engineOf(path: PlaybackPath): AudioEngine {
        return path === 'effects' ? this.effects : this.plain
    }

    /** The wanted path; the plain one while the effects path waits for a gesture. */
    private targetPath(): PlaybackPath {
        const wanted = wantedPath({
            supported: this.options.supported,
            hidden: this.hidden,
            interrupted: this.interrupted,
        })
        return wanted === 'effects' && this.pendingEffects ? 'plain' : wanted
    }

    /**
     * The events of a path; only those of the active one reach the store, and none of an effects
     * path that was replaced (current tells whether the engine still is the one of its path).
     */
    private eventsOf(path: PlaybackPath, current: () => boolean): EngineEvents {
        const active = (): boolean => this.active === path && current()
        return {
            timeupdate: (position, duration) => {
                if (active()) {
                    this.events.timeupdate?.(position, duration)
                }
            },
            playing: () => {
                if (active()) {
                    this.wantsPlay = true
                    this.events.playing?.()
                }
            },
            paused: (bySystem) => {
                if (active()) {
                    this.wantsPlay = false
                    // A handover started just before must not start the track on the other path.
                    this.cancelHandover()
                    if (bySystem) {
                        this.pausedBySystem = true
                    }

                    this.events.paused?.(bySystem)
                }
            },
            waiting: () => {
                if (active()) {
                    this.events.waiting?.()
                }
            },
            ended: () => {
                if (active()) {
                    this.wantsPlay = false
                    this.cancelHandover()
                    this.events.ended?.()
                    // The track stays on the path where it ended only while that path is wanted,
                    // e.g. after a handover that failed (see handOver).
                    this.sync()
                }
            },
            advanced: () => {
                if (active()) {
                    // A handover of the previous track starts again with the new one, and one
                    // that failed is tried again: the new track goes to the wanted path.
                    this.cancelHandover()
                    this.events.advanced?.()
                    this.sync()
                }
            },
            error: (error) => {
                if (active()) {
                    // A refused play leaves nothing playing until the user starts it.
                    if (isPlayRefused(error)) {
                        this.wantsPlay = false
                    }

                    this.cancelHandover()
                    this.events.error?.(error)
                }
            },
            outputPaused: () => {
                // Only WebKit of iPhone and iPad pauses the graph like a player; elsewhere a
                // suspended graph is an interruption (reported next) or a failed device.
                if (path !== 'effects' || !current() || !this.options.supported || this.hidden) {
                    return
                }

                // Also while the plain path plays: the pause of the lock screen or of the
                // headphones reached the graph instead of the page.
                if (this.wantsPlay) {
                    this.pause()
                    this.pausedBySystem = true
                    this.events.paused?.(true)
                }
            },
            outputResumed: () => {
                if (path !== 'effects' || !current() || this.hidden || !this.pausedBySystem) {
                    return
                }

                // The play of the lock screen or the headphones reached the graph instead of the
                // page: the player plays again, as for the play of the page.
                this.pausedBySystem = false
                this.events.systemPlay?.()
            },
            interrupted: () => {
                if (path !== 'effects' || !active()) {
                    return
                }

                if (this.hidden) {
                    this.interrupted = true
                } else {
                    // In the foreground the graph may stay interrupted for good (WebKit): the plain
                    // path plays on, and the next gesture tries the effects path again. The graph
                    // running again by itself does not move the track back, so two players that
                    // take the audio from each other cannot make it jump to and fro.
                    this.setEffectsPending(true)
                }

                this.sync()
            },
            outputStarted: () => {
                // The graph runs by itself: for the first time after play stopped waiting for it (a
                // browser under load), or again after its audio device failed. No other player took
                // the audio. Waiting for a gesture would keep the equalizer and the visualization off
                // without a reason; the track moves back.
                if (path === 'effects' && current() && this.pendingEffects) {
                    this.effectsStuck = false
                    this.setEffectsPending(false)
                    this.sync()
                }
            },
        }
    }

    /** Moves the playback to the wanted path if it is not there or on its way. */
    private sync(): void {
        const target = this.targetPath()
        if (this.handover) {
            if (this.handover.target === target) {
                return
            }

            this.cancelHandover()
        }

        if (target === this.active) {
            return
        }

        if (!this.current.source) {
            this.setPath(target)
        } else if (this.wantsPlay) {
            void this.handOver(target)
        } else {
            this.switchSilently(target)
        }
    }

    /** Moves a track that does not play to the other path at its position. */
    private switchSilently(target: PlaybackPath): void {
        const from = this.current
        const to = this.engineOf(target)
        const source = from.source
        if (source) {
            to.load(source, from.position)
            to.prepare(from.preparedSource)
        }

        this.setPath(target)
        from.stop()
    }

    /**
     * Hands a playing track over to the other path: it is loaded there at the position, starts once
     * it is ready and caught up, and only then the old path stops. Fails quietly (the old path plays
     * on) when the new one does not start, e.g. when a short track reaches its end there while it
     * catches up; the next track or the end of this one tries the wanted path again. Ends when a
     * command or a newer handover cancels it.
     */
    private async handOver(target: PlaybackPath): Promise<void> {
        const handover: Handover = { generation: ++this.generation, target }
        this.handover = handover
        const withinGesture = this.gestureResume
        const running = (): boolean => this.handover?.generation === handover.generation
        const timeout = this.options.timeout ?? handoverTimeout
        const from = this.current
        const to = this.engineOf(target)
        if (target === 'effects') {
            // Without a gesture the browser may keep the audio graph suspended: wait for one.
            const resumed = await this.effects.resumeOutput(timeout)
            if (!running()) {
                return
            }

            if (!resumed) {
                this.handover = null
                // Asked for within a gesture and still not running: the next one builds it anew.
                this.effectsStuck = withinGesture
                this.setEffectsPending(true)
                return
            }
        }

        const source = from.source
        if (!source) {
            this.handover = null
            return
        }

        to.load(source, from.position)
        await to.whenReady(timeout)
        if (!running()) {
            return
        }

        // Catch up the time the new path needed to load.
        to.seek(from.position)
        await to.play()
        if (!running()) {
            return
        }

        this.handover = null
        if (target === 'effects') {
            this.effectsStuck = false
        }

        if (to.paused) {
            to.stop()
            // The effects path plays on only where it is heard: through a graph that stopped it plays
            // unheard. The track waits paused, and the player says so (play tries again).
            if (
                target === 'plain' &&
                (this.effects.outputSuspended || this.effects.outputStalled)
            ) {
                this.wantsPlay = false
                from.pause()
                this.events.outputLost?.()
            }

            return
        }

        const prepared = from.preparedSource
        this.setPath(target)
        from.stop()
        if (prepared) {
            to.prepare(prepared)
        }

        // The store takes the analyser of the new path with it (none on the plain path).
        this.events.playing?.()
        this.events.timeupdate?.(to.position, to.duration)
    }

    /** Ends a running handover and stops its target path; true when one ran. */
    private cancelHandover(): boolean {
        const handover = this.handover
        if (!handover) {
            return false
        }

        this.handover = null
        this.engineOf(handover.target).stop()
        return true
    }

    private setPath(path: PlaybackPath): void {
        if (this.active !== path) {
            this.active = path
            this.options.onPathChange?.(path)
        }
    }

    private setEffectsPending(pending: boolean): void {
        if (this.pendingEffects !== pending) {
            this.pendingEffects = pending
            this.options.onEffectsPending?.(pending)
        }
    }
}
