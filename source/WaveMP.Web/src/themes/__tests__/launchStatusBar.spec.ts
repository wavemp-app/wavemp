import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { contentAreaId } from '@/router/scroll'
import {
    createThemeRestart,
    differsFromLaunchTheme,
    keepsLaunchStatusBar,
    launchStatusBarView,
    rememberLaunchTheme,
    rememberScrollForRestart,
    restartScrollStorageKey,
    restartSettleMilliseconds,
    restoreScrollAfterRestart,
    shownThemeKey,
    takeScrollAfterRestart,
    type ThemeRestartOptions,
} from '../launchStatusBar'

// User agents as iOS 27 reports them.
const iPadDesktop =
    'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) ' +
    'Version/27.0 Safari/605.1.15'
const iPadMobile =
    'Mozilla/5.0 (iPad; CPU OS 27_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) ' +
    'Version/27.0 Mobile/15E148 Safari/604.1'
const iPhone =
    'Mozilla/5.0 (iPhone; CPU iPhone OS 27_0 like Mac OS X) AppleWebKit/605.1.15 ' +
    '(KHTML, like Gecko) Version/27.0 Mobile/15E148 Safari/604.1'

function setTheme(theme: string, variant: string): void {
    document.documentElement.dataset.theme = theme
    document.documentElement.dataset.themeVariant = variant
}

describe('installed app on the iPad', () => {
    it('keeps the status bar of the start as installed app on the iPad', () => {
        expect(
            keepsLaunchStatusBar({ userAgent: iPadDesktop, maxTouchPoints: 5, standalone: true }),
        ).toBe(true)
        expect(
            keepsLaunchStatusBar({ userAgent: iPadMobile, maxTouchPoints: 5, standalone: true }),
        ).toBe(true)
    })

    it('does not in a tab of Safari on the iPad', () => {
        expect(
            keepsLaunchStatusBar({ userAgent: iPadDesktop, maxTouchPoints: 5, standalone: false }),
        ).toBe(false)
        expect(
            keepsLaunchStatusBar({ userAgent: iPadMobile, maxTouchPoints: 5, standalone: false }),
        ).toBe(false)
    })

    it('does not on the iPhone, which repaints the status bar at once', () => {
        expect(
            keepsLaunchStatusBar({ userAgent: iPhone, maxTouchPoints: 5, standalone: true }),
        ).toBe(false)
    })

    it('does not on a Mac, which has no touch screen', () => {
        expect(
            keepsLaunchStatusBar({ userAgent: iPadDesktop, maxTouchPoints: 0, standalone: true }),
        ).toBe(false)
    })

    it('reads the view of the window', () => {
        const win = {
            navigator: { userAgent: iPadDesktop, maxTouchPoints: 5, standalone: true },
            matchMedia: () => ({ matches: false }),
        } as unknown as Window
        expect(launchStatusBarView(win)).toEqual({
            userAgent: iPadDesktop,
            maxTouchPoints: 5,
            standalone: true,
        })

        const display = {
            navigator: { userAgent: iPadDesktop, maxTouchPoints: 5 },
            matchMedia: (query: string) => ({ matches: query === '(display-mode: standalone)' }),
        } as unknown as Window
        expect(launchStatusBarView(display).standalone).toBe(true)

        const tab = {
            navigator: { userAgent: iPadDesktop, maxTouchPoints: 5, standalone: false },
            matchMedia: () => ({ matches: false }),
        } as unknown as Window
        expect(launchStatusBarView(tab).standalone).toBe(false)
    })
})

describe('theme of the start', () => {
    afterEach(() => {
        delete document.documentElement.dataset.theme
        delete document.documentElement.dataset.themeVariant
        rememberLaunchTheme()
    })

    it('names the theme and variant shown', () => {
        setTheme('accent', 'dark')
        expect(shownThemeKey()).toBe('accent:dark')
        delete document.documentElement.dataset.theme
        expect(shownThemeKey()).toBeNull()
    })

    it('tells another theme or variant from the theme of the start', () => {
        setTheme('midnight', 'dark')
        rememberLaunchTheme()
        expect(differsFromLaunchTheme()).toBe(false)

        setTheme('daylight', 'light')
        expect(differsFromLaunchTheme()).toBe(true)

        setTheme('midnight', 'dark')
        expect(differsFromLaunchTheme()).toBe(false)

        setTheme('accent', 'light')
        rememberLaunchTheme()
        setTheme('accent', 'dark')
        expect(differsFromLaunchTheme()).toBe(true)
    })

    it('differs from nothing before the start remembered a theme', () => {
        delete document.documentElement.dataset.theme
        rememberLaunchTheme()
        setTheme('daylight', 'light')
        expect(differsFromLaunchTheme()).toBe(false)
    })
})

describe('place on the page across the restart', () => {
    let container: HTMLElement

    beforeEach(() => {
        sessionStorage.clear()
        container = document.createElement('main')
        container.id = contentAreaId
        document.body.append(container)
        window.history.replaceState(null, '', '/settings')
    })

    afterEach(() => {
        container.remove()
        sessionStorage.clear()
        vi.unstubAllGlobals()
    })

    it('is remembered with the address of the page and taken once', () => {
        container.scrollTop = 240
        rememberScrollForRestart(window, sessionStorage)

        const stored = JSON.parse(sessionStorage.getItem(restartScrollStorageKey)!)
        expect(stored.path).toBe('/settings')
        expect(takeScrollAfterRestart('/settings', sessionStorage)).toBe(stored.top)
        expect(takeScrollAfterRestart('/settings', sessionStorage)).toBeNull()
    })

    it('applies to the same page only', () => {
        sessionStorage.setItem(
            restartScrollStorageKey,
            JSON.stringify({ path: '/settings', top: 300 }),
        )
        expect(takeScrollAfterRestart('/library', sessionStorage)).toBeNull()
        expect(sessionStorage.getItem(restartScrollStorageKey)).toBeNull()
    })

    it('ignores what it cannot read', () => {
        sessionStorage.setItem(restartScrollStorageKey, '{no json')
        expect(takeScrollAfterRestart('/settings', sessionStorage)).toBeNull()
        sessionStorage.setItem(
            restartScrollStorageKey,
            JSON.stringify({ path: '/settings', top: 'far' }),
        )
        expect(takeScrollAfterRestart('/settings', sessionStorage)).toBeNull()
        expect(takeScrollAfterRestart('/settings', null)).toBeNull()
    })

    it('brings the content area back to its place after the start', () => {
        const frames: FrameRequestCallback[] = []
        vi.spyOn(window, 'requestAnimationFrame').mockImplementation((callback) => {
            frames.push(callback)
            return frames.length
        })
        // The content area of jsdom takes any position.
        let top = 0
        Object.defineProperty(container, 'scrollTop', {
            configurable: true,
            get: () => top,
            set: (value: number) => {
                top = value
            },
        })
        sessionStorage.setItem(
            restartScrollStorageKey,
            JSON.stringify({ path: '/settings', top: 420 }),
        )

        restoreScrollAfterRestart(window, sessionStorage)
        // Not before the next frame, after the router placed the page at its top.
        expect(top).toBe(0)
        frames.shift()!(0)
        expect(top).toBe(420)
        expect(frames).toHaveLength(0)
        expect(sessionStorage.getItem(restartScrollStorageKey)).toBeNull()
    })
})

/** A restart with fake timers and a fake reload. */
function setup(overrides: Partial<ThemeRestartOptions> = {}) {
    const state = { applies: true, differs: true, busy: false }
    const timers = new Map<number, () => void>()
    let nextTimer = 1
    const options: ThemeRestartOptions = {
        applies: () => state.applies,
        differsFromLaunch: () => state.differs,
        busy: () => state.busy,
        beforeRestart: vi.fn(() => Promise.resolve()),
        restart: vi.fn(),
        onWaitingChange: vi.fn(),
        setTimeout: vi.fn((handler: () => void) => {
            const id = nextTimer++
            timers.set(id, handler)
            return id
        }),
        clearTimeout: vi.fn((id: number) => {
            timers.delete(id)
        }),
        ...overrides,
    }
    const restart = createThemeRestart(options)
    /** Runs the timers that are due (the pause after the last change). */
    const elapse = async () => {
        const due = [...timers.values()]
        timers.clear()
        for (const handler of due) {
            handler()
        }
        await Promise.resolve()
        await Promise.resolve()
    }
    return { state, options, restart, elapse, timers }
}

/** A saving that the test completes. */
function saving() {
    let resolve!: () => void
    let reject!: (error: unknown) => void
    const promise = new Promise<void>((done, fail) => {
        resolve = done
        reject = fail
    })
    return { promise, resolve, reject }
}

async function settled(): Promise<void> {
    for (let index = 0; index < 5; index++) {
        await Promise.resolve()
    }
}

describe('restart after a change of the theme', () => {
    it('starts the app again once the change is saved and a moment passed', async () => {
        const { restart, options, elapse } = setup()
        const save = saving()

        const tracked = restart.track(save.promise)
        expect(tracked).toBe(save.promise)
        await settled()
        expect(options.setTimeout).not.toHaveBeenCalled()

        save.resolve()
        await settled()
        expect(options.setTimeout).toHaveBeenCalledWith(
            expect.any(Function),
            restartSettleMilliseconds,
        )
        expect(options.restart).not.toHaveBeenCalled()

        await elapse()
        expect(options.beforeRestart).toHaveBeenCalledOnce()
        expect(options.restart).toHaveBeenCalledOnce()
    })

    it('does nothing but save where the status bar follows by itself', async () => {
        const { restart, state, options, elapse } = setup()
        state.applies = false
        const save = saving()

        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()

        expect(options.setTimeout).not.toHaveBeenCalled()
        expect(options.restart).not.toHaveBeenCalled()
    })

    it('starts again once for quick changes, after the last one is saved', async () => {
        const { restart, options, elapse, timers } = setup()
        const first = saving()
        const second = saving()

        restart.track(first.promise)
        restart.track(second.promise)
        first.resolve()
        await settled()
        expect(timers.size).toBe(0)

        second.resolve()
        await settled()
        expect(timers.size).toBe(1)

        // Another change within the pause starts the pause again.
        const third = saving()
        restart.track(third.promise)
        expect(timers.size).toBe(0)
        third.resolve()
        await settled()
        await elapse()

        expect(options.restart).toHaveBeenCalledOnce()
    })

    it('does not start again when the theme of the start is shown again', async () => {
        const { restart, state, options, elapse } = setup()
        const save = saving()
        state.differs = false

        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()

        expect(options.restart).not.toHaveBeenCalled()
    })

    it('starts again after a failed save only if another theme is still shown', async () => {
        const { restart, state, options, elapse } = setup()
        const failed = saving()
        // The saver shows the saved theme again, which is the theme of the start.
        state.differs = false

        const tracked = restart.track(failed.promise)
        failed.reject(new Error('offline'))
        await expect(tracked).rejects.toThrow('offline')
        await settled()
        await elapse()

        expect(options.restart).not.toHaveBeenCalled()
    })

    it('waits while music plays and starts again once it stops', async () => {
        const { restart, state, options, elapse } = setup()
        const save = saving()
        state.busy = true

        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()
        expect(options.restart).not.toHaveBeenCalled()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(true)

        // Still playing: nothing happens.
        restart.playbackChanged()
        await settled()
        expect(options.restart).not.toHaveBeenCalled()

        state.busy = false
        restart.playbackChanged()
        await settled()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(false)
        expect(options.beforeRestart).toHaveBeenCalledOnce()
        expect(options.restart).toHaveBeenCalledOnce()
    })

    it('stops waiting when the theme of the start is chosen again while music plays', async () => {
        const { restart, state, options, elapse } = setup()
        state.busy = true
        const first = saving()
        restart.track(first.promise)
        first.resolve()
        await settled()
        await elapse()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(true)

        state.differs = false
        const back = saving()
        restart.track(back.promise)
        back.resolve()
        await settled()
        await elapse()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(false)

        state.busy = false
        restart.playbackChanged()
        await settled()
        expect(options.restart).not.toHaveBeenCalled()
    })

    it('saves what has to survive before it starts again', async () => {
        const order: string[] = []
        let finishSave!: () => void
        const { restart, options, elapse } = setup({
            beforeRestart: vi.fn(
                () =>
                    new Promise<void>((resolve) => {
                        order.push('save')
                        finishSave = () => {
                            order.push('saved')
                            resolve()
                        }
                    }),
            ),
            restart: vi.fn(() => {
                order.push('restart')
            }),
        })
        const save = saving()
        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()
        expect(options.restart).not.toHaveBeenCalled()

        finishSave()
        await settled()
        expect(order).toEqual(['save', 'saved', 'restart'])
    })

    it('waits again when music starts while it saves', async () => {
        let finishSave!: () => void
        const { restart, state, options, elapse } = setup({
            beforeRestart: vi.fn(
                () =>
                    new Promise<void>((resolve) => {
                        finishSave = resolve
                    }),
            ),
        })
        const save = saving()
        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()

        state.busy = true
        finishSave()
        await settled()
        expect(options.restart).not.toHaveBeenCalled()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(true)
    })

    it('starts again even if what has to survive could not be saved', async () => {
        const { restart, options, elapse } = setup({
            beforeRestart: vi.fn(() => Promise.reject(new Error('offline'))),
        })
        const save = saving()
        restart.track(save.promise)
        save.resolve()
        await settled()
        await elapse()
        await settled()

        expect(options.restart).toHaveBeenCalledOnce()
    })

    it('forgets the changes of a profile that is no longer selected', async () => {
        const { restart, state, options, elapse, timers } = setup()
        const save = saving()
        restart.track(save.promise)
        restart.reset()
        save.resolve()
        await settled()
        expect(timers.size).toBe(0)

        state.busy = true
        const waiting = saving()
        restart.track(waiting.promise)
        waiting.resolve()
        await settled()
        await elapse()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(true)

        restart.reset()
        expect(options.onWaitingChange).toHaveBeenLastCalledWith(false)
        state.busy = false
        restart.playbackChanged()
        await settled()
        expect(options.restart).not.toHaveBeenCalled()
    })
})
