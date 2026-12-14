// The status bar of the installed app on the iPad. iPadOS takes the color of the opaque status bar
// of a Home Screen web app once, when the app starts, and keeps it while the app runs: neither the
// strip under the status bar (layout.css) nor <meta name="theme-color"> repaints it, unlike on the
// iPhone. After the theme of the profile changed on the settings page, the app therefore starts
// once more by itself (a reload), so the status bar takes the color of the new theme: when the
// change is saved, after a short pause for further changes, and only while no music plays here.
// The page and the place on it, the theme (saved locally and on the server) and where the profile
// stopped listening (src/stores/resume.ts) survive the reload. Framework-free; the store of the same
// name (src/stores/themeRestart.ts) connects it to the app.

import { contentAreaId } from '@/router/scroll'

/** What tells an installed app on the iPad. */
export interface LaunchStatusBarView {
    readonly userAgent: string
    /** Touch points of the device; iPadOS reports more than one, a Mac none. */
    readonly maxTouchPoints: number
    /** Whether the page runs as installed app (Home Screen web app), not in a tab of the browser. */
    readonly standalone: boolean
}

/**
 * Whether the status bar keeps the color of the start while the app runs: the installed app on
 * the iPad. iPadOS names itself a Mac towards web pages by default (the desktop website), but
 * unlike a Mac it has a touch screen. Not on the iPhone, which repaints the status bar at once,
 * and not in a tab of Safari.
 */
export function keepsLaunchStatusBar(view: LaunchStatusBarView): boolean {
    if (!view.standalone) {
        return false
    }

    return (
        /\biPad\b/.test(view.userAgent) ||
        (/\bMacintosh\b/.test(view.userAgent) && view.maxTouchPoints > 1)
    )
}

/** The current view of the window. */
export function launchStatusBarView(win: Window = window): LaunchStatusBarView {
    const navigator = win.navigator as Navigator & { readonly standalone?: boolean }
    return {
        userAgent: navigator.userAgent,
        maxTouchPoints: navigator.maxTouchPoints ?? 0,
        standalone:
            navigator.standalone === true ||
            (win.matchMedia?.('(display-mode: standalone)').matches ?? false),
    }
}

/** The theme and variant shown, as <html> names them (applyTheme); null before the first theme. */
export function shownThemeKey(doc: Document = document): string | null {
    const { theme, themeVariant } = doc.documentElement.dataset
    return theme ? `${theme}:${themeVariant ?? ''}` : null
}

/** The theme the app started with, whose color the status bar of the iPad keeps. */
let launchThemeKey: string | null = null

/** Remembers the theme shown at the start of the app; called once, before the first paint. */
export function rememberLaunchTheme(doc: Document = document): void {
    launchThemeKey = shownThemeKey(doc)
}

/**
 * Whether the theme shown now is another one than at the start of the app (another theme or
 * variant), so the status bar of the iPad shows the color of a theme that is no longer shown.
 */
export function differsFromLaunchTheme(doc: Document = document): boolean {
    const shown = shownThemeKey(doc)
    return launchThemeKey !== null && shown !== null && shown !== launchThemeKey
}

/** Key in sessionStorage of the place on the page before the restart. */
export const restartScrollStorageKey = 'wavemp.restartScroll.v1'

/** How long the place waits for the page to become tall enough after the restart, in ms. */
const restoreScrollTimeout = 1500

interface RestartScroll {
    readonly path: string
    readonly top: number
}

function sessionStorageOf(win: Window): Storage | null {
    try {
        return win.sessionStorage
    } catch {
        return null
    }
}

/** The address of the page, which the restart keeps. */
function pathOf(win: Window): string {
    return `${win.location.pathname}${win.location.search}${win.location.hash}`
}

/** Remembers the place on the page (the content area of the app shell) for the restart. */
export function rememberScrollForRestart(
    win: Window = window,
    storage: Storage | null = sessionStorageOf(win),
): void {
    const container = win.document.getElementById(contentAreaId)
    if (!storage || !container) {
        return
    }

    const value: RestartScroll = { path: pathOf(win), top: container.scrollTop }
    try {
        storage.setItem(restartScrollStorageKey, JSON.stringify(value))
    } catch {
        // Storage may be full or blocked; the page then starts at its top.
    }
}

/**
 * The place on the page remembered before the restart, if the restart opened the same page;
 * forgets it, so it applies to this start only.
 */
export function takeScrollAfterRestart(path: string, storage: Storage | null): number | null {
    let value: unknown
    try {
        const stored = storage?.getItem(restartScrollStorageKey)
        storage?.removeItem(restartScrollStorageKey)
        value = stored ? JSON.parse(stored) : null
    } catch {
        return null
    }

    if (
        !value ||
        typeof value !== 'object' ||
        (value as RestartScroll).path !== path ||
        typeof (value as RestartScroll).top !== 'number' ||
        !Number.isFinite((value as RestartScroll).top)
    ) {
        return null
    }

    return Math.max(0, (value as RestartScroll).top)
}

/**
 * Brings the page back to its place after the restart: on the next frames, after the router has
 * placed the page at its top, until the page is tall enough (or the time is up, or the user
 * scrolls himself). Called once, after the app is mounted.
 */
export function restoreScrollAfterRestart(
    win: Window = window,
    storage: Storage | null = sessionStorageOf(win),
): void {
    const top = takeScrollAfterRestart(pathOf(win), storage)
    if (top === null || top === 0) {
        return
    }

    const deadline = win.performance.now() + restoreScrollTimeout
    let active = true
    const stop = () => {
        active = false
    }
    for (const type of ['wheel', 'touchstart', 'pointerdown', 'keydown'] as const) {
        win.addEventListener(type, stop, { once: true, passive: true, capture: true })
    }

    const attempt = () => {
        const container = win.document.getElementById(contentAreaId)
        if (!active) {
            return
        }

        if (container) {
            container.scrollTop = top
            if (Math.abs(container.scrollTop - top) < 1) {
                return
            }
        }

        if (win.performance.now() < deadline) {
            win.requestAnimationFrame(attempt)
        }
    }
    win.requestAnimationFrame(attempt)
}

export interface ThemeRestartOptions {
    /** Whether the app has to start again for the status bar: the installed app on the iPad. */
    applies(): boolean
    /** Whether the theme shown now differs from the theme of the start. */
    differsFromLaunch(): boolean
    /** Whether music plays here (or is about to), which a restart would stop. */
    busy(): boolean
    /** Saves what has to survive the restart, e.g. where the profile stopped listening. */
    beforeRestart(): Promise<void>
    /** Starts the app again (a reload). */
    restart(): void
    /** Tells whether a restart waits for the music to stop. */
    onWaitingChange?(waiting: boolean): void
    setTimeout(handler: () => void, milliseconds: number): number
    clearTimeout(id: number): void
    /** Pause after the last saved change, so quick changes restart once; in ms. */
    readonly settleMilliseconds?: number
}

export interface ThemeRestart {
    /**
     * Follows the saving of a change of the theme on the settings page: once every change is
     * saved and no further one followed for a moment, the app starts again if the theme differs
     * from the theme of its start; while music plays, as soon as it stops. Returns the saving.
     */
    track(saving: Promise<void>): Promise<void>
    /** Tells that the music may have stopped, so a waiting restart can go on. */
    playbackChanged(): void
    /** Forgets every change, e.g. when another profile is selected. */
    reset(): void
}

/** Pause after the last saved change of the theme before the app starts again, in ms. */
export const restartSettleMilliseconds = 1000

/** Creates the restart of the app after changes of the theme, see ThemeRestart. */
export function createThemeRestart(options: ThemeRestartOptions): ThemeRestart {
    const settle = options.settleMilliseconds ?? restartSettleMilliseconds
    /** Changes whose saving has not finished yet. */
    let saving = 0
    let timer: number | null = null
    /** Whether a restart waits for the music to stop. */
    let waiting = false
    /** Whether the restart is on its way; the page goes away. */
    let restarting = false
    /** Increases with every reset, so changes of an earlier profile are ignored. */
    let generation = 0

    function setWaiting(value: boolean): void {
        if (waiting !== value) {
            waiting = value
            options.onWaitingChange?.(value)
        }
    }

    function cancelTimer(): void {
        if (timer !== null) {
            options.clearTimeout(timer)
            timer = null
        }
    }

    function schedule(): void {
        cancelTimer()
        timer = options.setTimeout(() => {
            timer = null
            void attempt()
        }, settle)
    }

    async function attempt(): Promise<void> {
        if (restarting || saving > 0 || timer !== null) {
            return
        }

        if (!options.differsFromLaunch()) {
            setWaiting(false)
            return
        }

        if (options.busy()) {
            setWaiting(true)
            return
        }

        setWaiting(false)
        restarting = true
        const own = generation
        try {
            await options.beforeRestart()
        } catch {
            // What could not be saved is lost as on any other start; the theme is saved already.
        }

        if (own !== generation) {
            return
        }

        // A change or music that started meanwhile: wait again.
        if (saving > 0 || options.busy() || !options.differsFromLaunch()) {
            restarting = false
            void attempt()
            return
        }

        options.restart()
    }

    return {
        track(saved) {
            if (!options.applies()) {
                return saved
            }

            const own = generation
            saving++
            cancelTimer()
            const done = () => {
                if (own !== generation) {
                    return
                }

                saving--
                if (saving === 0) {
                    schedule()
                }
            }
            saved.then(done, done)
            return saved
        },

        playbackChanged() {
            if (waiting && !options.busy()) {
                void attempt()
            }
        },

        reset() {
            generation++
            saving = 0
            restarting = false
            cancelTimer()
            setWaiting(false)
        },
    }
}
