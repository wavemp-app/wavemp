// Seeking by double click or double tap on the video, like on the big video sites: a double click
// or double tap on the left half jumps back, on the right half forward, by the seconds of the
// profile. Further clicks or taps on the same half right after it add the same seconds again, and
// the player seeks once at the end of the series. The keys of the video (arrows and J/L) seek at
// once and show the same overlay. Pure logic with injectable timers, so the components and the
// tests share it.

import { seekTarget } from '@/shortcuts/actions'

/** The half of the video: the left one jumps back, the right one forward. */
export type VideoSeekDirection = 'backward' | 'forward'

/** Milliseconds within which a second click or tap on the same half makes a double click. */
export const doubleTapWindow = 300

/** Milliseconds after the last click, tap or key of a series until it seeks and the overlay goes. */
export const seekSeriesWindow = 700

/** Seconds the arrow keys jump while the video has the focus, like the arrows everywhere else. */
export const videoArrowSeekSeconds = 5

/** Seconds J and L jump while the video has the focus. */
export const videoKeySeekSeconds = 10

/** What the overlay of the video shows while a series runs. */
export interface VideoSeekOverlay {
    readonly direction: VideoSeekDirection
    /** The seconds of the series so far. */
    readonly seconds: number
    /** Whether the series reaches the start or the end of the song, where the jump stops. */
    readonly limit: boolean
    /** Clicks, taps or keys of the series so far. */
    readonly count: number
    /** Grows with every click, tap or key of every series, so an effect can start anew for each. */
    readonly serial: number
}

/** Timers of the gesture; the browser timers by default, fake ones in tests. */
export interface VideoSeekTimers {
    set(callback: () => void, milliseconds: number): unknown
    clear(handle: unknown): void
}

export interface VideoSeekOptions {
    /** Seconds a double click or double tap jumps (setting of the profile). */
    step(): number
    /** The position of the music in its file, in seconds. */
    position(): number
    /** The length of the file, in seconds; 0 while it is unknown. */
    duration(): number
    /** Moves the music (and with it the video) to a position of its file. */
    seek(position: number): void
    /** The overlay changed; null hides it. */
    overlay(value: VideoSeekOverlay | null): void
    timers?: VideoSeekTimers
}

export interface VideoSeekGesture {
    /**
     * A click or tap on a half of the video. The first one waits for a second one; without it
     * `single` runs once the window has passed, so a single click keeps its function.
     */
    tap(direction: VideoSeekDirection, single?: () => void): void
    /** A key of the video: seeks at once by the seconds and shows them in the overlay. */
    key(direction: VideoSeekDirection, seconds: number): void
    /** Ends what runs: a series still seeks, a waiting single click is dropped. */
    dispose(): void
}

const browserTimers: VideoSeekTimers = {
    set: (callback, milliseconds) => setTimeout(callback, milliseconds),
    clear: (handle) => clearTimeout(handle as ReturnType<typeof setTimeout>),
}

/** The half of the video at a horizontal point: left of the middle backward, otherwise forward. */
export function videoSeekDirection(x: number, left: number, width: number): VideoSeekDirection {
    return x < left + width / 2 ? 'backward' : 'forward'
}

/** The signed seconds of a series. */
export function videoSeekDelta(direction: VideoSeekDirection, seconds: number): number {
    return direction === 'backward' ? -seconds : seconds
}

/** The seconds left in a direction from the position: to the start or to the end of the file. */
export function videoSeekRoom(
    direction: VideoSeekDirection,
    position: number,
    duration: number,
): number {
    return direction === 'backward' ? Math.max(0, position) : Math.max(0, duration - position)
}

interface Pending {
    readonly direction: VideoSeekDirection
    readonly single?: () => void
    readonly timer: unknown
}

interface Series {
    readonly kind: 'tap' | 'key'
    readonly direction: VideoSeekDirection
    seconds: number
    limit: boolean
    count: number
    timer: unknown
}

export function createVideoSeekGesture(options: VideoSeekOptions): VideoSeekGesture {
    const timers = options.timers ?? browserTimers
    let pending: Pending | null = null
    let series: Series | null = null
    let serial = 0

    function canSeek(): boolean {
        return options.duration() > 0
    }

    function show(): void {
        options.overlay(
            series
                ? {
                      direction: series.direction,
                      seconds: series.seconds,
                      limit: series.limit,
                      count: series.count,
                      serial,
                  }
                : null,
        )
    }

    /** Ends the series: a series of clicks or taps seeks now, keys have sought already. */
    function finish(): void {
        const ended = series
        if (!ended) {
            return
        }

        timers.clear(ended.timer)
        series = null
        if (ended.kind === 'tap') {
            const target = seekTarget(
                options.position(),
                options.duration(),
                videoSeekDelta(ended.direction, ended.seconds),
            )
            if (target !== null) {
                options.seek(target)
            }
        }

        show()
    }

    function wait(): void {
        if (series) {
            timers.clear(series.timer)
            series.timer = timers.set(finish, seekSeriesWindow)
        }
    }

    /** One more step of a series of clicks or taps; it stops growing at the start or end. */
    function addStep(current: Series): void {
        const room = videoSeekRoom(current.direction, options.position(), options.duration())
        if (!current.limit) {
            current.seconds += options.step()
            current.limit = current.seconds >= room
        }

        current.count += 1
        serial += 1
        wait()
        show()
    }

    /** Runs the single click that waits, at once. */
    function flushPending(): void {
        const waiting = pending
        if (waiting) {
            timers.clear(waiting.timer)
            pending = null
            waiting.single?.()
        }
    }

    function tap(direction: VideoSeekDirection, single?: () => void): void {
        if (series) {
            if (series.kind === 'tap' && series.direction === direction) {
                addStep(series)
                return
            }

            // The other half or a series of keys: that one ends, this tap starts anew.
            finish()
        }

        if (pending && pending.direction === direction) {
            timers.clear(pending.timer)
            pending = null
            if (!canSeek()) {
                return
            }

            series = { kind: 'tap', direction, seconds: 0, limit: false, count: 0, timer: null }
            addStep(series)
            return
        }

        flushPending()
        const timer = timers.set(() => {
            pending = null
            single?.()
        }, doubleTapWindow)
        pending = { direction, single, timer }
    }

    function key(direction: VideoSeekDirection, seconds: number): void {
        flushPending()
        if (series && (series.kind !== 'key' || series.direction !== direction)) {
            finish()
        }

        const target = seekTarget(
            options.position(),
            options.duration(),
            videoSeekDelta(direction, seconds),
        )
        if (target === null) {
            return
        }

        options.seek(target)
        series ??= { kind: 'key', direction, seconds: 0, limit: false, count: 0, timer: null }
        series.seconds += seconds
        series.count += 1
        serial += 1
        series.limit = videoSeekRoom(direction, target, options.duration()) <= 0
        wait()
        show()
    }

    function dispose(): void {
        if (pending) {
            timers.clear(pending.timer)
            pending = null
        }

        finish()
    }

    return { tap, key, dispose }
}
