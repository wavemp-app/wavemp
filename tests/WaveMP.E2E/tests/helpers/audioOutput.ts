import type { Page } from '@playwright/test'

// A browser under load may need more than a moment to start the audio output of a page: the audio
// graph of the player (Web Audio) is still suspended when play stops waiting for it, so the music
// starts without it, and the visualization, which listens to the graph, waits for it. Chromium may
// also fail to open the audio device of the graph at all; it then reports an error and suspends
// the graph until the page asks it to resume again.

/** The name of the function on the window that lets the held audio output start. */
const startName = '__wavempStartAudioOutput'

/**
 * Holds the audio output of every page the tab loads afterwards until {@link startAudioOutput}:
 * until then its audio graph reports the state suspended, and asking it to resume waits. Then it
 * runs and reports the change, as a browser does once its audio output started. Call it before the
 * page loads.
 */
export async function holdAudioOutput(page: Page): Promise<void> {
    await page.addInitScript((name) => {
        let release: () => void = () => undefined
        const released = new Promise<void>((resolve) => {
            release = resolve
        })
        Object.defineProperty(window, name, { value: () => release() })

        const Context = window.AudioContext
        class HeldContext extends Context {
            private started = false
            private readonly start: Promise<void>

            constructor(options?: AudioContextOptions) {
                super(options)
                void super.suspend()
                this.start = released
                    .then(() => super.resume())
                    .then(() => {
                        this.started = true
                        this.dispatchEvent(new Event('statechange'))
                    })
            }

            override get state(): AudioContextState {
                return this.started ? super.state : 'suspended'
            }

            override resume(): Promise<void> {
                return this.started ? super.resume() : this.start
            }
        }

        window.AudioContext = HeldContext
    }, startName)
}

/**
 * Lets the held audio output start (see {@link holdAudioOutput}). It is no gesture of the user: no
 * click, tap or key press reaches the page.
 */
export async function startAudioOutput(page: Page): Promise<void> {
    await page.evaluate((name) => {
        ;(window as unknown as Record<string, () => void>)[name]!()
    }, startName)
}

/** The name of the object on the window that lets the audio device fail and work again. */
const deviceName = '__wavempAudioDevice'

/**
 * Lets a test fail the audio device of every page the tab loads afterwards
 * ({@link failAudioDevice}) and let it work again ({@link restoreAudioDevice}). Until then the audio
 * graphs of the page run as usual. Call it before the page loads.
 */
export async function controlAudioDevice(page: Page): Promise<void> {
    await page.addInitScript((name) => {
        let failing = false
        const contexts: FailingContext[] = []
        Object.defineProperty(window, name, {
            value: {
                fail: () => {
                    failing = true
                    contexts.forEach((context) => context.fail())
                },
                restore: () => {
                    failing = false
                },
            },
        })

        // As Chromium reports it when the device of a graph cannot be opened or is lost: an error,
        // then the graph is suspended. Asking it to resume reports the error again and waits, and a
        // graph whose resume failed tries the device again only after it was suspended.
        const Context = window.AudioContext
        class FailingContext extends Context {
            /** A resume failed: the next one tries the device only after a suspend. */
            private blocked = false
            private readonly waiting: (() => void)[] = []

            constructor(options?: AudioContextOptions) {
                super(options)
                contexts.push(this)
            }

            override resume(): Promise<void> {
                if (failing) {
                    this.blocked = true
                    window.setTimeout(() => this.dispatchEvent(new Event('error')), 0)
                }

                if (this.blocked) {
                    return new Promise((resolve) => this.waiting.push(resolve))
                }

                return super.resume().then(() => {
                    this.waiting.splice(0).forEach((resolve) => resolve())
                })
            }

            override suspend(): Promise<void> {
                this.blocked = false
                return super.suspend()
            }

            /** The device fails: an error, then the graph is suspended. */
            fail(): void {
                this.dispatchEvent(new Event('error'))
                void super.suspend()
            }
        }

        window.AudioContext = FailingContext
    }, deviceName)
}

interface AudioDevice {
    fail(): void
    restore(): void
}

/**
 * Lets the audio device of the page fail (see {@link controlAudioDevice}) until
 * {@link restoreAudioDevice}. It is no gesture of the user.
 */
export async function failAudioDevice(page: Page): Promise<void> {
    await page.evaluate((name) => {
        ;(window as unknown as Record<string, AudioDevice>)[name]!.fail()
    }, deviceName)
}

/**
 * Lets the failing audio device of the page work again (see {@link controlAudioDevice}). It is no
 * gesture of the user: no click, tap or key press reaches the page, and nothing resumes the audio
 * graph by itself.
 */
export async function restoreAudioDevice(page: Page): Promise<void> {
    await page.evaluate((name) => {
        ;(window as unknown as Record<string, AudioDevice>)[name]!.restore()
    }, deviceName)
}
