import { expect, test, type APIRequestContext, type Page } from '../helpers/test'
import { send, sessionHeaders } from '../../screenshots/helpers'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from '../helpers/api'
import {
    attachRecording,
    controlLockScreen,
    hasToken,
    part,
    recordedSamples,
    startRecording,
    traceMediaElements,
    transport,
} from '../helpers/background'
import { homeUrl, profileTile } from '../helpers/navigation'
import { emptyStorageState } from '../helpers/storage'

// The next song follows by itself on iPhone and iPad (#364), in WebKit with the screen of an
// iPhone and an iPad (projects "webkit-iphone" and "webkit-ipad"), as the app installed on the home
// screen (display mode standalone). WebKit there refuses to start an audio element with sound that
// was never loaded or played within a gesture of the user (play() fails with NotAllowedError), and
// the element keeps that permission once it has it. The player plays the next song on its second
// element, which it loads before the current song ends, long after the tap that started the music:
// before the fix, the next song was shown but stayed paused.
//
// The WebKit of Playwright has no such restriction, so the init script of requireGestureForAudio
// adds it as the WebKit of the iOS simulators showed it in their logs ("User gesture required for
// audio rate change"): a play of an audible element that was never loaded, given a source or
// played within a second after a tap, click or key press of the user is refused. A second, because
// WebKit lets a gesture carry over to what the page does in the moments after it (a request, a
// timer); the model is rather generous, so the tests show the bug and not a stricter model.
//
// Each test saves a queue of four songs that waits paused at its first song: Loose Song (60
// seconds), First Song, Second Song and First Song again (two seconds each, see
// scripts/generate-media.sh). The test taps play, and once more than the second of the gesture has
// passed, it moves Loose Song to its last seconds the way the lock screen does (the action seekto
// of the media session, no gesture). The player then loads the next song without a gesture, and
// the whole queue has to play through by itself: with the crossfade off (gapless) and on, with
// shuffle off and on, and with the songs played directly and transcoded (HLS). The transcoded
// tests make the browser tell the server it plays WAV only, which no test song is, so every song
// arrives as HLS and attaches through hls.js.

test.describe.configure({ mode: 'serial' })
test.use({ storageState: emptyStorageState, locale: 'en-US' })

/** Touch points of an iPhone and an iPad. */
const appleTouchPoints = 5

/** Key of the id of the device in the local storage of the web app (src/player/device.ts). */
const deviceIdKey = 'wavemp.device-id'

/** How long to wait for the page to load the profile and its queue. */
const loadTime = { timeout: 15_000 }

/** How long the four songs may take from the jump to the end of Loose Song until the queue ended. */
const playThrough = { timeout: 30_000 }

/** Milliseconds a gesture of the user carries over in the model of WebKit (see above). */
const gestureWindow = 1000

/** The second the test moves Loose Song to (it lasts 60 seconds). */
const nearTheEnd = 57

/** The songs of the queue, in the order they play. */
const queueTitles = ['Loose Song', 'First Song', 'Second Song', 'First Song'] as const

/** State of the model of WebKit in the page. */
interface GestureWindow {
    /** Plays the model refused. */
    e2eRefusedPlays: string[]
    /** Refuse every play without a gesture, also of elements that may start (the blocked test). */
    e2eRefuseAll: boolean
    e2eLockScreen: Record<string, MediaSessionActionHandler | null>
}

/** iPhone and iPad as the player recognizes them: Web Audio, touch points and gesture events. */
async function emulateAppleDevice(page: Page): Promise<void> {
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
async function emulateStandalone(page: Page): Promise<void> {
    await page.addInitScript(() => {
        const matchMedia = window.matchMedia.bind(window)
        window.matchMedia = (query: string) => {
            const list = matchMedia(query)
            if (!/display-mode:\s*standalone/.test(query)) {
                return list
            }

            // A whole MediaQueryList: the app also listens to changes of the display mode.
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

/** The restriction of WebKit on iPhone and iPad for audio elements (see the top of the file). */
async function requireGestureForAudio(page: Page): Promise<void> {
    await page.addInitScript((windowMs) => {
        const state = window as unknown as GestureWindow
        state.e2eRefusedPlays = []
        state.e2eRefuseAll = false
        let lastGesture = Number.NEGATIVE_INFINITY
        // On the window in the capture phase, before any listener of the app sees the event.
        for (const type of ['touchend', 'click', 'keydown', 'mouseup', 'pointerup']) {
            window.addEventListener(
                type,
                (event) => {
                    if (event.isTrusted) {
                        lastGesture = performance.now()
                    }
                },
                { capture: true },
            )
        }

        const inGesture = (): boolean => performance.now() - lastGesture <= windowMs
        const allowed = new WeakSet<HTMLMediaElement>()
        const prototype = HTMLMediaElement.prototype
        const { load, play } = prototype
        const src = Object.getOwnPropertyDescriptor(prototype, 'src')!
        prototype.load = function (this: HTMLMediaElement): void {
            if (inGesture()) {
                allowed.add(this)
            }

            load.call(this)
        }
        Object.defineProperty(prototype, 'src', {
            configurable: true,
            get(this: HTMLMediaElement) {
                return src.get!.call(this)
            },
            set(this: HTMLMediaElement, value: string) {
                if (inGesture()) {
                    allowed.add(this)
                }

                src.set!.call(this, value)
            },
        })
        prototype.play = function (this: HTMLMediaElement): Promise<void> {
            const gesture = inGesture()
            if (gesture) {
                allowed.add(this)
            }

            const audible = !this.muted && this.volume > 0
            if ((audible && !allowed.has(this)) || (state.e2eRefuseAll && !gesture)) {
                state.e2eRefusedPlays.push(this.currentSrc.replace(/\?.*$/, ''))
                return Promise.reject(
                    new DOMException(
                        'User gesture required for audio rate change',
                        'NotAllowedError',
                    ),
                )
            }

            return play.call(this)
        }
    }, gestureWindow)
}

/**
 * Lets the browser tell the server that it plays WAV only, a format of none of the test songs, so
 * every song arrives transcoded as HLS. (Without any format the server answers 400.)
 */
async function playOnlyHls(page: Page): Promise<void> {
    await page.addInitScript(() => {
        const prototype = HTMLMediaElement.prototype
        const { canPlayType } = prototype
        prototype.canPlayType = function (this: HTMLMediaElement, type: string) {
            if (!type.startsWith('audio/')) {
                return canPlayType.call(this, type)
            }

            return type.startsWith('audio/wav') ? 'probably' : ''
        }
    })
}

/** The profile of the running test. */
let listener: TestUser | null = null

interface QueueOptions {
    readonly crossfade: boolean
    readonly shuffle: boolean
}

/**
 * Selects the profile of the test with autoplay off and the crossfade of the options, and the four
 * songs as its queue, which waits paused at Loose Song on the device of the page.
 */
async function startWith(
    page: Page,
    request: APIRequestContext,
    profile: TestUser,
    options: QueueOptions,
): Promise<void> {
    const headers = await sessionHeaders(request, profile.id)
    await send(request, headers, 'patch', '/api/v1/me/settings', {
        language: 'en',
        autoplay: { enabled: false },
        // Songs of the same album fade into each other as well, so every change of song fades.
        crossfade: {
            enabled: options.crossfade,
            seconds: 1,
            albumsGapless: false,
        },
    })
    const trackIds: string[] = []
    for (const title of queueTitles) {
        trackIds.push(await findTrackId(request, title))
    }

    const device = {
        id: `webkit-next-${uniqueSuffix()}`,
        name: 'Safari · iPhone',
    }
    await send(request, headers, 'put', '/api/v1/me/playback-state', {
        items: trackIds.map((trackId) => ({ trackId })),
        currentIndex: 0,
        positionMilliseconds: 0,
        shuffle: options.shuffle,
        // Shuffled: the positions of the items before shuffling; the queue plays in its order.
        originalOrder: options.shuffle ? [3, 1, 2, 0] : [],
        repeat: 'Off',
        device,
    })

    // The saved queue belongs to this device, so the player takes it over without a notice.
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value), [
        deviceIdKey,
        device.id,
    ] as const)
    await page.goto('/profiles', { waitUntil: 'domcontentloaded' })
    await profileTile(page, profile.name).click()
    await expect(page).toHaveURL(homeUrl, loadTime)
    await expect(part(page, 'now-playing-title')).toHaveText(queueTitles[0], loadTime)
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/, loadTime)
    await expect(part(page, 'btn-shuffle').first()).toHaveAttribute(
        'data-state',
        options.shuffle ? 'on' : 'off',
    )
}

/**
 * Taps play, waits until Loose Song plays and the gesture of the tap is over, and moves the song to
 * its last seconds from the lock screen, so the next song loads without a gesture.
 */
async function playAndJumpToTheEnd(page: Page): Promise<void> {
    await part(page, 'btn-play').click()
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/, loadTime)
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/, loadTime)
    // More than the second a gesture carries over, measured on the clock of the page.
    await page.evaluate(
        (wait) => new Promise((resolve) => setTimeout(resolve, wait)),
        gestureWindow + 500,
    )
    await startRecording(page)
    await page.evaluate((seekTime) => {
        const handler = (window as unknown as GestureWindow).e2eLockScreen.seekto
        if (!handler) {
            throw new Error('The app handles no seekto of the lock screen.')
        }

        handler({ action: 'seekto', seekTime })
    }, nearTheEnd)
}

/** The titles the transport bar showed while playing, without repeats in a row. */
async function playedTitles(page: Page): Promise<string[]> {
    const titles: string[] = []
    for (const sample of await recordedSamples(page)) {
        if (hasToken(sample, 'playing') && sample.title !== titles.at(-1)) {
            titles.push(sample.title)
        }
    }

    return titles
}

function refusedPlays(page: Page): Promise<string[]> {
    return page.evaluate(() => (window as unknown as GestureWindow).e2eRefusedPlays)
}

test.beforeEach(async ({ page, request }) => {
    test.setTimeout(90_000)
    await emulateAppleDevice(page)
    await emulateStandalone(page)
    await requireGestureForAudio(page)
    await controlLockScreen(page)
    await traceMediaElements(page)
    await page.goto('/profiles', { waitUntil: 'domcontentloaded' })
    const capable = await page.evaluate(
        () => 'AudioContext' in window && 'mediaSession' in navigator,
    )
    // As in background-playback.spec.ts: the WebKit of Windows has neither API; npm run
    // test:webkit runs the tests in the WebKit of Linux, where a missing API fails them.
    test.skip(
        !capable && process.platform === 'win32',
        'The WebKit of Windows has no Web Audio or Media Session; ' +
            'npm run test:webkit runs the tests in the Playwright image',
    )
    expect(capable, 'WebKit with Web Audio and the Media Session API').toBe(true)
    listener = await createUser(request, `Next ${uniqueSuffix()}`)
})

test.afterEach(async ({ page, request }, testInfo) => {
    await attachRecording(page, testInfo)
    if (listener) {
        await deleteUser(request, listener.id)
        listener = null
    }
})

const variants = [
    { name: 'direct, gapless', crossfade: false, shuffle: false, hls: false },
    {
        name: 'direct, gapless, shuffled',
        crossfade: false,
        shuffle: true,
        hls: false,
    },
    {
        name: 'direct, with crossfade',
        crossfade: true,
        shuffle: false,
        hls: false,
    },
    {
        name: 'direct, with crossfade, shuffled',
        crossfade: true,
        shuffle: true,
        hls: false,
    },
    {
        name: 'transcoded, gapless, shuffled',
        crossfade: false,
        shuffle: true,
        hls: true,
    },
    {
        name: 'transcoded, with crossfade',
        crossfade: true,
        shuffle: false,
        hls: true,
    },
] as const

for (const variant of variants) {
    test(`plays the whole queue through by itself (${variant.name})`, async ({ page, request }) => {
        if (variant.hls) {
            await playOnlyHls(page)
        }

        // How the server delivers each song of the queue: directly or transcoded as HLS.
        const methods: string[] = []
        page.on('response', async (response) => {
            if (/\/api\/v1\/tracks\/[^/]+\/playback\b/.test(response.url()) && response.ok()) {
                const body = (await response.json().catch(() => null)) as {
                    method?: string
                    protocol?: string
                } | null
                methods.push(body?.protocol === 'Hls' ? 'Hls' : (body?.method ?? 'unknown'))
            }
        })

        await startWith(page, request, listener!, variant)
        await playAndJumpToTheEnd(page)

        // Every song follows by itself; the queue ends paused at the end of its last song.
        await expect.poll(() => playedTitles(page), playThrough).toEqual([...queueTitles])
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused', playThrough)
        await expect(part(page, 'now-playing-title')).toHaveText(queueTitles.at(-1)!)
        expect(await refusedPlays(page)).toEqual([])

        // Nothing paused between the songs, and the player never showed a refused start.
        const samples = await recordedSamples(page)
        const lastPlaying = samples.findLastIndex((sample) => hasToken(sample, 'playing'))
        const between = samples.slice(0, lastPlaying + 1)
        expect(between.filter((sample) => !hasToken(sample, 'playing'))).toEqual([])
        expect(samples.filter((sample) => hasToken(sample, 'blocked'))).toEqual([])

        expect(methods.length).toBeGreaterThanOrEqual(queueTitles.length)
        // Played directly where the browser can (the MP3 songs; the WebKit of Linux has the FLAC
        // of Second Song transcoded), all transcoded in the HLS variants.
        if (variant.hls) {
            expect(new Set(methods)).toEqual(new Set(['Hls']))
        } else {
            expect(methods).toContain('DirectPlay')
        }
    })
}

test('explains a start of the next song that the browser refuses', async ({ page, request }) => {
    await startWith(page, request, listener!, {
        crossfade: false,
        shuffle: false,
    })
    await playAndJumpToTheEnd(page)
    // From now on the browser refuses every start without a gesture of the user.
    await page.evaluate(() => {
        ;(window as unknown as GestureWindow).e2eRefuseAll = true
    })

    // The next song waits in a state of its own, with a notice, instead of a silent pause.
    await expect(transport(page)).toHaveAttribute('data-state', /\bblocked\b/, playThrough)
    await expect(part(page, 'now-playing-title')).toHaveText(queueTitles[1])
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    const message = part(page, 'transport-message')
    await expect(message).toHaveAttribute('data-state', 'blocked')
    await expect(message).toHaveText(
        'The browser did not let the song start by itself. Press play to continue.',
    )
    expect((await refusedPlays(page)).length).toBeGreaterThan(0)

    // A tap on play starts it, and the notice is gone.
    await page.evaluate(() => {
        ;(window as unknown as GestureWindow).e2eRefuseAll = false
    })
    await part(page, 'btn-play').click()
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/, loadTime)
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bblocked\b/)
    await expect(message).toHaveAttribute('data-state', 'empty')
})
