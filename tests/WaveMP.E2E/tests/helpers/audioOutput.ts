import type { Page } from '@playwright/test'

// A browser under load may need more than a moment to start the audio output of a page: the audio
// graph of the player (Web Audio) is still suspended when play stops waiting for it, so the music
// starts without it, and the visualization, which listens to the graph, waits for it.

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
